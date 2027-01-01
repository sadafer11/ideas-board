using System.Diagnostics;

namespace IdeasBoard;

/// Finding files and folders again that were moved on the PC. Nothing here changes a file.
public static class Lost
{
    /// Exact: the same name and size, or a folder with the same things in it. Renamed: only its kind and size are the same.
    public sealed record Found(string Path, bool Exact, bool Renamed = false);

    static readonly StringComparison Same = StringComparison.OrdinalIgnoreCase;
    static readonly HashSet<string> Never = new(StringComparer.OrdinalIgnoreCase) { "Windows", "Program Files", "Program Files (x86)", "ProgramData", "AppData", "$Recycle.Bin", "System Volume Information", "node_modules", "Recovery", "Windows.old", "WinSxS", "proc", "sys", "dev" };

    /// Where things usually go: around the old place first, then the person's own folders, then the other drives.
    public static List<string> Places(string old)
    {
        var all = new List<string>(); var near = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(old));
        while (near != null && !Directory.Exists(near)) near = Path.GetDirectoryName(near);
        if (near != null) { all.Add(near); if (Path.GetDirectoryName(near) is { } above && above != Path.GetPathRoot(above)) all.Add(above); }
        foreach (var f in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.UserProfile }) all.Add(Environment.GetFolderPath(f));
        all.AddRange(SyncedFolders.Find().Select(f => f.Path));
        if (OperatingSystem.IsWindows()) foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType is DriveType.Fixed or DriveType.Removable && d.IsReady) all.Add(d.RootDirectory.FullName); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return all.Where(p => p != "" && Directory.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// Looks through these folders and what is in them, the nearest levels first. about: "MP4 · 3.2 MB", as its card says. inside: names that were in the folder.
    public static List<Found> Search(string old, string? about, IReadOnlyCollection<string>? inside, IEnumerable<string> places, TimeSpan most, CancellationToken stop)
    {
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(old)), type = Path.GetExtension(name); bool folder = inside != null;
        var found = new List<Found>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var next = new Queue<string>(); var clock = Stopwatch.StartNew();
        foreach (var p in places) { var t = Path.TrimEndingDirectorySeparator(p); if (seen.Add(t)) next.Enqueue(t); }
        var look = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
        while (next.TryDequeue(out var at) && clock.Elapsed < most && !stop.IsCancellationRequested)
            try
            {
                foreach (var i in new DirectoryInfo(at).EnumerateFileSystemInfos("*", look))
                {
                    if (stop.IsCancellationRequested) break;
                    if (i is DirectoryInfo)
                    {
                        if (Never.Contains(i.Name) || i.Name.StartsWith('.')) continue;
                        if ((i.Attributes & FileAttributes.ReparsePoint) != 0 && i.LinkTarget != null) continue;   // a link to somewhere else can lead in circles
                        if (!seen.Add(i.FullName)) continue; next.Enqueue(i.FullName);
                        if (folder && i.Name.Equals(name, Same)) Keep(new(i.FullName, Alike(i.FullName, inside!)));
                    }
                    else if (!folder)
                    {
                        bool named = i.Name.Equals(name, Same); if (!named && !Path.GetExtension(i.Name).Equals(type, Same)) continue;
                        long size = ((FileInfo)i).Length; bool sized = about != null && Sets.KindOf(i.Name, size) == about;
                        if (named) Keep(new(i.FullName, sized)); else if (sized && size >= 1_000_000 && found.Count(f => f.Renamed) < 20) Keep(new(i.FullName, false, true));
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return found.OrderByDescending(f => f.Exact).ThenBy(f => f.Renamed).Take(40).ToList();
        void Keep(Found f)
        {
            found.Add(f); if (f.Exact && clock.Elapsed + TimeSpan.FromSeconds(1.5) < most) most = clock.Elapsed + TimeSpan.FromSeconds(1.5);   // a second one may be close by
        }
    }
    static bool Alike(string path, IReadOnlyCollection<string> inside)
    {
        if (inside.Count == 0) return false; int there = inside.Take(60).Count(n => Path.Exists(Path.Combine(path, n))); return there * 2 >= Math.Min(60, inside.Count);
    }

    /// What was moved as a whole, when a file went from one place to the other: the two highest folders that explain it.
    public static (string From, string To) Move(string old, string now)
    {
        string a = Path.TrimEndingDirectorySeparator(old), b = Path.TrimEndingDirectorySeparator(now);
        while (Path.GetDirectoryName(a) is { } x && Path.GetDirectoryName(b) is { } y) { bool same = Path.GetFileName(a).Equals(Path.GetFileName(b), Same); a = x; b = y; if (!Path.GetFileName(a).Equals(Path.GetFileName(b), Same) || Path.GetFileName(a) == "" || !same) break; }
        return (a, b);
    }
    public static bool Under(string path, string folder) => path.Equals(folder, Same) || path.StartsWith(Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar, Same);
    /// The same path after the move, or null when it was not in there.
    public static string? After(string path, string from, string to) => !Under(path, from) ? null : path.Length <= from.Length ? to : Path.Combine(to, path[from.Length..].TrimStart('/', '\\'));
}
