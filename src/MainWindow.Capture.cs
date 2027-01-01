using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Threading;

namespace IdeasBoard;

/// Quick capture from any app, and staying around for it after the window is closed.
public sealed partial class MainWindow
{
    CaptureWindow? _capture; TrayIcon? _tray; bool _quit;

    /// Another start of the app, or the icon next to the clock, asks for the window.
    public void Come()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: null } d) { d.MainWindow = this; d.ShutdownMode = ShutdownMode.OnMainWindowClose; }
        if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate(); if (OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } h) Hotkey.SetForegroundWindow(h.Handle);
    }

    void StartCapture()
    {
        if (!Hotkey.Listen(Settings.Now.CaptureKey, () => Dispatcher.UIThread.Post(Capture))) Tell("Another app already uses " + Hotkey.Keys[Settings.Now.CaptureKey].Name + ", so quick capture has no key. You can pick another one in Settings.");
        ShowTray();
    }

    void ShowTray()
    {
        bool on = Settings.Now.StayAround || _quiet && !_opened; if (!on) { if (_tray != null) _tray.IsVisible = false; return; }
        if (_tray == null)
        {
            using var icon = AssetLoader.Open(new Uri("avares://IdeasBoard/Fonts/icon.ico")); var menu = new NativeMenu();
            void Add(string name, Action act) { var i = new NativeMenuItem(name); i.Click += (_, _) => act(); menu.Items.Add(i); }
            Add("Open Ideas Board", Come); Add("Quick capture", Capture); Add("Quit", () => { _quit = true; if (_opened) Close(); else { SaveNow(); _tray!.IsVisible = false; Toast.Away(); (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(); } });
            _tray = new TrayIcon { Icon = new WindowIcon(icon), ToolTipText = "Ideas Board", Menu = menu }; _tray.Clicked += (_, _) => Come();
            TrayIcon.SetIcons(Application.Current!, [_tray]);
        }
        _tray.IsVisible = true;
    }

    /// True when the window only goes out of sight, and the app stays for quick capture.
    bool StepBack(WindowClosingEventArgs e)
    {
        if (_quit || !Settings.Now.StayAround || e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown) return false;
        e.Cancel = true; Hide(); return true;
    }

    void Capture() => Capture(null);
    /// page: what the button in the browser sent.
    public void Capture(SentPage? page)
    {
        if (_capture != null) { if (page != null) _capture.Take(page); _capture.Activate(); return; }
        var list = new List<(string?, string)> { (null, "Quick notes"), ("", Boards.Open.Name) }; string? last = Settings.Now.CaptureInto;
        var places = new List<Note>(); void Walk(Note n) { foreach (var c in n.Children) if (c.IsProject && !c.IsAuto && c.Id != _board.File.Inbox) { places.Add(c); Walk(c); } } Walk(_board.Root);
        foreach (var n in places.OrderByDescending(n => n.Id == last).ThenByDescending(n => n.Modified).Take(5)) list.Add((n.Id, Search.TitleOf(n)));
        _capture = new CaptureWindow(list, last == null ? 0 : Math.Max(0, list.FindIndex(t => t.Item1 == last)));
        _capture.Closed += (_, _) => _capture = null;
        _capture.Kept = async (text, files, pictures, into) =>
        {
            // Words written with one page from the browser belong to it.
            if (pictures is [{ Kind: ElementKind.Link } sent] && files.Count == 0) { sent.Body = text; text = ""; }
            var notes = new List<Note>(); if (FromText(text) is { } words) notes.Add(words);
            notes.AddRange(pictures); notes.AddRange(await FromFiles(files));
            // Words with one picture are its caption.
            if (notes.Count == 2 && notes[0] is { Kind: ElementKind.Text, Body: "" } cap && notes[1].Kind == ElementKind.Image) { notes[1].Title = cap.Title; notes.RemoveAt(0); }
            if (notes.Count == 0) return;
            Settings.Now.CaptureInto = into; var where = _board.Capture(notes, into);
            foreach (var n in notes) if (n.Kind == ElementKind.Link) FetchPreview(n);
            SaveSoon(); Tell((notes.Count == 1 ? "“" + Short(Search.TitleOf(notes[0])) + "” is" : notes.Count + " new notes are") + " in “" + NameOf(where) + "”.", true, ("Show", () => _board.Reveal(notes[0])));
            foreach (var n in notes) if (n.Kind == ElementKind.File && File.Exists(n.FilePath) && await Thumbnails.Of(n.FilePath!) is { } preview) _board.SetPreview(n.Id, preview);
        };
        if (page != null) _capture.Take(page); _capture.Show();
    }
}
