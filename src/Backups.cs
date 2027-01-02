using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace IdeasBoard;

/// One backup: a zip with every board, its log and trash, the templates, films and books. How many things are on its boards is only counted when asked.
public sealed record Backup(string Path, DateTime When, bool ByHand);

/// A copy of everything once a day, in the backups folder, and if the person chose one, in a second folder together with the pictures.
/// Keys and sign-ins are never in it, and neither is what services only lend.
public static class Backups
{
    const string Day = "yyyy-MM-dd", Moment = "yyyy-MM-dd HH-mm-ss"; public const int Days = 14, Weeks = 26;
    static readonly string[] Files = ["boards.json", "settings.json", "templates.json", "films.json", "books.json", "drawer.json"], PerBoard = ["board.json", "activity.jsonl", "trash.json"];
    public static string Folder => Path.Combine(Store.Folder, "backups");
    /// The folder of the second copy, inside the one the person chose.
    public static string? Second => Settings.Now.BackupInto is { Length: > 0 } f ? Path.Combine(f, "Ideas Board backups") : null;
    public static string? Trouble { get; private set; }
    static readonly SemaphoreSlim One = new(1);

    static DateTime? WhenOf(string file, out bool byHand)
    {
        var name = Path.GetFileNameWithoutExtension(file); byHand = false;
        if (DateTime.TryParseExact(name, Day, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
        byHand = true; return DateTime.TryParseExact(name, Moment, CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : null;
    }

    /// Newest first. Those of the second folder are only listed when this PC does not have them.
    public static List<Backup> List()
    {
        var all = new Dictionary<string, Backup>();
        foreach (var folder in new[] { Folder, Second })
            try { if (folder != null && Directory.Exists(folder)) foreach (var f in Directory.EnumerateFiles(folder, "*.zip")) if (WhenOf(f, out var hand) is { } w) all.TryAdd(Path.GetFileName(f), new(f, w, hand)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return all.Values.OrderByDescending(b => b.When).ToList();
    }

    public static bool DueNow => !File.Exists(Path.Combine(Folder, DateTime.Now.ToString(Day, CultureInfo.InvariantCulture) + ".zip")) || Second is { } s && !File.Exists(Path.Combine(s, DateTime.Now.ToString(Day, CultureInfo.InvariantCulture) + ".zip"));

    /// Makes today's backup when there is none, or one of this moment. Returns what went wrong.
    public static async Task<string?> Make(bool now)
    {
        await One.WaitAsync();
        try { return Trouble = await Task.Run(() => Write(now)); } finally { One.Release(); }
    }

    static string? Write(bool now)
    {
        var name = DateTime.Now.ToString(now ? Moment : Day, CultureInfo.InvariantCulture) + ".zip"; var full = Path.Combine(Folder, name);
        try
        {
            if (!File.Exists(full))
            {
                Directory.CreateDirectory(Folder); var tmp = full + ".tmp"; int boards = 0;
                using (var zip = new ZipArchive(File.Create(tmp), ZipArchiveMode.Create))
                {
                    void Put(string file, string entry) { if (!File.Exists(file)) return; using var from = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var to = zip.CreateEntry(entry, CompressionLevel.Optimal).Open(); from.CopyTo(to); if (entry.EndsWith("board.json", StringComparison.Ordinal)) boards++; }
                    foreach (var f in Files) Put(Path.Combine(Store.Folder, f), f);
                    foreach (var b in Boards.All.ToList()) foreach (var f in PerBoard) Put(Path.Combine(Boards.FolderFor(b), f), b.Id == "" ? f : "boards/" + b.Id + "/" + f);
                }
                if (boards == 0) { File.Delete(tmp); return null; }   // the first start: there is nothing yet
                File.Move(tmp, full, true);
            }
            Thin(Folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "The backup could not be written: " + e.Message; }
        if (Second is not { } second) return null;
        try
        {
            if (!Directory.Exists(Settings.Now.BackupInto)) return "The folder for the second copy is not there right now: " + Settings.Now.BackupInto;
            Directory.CreateDirectory(second); Copy(full, Path.Combine(second, name)); Thin(second);
            var media = Path.Combine(second, "media"); Directory.CreateDirectory(media);
            // Pictures never change, so only new ones are copied.
            if (Directory.Exists(Store.Media)) foreach (var f in Directory.EnumerateFiles(Store.Media)) if (Path.GetFileName(f) is var n && !Films.IsLent(n) && Path.GetExtension(n).Length is > 1 and < 6 && !File.Exists(Path.Combine(media, n))) Copy(f, Path.Combine(media, n));
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "The second copy could not be written: " + e.Message; }
    }
    static void Copy(string from, string to) { if (File.Exists(to)) return; var tmp = to + ".tmp"; File.Copy(from, tmp, true); File.Move(tmp, to, true); }

    /// The last fourteen days stay, then one a week for half a year. Those made by hand stay as long as the days they are among: the newest ten.
    public static List<string> TooMany(IEnumerable<string> files, DateTime today)
    {
        var all = files.Select(f => (File: f, When: WhenOf(f, out var hand), Hand: hand)).Where(f => f.When != null).OrderByDescending(f => f.When).ToList(); var gone = all.Where(f => f.Hand).Skip(10).Select(f => f.File).ToList(); var weeks = new HashSet<int>();
        var daily = all.Where(f => !f.Hand).ToList();
        foreach (var f in daily.Skip(Days)) { int week = (int)((today - f.When!.Value).TotalDays / 7); if (week > Weeks || !weeks.Add(week)) gone.Add(f.File); }
        return gone;
    }
    static void Thin(string folder) { foreach (var f in TooMany(Directory.EnumerateFiles(folder, "*.zip").ToList(), DateTime.Today)) File.Delete(f); }

    /// The boards in a backup, with their names.
    public static List<(BoardEntry Board, BoardFile File)>? Read(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path); var names = new BoardList(); var found = new List<(BoardEntry, BoardFile)>();
            byte[]? Get(string entry) { if (zip.GetEntry(entry) is not { Length: < 300_000_000 } e) return null; using var s = e.Open(); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
            if (Get("boards.json") is { } list) names = JsonSerializer.Deserialize(list, BoardListJson.Default.BoardList) ?? names;
            if (names.Boards.All(b => b.Id != "")) names.Boards.Insert(0, new BoardEntry());
            foreach (var b in names.Boards.Where(b => b.Id == "" || Guid.TryParseExact(b.Id, "N", out _)))
                if (Get(b.Id == "" ? "board.json" : "boards/" + b.Id + "/board.json") is { } data && JsonSerializer.Deserialize(data, BoardJson.Default.BoardFile) is { } f) { f.Root.Link(); found.Add((b, f)); }
            return found.Count == 0 ? null : found;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return null; }
    }

    /// What was in the drawer.
    public static List<DrawerItem> DrawerOf(string path)
    {
        try { using var zip = ZipFile.OpenRead(path); if (zip.GetEntry("drawer.json") is not { Length: < 300_000_000 } e) return []; using var r = new StreamReader(e.Open()); return Drawer.Read(r.ReadToEnd()).Items; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return []; }
    }

    public static int CountOf(BoardFile f) { int n = 0; void Walk(Note k) { foreach (var c in k.Own) { n++; Walk(c); } } Walk(f.Root); return n; }

    /// Pictures of a backup that this PC does not have, from the media folder beside the zip.
    public static void BringPictures(BoardFile f, string zip)
    {
        var media = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(zip))!, "media"); if (!Directory.Exists(media)) return; Directory.CreateDirectory(Store.Media);
        void Walk(Note n)
        {
            if (n.Media is { } m && m == Path.GetFileName(m) && !File.Exists(Path.Combine(Store.Media, m)) && File.Exists(Path.Combine(media, m))) try { Copy(Path.Combine(media, m), Path.Combine(Store.Media, m)); Pictures.Again(m); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            foreach (var c in n.Children) Walk(c);
        }
        Walk(f.Root);
    }
}
