using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Media.Transformation;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The drawer at the left edge: a place for things that get their real place later. All boards share it.
public sealed partial class MainWindow
{
    const double DrawerWide = 264, DrawerEdge = 64; const string QuickWords = "Your quick notes are in the drawer now, at the left edge of the board.";
    Pane _drawer = null!, _drawerPill = null!; Border _drawerVeil = null!, _drawerRing = null!; TextBlock _drawerName = null!; readonly TextBlock _drawerCount = Words("", 13, "IbSoft"), _pillCount = Words("", 12, "IbSoft", Look.Title), _drawerEmpty = Words("Drag things here to leave them for later. They wait here on every board.", 13, "IbSoft");
    readonly StackPanel _drawerRows = new(); readonly ContentControl _drawerBy = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch }; Control _slot = null!; ScrollViewer _drawerScroll = null!;
    /// What is dragged from the drawer or over it, above everything else.
    readonly Canvas _ghosts = new() { IsHitTestVisible = false }; Pane? _ghost; object? _ghostOf;
    bool _drawerOpen, _drawerPassing, _drawerHot; int _drawerTurn; long _drawerTill; (DrawerItem Item, Control From, Point At, bool Moves)? _pulled;
    readonly DispatcherTimer _drawerRest = new() { Interval = TimeSpan.FromMilliseconds(150) };

    void BuildDrawer()
    {
        _pillCount.HorizontalAlignment = HorizontalAlignment.Center;
        var pill = Btn(new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Center, Children = { new Icon("drawer", 17, true), _pillCount } }, "Drawer: things you leave here for later (Ctrl+Q)", ToggleDrawer); pill.Padding = new Thickness(0); pill.Width = 36; pill.MinHeight = 62; pill.HorizontalContentAlignment = HorizontalAlignment.Center; pill.VerticalContentAlignment = VerticalAlignment.Center;
        _drawerPill = Panel(pill); _drawerPill.HorizontalAlignment = HorizontalAlignment.Left; _drawerPill.VerticalAlignment = VerticalAlignment.Center;

        _drawerName = Words("Drawer", 17, "IbInk", Look.Project); _drawerCount.Margin = new Thickness(9, 2, 0, 0); var close = IconBtn("left", "Close the drawer (Ctrl+Q)", () => OpenDrawer(false)); close.Margin = new Thickness(0, 0, -8, 0); DockPanel.SetDock(close, Dock.Right); DockPanel.SetDock(_drawerName, Dock.Left); _drawerName.VerticalAlignment = _drawerCount.VerticalAlignment = VerticalAlignment.Center;
        var head = new DockPanel { Height = 40, Children = { close, _drawerName, _drawerCount } }; DockPanel.SetDock(head, Dock.Top); _drawerBy.Margin = new Thickness(0, 4, 0, 4); DockPanel.SetDock(_drawerBy, Dock.Top);
        _drawerEmpty.TextWrapping = TextWrapping.Wrap; _drawerEmpty.Margin = new Thickness(0, 2, 0, 8); DockPanel.SetDock(_drawerEmpty, Dock.Top);
        var dashes = new Avalonia.Controls.Shapes.Rectangle { StrokeThickness = 1.5, StrokeDashArray = new AvaloniaList<double> { 4, 3 }, RadiusX = 11, RadiusY = 11 }.Use(Avalonia.Controls.Shapes.Shape.StrokeProperty, "IbSoft");
        _slot = new StackPanel { Width = DrawerTile.Wide, Margin = DrawerTile.Gap, Children = { new Panel { Height = DrawerTile.High, Children = { dashes } }, DrawerTile.Line("Drop it here", 13, "IbSoft", 7) } };
        _drawerScroll = new ScrollViewer { Content = _drawerRows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 0, -14, 0) };
        _drawerVeil = new Border { IsHitTestVisible = false }.Use(Border.BackgroundProperty, "IbSolid");
        _drawerRing = new Border { IsHitTestVisible = false, IsVisible = false, BorderThickness = new Thickness(1.5), [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel) }.Use(Border.BorderBrushProperty, "IbAccent");
        _drawer = Panel(new Border { ClipToBounds = true, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel), Child = new Panel { Children = { _drawerVeil, new DockPanel { Margin = new Thickness(16, 8, 16, 2), Children = { head, _drawerBy, _drawerEmpty, _drawerScroll } }, _drawerRing } } });
        _drawer.Padding = default; _drawer.Width = DrawerWide; _drawer.HorizontalAlignment = HorizontalAlignment.Left; _drawer.VerticalAlignment = VerticalAlignment.Center; _drawer.IsVisible = false; _drawer.BoxShadow = BoxShadows.Parse("0 14 34 -14 #40000000");

        Drawer.Changed += FillDrawer; Drawer.Changed += SaveSoon; _board.OverLeft = HeldNear; _drawerRest.Tick += (_, _) => RestDrawer();
        foreach (var place in new Control[] { _drawer, _drawerPill })
        {
            DragDrop.SetAllowDrop(place, true); DragDrop.AddDragLeaveHandler(place, (_, _) => HeatDrawer(false));
            DragDrop.AddDragOverHandler(place, (_, e) => { e.DragEffects = e.DataTransfer.Contains(DataFormat.File) || e.DataTransfer.Contains(DataFormat.Text) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; if (e.DragEffects != DragDropEffects.None) NearDrawer(e.GetPosition(_board), true); });
            DragDrop.AddDropHandler(place, async (_, e) =>
            {
                e.Handled = true; var files = e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).Where(f => f != null).ToList(); var text = e.DataTransfer.TryGetText(); HeatDrawer(false); _drawerTill = Environment.TickCount64 + 2000; Activate();
                if (files is { Count: > 0 }) await KeepFiles(files); else if (text != null && FromText(text) is { } n) Keep([n]);
            });
        }
        DrawerLook(); FillDrawer();
    }

    async Task KeepFiles(IEnumerable<string?> paths)
    {
        var list = await FromFiles(paths); Keep(list);
        foreach (var n in list.Where(n => n.Kind == ElementKind.File && System.IO.File.Exists(n.FilePath))) if (await Thumbnails.Of(n.FilePath!) is { } preview) _board.SetPreview(n.Id, preview);
    }
    /// New things go straight into the drawer.
    void Keep(IReadOnlyList<Note> list)
    {
        foreach (var n in list) { n.FitPicture(); Drawer.Put(n); if (n.Kind == ElementKind.Link) FetchPreview(n); }
    }
    void PutAside(IReadOnlyList<Note> list) { int n = list.Count; var first = Search.TitleOf(list[0]); _board.PutInDrawer(list.ToList()); if (!_drawerOpen) Tell((n == 1 ? "“" + Short(first) + "” is" : n + " things are") + " in the drawer now.", true, ("Undo", _board.Undo)); }

    // ---------- opening and closing ----------

    void ToggleDrawer() => OpenDrawer(!_drawerOpen || _drawerPassing);
    /// passing: only for what is being dragged. It closes by itself, and the board stays where it is.
    void OpenDrawer(bool open, bool passing = false)
    {
        bool was = _drawerPassing; _drawerPassing = open && passing; if (_drawerPassing) _drawerRest.Start(); else if (!_board.Carrying) _drawerRest.Stop();
        if (open == _drawerOpen) { if (was != _drawerPassing) Places(); return; } _drawerOpen = open; int turn = ++_drawerTurn;
        static TransformOperations At(double x) => TransformOperations.Parse("translateX(" + (int)x + "px)"); Transitions Slides() => [new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(220), Easing = new CubicEaseOut() }];
        if (open) { FillDrawer(); if (!_drawer.IsVisible) { _drawer.Transitions = null; _drawer.RenderTransform = At(-DrawerWide - 24); _drawer.IsVisible = true; } Dispatcher.UIThread.Post(() => { if (turn == _drawerTurn) { _drawer.Transitions = Slides(); _drawer.RenderTransform = At(0); } }, DispatcherPriority.Background); }
        else { HeatDrawer(false); _drawer.Transitions = Slides(); _drawer.RenderTransform = At(-DrawerWide - 24); DispatcherTimer.RunOnce(() => { if (turn == _drawerTurn) _drawer.IsVisible = false; }, TimeSpan.FromMilliseconds(230)); }
        Places();
    }
    /// Its place and size in the window, between the bars, and the room the board leaves for it.
    void PlaceDrawer()
    {
        double high = Bounds.Height, foot = DrawerFoot; var m = new Thickness(12, BarHeight, 0, foot); if (_drawer.Margin != m) _drawer.Margin = _drawerPill.Margin = m;
        _drawerPill.IsVisible = !_drawerOpen && !Drawing && high > 300 && _board.PageAt >= 62 && !(SongsOpen && Bounds.Width - MusicRoom < 1040 + 124); _board.Left = _drawerOpen && !_drawerPassing ? DrawerWide + 12 : 0;
    }
    /// What the open drawer takes from the left side, where a page beside it still has room.
    double DrawerRoom => _drawerOpen && !_drawerPassing && Bounds.Width - MusicRoom - DrawerWide - 12 > 420 ? DrawerWide + 12 : 0;
    /// Also in a low window it stays above the bar, and above the corner with undo and zoom where that is over the bar.
    double DrawerFoot => Math.Max(30 + Math.Max(44, (Drawing ? _pens : _dock).Bounds.Height), _corner.Margin.Bottom > 20 ? _corner.Margin.Bottom + _corner.Bounds.Height + 12 : 0);
    void DrawerLook() { _drawerName.FontFamily = Look.Project; _drawerName.FontSize = Look.ProjectSize(18); _drawerVeil.Opacity = Glass.Veil; if (_drawerOpen) FillDrawer(); }

    /// Something is dragged near the left edge, from the board or from another app. True when it is over the drawer.
    bool NearDrawer(Point p, bool foreign)
    {
        double y = p.Y; if (!_drawerOpen && p.X < DrawerEdge && y > BarHeight && y < _board.Bounds.Height - DrawerFoot) OpenDrawer(true, true);
        bool over = _drawerOpen && (p.X < DrawerEdge || OverBox(p)) && y > BarHeight && y < _board.Bounds.Height - DrawerFoot; if (over) _drawerTill = Environment.TickCount64 + 450; HeatDrawer(over); if (foreign && over) _drawerRest.Start(); return over;
    }
    bool OverBox(Point p) { var at = new Rect(_drawer.Bounds.Position, _drawer.Bounds.Size); return at.Contains(p); }
    /// What is lifted on the board, at every step of the way.
    bool HeldNear(Point? p)
    {
        if (p is not { } at) { HeatDrawer(false); if (_pulled == null) ShowGhost(null, default, null); if (_drawerPassing) _drawerTill = Environment.TickCount64 + 1600; return false; }
        bool over = NearDrawer(at, false); if (over) { var held = _board.Carried; ShowGhost(held[0], at, held.Count > 1 ? held.Count + " things" : null); } else ShowGhost(null, default, null); return over;
    }
    void RestDrawer()
    {
        long now = Environment.TickCount64; if (_pulled is { Moves: true }) return; if (now > _drawerTill) HeatDrawer(false); if (!_drawerPassing) { _drawerRest.Stop(); return; }
        if (_drawer.IsPointerOver && !_board.Carrying) { _drawerTill = Math.Max(_drawerTill, now + 700); return; } if (now > _drawerTill) OpenDrawer(false);
    }
    /// Lights up while something can be let go here.
    void HeatDrawer(bool on)
    {
        if (_drawerHot == on) return; _drawerHot = on; _slot.IsVisible = on; _drawerRing.IsVisible = on; if (on) _drawerScroll.Offset = default;
        _drawerEmpty.IsVisible = !on && Drawer.All.Count == 0;
    }

    // ---------- what is in it ----------

    void FillDrawer()
    {
        int n = Drawer.All.Count; _pillCount.Text = n > 999 ? "999+" : n.ToString(); _pillCount.IsVisible = n > 0; _drawerCount.Text = n > 0 ? n.ToString() : ""; if (!_drawerOpen || _pulled != null) return;
        _drawerEmpty.IsVisible = n == 0 && !_drawerHot; _drawerBy.IsVisible = n > 1; int by = Settings.Now.DrawerBy; _drawerBy.Content = n > 1 ? Order([("Date", 0), ("Type", 1), ("Name", 2)], by, i => { Settings.Now.DrawerBy = i; SaveSoon(); FillDrawer(); }) : null;
        (_slot.Parent as Panel)?.Children.Remove(_slot); _slot.IsVisible = _drawerHot; _drawerRows.Children.Clear(); WrapPanel? first = null;
        foreach (var (name, items) in Drawer.Sorted(Drawer.All, by, DateTime.Now))
        {
            if (name != null) { var t = Side.Heading(name); t.Margin = new Thickness(0, 8, 0, 6); _drawerRows.Children.Add(t); } else _drawerRows.Children.Add(new Border { Height = 6 });
            var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left, Width = 2 * (DrawerTile.Wide + 12) }; if (first == null) { first = row; row.Children.Add(_slot); } _drawerRows.Children.Add(row);
            foreach (var i in items) row.Children.Add(TileFor(i));
        }
        if (first == null) _drawerRows.Children.Add(new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left, Width = 2 * (DrawerTile.Wide + 12), Children = { _slot } });
    }

    Control TileFor(DrawerItem i)
    {
        var tile = new DrawerTile(i); ToolTip.SetTip(tile, Search.TitleOf(i.Note) + "\nDrag it onto the board, or double-click");
        tile.PointerPressed += (_, e) =>
        {
            var k = e.GetCurrentPoint(tile).Properties; e.Handled = true; FinishEdit(true); if (k.IsRightButtonPressed) { ShowDrawerMenu(i, e.GetPosition(this)); return; } if (!k.IsLeftButtonPressed) return;
            if (e.ClickCount == 2) { PutOut(i, _board.FreeSpot()); return; } _pulled = (i, tile, e.GetPosition(this), false); e.Pointer.Capture(tile);
        };
        tile.PointerMoved += (_, e) =>
        {
            if (_pulled is not { } d || d.From != tile) return; var p = e.GetPosition(this);
            if (!d.Moves) { if (Math.Abs(p.X - d.At.X) + Math.Abs(p.Y - d.At.Y) < 6) return; _pulled = d with { Moves = true }; ToolTip.SetIsOpen(tile, false); tile.Opacity = 0.35; Cursor = new Cursor(StandardCursorType.SizeAll); }
            ShowGhost(i.Note, e.GetPosition(_board), null); _board.Aim(Lands(p) ? _board.HolderAt(e.GetPosition(_board), [i.Note]) : null);
        };
        tile.PointerReleased += (_, e) => { if (_pulled is not { } d || d.From != tile) return; var p = e.GetPosition(this); var at = e.GetPosition(_board); bool lands = d.Moves && Lands(p); LetGo(); e.Pointer.Capture(null); if (lands) PutOut(i, at); };
        tile.PointerCaptureLost += (_, _) => { if (_pulled?.From == tile) LetGo(); };
        return tile;
        void LetGo() { _pulled = null; tile.Opacity = 1; Cursor = null; ShowGhost(null, default, null); _board.Aim(null); }
    }
    /// Only the board itself takes things, not the bars and panels over it.
    bool Lands(Point p) => this.InputHitTest(p) == _board;
    void PutOut(DrawerItem i, Point at)
    {
        if (!_board.TakeOut([i], at)) return; if (i.Note.Kind == ElementKind.Link && i.Note.Media == null) FetchPreview(i.Note); _board.Focus();
    }
    void ShowDrawerMenu(DrawerItem i, Point p)
    {
        var n = i.Note; var menu = new StackPanel { MinWidth = 200 }; void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); }));
        Add("Put on this board", null, () => PutOut(i, _board.FreeSpot())); if (n.Kind == ElementKind.Link && n.Url != null && Web.Address(n.Url) != null || n.Kind == ElementKind.File && Path.Exists(n.FilePath)) Add("Open", null, () => OpenElsewhere(n));
        menu.Children.Add(Gap()); Add("Delete", null, () => { Drawer.Remove([n.Id]); Trash.Add(n, "Drawer"); Tell("“" + Short(Search.TitleOf(n)) + "” is in the trash.", true, ("Undo", () => { Trash.Forget(n.Id); Drawer.Put(n, i.At); })); });
        Pop(menu, p + new Vector(4, 4));
    }

    /// What is held, beside the pointer, where the board cannot show it.
    void ShowGhost(Note? n, Point at, string? words)
    {
        if (n == null) { if (_ghost != null) { _ghosts.Children.Clear(); _ghost = null; _ghostOf = null; } return; }
        if (_ghostOf != n || _ghost == null)
        {
            _ghosts.Children.Clear(); _ghostOf = n; var name = DrawerTile.Line(words ?? Search.TitleOf(n), 13, "IbInk", 0); name.VerticalAlignment = VerticalAlignment.Center; name.MaxWidth = 130; name.Margin = new Thickness(0, 0, 8, 0);
            _ghost = Panel(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { new DrawerFace(n) { Width = 54, Height = 42 }, name } }); _ghost.Padding = new Thickness(6); _ghost.RenderTransform = new RotateTransform(-3); _ghosts.Children.Add(_ghost);
        }
        Canvas.SetLeft(_ghost, at.X - 30); Canvas.SetTop(_ghost, at.Y - 26);
    }
}

/// A thing in the drawer: what it looks like, its name and what it is.
sealed class DrawerTile : StackPanel
{
    public const double Wide = 110, High = 80; public static readonly Thickness Gap = new(0, 0, 12, 14);
    public DrawerTile(DrawerItem i)
    {
        Width = Wide; Margin = Gap; Background = Brushes.Transparent; Cursor = new Cursor(StandardCursorType.Hand); var n = i.Note; var kind = Drawer.KindOf(n); if (n.IsProject && n.Children.Count > 0) kind += ", " + n.Children.Count + (n.Children.Count == 1 ? " item" : " items");
        Children.Add(new DrawerFace(n) { Height = High }); Children.Add(Line(Search.TitleOf(n), 13, "IbInk", 7)); Children.Add(Line(kind, 12, "IbSoft", 1));
    }
    public static TextBlock Line(string text, double size, string ink, double above)
    {
        var t = Words(text.Split('\n')[0], size, ink, size > 12.5 ? Look.Title : null); t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; t.Margin = new Thickness(0, above, 0, 0); return t;
    }
}

/// The picture of a thing, the first words of a note, or else its icon.
sealed class DrawerFace(Note n) : Control
{
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Pictures.Loaded += InvalidateVisual; }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Pictures.Loaded -= InvalidateVisual; }
    public override void Render(DrawingContext g)
    {
        var box = new Rect(Bounds.Size); double corner = Math.Min(Rounds.Value(Rounds.Item), 12), scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1; bool small = box.Height < 60; if (small) corner = Math.Min(corner, 9);
        var image = n.Media == null || BoardView.IsIcon(n) ? null : Pictures.Get(n.Media, Math.Max(box.Width, box.Height) * 1.4 * scale, out _); if (image != null) { g.Custom(new PictureOperation(image, BoardView.FullPicture(n, box), box, corner, 1, 1)); return; }
        bool plain = n.Color == 0 && n.CustomHue == null; var ground = plain ? Palette.Fade(Palette.Ink, Palette.Dark ? 0.08 : 0.06) : Palette.Mix(Palette.Panel, Palette.Card(n), Palette.Dark ? 0.6 : 0.75);
        g.DrawRectangle(new SolidColorBrush(ground), null, new RoundedRect(box, corner)); var ink = plain ? Palette.Ink : Palette.Ink;
        string words = n.IsProject || n.Kind is ElementKind.Image or ElementKind.Link or ElementKind.File ? "" : n.Items is { Count: > 0 } steps ? string.Join("\n", steps.Take(4).Select(s => (s.Done ? "● " : "○ ") + s.Text)) : n.Body != "" ? Rich.Plain(n.Body) : n.Title;
        if (words == "" || small) { double z = small ? 17 : 22; DotIcon.Draw(g, n.Album != null ? "album" : n.IsProject ? "board" : n.Kind switch { ElementKind.Image => "image", ElementKind.Link => n.Film != null ? "film" : "link", ElementKind.File => "file", ElementKind.Checklist => "check", ElementKind.Roadmap => "road", _ => "text" }, new Rect(box.Center.X - z / 2, box.Center.Y - z / 2, z, z), Palette.Fade(ink, 0.8), Palette.Accent); return; }
        using var t = new TextLayout(words, new Typeface(Look.Text), 11.5, new SolidColorBrush(Palette.Fade(ink, 0.9)), TextAlignment.Left, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: box.Width - 20, maxHeight: box.Height - 18, lineHeight: 15); t.Draw(g, new Point(10, 9));
    }
}
