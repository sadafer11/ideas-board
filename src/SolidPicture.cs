using System.Numerics;
using SkiaSharp;

namespace IdeasBoard;

/// Draws a 3D model dot by dot. That needs no graphics card, and a model of a million triangles can still be turned around.
public sealed class SolidPicture(SolidFile model)
{
    /// Turn goes around it, Tilt above and below it, Far is how close one is: 1 shows all of it.
    public readonly record struct View(float Turn, float Tilt, float Near, Vector2 Aside, int Lie);

    int _w, _h; int[] _dots = []; float[] _deep = []; Vector4[] _on = []; Vector3[] _face = []; readonly Lock _one = new();
    /// The whole of it from any side, whatever its shape.
    readonly float _size = Math.Max(1e-12f, (model.High - model.Low).Length() / 2); readonly Vector3 _mid = (model.High + model.Low) / 2;

    static Matrix4x4 Lying(int lie, bool z) => ((lie + (z ? 1 : 0)) & 3) switch { 0 => Matrix4x4.Identity, 1 => Matrix4x4.CreateRotationX(-MathF.PI / 2), 2 => Matrix4x4.CreateRotationX(-MathF.PI), _ => Matrix4x4.CreateRotationX(MathF.PI / 2) };

    /// Into dots of blue, green, red and clearness, which are already multiplied. The list stays the same until the next call.
    public int[] Draw(int w, int h, View v)
    {
        lock (_one)
        {
            if (w != _w || h != _h) { (_w, _h) = (w, h); _dots = new int[w * h]; _deep = new float[w * h]; } Array.Clear(_dots); Array.Fill(_deep, float.MaxValue); int n = model.At.Length; if (_on.Length != n) { _on = new Vector4[n]; _face = new Vector3[n]; }
            const float Away = 4.6f; float lens = Math.Min(w, h) * 0.5f * MathF.Sqrt(Away * Away - 1) * v.Near * 0.9f; var turn = Matrix4x4.CreateTranslation(-_mid) * Matrix4x4.CreateScale(1 / _size) * Lying(v.Lie, model.UpIsZ) * Matrix4x4.CreateRotationY(v.Turn) * Matrix4x4.CreateRotationX(v.Tilt); float cx = w / 2f + v.Aside.X * Math.Min(w, h), cy = h * 0.475f + v.Aside.Y * Math.Min(w, h);
            Parallel.For(0, (n + 16383) / 16384, c => { for (int i = c * 16384, e = Math.Min(n, i + 16384); i < e; i++) { var p = Vector3.Transform(model.At[i], turn); float z = Away - p.Z, k = z > 0.05f ? 1 / z : 0; _on[i] = new(cx + p.X * lens * k, cy - p.Y * lens * k, z, k); _face[i] = Vector3.TransformNormal(model.Facing[i], turn) * _size; } });
            // The picture is made in strips, each on its own, and every triangle is only looked at in those it touches.
            int strips = Math.Clamp(Environment.ProcessorCount * 2, 1, 32), high = (h + strips - 1) / strips;
            foreach (bool clear in new[] { false, true }) foreach (var g in model.Groups)
            {
                if (g.Skin.Clear != clear) continue; var corners = g.Corners; int count = corners.Length / 3, chunk = 20_000, chunks = (count + chunk - 1) / chunk; var lists = new List<int>[chunks * strips];
                Parallel.For(0, chunks, c =>
                {
                    for (int t = c * chunk, e = Math.Min(count, t + chunk); t < e; t++)
                    {
                        var (a, b, d) = (_on[corners[t * 3]], _on[corners[t * 3 + 1]], _on[corners[t * 3 + 2]]); if (a.W == 0 || b.W == 0 || d.W == 0) continue; float lo = Math.Min(a.Y, Math.Min(b.Y, d.Y)), hi = Math.Max(a.Y, Math.Max(b.Y, d.Y)); if (hi < 0 || lo >= h || Math.Max(a.X, Math.Max(b.X, d.X)) < 0 || Math.Min(a.X, Math.Min(b.X, d.X)) >= w) continue;
                        for (int s = Math.Max(0, (int)lo / high), z = Math.Min(strips - 1, (int)hi / high); s <= z; s++) (lists[c * strips + s] ??= new(chunk / strips + 16)).Add(t);
                    }
                });
                Parallel.For(0, strips, s => { for (int c = 0; c < chunks; c++) if (lists[c * strips + s] is { } l) foreach (int t in l) Fill(g, corners[t * 3], corners[t * 3 + 1], corners[t * 3 + 2], s * high, Math.Min(h, (s + 1) * high)); });
            }
            return _dots;
        }
    }

    static readonly Vector3 Lamp = Vector3.Normalize(new(-0.45f, 0.75f, 0.9f)), Other = Vector3.Normalize(new(0.8f, 0.1f, 0.35f));
    void Fill(SolidFile.Group g, int ia, int ib, int ic, int y0, int y1)
    {
        var (a, b, c) = (_on[ia], _on[ib], _on[ic]); float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); if (area == 0 || !float.IsFinite(area)) return; float per = 1 / area; int x0 = Math.Max(0, (int)MathF.Floor(Math.Min(a.X, Math.Min(b.X, c.X)))), x1 = Math.Min(_w - 1, (int)MathF.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X)))); y0 = Math.Max(y0, (int)MathF.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)))); y1 = Math.Min(y1, (int)MathF.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))) + 1);
        var k = g.Skin; var (fa, fb, fc) = (_face[ia], _face[ib], _face[ic]); bool same = fa == fb && fb == fc && model.Tone == null && k.Dots == null; var flat = same ? Lit(k, fa, k.Color) : default; float e1x = (c.Y - b.Y) * -per, e2x = (a.Y - c.Y) * -per;
        for (int y = y0; y < y1; y++)
        {
            float px = x0 + 0.5f, py = y + 0.5f, wa = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) * per, wb = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) * per; int at = y * _w + x0;
            for (int x = x0; x <= x1; x++, at++, wa += e1x, wb += e2x)
            {
                float wc = 1 - wa - wb; if (wa < 0 || wb < 0 || wc < 0) continue; float one = wa * a.W + wb * b.W + wc * c.W, z = 1 / one; if (z >= _deep[at]) continue; Vector4 color;
                if (same) color = flat;
                else
                {
                    float pa = wa * a.W * z, pb = wb * b.W * z, pc = wc * c.W * z; color = k.Color; if (model.Tone is { } tone) color *= tone[ia] * pa + tone[ib] * pb + tone[ic] * pc;
                    if (k.Dots is { } dots && model.Spot is { } spot) { var uv = spot[ia] * pa + spot[ib] * pb + spot[ic] * pc; float u = uv.X - MathF.Floor(uv.X), t = uv.Y - MathF.Floor(uv.Y); int q = dots[Math.Clamp((int)(t * k.H), 0, k.H - 1) * k.W + Math.Clamp((int)(u * k.W), 0, k.W - 1)]; color *= new Vector4(q >> 16 & 255, q >> 8 & 255, q & 255, q >>> 24) / 255f; }
                    if (k.Cut && color.W < 0.5f) continue; color = Lit(k, fa * pa + fb * pb + fc * pc, color);
                }
                if (k.Clear && color.W < 0.995f) { if (color.W < 0.004f) continue; int under = _dots[at]; float left = 1 - color.W; _dots[at] = Dot(new(color.X * color.W + (under >> 16 & 255) / 255f * left, color.Y * color.W + (under >> 8 & 255) / 255f * left, color.Z * color.W + (under & 255) / 255f * left, color.W + (under >>> 24) / 255f * left)); }
                else { _deep[at] = z; color.W = 1; _dots[at] = Dot(color); }
            }
        }
    }
    static int Dot(Vector4 c) { c = Vector4.Clamp(c, Vector4.Zero, Vector4.One) * 255 + new Vector4(0.5f); return (int)c.W << 24 | (int)c.X << 16 | (int)c.Y << 8 | (int)c.Z; }
    /// Light from above the shoulder, a little from the other side, and never quite dark. A side that faces away is lit as its back would be.
    static Vector4 Lit(SolidFile.Skin k, Vector3 n, Vector4 c)
    {
        if (k.Glow) return c; float l = n.Length(); n = l > 1e-12f ? n / l : Vector3.UnitZ; if (n.Z < 0) n = -n; float main = Math.Max(0, Vector3.Dot(n, Lamp)), side = Math.Max(0, Vector3.Dot(n, Other)), light = 0.36f + 0.24f * n.Z + 0.46f * main + 0.1f * side, shine = MathF.Pow(Math.Max(0, Vector3.Dot(n, Vector3.Normalize(Lamp + Vector3.UnitZ))), 40) * 0.13f; return new(c.X * light + shine, c.Y * light + shine, c.Z * light + shine, c.W);
    }

    /// A picture with smooth edges, for the card on the board.
    public SKBitmap Still(int side, View v)
    {
        var dots = Draw(side * 2, side * 2, v); using var large = new SKBitmap(new SKImageInfo(side * 2, side * 2, SKColorType.Bgra8888, SKAlphaType.Premul)); System.Runtime.InteropServices.Marshal.Copy(dots, 0, large.GetPixels(), dots.Length); return large.Resize(new SKImageInfo(side, side, SKColorType.Bgra8888, SKAlphaType.Premul), new SKSamplingOptions(SKFilterMode.Linear));
    }
    public static readonly View Usual = new(-0.6f, 0.42f, 1, default, 0);
}
