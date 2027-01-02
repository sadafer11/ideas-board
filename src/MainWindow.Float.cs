using Avalonia.Controls;
using Avalonia.Threading;

namespace IdeasBoard;

/// Things from the board in windows of their own, to look at while doing something else.
public sealed partial class MainWindow
{
    readonly List<FloatWindow> _floats = [];

    /// Whether it plays or shows in a floating window: a video or a PDF. Music has its own place at the right of the board.
    static bool Floats(Note n) => n.Kind is ElementKind.Link or ElementKind.File && Playable.From(n) is { } p && p.Kind != Playable.Picture;
    /// It needs the player, which takes a moment to get ready.
    static bool Plays(Note n) => Floats(n) && Playable.From(n) is { Reads: false };
    static string FloatWord(Note n) => Playable.From(n)?.Kind is Playable.Video or Playable.Music ? "Play" : Playable.From(n) is { Reads: true } ? "Open" : "In a window";

    /// False when it cannot be shown here, and has to open elsewhere.
    bool Float(Note n)
    {
        if (Playable.From(n) is not { } what) return false; if (what.Kind == Playable.Music) return PlayNote(n); if (!what.IsPage && !File.Exists(what.Page.LocalPath)) return false;
        if (what.Kind != Playable.Picture && !what.Reads && !FloatWindow.CanPlay) { Tell(NoPlayer); return false; }
        var key = what.Page.AbsoluteUri; if (_floats.FirstOrDefault(f => f.Key == key) is { } there) { if (there.WindowState == WindowState.Minimized) there.WindowState = WindowState.Normal; there.Activate(); return true; }
        var w = new FloatWindow(what, key, Named(n), !_floats.Any(f => f.Plays)) { OpenPage = Start, OpenFile = f => OpenFile(f), Say = t => Tell(t, true), OpenFolder = OpenFolder }; Leads(w, n, what); w.Anew = () => Float(n); w.Started += _music.Pause;
        w.Place(this, MusicRoom * _unit, _floats.Count); _floats.Add(w); w.Closed += (_, _) => { _floats.Remove(w); SaveSoon(); }; w.Show(this); return true;
    }
    /// A file that is on no board, such as one out of a zip file. False when the app cannot show it.
    bool OpenFile(string path) { var name = Path.GetFileName(path); var n = new Note { Kind = ElementKind.File, FilePath = path, FileName = name, Title = name }; return Playable.From(n) != null && Float(n); }
    const string NoPlayer = "Playing here needs Microsoft WebView2, which is missing on this PC. It opens outside instead.";
    async Task SignInAgain(Action? then)
    {
        if (_signing != null) return; _signing = new(); Tell("Waiting for you to agree on Spotify's page in your browser…", false, ("Stop waiting", () => _signing?.Cancel()));
        try { if (await Sets.SignInAgain(Start, _signing.Token) is { } problem) { Tell(problem); return; } } catch (OperationCanceledException) { _notice.IsVisible = false; return; } finally { _signing = null; if (_settings.Open) FillSettings(); }
        Activate(); Tell("You are signed in to Spotify.", true); then?.Invoke();
    }

    static string Named(Note n) => n.Title.Length > 0 ? n.Title : n.FileName ?? Search.TitleOf(n);
    void Leads(FloatWindow w, Note n, Playable what)
    {
        var (url, file) = (n.Url, n.FilePath ?? (n.Kind == ElementKind.Image ? what.Page.LocalPath : null));
        w.Outside = why => { if (why != null) Tell(why, true); if (n.Kind == ElementKind.Link ? url != null && Web.Address(url) is not null : file != null) Start(n.Kind == ElementKind.Link ? Web.Address(url!)! : file!); };
    }

    void CloseFloats() { foreach (var f in _floats.ToList()) f.Leave(); }
}
