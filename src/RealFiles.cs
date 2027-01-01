using System.Runtime.InteropServices;

namespace IdeasBoard;

/// What the app does to the files of a linked folder: it copies new ones in, and sends old ones to the Recycle Bin.
/// It never writes over a file, and never deletes one for good by itself.
public static class RealFiles
{
    public sealed record Result(List<string> Done, List<string> There, string? Problem);

    /// Copies files and whole folders into a folder. One that has its name already gets a number. There: what lay in it before.
    public static Result Copy(IReadOnlyList<(string Path, string Name)> files, string folder)
    {
        var done = new List<string>(); var there = new List<string>(); string? problem = null; folder = Path.GetFullPath(folder);
        if (!Directory.Exists(folder)) return new(done, there, "This folder is not there right now: " + folder);
        foreach (var (from, name) in files)
        {
            try
            {
                var source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(from)); bool dir = Directory.Exists(source);
                if (string.Equals(Path.GetDirectoryName(source), Path.TrimEndingDirectorySeparator(folder), StringComparison.OrdinalIgnoreCase)) { there.Add(source); continue; }
                if (!dir && !File.Exists(source)) { problem ??= "“" + name + "” is no longer where it was."; continue; }
                if (dir && Inside(folder, source)) { problem ??= "A folder cannot be copied into itself."; continue; }
                done.Add(dir ? CopyFolder(source, folder, name) : CopyFile(source, folder, name));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) { problem ??= "“" + name + "” could not be copied: " + e.Message; }
        }
        return new(done, there, problem);
    }

    static bool Inside(string path, string folder) => (Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar).StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// A name that is free, like "Plan (2).pdf".
    public static string Free(string folder, string name, bool dir)
    {
        name = string.Join("_", name.Split(Path.GetInvalidFileNameChars())).TrimEnd(' ', '.'); if (name == "") name = "File"; string type = dir ? "" : Path.GetExtension(name), bare = dir ? name : Path.GetFileNameWithoutExtension(name);
        for (int i = 1; ; i++) { var full = Path.Combine(folder, i == 1 ? name : $"{bare} ({i}){type}"); if (!Path.Exists(full)) return full; }
    }

    static string CopyFile(string source, string folder, string name)
    {
        // Under another name first, so that half a file never looks like a whole one.
        var part = Path.Combine(folder, "~" + Guid.NewGuid().ToString("N")[..10] + ".part");
        try
        {
            File.Copy(source, part, false);
            for (int i = 0; ; i++) { var to = Free(folder, name, false); try { File.Move(part, to, false); return to; } catch (IOException) when (i < 5 && Path.Exists(to)) { } }
        }
        finally { try { if (File.Exists(part)) File.Delete(part); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    static string CopyFolder(string source, string folder, string name)
    {
        var to = Free(folder, name, true); Directory.CreateDirectory(to);
        foreach (var i in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            // Links to other places are left out, since they can lead in circles. Files that are still in the cloud are no links.
            if (i.LinkTarget != null) continue; if (i is DirectoryInfo) CopyFolder(i.FullName, to, i.Name); else File.Copy(i.FullName, Path.Combine(to, i.Name), false);
        }
        return to;
    }

    /// Sends files and folders to the Recycle Bin. Returns those that are gone from their place.
    /// Where there is no bin, like on some network drives, Windows itself asks before it deletes anything.
    public static Task<List<string>> Recycle(IReadOnlyList<string> paths, nint window)
    {
        var end = new TaskCompletionSource<List<string>>();
        var work = new Thread(() =>
        {
            try { foreach (var p in paths) { if (!Path.IsPathFullyQualified(p) || !Path.Exists(p)) continue; if (OperatingSystem.IsWindows()) ToBin(p, window); else Aside(p); } }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ExternalException) { ProblemLog.Add("recycle", e); }
            end.SetResult(paths.Where(p => !Path.Exists(p)).ToList());
        }) { IsBackground = true };
        if (OperatingSystem.IsWindows()) work.SetApartmentState(ApartmentState.STA);
        work.Start(); return end.Task;
    }

    /// Only for trying the app on other systems: they have no Recycle Bin that Windows calls could reach.
    static void Aside(string path)
    {
        var bin = Path.Combine(Store.Folder, "recycled"); Directory.CreateDirectory(bin); var to = Free(bin, Path.GetFileName(path), Directory.Exists(path));
        if (Directory.Exists(path)) Directory.Move(path, to); else File.Move(path, to);
    }

    static void ToBin(string path, nint window)
    {
        // Undo allowed, no question from Windows, except when it would be deleted for good. The list of names ends with two zeros.
        var from = Marshal.StringToHGlobalUni(Path.GetFullPath(path) + "\0");
        try { var what = new Operation { Window = window, Act = 3, From = from, Flags = 0x40 | 0x10 | 0x4000 | 0x4 }; int wrong = SHFileOperationW(ref what); if (wrong != 0) ProblemLog.Add("recycle", new ExternalException("SHFileOperation " + wrong)); }
        finally { Marshal.FreeHGlobal(from); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Operation { public nint Window; public uint Act; public nint From, To; public ushort Flags; public int Stopped; public nint Names, Title; }
    [DllImport("shell32.dll", ExactSpelling = true)] static extern int SHFileOperationW(ref Operation what);
}
