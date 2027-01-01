using Avalonia.Controls;
using Avalonia.Threading;

namespace IdeasBoard;

/// Things from the board in windows of their own, to look at while doing something else.
public sealed partial class MainWindow
{
    readonly List<FloatWindow> _floats = [];

    /// Whether it plays or shows in a floating window: a video or a PDF. Music has its own place at the right of the board.
    static bool Floats(Note n) => n.Kind is ElementKind.Link or ElementKind.File && Playable.From(n) is { } p && p.Kind != Playable.Picture;
    static string FloatWord(Note n) => Playable.From(n)?.Kind is Playable.Video or Playable.Music ? "Play" : "In a window";

    /// False when it cannot be shown here, and has to open elsewhere.
    bool Float(Note n)
    {
        if (Playable.From(n) is not { } what) return false; if (what.Kind == Playable.Music) return PlayNote(n); if (!what.IsPage && !File.Exists(what.Page.LocalPath)) return false;
        if (what.Kind != Playable.Picture && !FloatWindow.CanPlay) { Tell(NoPlayer); return false; }
        var key = what.Page.AbsoluteUri; if (_floats.FirstOrDefault(f => f.Key == key) is { } there) { if (there.WindowState == WindowState.Minimized) there.WindowState = WindowState.Normal; there.Activate(); return true; }
        var w = new FloatWindow(what, key, Named(n), !_floats.Any(f => f.Plays)) { OpenPage = Start }; Leads(w, n, what); w.Anew = () => Float(n); w.Started += _music.Pause;
        w.Place(this, MusicRoom, _floats.Count); _floats.Add(w); w.Closed += (_, _) => { _floats.Remove(w); SaveSoon(); }; w.Show(this); return true;
    }
    const string NoPlayer = "Playing here needs Microsoft WebView2, which is missing on this PC. It opens outside instead.";
    async Task SignInAgain(Action? then)
    {
        if (_signing != null) return; _signing = new(); Tell("Waiting for you to agree on Spotify's page in your browser…", false, ("Stop waiting", () => _signing?.Cancel()));
        try { if (await Sets.SignInAgain(Start, _signing.Token) is { } problem) { Tell(problem); return; } } catch (OperationCanceledException) { _notice.IsVisible = false; return; } finally { _signing = null; if (_settings.IsVisible) FillSettings(); }
        Activate(); Tell("You are signed in to Spotify.", true); then?.Invoke();
    }

    static string Named(Note n) => n.Title.Length > 0 ? n.Title : n.FileName ?? Search.TitleOf(n);
    void Leads(FloatWindow w, Note n, Playable what)
    {
        var (url, file) = (n.Url, n.FilePath ?? (n.Kind == ElementKind.Image ? what.Page.LocalPath : null));
        w.Outside = why => { if (why != null) Tell(why, true); if (n.Kind == ElementKind.Link ? url != null && Web.Address(url) is not null : file != null) Start(n.Kind == ElementKind.Link ? Web.Address(url!)! : file!); };
    }

    void BrowserButton()
    {
        if (!FromBrowser.Set(true) && OperatingSystem.IsWindows()) { Tell("Windows did not let the app listen to the browser."); return; }
        Settings.Now.FromBrowser = true; SaveSoon(); if (_settings.IsVisible) FillSettings();
        try { var page = System.IO.Path.Combine(Store.Folder, "browser button.html"); File.WriteAllText(page, FromBrowser.Page()); Start(page); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Tell("The page with the button could not be made: " + e.Message); }
    }

    void CloseFloats() { foreach (var f in _floats.ToList()) f.Close(); }
}
