using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The buttons that always stand on the board. Everything that has a key has a button here or in a menu.
public sealed partial class MainWindow
{
    // At the top: what works from anywhere. In the dock: what you do with the board you are in. At the bottom left: steps back and zoom.
    readonly Button _undoBtn = null!, _redoBtn = null!, _levelBtn = null!;
    readonly StackPanel _zoomRow = new() { Orientation = Orientation.Horizontal, Children = { } };
    readonly Pane _corner = Panel(new StackPanel { Orientation = Orientation.Horizontal });
    readonly StackPanel _hereRow = new() { Orientation = Orientation.Horizontal, Spacing = 2 };
    Button _drawBtn = null!, _out = null!, _tidyBtn = null!, _exportBtn = null!, _hereBtn = null!, _menuBtn = null!, _musicBtn = null!, _weekBtn = null!, _logBtn = null!;
    readonly List<(Control Icon, Control Text)> _named = new(), _hereNamed = new(); int _roomy = -1, _hereRoomy = -1;

    static Button Named(string icon, string text, string tip, Action act, List<(Control, Control)> into)
    {
        var i = new Icon(icon, 15, true); var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        var b = Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { i, t } }, tip, act); b.Height = 32; b.Padding = new Thickness(11, 0); b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); b.VerticalContentAlignment = VerticalAlignment.Center;
        into.Add((i, t)); return b;
    }

    StackPanel TopButtons() => new()
    {
        Orientation = Orientation.Horizontal, Children =
        {
            (_dayBtn = Named("today", "Today", "What is due today, and what you worked on last (Ctrl+O)", ToggleDay, _named)),
            (_weekBtn = Named("week", "Calendar", "Due dates and your calendars, by day, week, month or year (Ctrl+W)", ToggleWeek, _named)),
            (_logBtn = Named("days", "Activity", "What you did, day by day (Ctrl+H)", ToggleLog, _named)),
            (_musicBtn = Named("music", "Music", "What plays and what comes next, at the right of the board (Ctrl+J)", ToggleMusic, _named)),
            (_menuBtn = Named("menu", "Menu", "Connections, templates, trash, settings and more", ShowAppMenu, _named)),
        }
    };

    void BuildCorner(out Button undo, out Button redo, out Button level)
    {
        undo = IconBtn("undo", "Undo (Ctrl+Z)", _board.Undo); redo = IconBtn("redo", "Redo (Ctrl+Y)", _board.Redo);
        level = Btn(_level, "Show everything here", () => { FinishEdit(true); _board.FlyTo(_board.Current); }); level.Padding = new Thickness(6, 0); level.Height = 32; level.MinWidth = 62; level.HorizontalContentAlignment = HorizontalAlignment.Center; level.VerticalContentAlignment = VerticalAlignment.Center; level[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item);
        _zoomRow.Children.Add(new Border { Width = 1, Height = 18, Margin = new Thickness(5, 0) }.Use(Border.BackgroundProperty, "IbEdge"));
        _zoomRow.Children.Add(IconBtn("minus", "Zoom out (Ctrl+−)", () => _board.ZoomStep(-0.5))); _zoomRow.Children.Add(level); _zoomRow.Children.Add(IconBtn("plus", "Zoom in (Ctrl++)", () => _board.ZoomStep(0.5)));
        ((StackPanel)_corner.Child!).Children.AddRange([undo, redo, _zoomRow]);
        _corner.HorizontalAlignment = HorizontalAlignment.Left; _corner.VerticalAlignment = VerticalAlignment.Bottom; _corner.Margin = new Thickness(14, 0, 0, 18); _corner.SizeChanged += (_, _) => PlaceCorner();
    }

    void BuildHere()
    {
        _out = IconBtn("back", "Go out one level (Esc)", () => { FinishEdit(true); _board.ZoomOut(); });
        _hereRow.Children.Add(new Border { Width = 1, Height = 18, Margin = new Thickness(5, 0) }.Use(Border.BackgroundProperty, "IbEdge"));
        _hereRow.Children.Add(_tidyBtn = Named("tidy", "Tidy up", "Put what is here in order (Ctrl+L)", () => From(_tidyBtn, () => { if (SongsOpen) ShowSongOrders(); else ShowTidy(_board.Current, null); }), _hereNamed));
        _hereRow.Children.Add(_workBtn = Named("columns", "Tasks", "The checklists in here as a task board: To do, Doing and Done (Ctrl+Shift+T)", ToggleWork, _hereNamed));
        _hereRow.Children.Add(_drawBtn = Named("draw", "Draw", "Arrows, shapes, sticky notes and a pen", () => StartDrawing(Tool.Sticky), _hereNamed));
        _hereRow.Children.Add(_exportBtn = Named("export", "Export", "Save what is here as a picture or PDF (Ctrl+E)", () => From(_exportBtn, () => ShowExport(Here_)), _hereNamed));
        _hereRow.Children.Add(_hereBtn = IconBtn("more", "More for what is here", () => From(_hereBtn, ShowHere)));
    }

    /// Words where there is room for them, icons where there is not.
    void FitBars()
    {
        double w = Bounds.Width; int room = w >= 1450 ? 2 : w >= 1270 ? 1 : 0;
        if (room != _roomy) { _roomy = room; foreach (var (i, t) in _named) { i.IsVisible = room != 1; t.IsVisible = room > 0; } }
        var here = _board.Current; int deep = 0; for (var n = here; n.Parent != null; n = n.Parent) deep++;
        int more = w >= 1190 + deep * 80 ? 1 : 0;
        if (more != _hereRoomy) { _hereRoomy = more; foreach (var (_, t) in _hereNamed) t.IsVisible = more > 0; }
        _out.IsVisible = here.Parent != null; _hereRow.IsVisible = here.Children.Count > 0 || here.Album == null; _tidyBtn.IsVisible = here.Children.Count > 1; _drawBtn.IsVisible = here.Album == null; _workBtn.IsVisible = here.Album == null && HasLists(here); if (WorkOpen) _workBtn.Use(Button.BackgroundProperty, "IbChosen"); else _workBtn.Background = Brushes.Transparent; _exportBtn.IsVisible = here.Children.Count > 0;
        ((TextBlock)_hereNamed[0].Text).Text = here.Album != null ? "Rows" : "Tidy up"; ToolTip.SetTip(_tidyBtn, here.Album != null ? "Choose what the rows are made of (Ctrl+L)" : "Put what is here in order (Ctrl+L)");
        (_undoBtn.IsHitTestVisible, _redoBtn.IsHitTestVisible) = (_board.CanUndo, _board.CanRedo); _undoBtn.Opacity = _board.CanUndo ? 1 : 0.35; _redoBtn.Opacity = _board.CanRedo ? 1 : 0.35;
        _zoomRow.IsVisible = here.Album == null;
        PlaceCorner(); PlaceFind();
    }
    /// In a narrow window the search makes way for the buttons beside it.
    void PlaceFind()
    {
        if (_more.TranslatePoint(default, _bar) is not { X: > 0 } at || _find.Bounds.Width < 10) return;
        double over = Math.Max(0, Bounds.Width / 2 + _find.Bounds.Width / 2 + 8 - at.X); var m = new Thickness(0, 0, 2 * over, 0); if (_find.Margin != m) _find.Margin = m;
    }
    /// What lies beside something else, once that has its size.
    void Places() { _map.Refresh(); PlaceMusic(); PlacePage(); PlaceCorner(); PlaceFind(); }
    /// In a deep project the path needs the whole width, so the corner moves up a line.
    void PlaceCorner()
    {
        var bar = Drawing ? _pens : _dock; var m = new Thickness(14, 0, 0, bar.Bounds.Width / 2 + (bar.Margin.Right - 14) / 2 + _corner.Bounds.Width + 22 > Bounds.Width / 2 ? 78 : 18); if (_corner.Margin != m) _corner.Margin = m;
    }

    Control? _anchor;
    /// Whatever opens now opens next to this button.
    void From(Control button, Action show) { _anchor = button; try { show(); } finally { _anchor = null; } }

    static Border Gap() => new Border { Height = 1, Margin = new Thickness(13, 5) }.Use(Border.BackgroundProperty, "IbEdge");
    /// A line between two groups, never at the start or twice.
    static void Part(StackPanel menu) { if (menu.Children.Count > 0 && menu.Children[^1] is Button) menu.Children.Add(Gap()); }

    void ShowAppMenu()
    {
        FinishEdit(true); var menu = new StackPanel { MinWidth = 250 };
        void Add(string icon, string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); }, icon));
        Add("link", "Connections", null, ShowConnections); Add("tag", "Tags", null, ShowAllTags); Add("kit", "Templates", "Ctrl+T", () => ShowTemplates(null)); Add("trash", "Trash", null, ShowTrash);
        Part(menu); if (_board.CanGoBack) Add("back", "Back", "Alt+Left", _board.GoBack); if (_board.CanGoForward) Add("redo", "Forward", "Alt+Right", _board.GoForward); Add("fit", "Whole main board", "Home", () => _board.FlyTo(_board.Root)); Add("board", "Your boards", null, ShowBoards);
        Part(menu); Add("smart", Palette.Dark ? "Switch to light" : "Switch to dark", null, () => { Settings.Now.Mode = Palette.Dark ? Mode.Light : Mode.Dark; Changed(); FillSettings(); }); Add("list", "All keys", "F1", ShowShortcuts); Add("settings", "Settings", "Ctrl+,", () => ShowSettings(_page));
        From(_menuBtn, () => Pop(menu, default));
    }

    /// The board or album that is open. A page of songs that is not on a board counts as what is around it.
    Note Here_ { get { var n = _board.Current; while (n.Guest) n = n.Parent!; return n; } }
    /// What can be done with the board you are in, besides the two buttons next to it.
    void ShowHere()
    {
        FinishEdit(true); if (SongsOpen && _board.Current.Guest) { ShowListMenu(new Point()); return; } var here = _board.Current; var menu = new StackPanel { MinWidth = 240 }; var button = _hereBtn;
        void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); }));
        Add("Select all", "Ctrl+A", _board.SelectEverything); Add("Search in here", "Ctrl+F", ShowSearch); if (here.Album == null) Add("Task board", "Ctrl+Shift+T", () => ShowWork(here));
        if (here.Parent != null)
        {
            Part(menu); Add("Rename", "F2", () => StartEdit(here, false)); if (here.Album == null && here.IsProject) Add("Shape…", null, () => From(button, () => ShowShapes([here])));
            if (here is { Shelf: null, Album: null }) Add("Save as template", null, () => KeepTemplate(here));
        }
        if (here.Album == null && here.Children.Count > 1) { Part(menu); Add(here.Tidy ? "Stop keeping it tidy" : "Keep it tidy by itself", null, () => _board.KeepTidy(here, !here.Tidy)); }
        Pop(menu, default);
    }
}
