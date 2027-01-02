using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// A small window over the board for one thing: a video, a PDF or a picture. The thing fills all of it.
/// Its name and buttons come up when the pointer is there, and go away again when it rests or leaves.
public sealed class FloatWindow : Window
{
    public const double Top = 34; const double Rim = 5;
    Playable _what; readonly Panel _stage = new(), _all = new(); readonly Button _pin; readonly TextBlock _name; NativeWebView? _web; string? _frame; PhotoView? _photo; double _shape; Size _was;
    readonly Hud _bar; readonly Hud? _deck; readonly DispatcherTimer _watch = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(60) }; PixelPoint _mouse; double _still, _until; bool _moving;
    // The app's own controls, for files from this PC and for YouTube.
    readonly bool _ours; readonly Icon _playIcon = new("play", 18, true), _loud = new("speaker", 15, true); readonly TextBlock _at = Words("0:00", 12, "IbInk"), _of = Words("0:00", 12, "IbInk"); readonly DotSlider _time = new(0, 1, 0), _volume = new(0, 1, Settings.Now.Loud); double _before = 1; DateTime _moved;
    public string Key { get; private set; }
    /// To the whole screen and back. Arrows that point out, or in.
    readonly Icon _whole1 = new("full", 15, true), _whole2 = new("full", 15, true); readonly Button _whole; Button? _whole3; readonly StackPanel buttons_ = null!;
    void ShowWhole()
    {
        bool all = WindowState != WindowState.Normal; _whole1.Name2 = _whole2.Name2 = all ? "unfull" : "full"; foreach (var b in new[] { _whole, _whole3 }) if (b != null) ToolTip.SetTip(b, all ? "Back to a window" : "Fill the screen");
        // On the whole screen this button is at the lower right, with the others of the film.
        _whole.IsVisible = !all || _under == null;
    }
    readonly Button _again; bool _go, _here; double _stop, _long, _asked;
    public bool Plays => _what.Kind == Playable.Video;
    /// A PDF has buttons of its own and nothing may lie on it. It stands in a thin frame, and the bar is a part of that.
    bool Framed => _what.Kind == Playable.Paper || _what.Reads; Reader? _reader; bool _sure;
    /// Nothing may lie on a film of YouTube either, but it needs no frame: its buttons float just above it. Films of this PC look the same.
    bool Page => Plays; bool FromWeb => _what.IsPage && Plays; WindowPill? _pill; readonly Ring _ring;
    /// As large as the app's other buttons.
    double _unit = Ui.Unit; double Bar_ => Top * _unit;
    double Above_ => _pill != null ? (WindowPill.Row + WindowPill.Gap) * _unit : 0;
    /// The buttons for a video stand under it, outside of its picture.
    readonly PlayPanel? _under; double Below_ => _under?.HighAt(new Size(Width, Height) / _unit) * _unit ?? 0;
    /// YouTube did not want the app's page here, so its own buttons are used. Kept until the app closes.
    static bool _plain; public Action? Anew; PixelRect _boxed;
    /// Opens it in its own program or in the browser. The words say why, or null when the person asked for it.
    public Action<string?>? Outside;
    public Action<string>? OpenPage, Say; public Func<string, bool>? OpenFile;
    /// What the frame takes from the window.
    double Across => Framed ? 2 * Rim : 0; double Down => Framed ? Bar_ + Rim : 0;
    static double Now => Environment.TickCount64 / 1000.0;

    public FloatWindow(Playable what, string key, string title, bool plays)
    {
        _what = what; Key = key; Title = title; _ours = (!what.IsPage || what.Tube && !_plain) && Plays; var kept = Settings.Now.Floats.GetValueOrDefault(what.Kind);
        double wide = kept is [_, _, > 0, > 0] ? kept[2] : what.W, high = kept is [_, _, > 0, > 0] ? kept[3] : what.H; MinWidth = Page ? 360 : what.Reads ? 400 : 320; MinHeight = what.Reads ? 260 : 110;
        if (Framed) (Width, Height) = (wide, high);
        // A film or a picture gives its window its own shape, so there is never anything beside it.
        else { _shape = what.Kind == Playable.Video && (what.IsPage || what is { W: 640, H: 400 }) && what.H <= what.W ? 16 / 9.0 : what.W / what.H; if (_shape < 1) wide = Math.Min(wide, what.W); Width = wide; Height = (wide - Across) / _shape + Down; }
        ExtendClientAreaToDecorationsHint = true; ExtendClientAreaTitleBarHeightHint = 0; WindowDecorationsTheme = NoFrame.Theme(); ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.Manual;
        using (var icon = AssetLoader.Open(new Uri("avares://IdeasBoard/Fonts/icon.ico"))) Icon = new WindowIcon(icon);
        if (Plays) Background = Brushes.Black; else this.Use(BackgroundProperty, "IbSolid");

        var light = new Avalonia.Controls.Shapes.Ellipse { Width = 7, Height = 7, Margin = new Thickness(11, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }.Use(Avalonia.Controls.Shapes.Shape.FillProperty, "IbAccent"); DockPanel.SetDock(light, Dock.Left);
        _name = Words(title, 13, "IbInk"); _name.TextTrimming = TextTrimming.CharacterEllipsis; _name.Margin = new Thickness(0, 0, 8, 0); _name.IsHitTestVisible = false;
        _pin = Small(IconBtn("pin", "Stay on top of other apps too", () => { Topmost = !Topmost; _bar!.Above(Topmost); _deck?.Above(Topmost); _ring!.Above(Topmost); ShowPin(); }));
        _again = Small(IconBtn("reset", "Start from the beginning", Again)); _again.IsVisible = false;
        var outside = Small(IconBtn("out", what.IsPage ? "Open in your browser" : "Open in its own program", () => Settled(() => { var go = Outside; Close(); go?.Invoke(null); })));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Children = { _again, _pin, outside } }; buttons.Children.Add(_whole = Small(Btn(_whole1, "Fill the screen", Grow))); buttons.Children.Add(Small(IconBtn("close", "Close (Esc)", Close))); DockPanel.SetDock(buttons, Dock.Right);
        if (what.Reads) MakeReader(); bool own = !Framed && what.Kind != Playable.Picture;
#if FAKE
        own |= Environment.GetEnvironmentVariable("IDEASBOARD_BARS") == "own";
#endif
        if (!own && !Framed) { _all.Children.Add(new Backdrop()); } if (Framed) { _all.Children.Add(_ground); _stage.Margin = new Thickness(Rim, Bar_, Rim, Rim); }
        _all.Children.Add(_stage); Content = _all;
        if (Page) { buttons.Margin = new Thickness(4, 0); buttons_ = buttons; _pill = Loose(new WindowPill(buttons, true)); }
        _ring = new Ring(this, !Page) { Pulled = Pull };
        Control Line() { var line = new DockPanel { Background = Brushes.Transparent, Children = { light, buttons } }; if (_reader is { } reader) { DockPanel.SetDock(reader.Tools, Dock.Right); reader.Tools.Margin = new Thickness(0, 0, 6, 0); line.Children.Add(reader.Tools); } line.Children.Add(_name); return line; }
        _bar = new Hud(this, _pill != null ? _pill : _what.Kind == Playable.Picture ? Loose(new WindowPill(buttons)) : Bar(Line(), Top), own, true);
        buttons.Margin = Framed ? default : new Thickness(4, 0); if (_ours) { _deck = new Hud(this, _under = Loose(PlayRow()), own, false); }
        if (what.Kind == Playable.Picture) _deck = new Hud(this, ZoomRow(), own, false);
        if (Page) { _pill!.Ground = Behind; if (_under != null) _under.Ground = Behind; }
        Scale(Ui.Unit); ShowPin(); Restyle();
        PropertyChanged += (_, e) => { if (e.Property == WindowStateProperty || e.Property == ActualTransparencyLevelProperty) SeeThrough(); if (e.Property == OffScreenMarginProperty) _all.Margin = OffScreenMargin; if (e.Property == WindowStateProperty) { ShowWhole(); if (Page) Edge(); if (Framed) _stage.Margin = WindowState == WindowState.Normal ? new Thickness(Rim, Bar_, Rim, Rim) : new Thickness(0, Bar_, 0, 0); Arrange_(); } };
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel); PositionChanged += (_, _) => Arrange_(); Resized += (_, _) => Arrange_();
        Closing += (_, e) => { if (!_sure && _reader is { Unsaved: true }) { if (e.CloseReason is WindowCloseReason.WindowClosing or WindowCloseReason.Undefined) { e.Cancel = true; Settled(Close); return; } _reader.PutAside(); } Remember(); }; Activated += (_, _) => _reader?.LookAgain(); Closed += (_, _) => { All.Remove(this); _watch.Stop(); _hold.Stop(); _ease.Stop(); _choose.Stop(); _bar.Gone(); _deck?.Gone(); _ring.Gone(); Clean(); };
        Opened += (_, _) => { All.Add(this); Round(); _was = ClientSize; _until = Now + 5; Room(); _ring.Open(Topmost); _bar.Open(Topmost); _deck?.Open(Topmost); Arrange_(); Pointing.InFront(this, _ring.Own, _bar.Own, _deck?.Own); _watch.Start(); if (FromWeb) _hold.Start(); }; _hold.Tick += (_, _) => Hold(); _watch.Tick += (_, _) => Watch(); _ease.Tick += (_, _) => Ease(); _choose.Tick += (_, _) => { _choose.Stop(); _seen = 0; ShowSharp(); Run("sharper(" + Settings.Now.Sharp + ")"); };
        if (what.Kind == Playable.Picture) ShowPicture(); else if (what.Reads) Opened += (_, _) => ShowReader();
        // The part that plays takes a moment to start. The controls are drawn before that, so they are there at once.
        else Opened += (_, _) => DispatcherTimer.RunOnce(() => { if (All.Contains(this)) ShowPage(plays); }, TimeSpan.FromMilliseconds(70));
    }

    public void Scale(double unit)
    {
        _unit = unit; _bar.Scale(unit); _deck?.Scale(unit); MinWidth = (Page ? 360 : _what.Reads ? 400 : 320) * Math.Max(1, unit); if (Framed) _stage.Margin = WindowState == WindowState.Normal ? new Thickness(Rim, Bar_, Rim, Rim) : new Thickness(0, Bar_, 0, 0);
        if (!IsVisible) return; Edge(); Arrange_(); Room();
    }

    static Button Small(Button b) { b.Width = 32; b.Height = 28; b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); return b; }
    T Loose<T>(T f) where T : Floating { f.Pulled = Carry; f.Twice = Grow; return f; }
    Control Bar(Control row, double high)
    {
        var p = new EdgeBar { Child = row, Top = high == Top, Height = high, Bare = Framed };
        p.PointerPressed += (_, e) => { if (!e.GetCurrentPoint(p).Properties.IsLeftButtonPressed) return; if (e.ClickCount == 2) Grow(); else Carry(); }; return p;
    }

    /// The bars are there while the pointer is used here, and a moment longer.
    void Watch()
    {
        Pointing.InFront(this, _ring.Own, _bar.Own, _deck?.Own); double now = Now; if (!Pointing.Read(out var p, out bool down)) { _bar.Show(true); _deck?.Show(true); return; }
        Ask(); if (p != _mouse) { _mouse = p; _still = now; }
        // The edges one can pull, and the way from the film to the bar above it, are a part of the window.
        var me = Box(); int edge = (int)(Ring.Out * RenderScaling); var all = new PixelRect(me.X - edge, me.Y - Math.Max(edge, (int)Math.Ceiling(Above_ * RenderScaling)), me.Width + 2 * edge, me.Height + Math.Max(edge, (int)Math.Ceiling(Below_ * RenderScaling)) + Math.Max(edge, (int)Math.Ceiling(Above_ * RenderScaling)));
        bool film = me.Contains(p), on = _bar.Holds(p) || _deck?.Holds(p) == true || !film && all.Contains(p), over = (film || on) && !Pointing.Covered(p, Others());
        bool show = Framed || _moving && _bar.On || !_moving && (now < _until || _ours && !_here || _time.Held || _volume.Held || over && (on || _paused || now - _still < 3)); if (show) _left = now;
        // A moment longer, so that a hand that slips off does not lose them.
        else show = _bar.On && !over && now - _left < 0.9;
        // Leaving the whole screen takes Windows a moment, and it does not tell of every step.
        if (show && !_bar.On || !_moving && !Framed && WindowState != WindowState.Minimized && (me != _boxed || _bar.Astray || _deck?.Astray == true)) Arrange_();
        // A film that makes room begins with that, and its buttons come a moment later.
        int wait = FromWeb && WindowState != WindowState.Normal ? 90 : 0; _bar.Show(show, wait); Edge(); _deck?.Show(show, wait); Frost(); if (!ReferenceEquals(_shown, Glass.Now)) { _shown = Glass.Now; if (WindowState == WindowState.Normal) Touch(); } _ring.Mark(show && (!Framed || over));
        // After a pull at the edge, the window takes the shape of the film again.
        if (_shape > 0 && !down && WindowState == WindowState.Normal && ClientSize is { Width: > 0 } z && Math.Abs((z.Width - Across) / _shape + Down - z.Height) > 2) { if (Math.Abs(z.Width - _was.Width) >= Math.Abs(z.Height - _was.Height)) Fit(z.Width); else Fit((z.Height - Down) * _shape + Across); }
        else if (!down) _was = ClientSize;
    }
    static readonly List<FloatWindow> All = []; public static bool Any => All.Count > 0; bool _paused; double _left;
    IEnumerable<Window> Others() { foreach (var f in All) if (f != this) { yield return f; if (f._bar.Own is { } a) yield return a; if (f._deck?.Own is { } b) yield return b; yield return f._ring.Own; } }
    PixelRect Box() => new(this.PointToScreen(default), PixelSize.FromSize(ClientSize, RenderScaling));
    /// The bars go where the window goes.
    void Arrange_()
    {
        if (!IsVisible) return; var me = Box(); double s = RenderScaling; _ring.Place(me, s, WindowState != WindowState.Normal); double high = _deck?.High(ClientSize) ?? 0; int deck = (int)Math.Round(high * s); double round = WindowState == WindowState.Normal ? EdgeBar.Round : 0; if (Framed) { Corners(); return; } if (me != _boxed) { _boxed = me; Touch(); }
        if (_pill != null)
        {
            bool all = WindowState != WindowState.Normal, down = all && FromWeb && Beside_(); if (_pill.Fill(all, down)) buttons_.Margin = all ? default : new Thickness(4, 0); double w = _pill.Wide * _unit;
            if (_under != null)
            {
                _under.Full = all; double tall = _under.HighAt(ClientSize / _unit) * _unit; _deck!.Place(new PixelPoint(me.X, all ? me.Bottom - (int)Math.Round(tall * s) : me.Bottom), new Size(ClientSize.Width, tall)); _under.InvalidateMeasure(); _under.InvalidateArrange();
            }
            // On the whole screen they are at the upper right: over a film of this PC, and beside one of YouTube.
            if (all) { var z = _pill.Filled * _unit; double off = Floating.Edge * _unit; _bar.Place(new PixelPoint(me.Right - (int)Math.Round((z.Width + off) * s), me.Y + (int)Math.Round(off * s)), z); return; }
            _bar.Place(new PixelPoint(me.Right - (int)Math.Round(w * s), me.Y - (int)Math.Round(Above_ * s)), new Size(w, Above_)); return;
        }
        // In a window of its own a bar makes the round corners itself; otherwise the window cuts them.
        _bar.Shape(_bar.Own != null ? round : 0); 
        _bar.Place(me.Position, new Size(ClientSize.Width, _bar.High(ClientSize))); _deck?.Place(new PixelPoint(me.X, me.Bottom - deck), new Size(ClientSize.Width, high));
    }

    /// What stands above and under the film needs its place on the screen too.
    void Room()
    {
        if (_pill == null || WindowState != WindowState.Normal || Screens.ScreenFromWindow(this) is not { } on) return; int top = on.WorkingArea.Y + (int)Math.Round((Above_ + 4) * RenderScaling), low = on.WorkingArea.Bottom - (int)Math.Round((Height + Below_) * RenderScaling);
        int y = Math.Max(top, _under != null ? Math.Min(Position.Y, low) : Position.Y); if (y != Position.Y) Position = new(Position.X, y);
    }
    /// On the whole screen a picture from YouTube makes room for its buttons while they are there, because nothing may lie on it.
    /// The app's own page does that by itself, so smoothly that no frame is lost. Any other page gets a smaller window, step by step.
    void Edge()
    {
        if (!FromWeb) return; bool all = WindowState != WindowState.Normal, on = all && _bar.On, beside = Beside_(); double side = on ? Aside * _unit : 0, low = on ? LowRoom : 0; var m = beside ? new Thickness(side, 0, side, low) : new Thickness(0, side, 0, low);
        if (_ours)
        {
            if (!_here || ClientSize is not { Width: > 1, Height: > 1 } z) return; var say = FormattableString.Invariant($"room({m.Left / z.Width:0.####},{m.Top / z.Height:0.####},{m.Right / z.Width:0.####},{m.Bottom / z.Height:0.####},{(all ? 1 : 0)})"); if (say != _room) { _room = say; Run(say); } return;
        }
        if (m == _goal) return; _goal = m; if (!all) { _ease.Stop(); _stage.Margin = m; return; } _start = _stage.Margin; _since = Now; _ease.Start();
    }
    string? _room, _frost; Thickness _goal, _start; double _since; readonly DispatcherTimer _ease = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
    void Ease() { double t = Math.Clamp((Now - _since) / 0.32, 0, 1), k = 1 - Math.Pow(1 - t, 3); double At(double a, double b) => a + (b - a) * k; _stage.Margin = new Thickness(At(_start.Left, _goal.Left), At(_start.Top, _goal.Top), At(_start.Right, _goal.Right), At(_start.Bottom, _goal.Bottom)); if (t >= 1) _ease.Stop(); }

    // ---------- the glass of the buttons ----------
    Scene? _shown;
    void Touch() { _bar.Touch(); _deck?.Touch(); }
    /// What a bubble shows through its glass: the board out of focus below a window, and the background of the app on the whole screen, where the film comes through it.
    (SkiaSharp.SKImage, Rect, bool)? Behind(Bubble b)
    {
        if (TopLevel.GetTopLevel(b) is not { } top) return null; double k = top.RenderScaling * _unit; var at = b.PointToScreen(default); Rect Here(PixelRect r) => new((r.X - at.X) / k, (r.Y - at.Y) / k, r.Width / k, r.Height / k); int see = Settings.Now.SeeThrough; var wall = Wall.Of(Settings.Now.WallNow, Palette.Dark).Image;
        if (WindowState != WindowState.Normal) return (Glass.Soft(wall), Here(Box()), see > 0);
        if (Owner is MainWindow { WindowState: not WindowState.Minimized } main && Glass.Now is { } scene) { var board = main.BoardBox; return (Glass.Through(scene, board, Screens.ScreenFromWindow(main)?.Bounds ?? board), Here(board), false); }
        return (Glass.Soft(wall), Here(Box()), false);
    }
    /// On the whole screen the page puts the film out of focus behind each bubble, as the glass of the app does with the board.
    void Frost()
    {
        if (FromWeb || !_ours || !_here) return; int see = Settings.Now.SeeThrough; var all = new List<string>();
        if (WindowState != WindowState.Normal && see > 0 && Look.Liquid && LiquidOperation.Works) { var me = Box(); foreach (var (x, y, w, h, r) in _bar.Spots(me).Concat(_deck?.Spots(me) ?? [])) all.Add(FormattableString.Invariant($"[{x * 100:0.###},{y * 100:0.###},{w * 100:0.###},{h * 100:0.###},{r:0.#}]")); }
        var say = "glass([" + string.Join(",", all) + "]," + (_bar.On ? 1 : 0) + "," + (see == 2 ? 20 : 3) + "," + (Palette.Dark ? 1 : 0) + ")"; if (say != _frost) { _frost = say; Run(say); }
    }
    /// The buttons at the upper right need this much beside the picture, or above it.
    const double Aside = Floating.One + 2 * Floating.Edge; double LowRoom => _under != null ? PlayPanel.Below * _unit : 0;
    /// Where they leave it larger: most films have some room at their sides once there is some under them.
    bool Beside_() => Beside(ClientSize, Aside * _unit, LowRoom, _shape > 0 ? _shape : 16 / 9.0);
    public static bool Beside(Size z, double side, double low, double shape) => Math.Min(z.Width - 2 * side, (z.Height - low) * shape) >= Math.Min(z.Width, (z.Height - low - side) * shape);

    /// The window follows the pointer until the button is let go. This works over a playing film too, which has the pointer to itself.
    void Carry()
    {
        if (_moving || WindowState != WindowState.Normal || !Pointing.Read(out var from, out _)) return; _moving = true; var start = Position; var t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(8) };
        t.Tick += (_, _) => { if (!IsVisible || !Pointing.Read(out var p, out bool down) || !down) { t.Stop(); _moving = false; _still = Now; Room(); Arrange_(); return; } var to = start + (p - from); if (to != Position) { Position = to; Arrange_(); } }; t.Start();
    }

    readonly DispatcherTimer _hold = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(12) }; bool _pressed = true; PixelPoint _from; Task<bool>? _free;
    PixelPoint _last; double _lastAt;
    /// A page has the pointer to itself, so a press on it is only watched. When the pointer then moves, and there is no button or slider of the page there,
    /// the window goes along. The page hears that the press has ended somewhere else, so it does not take it for a click.
    void Hold()
    {
        if (!Pointing.Read(out var p, out bool down)) return;
        if (!down) { _pressed = false; _free = null; return; }
        if (!_pressed) { _pressed = true; if (!_moving && (_under != null || WindowState == WindowState.Normal) && Box().Contains(p) && _deck?.Holds(p) != true && !_bar.Holds(p) && !Pointing.Covered(p, Others())) 
            {
                // Twice in the same place fills the screen, as with a film from this PC.
                if (_under != null && Now - _lastAt < 0.4 && Math.Abs(p.X - _last.X) + Math.Abs(p.Y - _last.Y) < 8 * RenderScaling) { _lastAt = 0; Grow(); return; } (_last, _lastAt) = (p, Now);
                if (WindowState == WindowState.Normal) { _from = p; _free = Free((p - Box().Position).ToPoint(RenderScaling)); }
            }
            return;
        }
        if (_free is not { IsCompleted: true } free || Math.Abs(p.X - _from.X) + Math.Abs(p.Y - _from.Y) < 6 * RenderScaling) return;
        _free = null; if (!free.Result) return; Pointing.LetGo(p); Carry();
    }
    /// Whether the page has nothing at this place that wants to be pressed or dragged itself.
    async Task<bool> Free(Point p)
    {
        // YouTube's own buttons are off, and nothing that is left in its picture is made to be dragged.
        if (_under != null) return true; bool safe = p.Y > 60 && p.Y < ClientSize.Height - 80; if (_web is not { } w) return safe;
        try { return (await w.InvokeScript(Playable.Free(p.X, p.Y))) is { } said ? said.Contains('1') : safe; } catch (Exception e) when (e is InvalidOperationException or COMException or TaskCanceledException) { return safe; }
    }

    [DllImport("user32.dll")] static extern bool GetWindowRect(nint window, out Edges r); [StructLayout(LayoutKind.Sequential)] struct Edges { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint how);
    /// The window gets larger or smaller while one pulls at a side or a corner. What lies across from there stays where it is, and a film keeps its shape.
    void Pull(int x, int y)
    {
        if (_moving || WindowState != WindowState.Normal || !Pointing.Read(out var from, out _)) return; _moving = true; double s = RenderScaling; var z = ClientSize; var start = Position; var a = (Screens.ScreenFromWindow(this) ?? Screens.Primary)?.WorkingArea.Size.ToSize(s) ?? new Size(1900, 1000);
        nint h = OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } me ? me.Handle : 0; if (h != 0 && !GetWindowRect(h, out _)) h = 0; Edges was = default; if (h != 0) GetWindowRect(h, out was); var last = z; var t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(12) };
        t.Tick += (_, _) =>
        {
            if (!IsVisible || !Pointing.Read(out var p, out bool down) || !down) { t.Stop(); _moving = false; _still = Now; _was = ClientSize; Room(); Arrange_(); return; }
            var to = Pulled(z, (p.X - from.X) / s, (p.Y - from.Y) / s, x, y, _shape, Across, Down, new Size(MinWidth, _shape > 0 ? 0 : MinHeight), new Size(a.Width - 2 * Ring.Out, a.Height - 2 * Ring.Out - Above_ - Below_)); if (to == last) return; last = to;
            int w = (int)Math.Round((to.Width - z.Width) * s), d = (int)Math.Round((to.Height - z.Height) * s);
            // In one step, so that the side across from there does not tremble.
            if (h != 0) SetWindowPos(h, 0, x < 0 ? was.L - w : was.L, y < 0 ? was.T - d : was.T, was.R - was.L + w, was.B - was.T + d, 0x14);
            else { MinHeight = Math.Min(MinHeight, to.Height); (Width, Height) = (to.Width, to.Height); var at = new PixelPoint(x < 0 ? start.X - w : start.X, y < 0 ? start.Y - d : start.Y); if (at != Position) Position = at; }
            Arrange_();
        }; t.Start();
    }
    /// The size after a pull by so much. shape: what is in the window keeps this proportion; 0 when it has none.
    public static Size Pulled(Size z, double dx, double dy, int x, int y, double shape, double across, double down, Size least, Size most)
    {
        if (shape <= 0) return new(Math.Clamp(z.Width + dx * x, Math.Min(least.Width, most.Width), most.Width), Math.Clamp(z.Height + dy * y, Math.Min(least.Height, most.Height), most.Height));
        // At a corner the window follows the pointer along its diagonal.
        double more = y == 0 ? dx * x : x == 0 ? dy * y * shape : (dx * x * shape + dy * y) * shape / (shape * shape + 1), wide = Math.Min(most.Width, (most.Height - down) * shape + across); wide = Math.Clamp(z.Width + more, Math.Min(least.Width, wide), wide); return new(wide, (wide - across) / shape + down);
    }

    /// The height that goes with this width for a film of this shape, as large as the screen allows.
    void Fit(double wide)
    {
        if (WindowState != WindowState.Normal || _shape <= 0) return; var a = (Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } s ? new Size(s.WorkingArea.Width / s.Scaling - 20, s.WorkingArea.Height / s.Scaling - 20 - Above_ - Below_) : new Size(1200, 800);
        wide = Math.Min(Math.Max(wide, MinWidth), Math.Min(a.Width, (a.Height - Down) * _shape + Across)); MinHeight = Math.Min(110, (MinWidth - Across) / _shape + Down); (Width, Height) = (wide, (wide - Across) / _shape + Down); _was = new(Width, Height);
        // It grew over the edge of the screen, so it moves back onto it.
        if (IsVisible && Screens.ScreenFromWindow(this) is { } on) { var (r, z) = (on.WorkingArea, PixelSize.FromSize(new Size(Width, Height), RenderScaling)); var to = new PixelPoint(Math.Max(r.X, Math.Min(Position.X, r.Right - z.Width)), Math.Max(r.Y, Math.Min(Position.Y, r.Bottom - z.Height))); if (to != Position) Position = to; Room(); }
    }

    /// The name, the time and all the buttons, in one low panel.
    PlayPanel PlayRow()
    {
        Button B(Button b, double wide = 34) { b.Width = wide; b.Height = b.MinHeight = 34; b.MinWidth = 0; b.Padding = default; b.HorizontalContentAlignment = HorizontalAlignment.Center; b.VerticalContentAlignment = VerticalAlignment.Center; b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.All_); Named(b); return b; }
        var play = B(Playing(Btn(_playIcon, "Play or pause (Space)", () => Run("flip()"))), 38); play.Height = 38; var main = new Bubble(play, 40) { Main = true, Margin = new Thickness(5, 0) }; var back = B(IconBtn("skipback", "10 seconds back (Left)", () => Run("go(m.currentTime-10)"))); var on = B(IconBtn("skipon", "10 seconds on (Right)", () => Run("go(m.currentTime+10)")));
        _repeat = B(IconBtn("repeat", "Play it over and over", () => { _loops = !_loops; ShowLoops(); Run("m.loop=" + (_loops ? "true" : "false")); }));
        _speed = Words("1×", 13, "IbInk"); _speed.FontWeight = FontWeight.SemiBold; var speed = B(Btn(_speed, "How fast it plays. Each press is the next speed.", () => Speed(Playable.NextSpeed(_rate))), 40);
        Button Said() { var said = Words("CC", 12, "IbInk"); said.FontWeight = FontWeight.Bold; _words = B(Btn(said, "Subtitles on or off", () => { Settings.Now.Subtitles = !Settings.Now.Subtitles; ShowWords(); Run("words(" + (Settings.Now.Subtitles ? "true" : "false") + ")"); })); ShowWords(); return _words; }
        Button Fine() { _sharp = Words("", 12, "IbInk"); _sharp.FontWeight = FontWeight.Bold; _fine = B(Btn(_sharp, "", Sharper), 40); ShowSharp(); return _fine; }
        var loud = B(Btn(_loud, "Sound", () => { if (_under?.Beside == false) { _under.Open(); return; } if (_volume.Value > 0) { _before = _volume.Value; Sound(0); } else Sound(_before > 0 ? _before : 1); })); var whole = _whole3 = B(Btn(_whole2, "Fill the screen", Grow));
        _name.FontSize = 14; _name.Margin = default; _name.TextAlignment = TextAlignment.Center;
        // A film of this PC has no subtitles that could be turned on here.
        var right = new List<(Control, int)> { (_repeat, 5), (speed, 3), (whole, 2) }; if (_what.Tube) right.InsertRange(0, [(Said(), 4), (Fine(), 4)]);
        if (!_what.Many) return new PlayPanel(_name, main, [(back, 1)], [(on, 1)], Times(), [.. right], _volume, loud);
        return new PlayPanel(_name, main, [(B(IconBtn("before", "The video before", () => Run("before()"))), 1), (back, 6)], [(on, 6), (B(IconBtn("next", "The next video", () => Run("after()"))), 1)], Times(), [.. right], _volume, loud);
    }
    /// How far it is, the line to move along, and how long it is.
    DockPanel Times()
    {
        _volume.Changed += Sound; _time.Changed += v => { _moved = DateTime.UtcNow; _at.Text = Playable.Clock(v); Run("go(" + v.ToString("0.##", CultureInfo.InvariantCulture) + ")"); };
        _at.MinWidth = _of.MinWidth = 32; _at.TextAlignment = TextAlignment.Right; _at.VerticalAlignment = _of.VerticalAlignment = VerticalAlignment.Center; _at.Margin = new Thickness(4, 0, 2, 0); _of.Margin = new Thickness(2, 0, 6, 0); ShowSound();
        var time = new DockPanel { Children = { _at, _of, _time } }; DockPanel.SetDock(_at, Dock.Left); DockPanel.SetDock(_of, Dock.Right); return time;
    }
    /// A hint has no room in the window of the buttons, so it stands where the name is while the pointer is on a button.
    void Named(Button b) { b.PointerEntered += (_, _) => _name.Text = ToolTip.GetTip(b) as string ?? Title; b.PointerExited += (_, _) => _name.Text = Title; }
    /// How sharp a film of YouTube is. Each press is the next choice; the film starts again at its place once the choice has rested for a moment.
    Button? _fine; TextBlock? _sharp; int _seen, _most; readonly DispatcherTimer _choose = new() { Interval = TimeSpan.FromMilliseconds(900) };
    void Sharper() { Settings.Now.Sharp = Playable.NextSharp(Settings.Now.Sharp, _most); ShowSharp(); _name.Text = ToolTip.GetTip(_fine!) as string; _choose.Stop(); _choose.Start(); }
    void ShowSharp() { _sharp!.Text = Playable.SharpWord(Settings.Now.Sharp); var was = ToolTip.GetTip(_fine!) as string; var tip = Playable.SharpTip(Settings.Now.Sharp, _choose.IsEnabled ? 0 : _seen, _most); ToolTip.SetTip(_fine!, tip); if (was != null && _name.Text == was) _name.Text = tip; }
    void ShowWords() { if (Settings.Now.Subtitles) _words!.Use(Button.BackgroundProperty, "IbChosen"); else _words!.Background = Brushes.Transparent; }
    Button? _repeat, _words; TextBlock? _speed; bool _loops; double _rate = 1;
    void ShowLoops() { if (_loops) _repeat!.Use(Button.BackgroundProperty, "IbChosen"); else _repeat!.Background = Brushes.Transparent; }
    void Speed(double v) { _rate = v; _speed!.Text = Playable.SpeedWord(v); Run("m.playbackRate=" + v.ToString("0.##", CultureInfo.InvariantCulture)); }
    Control ZoomRow()
    {
        _photo = new PhotoView { Carried = Carry }; var much = Words("100%", 12); much.Width = 52; much.TextAlignment = TextAlignment.Center; _photo.Changed += () => much.Text = Math.Round(_photo.Zoom * RenderScaling * 100) + "%"; _photo.Unreadable += () => Dispatcher.UIThread.Post(() => Fail("This picture could not be read."));
        return new Bubbles(new Bubble(Small(IconBtn("minus", "Smaller (Minus)", () => _photo.ZoomBy(-0.4))), 36), new Bubble(much, 36), new Bubble(Small(IconBtn("plus", "Larger (Plus)", () => _photo.ZoomBy(0.4))), 36), new Bubble(Small(IconBtn("fit", "The whole picture, or its real size (Space)", () => _photo.Toggle())), 36));
    }
    void Sound(double v) { _volume.Value = v; Settings.Now.Loud = v; ShowSound(); Run("m.volume=" + Settings.Strength(v).ToString("0.#####", CultureInfo.InvariantCulture)); }
    void ShowSound() { _loud.Name2 = _volume.Value > 0 ? "speaker" : "mute"; _loud.InvalidateVisual(); }
    async void Run(string script) { if (_web is { } w) try { await w.InvokeScript(script + ";0"); } catch (Exception e) when (e is InvalidOperationException or COMException or TaskCanceledException) { } }

    internal void OnKey(object? sender, KeyEventArgs e)
    {
        if (_reader?.Key(e) == true) { e.Handled = true; return; }
        if (e.Key == Avalonia.Input.Key.Escape) { e.Handled = true; Close(); return; }
        if (_photo != null) { e.Handled = true; switch (e.Key) { case Avalonia.Input.Key.Space: _photo.Toggle(); break; case Avalonia.Input.Key.OemPlus or Avalonia.Input.Key.Add: _photo.ZoomBy(0.4); break; case Avalonia.Input.Key.OemMinus or Avalonia.Input.Key.Subtract: _photo.ZoomBy(-0.4); break; default: e.Handled = false; break; } return; }
        if (!_ours || _volume.IsFocused && e.Key != Avalonia.Input.Key.Space) return;
        var act = e.Key switch { Avalonia.Input.Key.Space => "flip()", Avalonia.Input.Key.Left => "go(m.currentTime-10)", Avalonia.Input.Key.Right => "go(m.currentTime+10)", _ => null }; if (act != null) { e.Handled = true; Run(act); }
    }

    /// Opens the page for what there is to play, where the person stopped the last time.
    void Load(bool plays, bool anew = false)
    {
        double from = anew ? 0 : Playable.From(Settings.Now.Stops, Key); _again.IsVisible = from > 0; if (!_ours) { _web!.Navigate(_what.Opens(plays, from)); return; }
        _go = plays; _here = false; var old = _frame; var folder = Path.Combine(Path.GetTempPath(), "IdeasBoardPlayer"); Directory.CreateDirectory(folder); var frame = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".html");
        File.WriteAllText(frame, _what.Tube ? _what.TubeFrame(Title ?? "", plays, Settings.Now.Loud, Settings.Now.Subtitles, from, Settings.Now.Sharp) : _what.Frame(Title ?? "", plays, Settings.Now.Loud, from)); _frame = frame; _web!.Navigate(new Uri(frame)); if (old != null) Drop(old);
    }
    static void Drop(string file) { try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    void Again() { _again.IsVisible = false; Settings.Now.Stops.Remove(Key); _stop = 0; if (_ours) Run("go(0)"); else Load(true, true); Arrange_(); }
    void KeepStop() { if (Plays && _long > 0) Playable.Keep(Settings.Now.Stops, Key, _what.Kind, _stop, _long); }
    /// A page from elsewhere does not tell by itself how far it is.
    async void Ask()
    {
        if (_ours || _what.Kind != Playable.Video || _web is not { } w || Now - _asked < 4) return; _asked = Now;
        try { if (Playable.Far(await w.InvokeScript(Playable.HowFar)) is { } far) (_stop, _long) = (far.At, far.Long); if ((await w.InvokeScript(Playable.Running))?.Contains('1') == true) { if (!_playing) { _playing = true; Started?.Invoke(); } } else _playing = false; } catch (Exception e) when (e is InvalidOperationException or COMException or TaskCanceledException) { }
    }
    /// After a change of style, brightness or lettering.
    readonly Backdrop _ground = new() { IsVisible = false };
    /// The frame lets the desktop through just as the board does.
    public void SeeThrough()
    {
        if (!Framed) return; bool on = MainWindow.LetThrough(this); Background = Brushes.Transparent; if (!on) this.Use(BackgroundProperty, "IbSolid"); _ground.IsVisible = on; _ground.Opacity = BoardView.SolidNow; _ground.InvalidateVisual();
        TextOptions.SetTextRenderingMode(this, on ? TextRenderingMode.Antialias : TextRenderingMode.Unspecified);
    }
    public void Restyle()
    {
        SeeThrough(); FontFamily = Look.Buttons; _name.FontFamily = Look.Project; _name.FontSize = Look.ProjectSize(_under != null ? 14.5 : _ours ? 16 : 13.5); _frost = null; _reader?.Restyle(); _bar.Restyle(); _deck?.Restyle(); _ring.Restyle(); Round();
        foreach (var v in this.GetVisualDescendants()) v.InvalidateVisual();
    }

    void Grow() => WindowState = WindowState != WindowState.Normal ? WindowState.Normal : Framed ? WindowState.Maximized : WindowState.FullScreen;
    void ShowPin() { if (Topmost) _pin.Use(Button.BackgroundProperty, "IbChosen"); else _pin.Background = Brushes.Transparent; }

    /// Beside the last place, and always on a screen that is there.
    public void Place(Window over, double side, int others)
    {
        double s = over.RenderScaling; var size = new PixelSize((int)(Width * s), (int)(Height * s)); var kept = Settings.Now.Floats.GetValueOrDefault(_what.Kind); PixelPoint at;
        if (kept is [var x, var y, _, _]) at = new((int)x, (int)y);
        else at = new(over.Position.X + (int)((over.Bounds.Width - side - 40) * s) - size.Width, over.Position.Y + (int)((80 + Above_) * s));
        at = new(at.X - (int)(others * 34 * s), at.Y + (int)(others * 34 * s));
        var screen = Screens.All.FirstOrDefault(k => k.WorkingArea.Contains(new PixelPoint(at.X + size.Width / 2, at.Y + 20))) ?? over.Screens.ScreenFromWindow(over) ?? Screens.Primary;
        if (screen?.WorkingArea is { } a)
        {
            if (size.Width > a.Width || size.Height > a.Height) { Width = Math.Min(Width, a.Width / s - 20); Height = Math.Min(Height, a.Height / s - 20); size = new((int)(Width * s), (int)(Height * s)); }
            at = new(Math.Clamp(at.X, a.X, Math.Max(a.X, a.Right - size.Width)), Math.Clamp(at.Y, a.Y, Math.Max(a.Y, a.Bottom - size.Height)));
        }
        Position = at;
    }
    void Remember() { KeepStop(); if (WindowState == WindowState.Normal && Bounds.Width > 0) Settings.Now.Floats[_what.Kind] = [Position.X, Position.Y, Bounds.Width, Bounds.Height]; }

    void ShowPicture() { _stage.Children.Add(_photo!); _photo!.Changed += Once; _photo.Show(_what.Page.LocalPath, null, 0, 0); }
    void Once() { if (!_photo!.Ready) return; _photo.Changed -= Once; _shape = _photo.Natural.Width / _photo.Natural.Height; Fit(Width); }

    // ---------- files the app reads by itself ----------

    void MakeReader()
    {
        _reader = Reader.For(_what.Kind, _what.Page.LocalPath); _reader.OpenPage = u => OpenPage?.Invoke(u); _reader.OpenFile = f => OpenFile?.Invoke(f) == true; _reader.Say = t => Say?.Invoke(t); _reader.Outside = () => Settled(() => Outside?.Invoke(null));
        if (_reader is ZipReader z) z.OpenFolder = f => OpenFolder?.Invoke(f);
        _stage.Children.Add(new Border { Child = _reader, ClipToBounds = true, CornerRadius = new CornerRadius(6) }.Use(Border.BackgroundProperty, "IbSolid"));
    }
    public Action<string>? OpenFolder;
    async void ShowReader()
    {
        if (_reader is not { } r) return; try { await r.Start(); }
        catch (Reader.Cannot e) { if (All.Contains(this)) Fail(e.Message); }
        catch (Exception e) when (Reader.IsFileTrouble(e)) { ProblemLog.Add("open " + _what.Kind, e); if (All.Contains(this)) Fail("It could not be shown here, so it opened in its own program."); }
    }
    /// What was written is saved or given up first.
    void Settled(Action then) { if (_reader is { Unsaved: true } r) r.Settle(() => { _sure = true; then(); _sure = false; }); else then(); }
    /// Goes without a question. What was written and not saved is there again the next time. keep: false when its file is thrown away too.
    public void Leave(bool keep = true) { if (keep) _reader?.PutAside(); _sure = true; Close(); }

    void Fail(string why) { var go = Outside; Close(); go?.Invoke(why); }

    /// Windows has the part that plays videos and shows PDFs; Windows 11 always comes with it.
    public static bool CanPlay => !OperatingSystem.IsWindows() || WebViewAdapterInfo.GetAdapterInfo(WebViewAdapterType.WebView2).IsInstalled;
    public static string Keeps => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IdeasBoardPlayer");

    void ShowPage(bool plays)
    {
        try
        {
            var web = _web = new NativeWebView { Background = _what.Kind == Playable.Video ? Brushes.Black : new SolidColorBrush(Palette.Root) };
            web.EnvironmentRequested += (_, e) =>
            {
                if (e is not WindowsWebView2EnvironmentRequestedEventArgs w) return;
                w.UserDataFolder = Keeps; w.AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required"; w.EnableDevTools = false;
            };
            web.WebResourceRequested += (_, e) => { if (e.Request.Uri.Host == "www.youtube-nocookie.com" && e.Request.Uri.AbsolutePath.StartsWith("/embed/")) e.Request.Headers.TrySet("Referer", Playable.Me); };
            web.NavigationStarted += (_, e) => { if (e.Request is { } to && !(_ours && to.IsFile) && !_what.Stays(to)) { e.Cancel = true; if (to.Scheme is "https" or "http") OpenPage?.Invoke(to.AbsoluteUri); } };
            web.NewWindowRequested += (_, e) => { e.Handled = true; if (e.Request is { Scheme: "https" or "http" } to) OpenPage?.Invoke(to.AbsoluteUri); };
            web.WebMessageReceived += (_, e) => { if (_frame != null && Playable.Heard(e.Body) is { } h) Dispatcher.UIThread.Post(() => Hear(h.Word, h.Numbers)); };
            if (Framed) { web.NavigationCompleted += (_, _) => Corners(); web.SizeChanged += (_, _) => Corners(); }
            _stage.Children.Add(web);
            Load(plays);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or PlatformNotSupportedException or COMException or DllNotFoundException) { ProblemLog.Add("floating window", e); Fail("It could not be played here, so it opened outside."); }
    }

    void Hear(string word, double[] n)
    {
        if (_web == null) return; if (word == "size") { _here = true; _room = _frost = null; } else if (!_here && word == "at") return;
        switch (word)
        {
            case "cannot": Fail("This one needs its own program, so it opened there."); break;
            case "plain": _plain = true; var anew = Anew; Close(); anew?.Invoke(); break;
            case "close": Close(); break;
            case "grow": Grow(); break;
            case "size": _until = Now + 3; if (_what.Kind == Playable.Video && n[0] > 0 && n[1] > 0) { _shape = n[0] / n[1]; Fit(Width); } break;
            case "subs": if (_words != null) { _words.Opacity = n[0] > 0 ? 1 : 0.45; ToolTip.SetTip(_words, n[0] > 0 ? "Subtitles on or off" : "This video has no subtitles"); } break;
            case "sharp": (_seen, _most) = ((int)n[0], (int)n[1]); if (_fine != null) ShowSharp(); break;
            case "drag": Carry(); break;
            case "at":
                _paused = n[2] > 0; if (_paused == _playing) { _playing = !_paused; if (_playing) Started?.Invoke(); }
                // It was asked to play, but the page waited for a click.
                if (_go && n[1] > 0) { _go = false; if (n[2] > 0) Run("m.play()"); }
                (_stop, _long) = (n[0], n[1]);
                _playIcon.Name2 = n[2] > 0 ? "play" : "pause"; _playIcon.InvalidateVisual(); _of.Text = Playable.Clock(n[1]); _time.High = Math.Max(1, n[1]); _time.Step = 5;
                // While the person moves along the time, the film follows and not the other way around.
                if (!_time.Held && DateTime.UtcNow - _moved > TimeSpan.FromMilliseconds(400)) { _time.Value = n[0]; _at.Text = Playable.Clock(n[0]); }
                break;
        }
    }

    /// Something began to play here. Two things never sound through each other.
    public event Action? Started; bool _playing;
    public void Pause() { if (_playing) Run(_ours ? "m.pause()" : "document.querySelectorAll('video,audio').forEach(v=>v.pause())"); }

    [DllImport("user32.dll")] static extern int SetWindowRgn(nint window, nint shape, bool draw);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int what, ref int value, int size);
    /// Windows rounds the corners of the whole window, with the film in it, and draws a fine line around it.
    void Round() { if (!OperatingSystem.IsWindows() || TryGetPlatformHandle() is not { } h) return; var e = Palette.Edge; int round = 2, line = e.R | e.G << 8 | e.B << 16; DwmSetWindowAttribute(h.Handle, 33, ref round, 4); DwmSetWindowAttribute(h.Handle, 34, ref line, 4); }
    [DllImport("gdi32.dll")] static extern nint CreateRoundRectRgn(int x, int y, int right, int bottom, int w, int h);
    /// The page in a frame has soft corners too.
    void Corners()
    {
        if (!OperatingSystem.IsWindows() || _web?.TryGetPlatformHandle() is not { Handle: not 0 } h) return; double s = RenderScaling; int w = (int)Math.Round(_web.Bounds.Width * s), t = (int)Math.Round(_web.Bounds.Height * s), d = (int)Math.Round(12 * s);
        if (WindowState != WindowState.Normal || w < 50 || t < 50) { SetWindowRgn(h.Handle, 0, true); return; } SetWindowRgn(h.Handle, CreateRoundRectRgn(0, 0, w + 1, t + 1, d, d), true);
    }
    void Clean()
    {
        _web = null; _reader?.Gone(); _reader = null; _stage.Children.Clear(); if (_what.Reads) Pictures.Sweep();
        if (_frame != null) Drop(_frame);
    }
}
