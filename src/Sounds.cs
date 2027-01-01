using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SkiaSharp;

namespace IdeasBoard;

/// What is known of one sound file, from the names kept inside it.
public sealed class Sound
{
    public string Path { get; set; } = ""; public string Title { get; set; } = ""; public string By { get; set; } = ""; public string Album { get; set; } = "";
    public double Length { get; set; } public int No { get; set; } public long Changed { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Cover { get; set; }
    /// Only listed so far: what is inside was not read yet.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Bare { get; set; }
}
[JsonSerializable(typeof(List<Sound>))] public partial class SoundJson : JsonSerializerContext { }

/// The songs and other sounds on this PC. They stay where they are, and nothing about them leaves the PC.
public static class Sounds
{
    const FileAttributes Away = (FileAttributes)(0x1000 | 0x40000 | 0x400000); const int Most = 20000;
    static readonly Dictionary<string, Sound> Known = new(StringComparer.OrdinalIgnoreCase); static bool _loaded; static int _ask;
    static string FilePath => System.IO.Path.Combine(Store.Folder, "sounds.json"); static string Covers => System.IO.Path.Combine(Store.Folder, "sound covers");
    /// Everything in the folders, in no order. Reading: there is more to come.
    public static List<Sound> All { get; private set; } = []; public static bool Reading { get; private set; } public static bool Read_ { get; private set; }

    /// The music folder of Windows, until the person chooses others.
    public static List<string> Folders => Settings.Now.SoundFolders ?? (Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) is { Length: > 0 } m ? [m] : []);

    static void Load()
    {
        if (_loaded) return; _loaded = true;
        try { if (File.Exists(FilePath)) foreach (var s in JsonSerializer.Deserialize(File.ReadAllText(FilePath), SoundJson.Default.ListSound) ?? []) if (s.Path is { Length: > 0 }) Known[s.Path] = s; } catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
    }
    static void Save()
    {
        try { var tmp = FilePath + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(All.Where(s => !s.Bare).ToList(), SoundJson.Default.ListSound)); File.Move(tmp, FilePath, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// The song in this file, with what is known of it by now.
    public static Track Of(string path) { lock (Known) { Load(); return Of(Known.GetValueOrDefault(path) ?? Named(path)); } }
    public static Track Of(Sound s) => new() { File = s.Path, Title = s.Title, By = s.By, Album = s.Album, Length = s.Length, Cover = s.Cover is { } c ? System.IO.Path.Combine(Covers, c) : null };

    /// A file without names inside is known by its own: “Artist - Title”, or just a title. A number at the start is left out.
    public static Sound Named(string path)
    {
        var name = System.IO.Path.GetFileNameWithoutExtension(path).Replace('_', ' ').Trim(); var s = new Sound { Path = path, Bare = true };
        if (Regex.Match(name, @"^(\d{1,3})(?:\s*[.)]\s*|\s+-\s+|\s+)(?=\S*\p{L})(.+)$") is { Success: true } n) { s.No = int.Parse(n.Groups[1].Value); name = n.Groups[2].Value; }
        if (Regex.Match(name, @"^(.+?)\s+[-–]\s+(.+)$") is { Success: true } m) { s.By = m.Groups[1].Value; name = m.Groups[2].Value; } s.Title = name; return s;
    }

    /// Looks through the folders, and then into every file that is new or has changed. told: there is something new to show.
    public static async Task Read(Action told)
    {
        int ask = ++_ask; Reading = true; var folders = Folders.ToList(); var last = DateTime.UtcNow;
        try
        {
            var found = await Task.Run(() => { lock (Known) Load(); return List(folders); }); if (ask != _ask) return; All = found; Read_ = true; told(); var left = found.Where(s => s.Bare).ToList(); if (left.Count == 0) { Save(); return; }
            await Task.Run(() =>
            {
                foreach (var s in left)
                {
                    if (ask != _ask) return; try { if ((File.GetAttributes(s.Path) & Away) != 0) continue; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
                    Look(s); if (DateTime.UtcNow - last > TimeSpan.FromSeconds(1)) { last = DateTime.UtcNow; told(); }
                }
            });
            if (ask == _ask) { lock (Known) foreach (var s in All) Known[s.Path] = s; Save(); }
        }
        finally { if (ask == _ask) { Reading = false; told(); } }
    }
    static List<Sound> List(List<string> folders)
    {
        var all = new List<Sound>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var look = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, MaxRecursionDepth = 12, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
        foreach (var f in folders)
            try
            {
                if (!Directory.Exists(f)) continue;
                foreach (var i in new DirectoryInfo(f).EnumerateFiles("*", look))
                {
                    if (!Playable.IsSound(i.Name) || !seen.Add(i.FullName)) continue; long when = i.LastWriteTimeUtc.Ticks; Sound? s; lock (Known) s = Known.GetValueOrDefault(i.FullName);
                    if (s == null || s.Changed != when) { s = Named(i.FullName); s.Changed = when; } all.Add(s); if (all.Count >= Most) return all;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return all;
    }

    /// The names, the length and the cover inside a file.
    public static void Look(Sound s)
    {
        try
        {
            var t = new ATL.Track(s.Path); if (!string.IsNullOrWhiteSpace(t.Title) && t.Title != System.IO.Path.GetFileNameWithoutExtension(s.Path)) { s.Title = t.Title.Trim(); s.By = ""; } if (!string.IsNullOrWhiteSpace(t.Artist)) s.By = string.Join(", ", t.Artist.Split([';', '\\', '\0'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            if (!string.IsNullOrWhiteSpace(t.Album)) s.Album = t.Album.Trim(); s.Length = t.Duration; s.No = t.TrackNumber ?? s.No; if (t.EmbeddedPictures is { Count: > 0 } p) s.Cover = Keep((p.FirstOrDefault(k => k.PicType == ATL.PictureInfo.PIC_TYPE.Front) ?? p[0]).PictureData);
        }
        catch (Exception) { }   // a damaged file only keeps its own name; what reads it can fail in many ways
        s.Bare = false;
    }
    /// Songs of an album mostly have the same cover inside, so it is kept once.
    static string? Keep(byte[] data)
    {
        if (data.Length is < 100 or > 30_000_000) return null; var name = Convert.ToHexString(SHA256.HashData(data))[..24].ToLowerInvariant() + ".jpg"; var file = System.IO.Path.Combine(Covers, name); if (File.Exists(file)) return name;
        using var codec = SKCodec.Create(new MemoryStream(data)); if (codec == null || (long)codec.Info.Width * codec.Info.Height > 60_000_000) return null; using var whole = SKBitmap.Decode(codec); if (whole == null) return null; double f = Math.Min(1, 600.0 / Math.Max(whole.Width, whole.Height));
        using var small = f == 1 ? whole.Copy() : whole.Resize(new SKImageInfo(Math.Max(1, (int)(whole.Width * f)), Math.Max(1, (int)(whole.Height * f))), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)); using var jpg = small.Encode(SKEncodedImageFormat.Jpeg, 88);
        Directory.CreateDirectory(Covers); var tmp = file + "." + Environment.CurrentManagedThreadId + ".tmp"; File.WriteAllBytes(tmp, jpg.ToArray()); File.Move(tmp, file, true); return name;
    }

    public static readonly (string Key, string Name)[] Orders = [("by", "Artist"), ("title", "Title"), ("album", "Album"), ("new", "Newest first")];
    public static List<Sound> Shown(IReadOnlyList<Sound> all, string by, string find)
    {
        var words = Search.Fold(find).Split(' ', StringSplitOptions.RemoveEmptyEntries); IEnumerable<Sound> some = words.Length == 0 ? all : all.Where(p => Search.Fold(p.Title + " " + p.By + " " + p.Album) is var t && words.All(t.Contains)); var c = StringComparer.CurrentCultureIgnoreCase;
        return (by switch { "title" => some.OrderBy(s => s.Title, c), "album" => some.OrderBy(s => s.Album == "").ThenBy(s => s.Album, c).ThenBy(s => s.No).ThenBy(s => s.Title, c), "new" => some.OrderByDescending(s => s.Changed), _ => some.OrderBy(s => s.By == "").ThenBy(s => s.By, c).ThenBy(s => s.Album, c).ThenBy(s => s.No).ThenBy(s => s.Title, c) }).ToList();
    }
}
