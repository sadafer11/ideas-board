using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

public sealed partial class MainWindow : Window
{
    public const double BarHeight = 58;
    readonly BoardView _board;
    /// Where the board is on the screen, for windows that show it through their glass.
    internal PixelRect BoardBox => new(_board.PointToScreen(default), _board.PointToScreen(new Point(_board.Bounds.Width, _board.Bounds.Height)));
    readonly Canvas _overlay = new();
    readonly StackPanel _crumbs = new() { Orientation = Orientation.Horizontal, Spacing = 2 };
    readonly Pane _dock, _tools, _editor, _notice, _find, _more; readonly Border _brand;
    readonly Grid _bar;
    readonly StackPanel _toolRow = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    readonly TextBox _title = new() { FontFamily = Look.Title, FontSize = 16 };
    readonly TextBox _url = new() { PlaceholderText = "Web address", FontSize = 13 };
    readonly TextBox _body = new() { FontFamily = Look.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 74, MaxHeight = 320, FontSize = 14 };
    readonly Button _new;
    Button _maxBtn = null!; readonly Icon _maxIcon = new("full", 15, true);
    readonly TextBlock _level = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _hint = new() { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 20, 26), Padding = new Thickness(8, 4), IsHitTestVisible = false };
    readonly TextBlock _name = new() { Text = "Ideas Board", VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _noticeText = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 520, FontSize = 13 };
    readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(500) };
    Note? _editing; bool _editingNew; Note? _crumbFor, _toolsFor, _toolsParent; string _crumbText = ""; int _toolsCount; readonly MiniMap _map; readonly AlbumBar _roller;

    public MainWindow()
    {
        Title = "Ideas Board"; Width = 1280; Height = 800; MinWidth = 780; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ExtendClientAreaToDecorationsHint = true; ExtendClientAreaTitleBarHeightHint = BarHeight; WindowDecorationsTheme = NoFrame.Theme();
        using (var icon = AssetLoader.Open(new Uri("avares://IdeasBoard/Fonts/icon.ico"))) Icon = new WindowIcon(icon);
        Boards.Load(); var file = Store.Load(out var problem);
        Settings.Load(file.Dark); Activity.Load(); Trash.Load(); Drawer.Load(); int quick = problem == null ? Drawer.TakeInbox(file) : 0; Films.Load(); Books.Load(); Calendars.Load(); Repos.Load(); Sets.Load(); Templates.Load();
        Palette.Apply(WantsDark()); Ui.Apply();
        _board = new BoardView(file);

        BuildCorner(out _undoBtn, out _redoBtn, out _levelBtn); BuildHere();
        // The dock: what you can add, where you are, and what you can do there.
        _new = Strong(Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, Children = { new Icon("plus", 13, true), new TextBlock { Text = "Add" } } }, "Add something to this board (Ctrl+N for a note)", ShowAdd));
        _new.Padding = new Thickness(15, 9, 18, 9); _new[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item);
        _dock = Panel(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { _new, _out, _crumbs, _hereRow } }, 24);
        _dock.Margin = new Thickness(14, 14, 14, 18); _dock.HorizontalAlignment = HorizontalAlignment.Center; _dock.VerticalAlignment = VerticalAlignment.Bottom;
        _dock.SizeChanged += (_, _) => PlaceCorner();
        _tools = Panel(_toolRow); _tools.IsVisible = false;

        foreach (var b in new[] { _title, _body, _url }) b.Padding = new Thickness(8, 6);
        var done = Strong(Btn("Done", "Save (Ctrl+Enter)", () => FinishEdit(true))); done.HorizontalAlignment = HorizontalAlignment.Right; done.Padding = new Thickness(16, 7);
        _editor = Panel(new StackPanel { Spacing = 2, Children = { _title, _url, _body, new DockPanel { Children = { Docked(done, Dock.Right), _dress } } } }, 26);
        _editor.IsVisible = false; _editor.Padding = new Thickness(10, 8); _editor.BorderThickness = new Thickness(2); _editor.Use(Border.BorderBrushProperty, "IbAccent");

        // The top bar stands on the board itself. Empty parts of it move the window.
        var light = new Avalonia.Controls.Shapes.Ellipse { Width = 9, Height = 9, VerticalAlignment = VerticalAlignment.Center }.Use(Avalonia.Controls.Shapes.Shape.FillProperty, "IbAccent");
        var boards = Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, Children = { light, _name } }, "Your boards", ShowBoards); boards.Padding = new Thickness(8, 4); boards[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); NameBoard();
        _brand = new Border { Child = boards, Margin = new Thickness(14, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        var ask = new DockPanel { Children = { Docked(new Icon("search", 14, true), Dock.Left), Docked(Words("Ctrl+F", 12, "IbSoft"), Dock.Right), new TextBlock { Text = "Search", Margin = new Thickness(11, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } } };
        var find = Btn(ask, "Search everything, by words or by date (Ctrl+F)", ShowSearch); find.Width = 250; find.Height = 32; find.Padding = new Thickness(12, 0); find.HorizontalContentAlignment = HorizontalAlignment.Stretch; find.VerticalContentAlignment = VerticalAlignment.Center;
        _find = Panel(find); _find.HorizontalAlignment = HorizontalAlignment.Center; _find.VerticalAlignment = VerticalAlignment.Center;

        var min = IconBtn("min", "Minimize", () => WindowState = WindowState.Minimized);
        var max = _maxBtn = IconBtn("full", "Fill the screen", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized); max.Content = _maxIcon;
        var close = IconBtn("close", "Close", Close);
        ToolTip.SetTip(max, null);   // Windows shows its own window layouts here
        var win = Panel(new StackPanel { Orientation = Orientation.Horizontal, Children = { min, max, close } });
        var more = _more = Panel(TopButtons());
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 12, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Children = { more, win } };
        var strip = new Border { Background = Brushes.Transparent };
        _bar = new Grid { Height = BarHeight, VerticalAlignment = VerticalAlignment.Top, Children = { strip, _brand, _find, right } };
        void Role(Visual v, WindowDecorationsElementRole r) => WindowDecorationProperties.SetElementRole(v, r);
        Role(strip, WindowDecorationsElementRole.TitleBar); Role(_find, WindowDecorationsElementRole.User); Role(_brand, WindowDecorationsElementRole.User); Role(more, WindowDecorationsElementRole.User); Role(win, WindowDecorationsElementRole.User);
        Role(min, WindowDecorationsElementRole.MinimizeButton); Role(max, WindowDecorationsElementRole.MaximizeButton); Role(close, WindowDecorationsElementRole.CloseButton);

        _notice = Panel(new StackPanel { Spacing = 6, Children = { _noticeText, _noticeRow } });
        _notice.IsVisible = false; _notice.Padding = new Thickness(14); _notice.Margin = new Thickness(14, BarHeight + 8, 14, 14);
        _notice.HorizontalAlignment = HorizontalAlignment.Center; _notice.VerticalAlignment = VerticalAlignment.Top;
        if (problem != null) { _mayBackup = false; Tell(problem + " Settings, Data has a copy of every day.", false, ("Open Backups", ShowBackups)); }

        _hint.Use(TextBlock.ForegroundProperty, "IbSoft"); _level.Use(TextBlock.ForegroundProperty, "IbInk"); _name.Use(TextBlock.ForegroundProperty, "IbInk"); _noticeText.Use(TextBlock.ForegroundProperty, "IbInk");
        _overlay.Children.Add(_tools); _overlay.Children.Add(_editor); BuildDraw(); BuildTable();
        BuildSearch(); BuildLog(); BuildWeek(); BuildDay(); BuildWork(); BuildSettings(); BuildDrawer(); BuildSongs(); BuildMusic(); BuildPop(); BuildTour(); BuildPhoto(); _roller = new AlbumBar(_board) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsVisible = false }; _map = new MiniMap(_board) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 16, 18), IsVisible = false };
        _frame.Children.AddRange([_board, _songs, _roller, _corner, _hint, _map, _drawerPill, _drawer, _overlay, _work, _dock, _pens, _photo, _bar, _ringLayer, _handle, _tour, _notice, _ghosts, _shade, _popLayer]); foreach (var s in Sides) _frame.Children.Insert(_frame.Children.IndexOf(_tour), s.Box);
        // The player of YouTube is a window of Windows itself and keeps its own size, so it lies outside of what is made larger.
        _sized.Child = _frame; Content = _whole = new Grid { Children = { _music, _sized } };
        if (quick > 0) { SaveSoon(); Tell(QuickWords, true); }

        _board.Writing = () => _editing != null || _tabling != null || _popLayer.IsVisible;
        _board.ViewChanged += Sync; _board.ViewChanged += CheckPhoto; _board.PictureRequested += n => { if (!ShowPhoto(n)) { if (n.Kind == ElementKind.File) TellLost(n); else Tell("This picture is no longer on this PC.", true); } };
        _board.EditRequested += StartEdit; _board.Refused += t => Tell(t, true); _board.TagRequested += SearchTag; _board.RuleRequested += a => ShowRule(a, null);
        _board.MenuRequested += ShowMenu; _board.AddRequested += ShowAdd; _board.FindRequested += SearchIn;
        _board.LiveOpened += OpenLive; _board.SongPressed += PressSong; _board.LockedUsed += (_, app) => TellOff(app); _board.OpenRequested += OpenOutside; _board.FolderOpened += n => _ = ReadInto(n, true); _board.FolderRequested += n => { if (Sets.FolderOf(n) is { } f) OpenFolder(f); };
        _board.ArrowMenuRequested += ShowArrowMenu; _board.LinksRequested += (n, p) => ShowLinks(n, p);
        _board.ContentChanged += SaveSoon; _board.ContentChanged += DayChanged; _board.ContentChanged += () => { if (WorkOpen) Dispatcher.UIThread.Post(FillWork); }; _board.CameBack += CameBack; _board.Dropped += InAlbumNow; _board.MovedByMap += MovedNow;
        _hush.Tick += (_, _) => { _hush.Stop(); _notice.IsVisible = false; };
        _save.Tick += (_, _) => { if (!_board.Busy) { _save.Stop(); SaveNow(); } };
        _early.Tick += (_, _) => { if (_board.Busy || _editing != null) return; _early.Stop(); if (Settings.Now.PlayerReady && Settings.Now.PlayInside && _board.Has(Plays)) _music.Warm(); }; Opened += (_, _) => _early.Start();
        _warm.Tick += (_, _) => { if (SongsOpen && Environment.TickCount64 - _songsAt < 900) return; _warm.Stop(); _music.Warm(); };
        // What is being written is saved about every second, without waiting for the end of it.
        _writing.Tick += (_, _) => { _writing.Stop(); if (_editing != null || _marking != null || _tabling != null) SaveSoon(); };
        foreach (var box in new[] { _title, _body, _url, _markBox }) box.TextChanged += (_, _) => { if ((_editing != null || _marking != null) && !_writing.IsEnabled) _writing.Start(); };
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        // The side buttons work wherever the pointer is. A panel that lies over the board closes first.
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            var side = e.GetCurrentPoint(this).Properties.PointerUpdateKind; if (side is not (PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton2Pressed)) return; e.Handled = true; FinishEdit(true);
            if (side == PointerUpdateKind.XButton1Pressed) { if (PutAway()) return; } else if (_photoOf != null) return;
            _board.SideButton(e.GetCurrentPoint(this).Properties);
        }, RoutingStrategies.Tunnel);
        _board.AddHandler(PointerPressedEvent, (_, _) => { _board.PutsAway = _editing != null || _tabling != null; FinishEdit(true); }, RoutingStrategies.Tunnel);
        PrepareDrop(); PrepareFolders(); _look.Tick += (_, _) => LookAgain();
        Closing += (_, e) => { _board.CancelLift(); FinishEdit(true); _save.Stop(); SaveNow(); CloseFloats(); _music.Leave(); if (StepBack(e)) return; if (_tray != null) _tray.IsVisible = false; Toast.Away(); };
        Opened += (_, _) => { if (_opened) return; _opened = true; SeeThrough(); _board.Focus(); PaintFrame(); StartFilms(); StartLive(); if (!_quiet) { StartConnections(); ShowTray(); } StartCare(); if (Store.Fresh) StartTour(); };
        _map.SizeChanged += (_, _) => { PlaceBars(); if (_tools.IsVisible && _toolsMark == null) PlaceTools(); };
        foreach (var p in new Control[] { _dock, _more, _find }) p.SizeChanged += (_, _) => Dispatcher.UIThread.Post(Places, DispatcherPriority.Loaded);
        PropertyChanged += (_, e) =>
        {
            if (e.Property == BoundsProperty) FitSize(); if (e.Property == BoundsProperty && _opened) { ClosePop(); FitBars(); if (_musicOpen) SizeMusic(); Dispatcher.UIThread.Post(Places, DispatcherPriority.Loaded); }
            if (e.Property == WindowStateProperty) { bool big = WindowState == WindowState.Maximized; _maxIcon.Name2 = big ? "unfull" : "full"; ToolTip.SetTip(_maxBtn, big ? "Back to a window" : "Fill the screen"); SeeThrough(); }
            else if (e.Property == ActualTransparencyLevelProperty) SeeThrough();
            else if (e.Property == OffScreenMarginProperty) _whole.Margin = OffScreenMargin;
        };
        if (Application.Current!.PlatformSettings is { } system) system.ColorValuesChanged += (_, _) => { if (Settings.Now.Mode == Mode.System) ApplyTheme(); };
        ApplyTheme();
    }

    bool _opened;

    /// Everything but the board's notes can be made larger or smaller. What is measured here is measured inside of that.
    readonly Grid _frame = new(); readonly LayoutTransformControl _sized = new(); Grid _whole = null!; double _unit = 1;
    new Rect Bounds => new(base.Bounds.Size / _unit);
    /// In a small window it gets no larger than there is room for.
    void FitSize()
    {
        double want = Settings.Now.Size, unit = Math.Min(want, Math.Max(Math.Min(want, 1), Math.Min(base.Bounds.Width / 780, base.Bounds.Height / 480))); Ui.Unit = want; if (base.Bounds.Width < 10 || Math.Abs(unit - _unit) < 0.004) return;
        _unit = unit; _board.SetUnit(unit); _sized.LayoutTransform = unit == 1 ? null : new ScaleTransform(unit, unit); ExtendClientAreaTitleBarHeightHint = BarHeight * unit;
    }
    void Resized_() { ClosePop(); FitSize(); Ui.Apply(); foreach (var f in _floats) { f.Restyle(); f.Scale(Ui.Unit); } FitBars(); if (_musicOpen) SizeMusic(); Dispatcher.UIThread.Post(Places, DispatcherPriority.Loaded); SaveSoon(); }
    static T Docked<T>(T c, Dock d) where T : Control { DockPanel.SetDock(c, d); return c; }

    readonly DispatcherTimer _hush = new() { Interval = TimeSpan.FromSeconds(7) };
    /// passing: good news that goes away by itself.
    void Tell(string text, bool passing = false, (string Name, Action Act)? more = null)
    {
        _noticeRow.Children.Clear(); if (more is { } m) _noticeRow.Children.Add(Soft(Btn(m.Name, m.Name, () => { _notice.IsVisible = false; m.Act(); })));
        _noticeRow.Children.Add(Soft(Btn("Close", "Hide this message", () => _notice.IsVisible = false))); _noticeText.Text = text; _notice.IsVisible = true; _hush.Stop(); if (passing) _hush.Start();
    }
    readonly StackPanel _noticeRow = new() { Orientation = Orientation.Horizontal, Spacing = 4 };

    readonly DispatcherTimer _writing = new() { Interval = TimeSpan.FromMilliseconds(700) };
    void SaveSoon() { _save.Stop(); _save.Start(); }
    bool SaveNow()
    {
        try { _board.RememberView(); _board.File.Dark = Palette.Dark; Drawer.Save(); Action save = () => Store.Save(_board.File); if (_tabling is { } tn) { var (title, table) = TableNow(); save = () => { var was = (tn.Title, tn.Table); (tn.Title, tn.Table) = (title, table); try { Store.Save(_board.File); } finally { (tn.Title, tn.Table) = was; } }; } else if (_editing is { } n) save = () => Typing.With(n, Typing.Of(n, _title.Text, _body.Text, _url.Text), () => Store.Save(_board.File)); else if (_marking is { } m) save = () => Typing.With(m, _markBox.Text, () => Store.Save(_board.File)); save(); Drawer.Saved(); Activity.Save(); Trash.Save(); Films.Save(); Books.Save(); Sets.Save(); Templates.Save(); Settings.Now.Save(); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { Tell("Your last change could not be saved: " + e.Message); return false; }
    }

    static bool WantsDark() => Settings.Now.Mode == Mode.Dark ||
        (Settings.Now.Mode == Mode.System && Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark);

    void ApplyTheme()
    {
        Palette.Apply(WantsDark()); Ui.Apply();
        Application.Current!.RequestedThemeVariant = Palette.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        FontFamily = Look.Buttons; SeeThrough();
        _level.FontFamily = _name.FontFamily = Look.Project; _level.FontSize = Look.ProjectSize(19); _name.FontSize = Look.ProjectSize(20);
        _toolsFor = null; _toolsMark = null; _crumbFor = null; if (Drawing) MarkPens();
        _board.Restyle(); PaintFrame();
        foreach (var i in new Visual[] { _bar, _photo, _dock, _pens, _corner, _overlay, _songs, _handle, _drawer, _drawerPill }.Concat(Sides.Select(s => s.Box)).SelectMany(v => v.GetSelfAndVisualDescendants2())) i.InvalidateVisual();
        foreach (var f in _floats) f.Restyle(); MusicLook(); Sync();
    }

    /// Asks Windows for a window of the chosen kind, and says whether the desktop shows through it now.
    public static bool LetThrough(Window w)
    {
        int kind = Settings.Now.SeeThrough; var level = kind == 1 ? WindowTransparencyLevel.Transparent : WindowTransparencyLevel.AcrylicBlur; var asked = w.TransparencyLevelHint;
        if (kind == 0) { if (asked.Count > 0 && asked[0] != WindowTransparencyLevel.None) w.TransparencyLevelHint = [WindowTransparencyLevel.None]; } else if (asked.Count == 0 || asked[0] != level) w.TransparencyLevelHint = [level, WindowTransparencyLevel.Transparent];
        return kind > 0 && w.WindowState == WindowState.Normal && w.ActualTransparencyLevel != WindowTransparencyLevel.None;
    }
    /// Lets the desktop show through the ground of the board, when that is wanted and the window does not fill the screen.
    void SeeThrough()
    {
        bool on = LetThrough(this);
        Background = on ? Brushes.Transparent : new SolidColorBrush(Palette.Root); BoardView.Solid = on ? BoardView.SolidNow : 1; _board.InvalidateVisual(); foreach (var f in _floats) f.SeeThrough(); foreach (var s in Sides) s.Restyle();
        // Letters with colored edges only work on something solid.
        TextOptions.SetTextRenderingMode(this, on ? TextRenderingMode.Antialias : TextRenderingMode.Unspecified); Sync();
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int what, ref int value, int size);
    /// The thin line Windows draws around the window follows the theme too.
    void PaintFrame()
    {
        if (!OperatingSystem.IsWindows() || TryGetPlatformHandle() is not { } h) return;
        try
        {
            var e = Palette.Edge; int color = e.R | e.G << 8 | e.B << 16, dark = Palette.Dark ? 1 : 0;
            DwmSetWindowAttribute(h.Handle, 34, ref color, 4); DwmSetWindowAttribute(h.Handle, 20, ref dark, 4);
        }
        catch (Exception x) when (x is DllNotFoundException or EntryPointNotFoundException) { }
    }

    // ---------- keeping the panels in step with the board ----------

    /// Gets the player ready once something that plays was chosen, but never while a list of songs is rising.
    readonly DispatcherTimer _early = new() { Interval = TimeSpan.FromSeconds(2.5) };
    readonly DispatcherTimer _warm = new() { Interval = TimeSpan.FromMilliseconds(350) }; Note? _warmFor;
    void Sync()
    {
        if (_board.Selected is { } one && one != _warmFor) { _warmFor = one; if (Settings.Now.PlayInside && one.Kind is ElementKind.Link or ElementKind.File && Plays(one)) { _warm.Stop(); _warm.Start(); } }
        var path = new List<Note>();
        for (Note? n = _board.Current; n != null; n = n.Parent) path.Insert(0, n);
        var inside = _board.Current is { Parent: not null, Album: null, Guest: false } into ? into : null; var steps = inside?.Progress ?? default;
        var text = string.Join("\n", path.Select(n => n.Id + n.Title)) + "\n" + steps + inside?.Body + inside?.Due + inside?.DueAt + inside?.DueDone + (inside?.Tags == null ? "" : string.Join(' ', inside.Tags)) + Dues.Today;
        if (_crumbFor != _board.Current || _crumbText != text)
        {
            _crumbFor = _board.Current; _crumbText = text;
            _crumbs.Children.Clear();
            // Deep paths keep the main board and the last few steps.
            var shown = path.Count <= 5 ? path : path.Take(1).Concat(path.Skip(path.Count - 3)).ToList();
            foreach (var n in shown)
            {
                if (_crumbs.Children.Count > 0) _crumbs.Children.Add(Words(path.Count > 5 && n == shown[1] ? "›  …  ›" : "›", 13, "IbSoft"));
                var name = n.Parent == null ? Boards.Open.Name : n.Title == "" ? "Untitled" : n.Title;
                var b = Btn(new TextBlock { Text = name, MaxWidth = 170, TextTrimming = TextTrimming.CharacterEllipsis }, "Go to " + name, () => { FinishEdit(true); if (n == _board.Current && n is { Parent: not null, Album: null, Guest: false }) StartEdit(n, false); else _board.FlyTo(n); });
                if (n == _board.Current) { b.FontFamily = Look.Project; b.FontSize = Look.ProjectSize(21); b.Padding = new Thickness(10, 3); }
                _crumbs.Children.Add(b); if (n != inside) continue;
                // What is known about the project you are in stands here and not over its notes.
                var facts = new List<string>(); if (!string.IsNullOrWhiteSpace(n.Body)) facts.Add(Rich.Plain(n.Body)); if (n.Tags is { Count: > 0 }) facts.Add(string.Join("  ", n.Tags.Select(t => "#" + t))); facts.Add("Click to change the name or the words"); ToolTip.SetTip(b, string.Join("\n", facts));
                string state = (steps.All > 0 ? $"{steps.Done}/{steps.All}" : "") + (n.Due is { } by ? (steps.All > 0 ? " · " : "") + Dues.Say(by, Dues.IsDone(n), n.DueAt, n.Again) : "");
                if (state != "") { var said = Words(state, 13, "IbSoft"); said.VerticalAlignment = VerticalAlignment.Center; said.Margin = new Thickness(0, 0, 8, 0); _crumbs.Children.Add(said); }
            }
        }
        _hint.Text = Drawing ? "Right-drag to move the board, Esc when you are done" : _board.Linking ? "Click the note it goes to, or an empty spot for a new one" : _board.Current.Parent == null ? "Right-click to add something" : _board.Current.Album != null ? "Scroll to see more, click outside to close" : "Esc or scroll back to go out";
        _map.Refresh(); _roller.Refresh(); PlaceMusic(); PlaceSongs(); PlacePage(); if (WorkOpen && !_board.Busy && WorkAt is { HasSteps: false } worked && worked != _board.Current) CloseWork(); PlaceWork();
        _hint.IsVisible = !_map.IsVisible && Bounds.Width > (Drawing ? 1500 : 1240) && _dock.Bounds.Width < Bounds.Width - 640 && _board.IsFree(_hint.Bounds);

        _level.Text = _board.ZoomPercent; if (_board.Current.Album != null) _hint.IsVisible = false; FitBars();
        // These stand on the board itself, so they hide the dots behind them.
        var on = _board.Current; while (on.Album != null) on = on.Parent!; var ground = new SolidColorBrush(Look.Glass || !Wall.IsPlain(Settings.Now.WallNow) ? Colors.Transparent : on.Parent == null ? Palette.Root : Palette.Board(on));
        if (BoardView.Solid < 1) _hint.IsVisible = false; if (BoardView.Solid < 1) ground = new SolidColorBrush(Palette.Fade(Palette.Panel, 0.6)); if (_hint.Background is not SolidColorBrush { Color: var had } || had != ground.Color) _hint.Background = _brand.Background = ground; _brand[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); _brand.IsVisible = true;
        if (Drawing && !_board.CanDraw) { _board.Tool = Tool.None; _pens.IsVisible = false; _dock.IsVisible = true; }
        var s = _board.Selected; var several = _board.Picked; var drawn = _board.PickedMark;
        bool show = !WorkOpen && s != null && s.Parent == _board.Current && !_board.Busy && _editing == null && !_popLayer.IsVisible && !_board.Linking;
        if (drawn != null && !_board.Busy && _editing == null && _marking == null && _tabling == null && !_popLayer.IsVisible)
        {
            if (_toolsMark != drawn) BuildMarkTools(drawn); _tools.IsVisible = true; _tools.Measure(Size.Infinity); var r = _board.MarkRect(drawn).Inflate(6); var z = _tools.DesiredSize; double y = r.Y - z.Height - 10;
            if (y < BarHeight + 4) y = r.Bottom + 12; Canvas.SetLeft(_tools, Clamp(r.Center.X - z.Width / 2, 10, _board.Free - z.Width - 10)); Canvas.SetTop(_tools, Clamp(y, BarHeight + 4, _board.Bounds.Height - z.Height - 84));
            _tools.IsVisible = new Rect(_board.Bounds.Size).Intersects(r); return;
        }
        if (_marking != null) PlaceMarkBox(); if (_tabling != null) { PlaceTable(); show = false; }
        if (show)
        {
            if (_toolsFor != s || _toolsParent != s!.Parent || _toolsCount != several.Count) BuildTools(several);
            _tools.IsVisible = true; _tools.Measure(Size.Infinity);   // what is hidden has no size
            PlaceTools(); show = _board.InSight(_board.PickedRect());
        }
        _tools.IsVisible = show;
        if (_editing != null) PlaceEditor();
    }

    /// The buttons over what is selected. They stay clear of the map, also while it is large.
    void PlaceTools()
    {
        var r = _board.PickedRect(); var z = _tools.DesiredSize;
        double y = r.Y - z.Height - 12;
        if (y < BarHeight + 4) y = Math.Min(r.Bottom + 14, _board.Bounds.Height - z.Height - 84);
        double x = Clamp(r.Center.X - z.Width / 2, 10, _board.Free - z.Width - 10);
        if (_map.IsVisible && new Rect(x, y, z.Width, z.Height).Intersects(_map.Bounds.Inflate(6))) x = Math.Max(10, _map.Bounds.X - z.Width - 10);
        Canvas.SetLeft(_tools, x);
        Canvas.SetTop(_tools, Clamp(y, BarHeight + 4, _board.Bounds.Height - z.Height - 84));
    }

    static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(v, hi));

    // ---------- text editing ----------

    void StartEdit(Note n, bool isNew)
    {
        if (n.MirrorOf != null) { _board.Reveal(_board.Real(n)); return; } if (!isNew && n.Album == null && _board.Blocks(n)) return; if (n.Live != null) { EditLive(n); return; }
        if (n.Shelf?.Of.StartsWith(BoardView.TodoList, StringComparison.Ordinal) == true) { Tell("These tasks live in Todoist, so change them there. Checking them off works from here.", true, ("Open Todoist", () => Start("https://app.todoist.com"))); return; }
        FinishEdit(true); ClosePop(); if (n.Table != null) { StartTable(n, isNew); return; }
        _editing = n; _editingNew = isNew;
        (_title.PlaceholderText, _body.PlaceholderText) = n.Kind switch
        {
            ElementKind.Checklist => ("Checklist name", "One thing to do per line"),
            ElementKind.Roadmap => ("Roadmap name", "One step per line, first to last"),
            ElementKind.Image => ("Caption (optional)", ""),
            ElementKind.Link => ("Name (found by itself if left empty)", ""),
            ElementKind.File => ("Name", ""),
            _ => ("Title", "Write something (optional)"),
        };
        if (n.Hint != null) _body.PlaceholderText = n.Hint;
        _title.Text = n.Title; _url.Text = n.Url ?? "";
        _body.Text = n.HasSteps ? string.Join("\n", n.Items!.Select(i => i.Text)) : n.Body;
        _url.IsVisible = n.Kind == ElementKind.Link; _body.IsVisible = n.HasSteps || n.Holds && n.Album == null; _dress.IsVisible = n.Holds && n.Album == null;
        _editor.IsVisible = true;
        Sync();
        var first = n.Kind == ElementKind.Link && isNew ? _url : _title;
        Dispatcher.UIThread.Post(() => { first.Focus(); first.SelectAll(); }, DispatcherPriority.Input);
    }

    void PlaceEditor()
    {
        var r = _editing == _board.Current ? _board.TitleOnScreen() : _board.ScreenRect(_editing!);
        _editor.Width = Clamp(r.Width, 320, 440);
        _editor.Measure(new Size(_editor.Width, double.PositiveInfinity));
        Canvas.SetLeft(_editor, Clamp(r.X, 10, _board.Free - _editor.Width - 10));
        Canvas.SetTop(_editor, Clamp(r.Y, BarHeight + 4, _board.Bounds.Height - _editor.DesiredSize.Height - 84));
    }

    void FinishEdit(bool keep)
    {
        FinishMark(); FinishTable(keep); if (_editing is not { } n) return;
        _editing = null; _editor.IsVisible = false;
        var typed = (_url.Text ?? "").Trim(); var (title, body, items, url) = Typing.Of(n, _title.Text, _body.Text, typed);
        if (n.Kind == ElementKind.Link && typed != "" && Web.Address(typed) == null) Tell("“" + typed + "” does not look like a web address.");
        bool empty = title == "" && !n.IsProject && (n.Kind == ElementKind.Link ? url == null : (_body.Text ?? "").Trim() == "");
        if (keep && !(_editingNew && empty))
        {
            bool fetch = n.Kind == ElementKind.Link && url != null && url != n.Url;
            _board.SetText(n, title, body, items, url, _editingNew);
            if (fetch) FetchPreview(n);
        }
        else if (_editingNew) _board.Discard(n);
        SaveSoon(); _board.Focus();
        Sync();
    }

    void OnKey(object? sender, KeyEventArgs e)
    {
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control), shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (_popLayer.IsVisible) { if (e.Key == Key.Escape) { ClosePop(); e.Handled = true; } return; }
        // A panel at the right has its own keys while it is in use. The board beside it stays usable.
        if (InSide(_search)) { SearchKey(e, ctrl); if (e.Handled) return; if (!ctrl) return; }
        if (InSide(_week)) { WeekKey(e, ctrl); if (e.Handled) return; }
        if (ctrl && e.Key == Key.W && _week.Open) { CloseWeek(); e.Handled = true; return; } if (ctrl && e.Key == Key.H && _log.Open) { CloseLog(); e.Handled = true; return; }
        if (SongsOpen && _photoOf == null && _editing == null && !_tour.IsVisible && !(_side != null && _side != _musicSide && (e.Key == Key.Escape || _side.Box.IsKeyboardFocusWithin))) { e.Handled = true; if (SongKey(e, ctrl)) return; e.Handled = false; }
        if (_photoOf != null && !ctrl && !e.KeyModifiers.HasFlag(KeyModifiers.Alt)) { PhotoKey(e); return; } if (_photoOf != null) ClosePhoto();
        if (_tour.IsVisible && _editing == null && e.Key is Key.Escape or Key.Enter) { if (e.Key == Key.Escape) EndTour(); else NextTour(); e.Handled = true; return; }
        if (_marking != null) return; if (_tabling != null) { if (e.Key == Key.Escape || ctrl && e.Key == Key.Enter) { FinishTable(true); e.Handled = true; } return; }
        if (_editing != null)
        {
            if (e.Key == Key.Escape || (ctrl && e.Key == Key.Enter)) { FinishEdit(true); e.Handled = true; }
            else if (e.Key == Key.Enter && _title.IsFocused && _body.IsVisible) { _body.Focus(); _body.CaretIndex = _body.Text?.Length ?? 0; e.Handled = true; }
            else if (e.Key == Key.Enter && !_body.IsFocused) { FinishEdit(true); e.Handled = true; }
            return;
        }
        e.Handled = true;
        if (e.Key == Key.Escape && _side != null && _side != _musicSide) { PutAway(); return; }
        if (WorkOpen && e.Key == Key.Escape) { CloseWork(); return; } if (WorkOpen && !ctrl && e.Key != Key.F1) { e.Handled = false; return; }
        if (_settings.Box.IsKeyboardFocusWithin && ctrl && e.Key == Key.F && !_connections) { Seek(!_seeking); FillSettings(); return; }
        // Inside the settings, plain keys belong to the control in use.
        if (_musicBox.IsKeyboardFocusWithin && !ctrl && e.Key is not (Key.F1 or Key.F2)) { if (e.Key == Key.Escape) { if (_mFind.IsFocused && !string.IsNullOrEmpty(_mFind.Text)) _mFind.Text = ""; else _board.Focus(); return; } if (e.Key == Key.Space && !_mFind.IsFocused) { MusicFlip(); return; } e.Handled = false; return; }
        if (!ctrl && (InSide(_log) || InSide(_week) || InSide(_day)) && e.Key is not (Key.F1 or Key.Home)) { e.Handled = false; return; }
        if (_settings.Box.IsKeyboardFocusWithin && (!ctrl || FocusManager?.GetFocusedElement() is TextBox)) { e.Handled = false; return; }
        switch (e.Key)
        {
            case Key.Escape: if (!_board.CancelArrow() && !_board.CancelLift()) { if (_board.PickedMark != null) _board.PickMark(null); else if (Drawing) StopDrawing(); else if (_board.Selected != null) _board.Select(null); else _board.ZoomOut(); } break;
            case Key.Enter when _board.Selected is { } s: _board.Open(s); break;
            case Key.F2: if ((_board.Selected ?? _board.Current) is { Parent: not null, Guest: false } t) StartEdit(t, false); break;
            case Key.Delete when _board.Selected != null: Delete(_board.Picked); break;
            case Key.Delete: if (!_board.RemoveMark()) _board.RemoveSelectedArrow(); break;
            case Key.Down when !ctrl: if (!_board.Nudge(1)) return; break; case Key.Up when !ctrl: if (!_board.Nudge(-1)) return; break;
            case Key.PageDown: _board.Page(1); break; case Key.PageUp: _board.Page(-1); break;
            case Key.BrowserBack: if (!PutAway()) _board.GoBack(); break; case Key.BrowserForward: _board.GoForward(); break;
            case Key.Left when e.KeyModifiers == KeyModifiers.Alt: _board.GoBack(); break; case Key.Right when e.KeyModifiers == KeyModifiers.Alt: _board.GoForward(); break;
            case Key.Home: _board.FlyTo(_board.Root); break;
            case Key.F when ctrl: ShowSearch(); break;
            case Key.OemComma when ctrl: ToggleSettings(); break;
            case Key.W when ctrl: ShowWeek(); break; case Key.O when ctrl: ToggleDay(); break;
            case Key.M when ctrl && _board.Selected != null: ShowSend(_board.Picked); break;
            case Key.L when ctrl: ShowTidy(_board.Current, _board.Picked is { Count: > 1 } some ? some : null); break;
            case Key.J when ctrl: ToggleMusic(); break; case Key.Q when ctrl: ToggleDrawer(); break; case Key.MediaPlayPause: MusicFlip(); break; case Key.MediaNextTrack: _music.Next(); break; case Key.MediaPreviousTrack: _music.Back(); break;
            case Key.E when ctrl: ShowExport(_board.Selected is { IsProject: true } sel ? sel : Here_); break;
            case Key.T when ctrl && shift: ToggleWork(); break;
            case Key.T when ctrl: ShowTemplates(null); break;
            case Key.H when ctrl: ShowLog(); break;
            case Key.N when ctrl: _board.Begin(ElementKind.Text); break;
            case Key.D when ctrl && _board.PickedMark is { } mark: _board.CopyMark(mark); break;
            case Key.D when ctrl && _board.Selected != null: _board.Duplicate(_board.Picked); break;
            case Key.A when ctrl: _board.SelectEverything(); break;
            case Key.G when ctrl && _board.Selected != null: _board.PutTogether(_board.Picked); break;
            case Key.K when ctrl: ShowCommands(); break;
            case Key.F1: ShowShortcuts(); break;
            case Key.C when ctrl && _board.Selected != null: CopyNotes(_board.Picked); break;
            case Key.X when ctrl && _board.Selected != null: CopyNotes(_board.Picked); _board.Delete(_board.Picked.Where(n => !BoardView.IsReal(n)).ToList()); break;
            case Key.V when ctrl: PasteAny(); break;
            case Key.Z when ctrl && shift: case Key.Y when ctrl: _board.Redo(); break;
            case Key.Z when ctrl: _board.Undo(); break;
            case Key.OemPlus when ctrl: case Key.Add when ctrl: _board.ZoomStep(0.5); break;
            case Key.OemMinus when ctrl: case Key.Subtract when ctrl: _board.ZoomStep(-0.5); break;
            default: e.Handled = false; break;
        }
    }
}
