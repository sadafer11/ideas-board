using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using SkiaSharp;

namespace IdeasBoard;

/// A 3D model: corners, and triangles between them, in groups that share a color or a picture.
public sealed class SolidFile
{
    /// Dots: a picture on the surface. Glow: it has its own light. Clear: one can see through it.
    public sealed class Skin { public Vector4 Color = new(0.72f, 0.74f, 0.78f, 1); public int[]? Dots; public int W, H; public bool Glow, Clear, Cut; }
    public sealed class Group { public int[] Corners = []; public Skin Skin = new(); }
    public Vector3[] At = []; public Vector3[] Facing = []; public Vector2[]? Spot; public Vector4[]? Tone; public List<Group> Groups = []; public bool UpIsZ;
    public Vector3 Low, High; public int Triangles => Groups.Sum(g => g.Corners.Length / 3);
    public const int Most = 12_000_000;

    public static SolidFile Read(string path)
    {
        var f = new FileInfo(path); if (f.Length > 900_000_000) throw new Reader.Cannot("This model is very large, so it opened in its own program.");
        using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var m = f.Extension.ToLowerInvariant() switch { ".stl" => Stl(s), ".glb" => Glb(All(s)), _ => Obj(s, Path.GetDirectoryName(path)!) };
        m.Groups.RemoveAll(g => g.Corners.Length == 0); if (m.At.Length == 0 || m.Groups.Count == 0) throw new Reader.Cannot("There is no shape in this model that could be shown here, so it opened in its own program."); m.Finish(); return m;
    }
    static byte[] All(Stream s) { var b = new byte[s.Length]; s.ReadExactly(b); return b; }

    void Finish()
    {
        for (int i = 0; i < At.Length; i++) if (!float.IsFinite(At[i].X + At[i].Y + At[i].Z)) At[i] = default; var used = new bool[At.Length]; Low = new(float.MaxValue); High = new(float.MinValue); foreach (var g in Groups) foreach (int i in g.Corners) { Low = Vector3.Min(Low, At[i]); High = Vector3.Max(High, At[i]); }
        if (Facing.Length == At.Length) return;
        // Nothing was said about how the light falls. Sides that meet at a low angle look round, and the others keep their edge.
        var flat = new List<Vector3>(); var near = new Dictionary<Vector3, List<int>>(); foreach (var g in Groups) for (int i = 0; i + 2 < g.Corners.Length; i += 3) { var (a, b, c) = (At[g.Corners[i]], At[g.Corners[i + 1]], At[g.Corners[i + 2]]); foreach (var p in new[] { a, b, c }) { if (!near.TryGetValue(p, out var l)) near[p] = l = []; l.Add(flat.Count); } flat.Add(Vector3.Cross(b - a, c - a)); }
        var unit = flat.Select(Unit).ToArray(); int no = 0, t = 0; var at = new Vector3[flat.Count * 3]; var face = new Vector3[at.Length]; var spot = Spot == null ? null : new Vector2[at.Length]; var tone = Tone == null ? null : new Vector4[at.Length];
        foreach (var g in Groups) for (int i = 0; i + 2 < g.Corners.Length; i += 3, t++) for (int k = 0; k < 3; k++, no++)
        {
            int c = g.Corners[i + k]; at[no] = At[c]; if (spot != null) spot[no] = Spot![c]; if (tone != null) tone[no] = Tone![c]; var all = near[At[c]]; Vector3 n = default; for (int q = 0; q < all.Count && q < 64; q++) if (Vector3.Dot(unit[all[q]], unit[t]) > 0.72f) n += flat[all[q]]; face[no] = n == default ? unit[t] : Unit(n); g.Corners[i + k] = no;
        }
        (At, Facing, Spot, Tone) = (at, face, spot, tone);
    }
    static Vector3 Unit(Vector3 v) { float l = v.Length(); return l > 1e-20f && float.IsFinite(l) ? v / l : Vector3.UnitY; }

    // ---------- STL ----------

    static SolidFile Stl(Stream s)
    {
        var head = new byte[84]; int n = s.ReadAtLeast(head, 84, false); if (n == 84 && BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(80)) is var count && count > 0 && 84 + 50L * count <= s.Length && (84 + 50L * count == s.Length || !Encoding.ASCII.GetString(head, 0, 5).Equals("solid", StringComparison.OrdinalIgnoreCase)))
        {
            if (count > Most) throw new Reader.Cannot("This model is very large, so it opened in its own program."); var m = new SolidFile { UpIsZ = true, At = new Vector3[count * 3], Facing = new Vector3[count * 3] }; var all = new int[count * 3]; var one = new byte[50 * 4096]; int i = 0;
            while (i < all.Length) { int want = (int)Math.Min(4096, count - i / 3) * 50; s.ReadExactly(one, 0, want); for (int k = 0; k < want; k += 50) { var f = MemoryMarshal.Cast<byte, float>(one.AsSpan(k, 48)); Vector3 a = new(f[3], f[4], f[5]), b = new(f[6], f[7], f[8]), c = new(f[9], f[10], f[11]), d = Unit(Vector3.Cross(b - a, c - a)); (m.At[i], m.At[i + 1], m.At[i + 2]) = (a, b, c); m.Facing[i] = m.Facing[i + 1] = m.Facing[i + 2] = d; (all[i], all[i + 1], all[i + 2]) = (i, i + 1, i + 2); i += 3; } }
            m.Groups.Add(new() { Corners = all }); return m;
        }
        s.Position = 0; var at = new List<Vector3>(); using var r = new StreamReader(s); while (r.ReadLine() is { } line) { var t = line.AsSpan().Trim(); if (!t.StartsWith("vertex", StringComparison.OrdinalIgnoreCase)) continue; at.Add(Three(line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), 1)); if (at.Count > Most * 3) break; } while (at.Count % 3 != 0) at.RemoveAt(at.Count - 1);
        var p = at.ToArray(); var face = new Vector3[p.Length]; for (int i = 0; i < p.Length; i += 3) face[i] = face[i + 1] = face[i + 2] = Unit(Vector3.Cross(p[i + 1] - p[i], p[i + 2] - p[i])); return new SolidFile { UpIsZ = true, At = p, Facing = face, Groups = [new() { Corners = Enumerable.Range(0, p.Length).ToArray() }] };
    }
    static float F(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    static Vector3 Three(string[] p, int from) => p.Length > from + 2 ? new(F(p[from]), F(p[from + 1]), F(p[from + 2])) : default;

    // ---------- OBJ ----------

    static SolidFile Obj(Stream s, string folder)
    {
        List<Vector3> v = [], n = []; List<Vector2> t = []; List<Vector4> tone = []; var seen = new Dictionary<(int, int, int), int>(); List<Vector3> at = [], face = []; List<Vector2> spot = []; List<Vector4> tones = []; var groups = new Dictionary<string, (List<int> Corners, Skin Skin)>(); var skins = new Dictionary<string, Skin>(); var now = Group_(""); bool allFace = true; int total = 0;
        (List<int>, Skin) Group_(string name) { if (!groups.TryGetValue(name, out var g)) groups[name] = g = ([], skins.GetValueOrDefault(name) ?? new Skin()); return g; }
        using var r = new StreamReader(s); string? more = null;
        while (r.ReadLine() is { } line)
        {
            if (more != null) { line = more + line; more = null; } if (line.EndsWith('\\')) { more = line[..^1] + " "; continue; } var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries); if (p.Length < 2) continue;
            switch (p[0])
            {
                case "v": v.Add(Three(p, 1)); if (p.Length >= 7) { while (tone.Count < v.Count - 1) tone.Add(Vector4.One); tone.Add(new(Three(p, 4), 1)); } break; case "vn": n.Add(Unit(Three(p, 1))); break; case "vt": t.Add(new(F(p[1]), p.Length > 2 ? 1 - F(p[2]) : 0)); break;
                case "mtllib": Mtl(string.Join(' ', p[1..]), folder, skins); break; case "usemtl": now = Group_(string.Join(' ', p[1..])); break;
                case "f":
                    int first = -1, last = -1; for (int i = 1; i < p.Length; i++)
                    {
                        var c = p[i].Split('/'); int I(int k, int count) => k < c.Length && int.TryParse(c[k], out int x) ? x < 0 ? count + x : x - 1 : -1; var key = (I(0, v.Count), I(1, t.Count), I(2, n.Count)); if (key.Item1 < 0 || key.Item1 >= v.Count) break;
                        if (!seen.TryGetValue(key, out int no)) { seen[key] = no = at.Count; at.Add(v[key.Item1]); spot.Add(key.Item2 >= 0 && key.Item2 < t.Count ? t[key.Item2] : default); bool has = key.Item3 >= 0 && key.Item3 < n.Count; allFace &= has; face.Add(has ? n[key.Item3] : default); if (tone.Count > 0) tones.Add(key.Item1 < tone.Count ? tone[key.Item1] : Vector4.One); }
                        if (first < 0) first = no; else if (last < 0) last = no; else { now.Item1.Add(first); now.Item1.Add(last); now.Item1.Add(no); last = no; if (++total > Most) throw new Reader.Cannot("This model is very large, so it opened in its own program."); }
                    }
                    break;
            }
        }
        return new SolidFile { At = [.. at], Facing = allFace ? [.. face] : [], Spot = t.Count > 0 ? [.. spot] : null, Tone = tones.Count == at.Count && tones.Count > 0 ? [.. tones] : null, Groups = groups.Values.Select(g => new Group { Corners = [.. g.Corners], Skin = g.Skin }).ToList() };
    }
    static void Mtl(string name, string folder, Dictionary<string, Skin> skins)
    {
        // The colors lie in a file beside it, and it may also be missing.
        if (MarkdownFile.Near(name.Replace('\\', '/').Replace("%", "%25"), folder) is not { } file || new FileInfo(file).Length > 20_000_000) return; Skin? k = null; foreach (var line in File.ReadLines(file))
        {
            var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries); if (p.Length < 2) continue; if (p[0] == "newmtl") { skins[string.Join(' ', p[1..])] = k = new(); continue; } if (k == null) continue;
            switch (p[0]) { case "Kd": k.Color = new(Three(p, 1), k.Color.W); break; case "d": k.Color.W = Math.Clamp(F(p[^1]), 0, 1); k.Clear = k.Color.W < 0.99f; break; case "Tr": k.Color.W = Math.Clamp(1 - F(p[1]), 0, 1); k.Clear = k.Color.W < 0.99f; break; case "map_Kd": if (MarkdownFile.Near(p[^1].Replace('\\', '/'), folder) is { } pic && new FileInfo(pic).Length < 100_000_000) { Paint(k, File.ReadAllBytes(pic)); if (k.Dots != null && k.Color is { X: 0, Y: 0, Z: 0 }) k.Color = new(1, 1, 1, k.Color.W); } break; }
        }
    }
    static void Paint(Skin k, byte[] picture)
    {
        using var codec = SKCodec.Create(new MemoryStream(picture)); if (codec == null || (long)codec.Info.Width * codec.Info.Height > 100_000_000) return; using var all = SKBitmap.Decode(codec, new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul)); if (all == null) return;
        double f = Math.Min(1, 2048.0 / Math.Max(all.Width, all.Height)); using var small = f < 1 ? all.Resize(new SKImageInfo((int)(all.Width * f), (int)(all.Height * f), SKColorType.Bgra8888, SKAlphaType.Unpremul), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)) : null; var b = small ?? all; k.Dots = MemoryMarshal.Cast<byte, int>(b.GetPixelSpan()).ToArray(); (k.W, k.H) = (b.Width, b.Height);
    }

    // ---------- GLB ----------

    static SolidFile Glb(byte[] b)
    {
        static uint U(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at)); if (b.Length < 20 || U(b, 0) != 0x46546C67 || U(b, 4) != 2) throw new Reader.Cannot("This model could not be read here, so it opened in its own program."); int json = checked((int)U(b, 12)); using var doc = JsonDocument.Parse(b.AsMemory(20, json)); var root = doc.RootElement; int data = 20 + json + 8; int long_ = data <= b.Length ? checked((int)U(b, data - 8)) : 0; if (data + (long)long_ > b.Length) throw new InvalidDataException();
        foreach (var x in List(root, "extensionsRequired")) if (x.GetString() is "KHR_draco_mesh_compression" or "EXT_meshopt_compression" or "KHR_meshopt_compression") throw new Reader.Cannot("This model is packed in a way the app cannot read, so it opened in its own program.");
        static JsonElement[] List(JsonElement e, string n) => e.TryGetProperty(n, out var a) && a.ValueKind == JsonValueKind.Array ? [.. a.EnumerateArray()] : []; static int Int(JsonElement e, string n, int or = -1) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) ? i : or; static float[] Nums(JsonElement e, string n) => List(e, n).Select(v => (float)v.GetDouble()).ToArray();
        var views = List(root, "bufferViews"); var access = List(root, "accessors"); var nodes = List(root, "nodes"); var meshes = List(root, "meshes"); var materials = List(root, "materials"); var textures = List(root, "textures"); var images = List(root, "images");
        ReadOnlySpan<byte> View(int i) { var v = views[i]; if (Int(v, "buffer") != 0) throw new InvalidDataException(); int at = Int(v, "byteOffset", 0), n = Int(v, "byteLength", 0); if (at < 0 || n < 0 || at + (long)n > long_) throw new InvalidDataException(); return b.AsSpan(data + at, n); }
        // Numbers of one kind, each with this many parts, as they are stored in one of five ways.
        float[] Read(int no, out int parts)
        {
            var a = access[no]; int count = Int(a, "count", 0), kind = Int(a, "componentType"); parts = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, _ => throw new InvalidDataException() }; if (count < 0 || count > Most * 3) throw new InvalidDataException(); var to = new float[count * parts]; if (a.TryGetProperty("sparse", out _)) throw new Reader.Cannot("This model is packed in a way the app cannot read, so it opened in its own program."); if (Int(a, "bufferView") is not (>= 0 and var view)) return to;
            var from = View(view); int off = Int(a, "byteOffset", 0), size = kind is 5120 or 5121 ? 1 : kind is 5122 or 5123 ? 2 : 4, step = Int(views[view], "byteStride", size * parts); bool whole = a.TryGetProperty("normalized", out var nm) && nm.ValueKind == JsonValueKind.True; if (off < 0 || step <= 0 || count > 0 && off + (long)step * (count - 1) + size * parts > from.Length) throw new InvalidDataException();
            for (int i = 0; i < count; i++) for (int p = 0; p < parts; p++) { var at = from[(off + i * step + p * size)..]; to[i * parts + p] = kind switch { 5126 => BinaryPrimitives.ReadSingleLittleEndian(at), 5121 => whole ? at[0] / 255f : at[0], 5123 => BinaryPrimitives.ReadUInt16LittleEndian(at) / (whole ? 65535f : 1), 5120 => whole ? Math.Max(-1, (sbyte)at[0] / 127f) : (sbyte)at[0], 5122 => whole ? Math.Max(-1, BinaryPrimitives.ReadInt16LittleEndian(at) / 32767f) : BinaryPrimitives.ReadInt16LittleEndian(at), _ => BinaryPrimitives.ReadUInt32LittleEndian(at) }; } return to;
        }
        int[] Order(int no) { var a = access[no]; int count = Int(a, "count", 0), kind = Int(a, "componentType"), size = kind == 5121 ? 1 : kind == 5123 ? 2 : 4; var from = View(Int(a, "bufferView"))[Int(a, "byteOffset", 0)..]; if ((long)count * size > from.Length || count > Most * 3) throw new InvalidDataException(); var to = new int[count]; for (int i = 0; i < count; i++) to[i] = kind switch { 5121 => from[i], 5123 => BinaryPrimitives.ReadUInt16LittleEndian(from[(i * 2)..]), _ => (int)BinaryPrimitives.ReadUInt32LittleEndian(from[(i * 4)..]) }; return to; }
        var skins = new Dictionary<int, Skin>(); Skin SkinOf(int i)
        {
            if (skins.TryGetValue(i, out var had)) return had; var k = skins[i] = new Skin(); if (i < 0 || i >= materials.Length) return k; var m = materials[i]; k.Color = Vector4.One; var mode = m.TryGetProperty("alphaMode", out var am) ? am.GetString() : ""; k.Clear = mode == "BLEND"; k.Cut = mode == "MASK"; k.Glow = m.TryGetProperty("extensions", out var ex) && ex.TryGetProperty("KHR_materials_unlit", out _);
            if (m.TryGetProperty("pbrMetallicRoughness", out var pbr)) { if (Nums(pbr, "baseColorFactor") is [var r, var g, var bl, var al]) k.Color = new(Shown(r), Shown(g), Shown(bl), al); if (pbr.TryGetProperty("baseColorTexture", out var t) && Int(t, "index") is >= 0 and var ti && ti < textures.Length) { int source = Int(textures[ti], "source"); if (source < 0 && textures[ti].TryGetProperty("extensions", out var tx) && tx.TryGetProperty("EXT_texture_webp", out var webp)) source = Int(webp, "source"); if (source >= 0 && source < images.Length && Int(images[source], "bufferView") is >= 0 and var iv) Paint(k, View(iv).ToArray()); } } if (!k.Clear) k.Color.W = 1; return k;
        }
        var model = new SolidFile(); List<Vector3> pos = [], face = []; List<Vector2> spot = []; List<Vector4> tone = []; var groups = new Dictionary<Skin, List<int>>(); bool anySpot = false, anyTone = false; int total = 0;
        void Node(int i, Matrix4x4 up, int deep)
        {
            if (deep > 60 || i < 0 || i >= nodes.Length) return; var n = nodes[i]; var m = Nums(n, "matrix") is { Length: 16 } f ? new Matrix4x4(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7], f[8], f[9], f[10], f[11], f[12], f[13], f[14], f[15]) : Matrix4x4.Identity;
            if (Nums(n, "scale") is [var sx, var sy, var sz]) m *= Matrix4x4.CreateScale(sx, sy, sz); if (Nums(n, "rotation") is [var qx, var qy, var qz, var qw]) m *= Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(new(qx, qy, qz, qw))); if (Nums(n, "translation") is [var tx, var ty, var tz]) m *= Matrix4x4.CreateTranslation(tx, ty, tz); m *= up;
            if (Int(n, "mesh") is >= 0 and var me && me < meshes.Length) foreach (var p in List(meshes[me], "primitives")) Put(p, m); foreach (var c in List(n, "children")) if (c.TryGetInt32(out int to)) Node(to, m, deep + 1);
        }
        void Put(JsonElement p, Matrix4x4 m)
        {
            int mode = Int(p, "mode", 4); if (mode is < 4 or > 6 || !p.TryGetProperty("attributes", out var at) || Int(at, "POSITION") is not (>= 0 and var pi)) return; var a = Read(pi, out int parts); if (parts != 3) return; int from = pos.Count, count = a.Length / 3; bool flip = m.GetDeterminant() < 0; var turned = Matrix4x4.Invert(m, out var inv) ? Matrix4x4.Transpose(inv) : m;
            for (int i = 0; i < count; i++) pos.Add(Vector3.Transform(new(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]), m)); var order = Int(p, "indices") is >= 0 and var ii ? Order(ii) : Enumerable.Range(0, count).ToArray(); if (mode != 4) { var fan = new List<int>(); for (int i = 2; i < order.Length; i++) { if (mode == 6) fan.AddRange([order[0], order[i - 1], order[i]]); else fan.AddRange(i % 2 == 0 ? [order[i - 2], order[i - 1], order[i]] : [order[i - 1], order[i - 2], order[i]]); } order = [.. fan]; }
            for (int i = 0; i < order.Length; i++) if ((uint)order[i] >= (uint)count) throw new InvalidDataException(); if (order.Length % 3 != 0) Array.Resize(ref order, order.Length / 3 * 3); if ((total += order.Length / 3) > Most) throw new Reader.Cannot("This model is very large, so it opened in its own program.");
            var src = Enumerable.Range(0, count).ToArray(); if (Int(at, "NORMAL") < 0)
            {   // Without a word about the light, every side is flat.
                src = order; var flat = src.Select(i => pos[from + i]).ToArray(); pos.RemoveRange(from, pos.Count - from); pos.AddRange(flat); order = Enumerable.Range(0, src.Length).ToArray();
            }
            if (Int(at, "NORMAL") is >= 0 and var ni && Read(ni, out _) is var nn && nn.Length == count * 3) for (int i = 0; i < count; i++) face.Add(Unit(Vector3.TransformNormal(new(nn[i * 3], nn[i * 3 + 1], nn[i * 3 + 2]), turned))); else { var own = new Vector3[src.Length]; for (int i = 0; i < order.Length; i += 3) { var c = Vector3.Cross(pos[from + order[i + 1]] - pos[from + order[i]], pos[from + order[i + 2]] - pos[from + order[i]]); if (flip) c = -c; own[order[i]] += c; own[order[i + 1]] += c; own[order[i + 2]] += c; } foreach (var o in own) face.Add(Unit(o)); }
            if (Int(at, "TEXCOORD_0") is >= 0 and var si && Read(si, out _) is var uv && uv.Length == count * 2) { anySpot = true; foreach (int i in src) spot.Add(new(uv[i * 2], uv[i * 2 + 1])); } else for (int i = 0; i < src.Length; i++) spot.Add(default);
            if (Int(at, "COLOR_0") is >= 0 and var ci && Read(ci, out int cp) is var col && cp >= 3 && col.Length == count * cp) { anyTone = true; foreach (int i in src) tone.Add(new(Shown(col[i * cp]), Shown(col[i * cp + 1]), Shown(col[i * cp + 2]), cp > 3 ? col[i * cp + 3] : 1)); } else for (int i = 0; i < src.Length; i++) tone.Add(Vector4.One);
            var skin = SkinOf(Int(p, "material")); if (!groups.TryGetValue(skin, out var g)) groups[skin] = g = []; foreach (int i in order) g.Add(from + i);
        }
        var scenes = List(root, "scenes"); var open = Int(root, "scene", 0); if (open >= 0 && open < scenes.Length) foreach (var n in List(scenes[open], "nodes")) Node(n.GetInt32(), Matrix4x4.Identity, 0); else { var under = nodes.SelectMany(n => List(n, "children")).Select(c => c.GetInt32()).ToHashSet(); for (int i = 0; i < nodes.Length; i++) if (!under.Contains(i)) Node(i, Matrix4x4.Identity, 0); }
        model.At = [.. pos]; model.Facing = [.. face]; model.Spot = anySpot ? [.. spot] : null; model.Tone = anyTone ? [.. tone] : null; model.Groups = groups.Select(g => new Group { Corners = [.. g.Value], Skin = g.Key }).ToList(); return model;
    }
    /// The file counts light, and the screen counts what the eye makes of it.
    static float Shown(float v) { v = Math.Clamp(v, 0, 1); return v <= 0.0031308f ? 12.92f * v : 1.055f * MathF.Pow(v, 1 / 2.4f) - 0.055f; }
}
