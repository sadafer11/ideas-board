using System.Runtime.InteropServices;

namespace IdeasBoard;

/// Gets a fresh Letterboxd export with one click: open ExportPage in the person's own browser, where they are
/// signed in, and wait here for the download. Letterboxd has no feed for the watchlist, so this is how it is refreshed.
/// It only looks at new files in Downloads whose name starts with "letterboxd", and only after the person asked.
public static class ExportWatcher
{
    /// Downloads the zip straight away when the browser is signed in to Letterboxd.
    public const string ExportPage = "https://letterboxd.com/data/export/";

    /// Call this first, then open the page, then Wait: a file that was there before is never taken for the new one.
    public static Dictionary<string, DateTime> Before(string folder) => Exports(folder).ToDictionary(f => f.FullName, f => f.LastWriteTimeUtc, StringComparer.OrdinalIgnoreCase);

    /// The path of the new export, or null when none came in time. Cancelling throws, as usual.
    public static async Task<string?> Wait(string folder, Dictionary<string, DateTime> before, TimeSpan patience, CancellationToken stop = default)
    {
        for (var until = DateTime.UtcNow + patience; DateTime.UtcNow < until; await Task.Delay(700, stop))
        {
            var found = await Task.Run(() =>
            {
                foreach (var f in Exports(folder).OrderByDescending(f => f.LastWriteTimeUtc))
                {
                    if (before.TryGetValue(f.FullName, out var was) && was == f.LastWriteTimeUtc) continue;
                    try { LetterboxdExport.Read(f.FullName); return f.FullName; }
                    catch (ConnectionException) { } // still being written, or not an export
                }
                return null;
            }, stop);
            if (found != null) return found;
        }
        return null;
    }

    static List<FileInfo> Exports(string folder)
    {
        try { return new DirectoryInfo(folder).EnumerateFiles("*.zip").Where(f => f.Name.StartsWith("letterboxd", StringComparison.OrdinalIgnoreCase)).ToList(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(); }
    }

    /// The Downloads folder, also when it was moved to another drive.
    public static string Downloads()
    {
        if (OperatingSystem.IsWindows())
            try
            {
                var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
                if (SHGetKnownFolderPath(in id, 0, 0, out var p) == 0) { var s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); if (!string.IsNullOrEmpty(s)) return s; }
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);
}
