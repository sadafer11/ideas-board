namespace IdeasBoard;

/// A OneDrive or Google Drive folder on this PC.
public sealed record SyncedFolder(string Name, string Path);

/// OnlineOnly: the contents are not on this PC, so reading them downloads the file. Null means it is not known (Google Drive): treat it as true.
public sealed record SyncedItem(string Name, string Path, bool IsFolder, long Size, DateTimeOffset Changed, bool? OnlineOnly);

/// Finds the folders that OneDrive and Google Drive keep on this PC and lists what is in them. No sign-in and no internet: the drive's own app syncs.
/// Only names, sizes and dates are read, never contents, so listing downloads nothing.
public static class SyncedFolders
{
    // Offline, RecallOnOpen, RecallOnDataAccess
    const FileAttributes Away = (FileAttributes)(0x1000 | 0x40000 | 0x400000);

    /// Empty when neither is found. A Google Drive that mirrors to an ordinary folder can't be recognized, so always offer choosing a folder too.
    public static List<SyncedFolder> Find()
    {
        var found = new List<SyncedFolder>();
        void Add(string name, string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (!found.Any(f => f.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) found.Add(new(name, path));
        }
        Add("OneDrive", Environment.GetEnvironmentVariable("OneDriveConsumer"));
        Add("OneDrive for work or school", Environment.GetEnvironmentVariable("OneDriveCommercial"));
        Add("OneDrive", Environment.GetEnvironmentVariable("OneDrive"));
        if (OperatingSystem.IsWindows()) foreach (var d in DriveInfo.GetDrives()) if (IsGoogle(d)) Add("Google Drive", d.RootDirectory.FullName);
        return found;
    }

    /// What is directly in a folder: folders first, then the files changed last. Hidden and system files are left out.
    /// Call it off the screen's thread: a drive can be slow to answer.
    public static List<SyncedItem> List(string folder, int most = 500)
    {
        try
        {
            bool google = OperatingSystem.IsWindows() && Path.GetPathRoot(Path.GetFullPath(folder)) is { Length: > 0 } root && !root.StartsWith(@"\\") && IsGoogle(new DriveInfo(root));
            var look = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
            var items = new List<SyncedItem>();
            foreach (var i in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", look))
            {
                if (i.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    bool dir = i is DirectoryInfo, away = (i.Attributes & Away) != 0;
                    items.Add(new(i.Name, i.FullName, dir, dir ? 0 : ((FileInfo)i).Length, new DateTimeOffset(i.LastWriteTimeUtc, TimeSpan.Zero), away ? true : google && !dir ? null : false));
                }
                catch (IOException) { } // it went away while we were looking
            }
            return items.OrderByDescending(i => i.IsFolder).ThenByDescending(i => i.IsFolder ? default : i.Changed).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).Take(most).ToList();
        }
        catch (DirectoryNotFoundException e) { throw new ConnectionException("This folder is not there right now. Check that OneDrive or Google Drive is running.", e); }
        catch (UnauthorizedAccessException e) { throw new ConnectionException("Windows does not let the app look in this folder.", e); }
        catch (Exception e) when (e is IOException or ArgumentException or NotSupportedException) { throw new ConnectionException("This folder could not be read. Check that OneDrive or Google Drive is running.", e); }
    }

    static bool IsGoogle(DriveInfo d)
    {
        try { return d.IsReady && d.VolumeLabel.StartsWith("Google Drive", StringComparison.OrdinalIgnoreCase); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
