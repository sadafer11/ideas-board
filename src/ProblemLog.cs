using System.Text;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// What went wrong and where in the app, for finding mistakes. Never what is on a board: names in quotes, paths,
/// addresses and anything that could be a key are taken out before a line is written.
public static partial class ProblemLog
{
    const int Most = 200_000;
    public static string FilePath => Path.Combine(Store.Folder, "problems.log");
    static string Before => Path.Combine(Store.Folder, "problems.previous.log");
    static string Mark => Path.Combine(Store.Folder, "stopped");
    static readonly Lock One = new(); static string? _last; static int _again;

    [GeneratedRegex("\"[^\"]*\"|'[^']*'|“[^”]*”")] private static partial Regex Quoted();
    [GeneratedRegex(@"\b[A-Za-z][A-Za-z0-9+.-]*://\S+|\bwww\.\S+|\S+@\S+")] private static partial Regex Address();
    [GeneratedRegex(@"[A-Za-z]:\\[^\r\n]*|\\\\[^\r\n]*|(?<![\w.])/(?:[^\s/]+/)+[^\r\n]*")] private static partial Regex Place();
    [GeneratedRegex(@"[A-Za-z0-9_\-+=/]{20,}")] private static partial Regex Key();

    /// The words of an error without anything of the person's.
    public static string Clean(string text)
    {
        text = Quoted().Replace(text, "[…]"); text = Address().Replace(text, "[address]"); text = Place().Replace(text, "[file]"); text = Key().Replace(text, "[…]").ReplaceLineEndings(" ");
        return text.Length > 300 ? text[..300] : text;
    }

    public static string Describe(Exception e)
    {
        var s = new StringBuilder(); int depth = 0;
        for (Exception? x = e; x != null && depth < 5; x = x is AggregateException { InnerExceptions.Count: > 0 } a ? a.InnerExceptions[0] : x.InnerException, depth++)
        {
            s.Append(depth == 0 ? "" : "caused by ").Append(x.GetType().FullName).Append(" (0x").Append(x.HResult.ToString("X8")).Append("): ").AppendLine(Clean(x.Message));
            // Only the names of the app's own methods; a stack trace has no values in it.
            foreach (var line in (x.StackTrace ?? "").Split('\n').Take(25)) if (line.Trim() is { Length: > 0 } l) s.Append("    ").AppendLine(Place().Replace(l, "[file]"));
        }
        return s.ToString();
    }

    public static void Add(string where, Exception e)
    {
        lock (One) try
        {
            var what = Describe(e); if (what == _last) { _again++; if (_again > 3) return; } else { _last = what; _again = 0; }
            Directory.CreateDirectory(Store.Folder);
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length > Most) File.Move(FilePath, Before, true);
            File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  version {Version}, {Environment.OSVersion.VersionString}, {where}\r\n{what.ReplaceLineEndings("\r\n")}\r\n");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }
    public static string Version => typeof(ProblemLog).Assembly.GetName().Version is { } v ? Updates.Shown(v.ToString(3)) : "";

    /// From the first moment on: what nobody else catches is written down.
    public static void Listen()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception x) Add("the app stopped", x);
            try { File.WriteAllText(Mark, ""); } catch (Exception y) when (y is IOException or UnauthorizedAccessException) { }
        };
        TaskScheduler.UnobservedTaskException += (_, e) => { Add("in the background", e.Exception); e.SetObserved(); };
    }

    /// Whether the app stopped by itself the last time. True only once.
    public static bool StoppedBefore()
    {
        try { if (!File.Exists(Mark)) return false; File.Delete(Mark); return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    static readonly Queue<DateTime> Lately = new();
    /// A mistake while something was clicked or drawn. The app goes on, unless it happens over and over.
    public static bool GoesOn(Exception e, DateTime now)
    {
        if (e is OutOfMemoryException) return false;
        Add("the app went on", e); Lately.Enqueue(now); while (Lately.Count > 0 && now - Lately.Peek() > TimeSpan.FromSeconds(30)) Lately.Dequeue();
        return Lately.Count <= 5;
    }
}
