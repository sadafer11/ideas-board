using Velopack;
using Velopack.Sources;

namespace IdeasBoard;

/// Newer versions of the app itself. Only the copy that was installed can replace itself; one from a zip cannot.
public static class Updates
{
    /// The public page the versions lie on. Nothing is asked while this is empty.
    public const string Page = "https://github.com/sadafer11/ideas-board";
    static UpdateManager? _manager; static UpdateInfo? _found;
    static IUpdateSource? Source
    {
        get
        {
            if (Environment.GetEnvironmentVariable("IDEASBOARD_UPDATES") is { Length: > 0 } folder && Directory.Exists(folder)) return new SimpleFileSource(new DirectoryInfo(folder));   // for trying it out
            return Page == "" ? null : new GithubSource(Page, null, false);
        }
    }
    static UpdateManager? Manager { get { if (_manager == null && Source is { } s) try { _manager = new UpdateManager(s); } catch (Exception e) { ProblemLog.Add("looking for a new version", e); } return _manager; } }

    public static bool Installed { get { try { return Manager is { IsInstalled: true }; } catch (Exception) { return false; } } }
    public static bool Possible => Source != null;
    public static string? Newer => _found == null ? null : Shown(_found.TargetFullRelease.Version.ToString());
    /// From 1.0.0 on in full; before that, a first number like 0.31.0 went without its last part.
    public static string Shown(string version) => version.StartsWith("0.", StringComparison.Ordinal) && version.EndsWith(".0", StringComparison.Ordinal) && version.Count(c => c == '.') == 2 ? version[..^2] : version;

    /// Whether there is a newer version. Throws nothing; the words say what went wrong.
    public static async Task<(bool Newer, string? Trouble)> Look()
    {
        if (Manager is not { } m || !Installed) return (false, null);
        try { _found = await Task.Run(m.CheckForUpdatesAsync); return (_found != null, null); }
        catch (Exception e) { ProblemLog.Add("looking for a new version", e); return (false, "The page with new versions could not be reached. Try again later."); }
    }

    /// Gets it, then closes this one and starts the new one. Only returns when it did not work.
    public static async Task<string> Install(Action<int> percent, Func<bool> save)
    {
        if (Manager is not { } m || _found is not { } f) return "There is no newer version.";
        try { await Task.Run(() => m.DownloadUpdatesAsync(f, percent)); }
        catch (Exception e) { ProblemLog.Add("getting a new version", e); return "The new version could not be downloaded. Nothing was changed."; }
        if (!save()) return "Your board could not be saved, so the new version was not installed.";
        try { m.ApplyUpdatesAndRestart(f, [.. Environment.GetCommandLineArgs().Skip(1).Where(a => a == "--software")]); } catch (Exception e) { ProblemLog.Add("installing a new version", e); }
        return "The new version could not be installed. Nothing was changed.";
    }
}
