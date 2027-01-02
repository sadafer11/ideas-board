using System.IO.Compression;

namespace IdeasBoard;

/// What is in a zip file, and ways to take some of it out.
public static class Unpack
{
    /// Path: with / between the folders, as it is in the zip file. Dir: a folder.
    public sealed record Item(string Path, string Name, bool Dir, long Size, DateTime When, bool Locked);

    /// Names in a zip file can be anything, also ways out of the folder they belong in. Those parts are left out.
    public static string? Clean(string name)
    {
        var parts = name.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).Where(p => p is not ("." or "..")).Select(Safe).ToList(); return parts.Count == 0 ? null : string.Join('/', parts);
    }
    static readonly string[] Taken = ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"];
    static string Safe(string p)
    {
        var s = new string(p.Select(c => c < 32 || "<>:\"|?*\\/".Contains(c) ? '_' : c).ToArray()).TrimEnd(' ', '.'); if (s == "") s = "_"; if (Taken.Contains(s.Split('.')[0].TrimEnd(), StringComparer.OrdinalIgnoreCase)) s = "_" + s; return s.Length > 180 ? s[..140] + Path.GetExtension(s) is { Length: <= 180 } cut ? cut : s[..180] : s;
    }

    static ZipArchive Open(string zip) => new(new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), ZipArchiveMode.Read);
    static bool IsDir(ZipArchiveEntry e) => e.FullName.EndsWith('/') || e.FullName.EndsWith('\\');
    /// Everything in it, with the folders that are only known from the files in them.
    public static List<Item> List(string zip)
    {
        using var z = Open(zip); var all = new Dictionary<string, Item>(StringComparer.Ordinal);
        foreach (var e in z.Entries)
        {
            if (Clean(e.FullName) is not { } p || p.StartsWith("__MACOSX/") || p.EndsWith("/.DS_Store") || p is "__MACOSX" or ".DS_Store") continue; if (!IsDir(e)) all.TryAdd(p, new(p, p[(p.LastIndexOf('/') + 1)..], false, e.Length, e.LastWriteTime.DateTime, e.IsEncrypted)); var up = IsDir(e) ? p : Up(p);
            while (up != "" && all.TryAdd(up, new(up, up[(up.LastIndexOf('/') + 1)..], true, 0, default, false))) up = Up(up);
        }
        return all.Values.ToList();
    }
    public static string Up(string path) => path.LastIndexOf('/') is >= 0 and var i ? path[..i] : "";

    /// Takes files and whole folders out into a folder of this PC. Names that are there already get a number. Gives the places of what was asked for.
    public static List<string> Take(string zip, IReadOnlyList<string> paths, string folder, CancellationToken stop = default)
    {
        using var z = Open(zip); var done = new List<string>(); var want = paths.Count == 0 ? z.Entries.Select(e => Clean(e.FullName)).OfType<string>().Where(p => p != "__MACOSX" && !p.StartsWith("__MACOSX/")).Select(p => p.Split('/')[0]).Distinct().ToList() : paths; var mark = Origin(zip); long room = Free(folder); Directory.CreateDirectory(folder);
        foreach (var w in want)
        {
            var mine = z.Entries.Where(e => Clean(e.FullName) is { } p && (p == w || p.StartsWith(w + "/", StringComparison.Ordinal))).ToList(); bool dir = mine.Any(e => Clean(e.FullName) != w || IsDir(e)); var to = RealFiles.Free(folder, w[(w.LastIndexOf('/') + 1)..], dir); if (dir) Directory.CreateDirectory(to);
            try
            {
                foreach (var e in mine)
                {
                    stop.ThrowIfCancellationRequested(); if (e.IsEncrypted) throw new InvalidDataException("It is locked with a password."); var p = Clean(e.FullName)!; var at = dir ? p == w ? to : Path.Combine(to, p[(w.Length + 1)..].Replace('/', Path.DirectorySeparatorChar)) : to; if (IsDir(e)) { Directory.CreateDirectory(at); continue; } if (dir && p == w) continue; Directory.CreateDirectory(Path.GetDirectoryName(at)!);
                    // A small file can say it is small and then never end. What is written counts, and the disk never fills up.
                    using (var s = e.Open()) using (var f = new FileStream(at, FileMode.CreateNew)) { var some = new byte[128 * 1024]; long mine_ = 0; int n; while ((n = s.Read(some)) > 0) { stop.ThrowIfCancellationRequested(); mine_ += n; room -= n; if (mine_ > e.Length) throw new InvalidDataException("It is larger than it says it is."); if (room < 300_000_000) throw new IOException("There is not enough room on this drive."); f.Write(some, 0, n); } }
                    try { File.SetLastWriteTime(at, e.LastWriteTime.DateTime); } catch (Exception x) when (x is ArgumentOutOfRangeException or IOException or UnauthorizedAccessException) { } Stamp(at, mark);
                }
            }
            catch { try { if (dir) Directory.Delete(to, true); else if (File.Exists(to)) File.Delete(to); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } throw; }
            done.Add(to);
        }
        return done;
    }
    static long Free(string folder) { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace; } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return long.MaxValue / 2; } }

    /// Windows notes on a file that it came from the internet, and warns before such a program starts. What comes out of a zip file keeps that note.
    static byte[]? Origin(string zip) { if (!OperatingSystem.IsWindows()) return null; try { return File.ReadAllBytes(zip + ":Zone.Identifier") is { Length: < 65536 } b ? b : null; } catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) { return null; } }
    static void Stamp(string file, byte[]? mark) { if (mark == null) return; try { File.WriteAllBytes(file + ":Zone.Identifier", mark); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) { } }

    // ---------- for a moment, and to stay ----------

    /// What is only looked at, or on its way to somewhere else, lies here.
    static readonly string Passing = Path.Combine(Path.GetTempPath(), "IdeasBoardUnzipped");
    public static bool IsPassing(string path) => Path.GetFullPath(path).StartsWith(Passing + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    public static List<string> TakePassing(string zip, IReadOnlyList<string> paths, CancellationToken stop = default)
    {
        var to = Path.Combine(Passing, Guid.NewGuid().ToString("N")[..12]); Directory.CreateDirectory(to); return Take(zip, paths, to, stop);
    }
    /// Another program may still be copying from there, so it goes a day later.
    public static void Tidy() { try { if (Directory.Exists(Passing)) foreach (var d in new DirectoryInfo(Passing).EnumerateDirectories()) if (d.CreationTimeUtc < DateTime.UtcNow.AddDays(-1)) d.Delete(true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    /// A place that stays, for what is put on a board: the board only knows where a file is.
    public static string? Lasting(string path)
    {
        try
        {
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); var home = Path.Combine(Store.Folder, "unzipped"); Directory.CreateDirectory(home); var r = RealFiles.Copy([(path, Path.GetFileName(path))], home); return r.Done.FirstOrDefault();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}
