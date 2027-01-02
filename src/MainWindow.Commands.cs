using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// What the app can do, for the search; the trash, the list of keys, and the first tour. The trash uses the panel of the search.
public sealed partial class MainWindow
{
    Action<string>? _list;      // fills the panel when it is not searching
    readonly DockPanel _foot = new() { Margin = new Thickness(0, 6, 0, 2) }; List<(string Icon, string Name, string Keys, Action Act)> _commands = []; bool _actionsFirst;

    void Ask(string title, string ask, Action<string>? list)
    {
        _search.Title.Text = title; _whenBtn.IsVisible = list == null; _query.PlaceholderText = ask; _list = list; _foot.Children.Clear(); _where.IsVisible = false; _reach.IsVisible = false;
        if (list != null) _chips.IsVisible = false; if (list != null) _tagRow.IsVisible = false; if (list != null) _calendar.IsVisible = false;
    }

    void ShowList(string title, string ask, Action<string> list)
    {
        OpenSide(_search, false); Ask(title, ask, list); _query.Text = ""; Refresh(); _search.Tint(WallTint);
        Dispatcher.UIThread.Post(() => _query.Focus(), DispatcherPriority.Input);
    }

    // ---------- what it can do ----------

    /// The same box as the search, with what the app can do on top.
    void ShowCommands() => SearchIn(null, true);
    List<(string Icon, string Name, string Keys, Action Act)> Commands()
    {
        var picked = _board.Picked; var here = _board.Current; var s = Settings.Now;
        var all = new List<(string Icon, string Name, string Keys, Action Act)>();
        void Add(string icon, string name, string keys, Action act) => all.Add((icon, name, keys, act));
        if (picked.Count > 0)
        {
            string what = picked.Count == 1 ? "“" + Search.TitleOf(picked[0]) + "”" : picked.Count + " notes";
            if (picked.Count == 1) { Add("run", "Open " + what, "Enter", () => _board.Open(picked[0])); Add("text", "Edit " + what, "F2", () => StartEdit(picked[0], false)); Add("link", "Link " + what + " to something", "", () => ShowLinks(picked[0])); }
            Add("tag", "Tag " + what, "", () => ShowTags(picked)); if (_board.Sizable(picked)) Add("box", "Change the size of " + what, "", () => ShowSizes(picked)); Add("week", "Set a due date for " + what, "", () => AskDate(picked, null, _board.PickedRect().TopRight + new Vector(18, 0))); if (picked.Count == 1) Add("run", "Draw an arrow from " + what, "", () => _board.BeginArrow(picked[0]));
            Add("out", "Send " + what + " to another project", "Ctrl+M", () => ShowSend(picked)); if (picked.Count > 1) Add("tidy", "Tidy up " + what, "Ctrl+L", () => ShowTidy(here, picked));
            Add("run", "Change the color of " + what, "", () => ShowColors(picked)); if (picked.Any(BoardView.Shaped)) Add("board", "Change the shape of " + what, "", () => ShowShapes(picked)); Add("run", "Duplicate " + what, "Ctrl+D", () => _board.Duplicate(picked));
            Add("board", "Put " + what + " in a new project", "Ctrl+G", () => _board.PutTogether(picked));
            if (here.Parent != null) Add("run", "Move " + what + " out of this project", "", () => _board.MoveOut(picked));
            Add("trash", "Delete " + what, "Del", () => Delete(picked));
        }
        Add("text", "New text note", "Ctrl+N", () => _board.Begin(ElementKind.Text)); Add("check", "New checklist", "", () => _board.Begin(ElementKind.Checklist)); Add("road", "New roadmap", "", () => _board.Begin(ElementKind.Roadmap)); Add("table", "New table", "", () => _board.Begin(ElementKind.Table));
        if (_board.CanDraw) foreach (var (tool, icon, name) in new[] { (Tool.Sticky, "sticky", "Put a sticky note"), (Tool.Arrow, "arrow", "Draw an arrow"), (Tool.Line, "line", "Draw a line"), (Tool.Box, "box", "Draw a box"), (Tool.Round, "round", "Draw a circle"), (Tool.Pen, "pen", "Draw with the pen") }) Add(icon, name, "", () => StartDrawing(tool));
        Add("kit", "New from a template", "Ctrl+T", () => ShowTemplates(null)); foreach (var t in Templates.Starters.Concat(Templates.Yours)) Add("kit", "New from template: " + t.Name, "", () => _board.AddTemplate(t.Make(), null));
        if (picked is [{ IsProject: true, Shelf: null, Album: null } one]) Add("kit", "Save “" + Search.TitleOf(one) + "” as a template", "", () => KeepTemplate(one)); else if (picked.Count == 0 && here is { Parent: not null, Shelf: null, Album: null }) Add("kit", "Save “" + Search.TitleOf(here) + "” as a template", "", () => KeepTemplate(here));
        Add("clock", "New countdown", "", () => NewCountdown(null)); Add("part", "New progress card", "", () => ChooseProgress(null, null)); Add("music", "New card with the song playing now", "", () => AddSongCard(null));
        Add("image", "Add pictures", "", () => PickFiles(true, null)); Add("out", "Add a link", "", () => _board.Begin(ElementKind.Link)); Add("file", "Add files", "", () => PickFiles(false, null));
        if (AddIns.On(AddIns.Tmdb) || AddIns.On(AddIns.Letterboxd)) Add("film", "Find a film", "", ShowFilms); if (AddIns.On(AddIns.Books)) Add("book", "Find a book", "", () => ShowBooks(null)); Add("link", "Add-ins", "", ShowConnections);
        Add("music", _musicOpen ? "Put the music away" : "Open the music", "Ctrl+J", ToggleMusic); if (_music.Now != null) { Add(_music.Still ? "play" : "pause", _music.Still ? "Play the music" : "Pause the music", "", MusicFlip); if (_music.CanNext) Add("next", "Next song", "", _music.Next); } if (PlaysOn is { } far) Add("pc", "Play the music from " + far.Name + " on this PC", "", () => _ = PlayHere());
        Add("drawer", _drawerOpen ? "Close the drawer" : "Open the drawer", "Ctrl+Q", ToggleDrawer); Add("today", "Today", "Ctrl+O", ShowDay); if (here.Album == null) Add("columns", "Task board of “" + NameOf(here) + "”", "Ctrl+Shift+T", () => ShowWork(here)); Add("week", "Calendar", "Ctrl+W", ShowWeek); foreach (var by in Enum.GetValues<Reach>()) Add("week", "Calendar: " + by, "", () => { if (_week.Open) SpanBy(by); else { Settings.Now.CalendarBy = by; ShowWeek(); } }); Add("days", "What you did, day by day", "Ctrl+H", ShowLog);
        foreach (var b in Boards.All) if (b != Boards.Open) Add("board", "Open the board “" + b.Name + "”", "", () => OpenBoard(b)); Add("board", "New board", "", NewBoard);
        Add("album", "New album", "", () => _board.NewAlbum(null, [])); Add("smart", "New smart album", "", () => ShowRule(null, null)); Add("tag", "All tags", "", ShowAllTags); if (picked.Count > 0) Add("album", "Put " + (picked.Count == 1 ? "“" + Search.TitleOf(picked[0]) + "”" : picked.Count + " things") + " in an album", "", () => ShowAlbums(picked));
        if (here.Children.Count > 1 && here.Album == null) { Add("tidy", "Tidy up “" + Search.TitleOf(here) + "”", "Ctrl+L", () => ShowTidy(here, null)); Add("tidy", here.Tidy ? "Stop keeping it tidy" : "Keep “" + Search.TitleOf(here) + "” tidy", "", () => _board.KeepTidy(here, !here.Tidy)); }
        Add("board", "Go to the main board", "Home", () => _board.FlyTo(_board.Root)); if (here.Parent != null) Add("board", "Go out one level", "Esc", _board.ZoomOut);
        Add("run", "Select everything here", "Ctrl+A", _board.SelectEverything); Add("run", "Undo", "Ctrl+Z", _board.Undo); Add("run", "Redo", "Ctrl+Y", _board.Redo); Add("run", "Paste", "Ctrl+V", () => PasteAny());
        Add("settings", Palette.Dark ? "Switch to light" : "Switch to dark", "", () => { s.Mode = Palette.Dark ? Mode.Light : Mode.Dark; Changed(); });
        Add("image", s.PicturesInColor ? "Show pictures in grey" : "Show pictures in color", "", () => { s.PicturesInColor = !s.PicturesInColor; Changed(false); });
        Add("board", s.Map == 1 ? "Show the map only when useful" : "Always show the map", "", () => { s.Map = s.Map == 1 ? 0 : 1; Sync(); SaveSoon(); });
        if (here.Children.Count > 0) Add("image", "Export “" + NameOf(here) + "” as a picture or PDF", "Ctrl+E", () => ShowExport(here));
        Add("settings", "Settings", "Ctrl+,", ToggleSettings); foreach (var (name, page, part) in SettingsParts) Add("settings", "Settings: " + name, "", () => ShowSettings(page, part)); Add("trash", "Trash", "", ShowTrash); Add("days", "Backups", "", ShowBackups); Add("file", "Open problem log", "", OpenLog); if (Updates.Installed) Add("run", "Look for a new version", "", () => { ShowSettings(InApp, "updates"); _ = LookForNew(true); }); Add("run", "All keys", "F1", ShowShortcuts); Add("run", "Welcome tour", "", StartTour);
        return all;
    }

    // ---------- trash ----------

    void ShowTrash()
    {
        bool sure = false;
        ShowList("Trash", "Find something you deleted", query =>
        {
            var words = Search.Words(query); var all = Trash.List(_board.Root); var list = all.Where(i => Search.Has(Search.TitleOf(i.Note) + "\n" + i.Note.Body, words)).ToList(); DateTime day = default;
            foreach (var i in list.Take(MostRows))
            {
                var on = i.At.LocalDateTime.Date; if (on != day) { day = on; Heading("Deleted " + (on >= DateTime.Today.AddDays(-1) ? LongDay(on).ToLowerInvariant() : LongDay(on))); }
                int inside = Count(i.Note);
                AddRow(i.Note.Children.Count > 0 ? "board" : IconOf(i.Note), Marked(Search.TitleOf(i.Note), words, 15), null, i.Where + (inside > 0 ? $", with {inside} inside" : ""), "Put back", () => { CloseSearch(); Trash.Remove(i); _board.Restore(i.Note, i.BoardId); });
            }
            if (list.Count == 0) Heading(all.Count == 0 ? "The trash is empty" : "Nothing found");
            _foot.Children.Clear();
            if (all.Count == 0) return;
            // Emptying cannot be undone, so it takes a second click.
            var empty = Btn(sure ? "Click again to delete " + Count(all.Count, "item") + " for good" : "Empty the trash", "Deletes everything in the trash for good", () => { if (sure) Trash.Empty(); sure = !sure; SaveSoon(); Refresh(); });
            if (sure) { empty.Padding = new Thickness(14, 8); Strong(empty); } else Soft(empty);
            _foot.Children.Add(Docked(empty, Dock.Left)); _foot.Children.Add(new Panel());
        });
    }
    static int Count(Note n) => n.Children.Sum(c => 1 + Count(c));

    // ---------- keys ----------

    void ShowShortcuts()
    {
        (string, (string, string)[])[] groups =
        [
            ("Moving around", [("Go inside, open", "Double-click"), ("Go out", "Esc"), ("Zoom", "Mouse wheel"), ("Zoom in an album", "Ctrl+wheel"), ("Move the view", "Drag empty space"), ("Slide an album's row", "Shift+wheel"), ("Up and down an album", "Mouse wheel"), ("Whole main board", "Home")]),
            ("Notes", [("New note", "Add, Ctrl+N"), ("New from a template", "Ctrl+T"), ("Everything you can add", "Right-click"), ("Edit", "F2"), ("Arrow", "Drag the red dot"), ("Undo, redo", "Ctrl+Z, Ctrl+Y"), ("Delete", "Del")]),
            ("Several notes", [("Add to the selection", "Shift+click"), ("Frame around notes", "Shift+drag"), ("Select all", "Ctrl+A"), ("Put in a project", "Ctrl+G"), ("Send to another project", "Ctrl+M"), ("Tidy up", "Ctrl+L"), ("Duplicate", "Ctrl+D"), ("Copy, cut, paste", "Ctrl+C, X, V")]),
            ("Finding", [("Search", "Ctrl+F"), ("Search with actions first", "Ctrl+K"), ("Export as picture or PDF", "Ctrl+E"), ("Today", "Ctrl+O"), ("Calendar", "Ctrl+W"), ("Task board", "Ctrl+Shift+T"), ("Drawer", "Ctrl+Q"), ("What you did", "Ctrl+H"), ("Music", "Ctrl+J"), ("Settings", "Ctrl+,"), ("This list", "F1")]),
        ];
        var grid = new UniformGrid { Columns = 2 };
        foreach (var (name, keys) in groups)
        {
            var part = new StackPanel { Spacing = 7, Margin = new Thickness(16, 12), Width = 330 }; var head = Words(name, 14, "IbInk", Look.Title); head.Margin = new Thickness(0, 0, 0, 3); part.Children.Add(head);
            foreach (var (what, key) in keys) part.Children.Add(new DockPanel { Children = { Docked(Words(key, 12.5, "IbSoft"), Dock.Right), Words(what, 13) } });
            grid.Children.Add(part);
        }
        FinishEdit(true); Pop(grid, new Point(Bounds.Width / 2, Bounds.Height / 2 - 200), center: true);
    }

    // ---------- tour ----------

    readonly Pane _tour = new() { IsVisible = false };
    readonly Border _ring = new() { IsVisible = false, IsHitTestVisible = false, BorderThickness = new Thickness(2), [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel) };
    readonly Canvas _ringLayer = new() { IsHitTestVisible = false };
    int _step;
    (string Title, string Text, Func<Control?> At)[] Steps => [
        ("Write anywhere", "Press Add at the bottom, or right-click an empty spot and choose Note. Drag a note to move it.", () => null),
        ("Every note is a board", "Double-click a note to go inside. Put notes in it and it becomes a project. Esc brings you back out.", () => null),
        ("Add more than words", "Checklists, pictures, links, films, books, and templates to start from. Dropping and pasting work too.", () => _new),
        ("Keep it in order", "Next to the name of where you are: tidy up, export as a picture or PDF, and more.", () => _hereRow.IsVisible ? _hereRow : _dock),
        ("Find anything", "Search by words or by date. The same box runs anything the app can do: type what you want.", () => _find),
        ("Everything else", "Calendar and Activity show your days, and Music plays your songs. Menu has add-ins, the trash and all settings.", () => _more),
    ];

    void BuildTour()
    {
        _tour.HorizontalAlignment = HorizontalAlignment.Center; _tour.VerticalAlignment = VerticalAlignment.Bottom; _tour.Margin = new Thickness(0, 0, 0, 92);
        _tour[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel); _tour.Padding = new Thickness(20, 16, 14, 12); _tour.Width = 430; _tour.BoxShadow = BoxShadows.Parse("0 14 34 -14 #40000000"); _tour.Use(Border.BackgroundProperty, "IbPanel");
        _ring.Use(Border.BorderBrushProperty, "IbAccent"); _ringLayer.Children.Add(_ring);
    }

    void StartTour() { _step = 0; _tour.IsVisible = true; ShowStep(); }
    void EndTour() { _tour.IsVisible = _ring.IsVisible = false; _board.Focus(); }
    void NextTour() { if (++_step >= Steps.Length) EndTour(); else ShowStep(); }

    void ShowStep()
    {
        var (title, text, at) = Steps[_step];
        var say = Words(text, 14, "IbSoft", Look.Text); say.TextWrapping = TextWrapping.Wrap; say.LineHeight = 20; say.Margin = new Thickness(0, 6, 6, 12);
        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < Steps.Length; i++) dots.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Width = 7, Height = 7 }.Use(Avalonia.Controls.Shapes.Shape.FillProperty, i <= _step ? "IbAccent" : "IbEdge"));
        bool last = _step == Steps.Length - 1;
        var next = Strong(Btn(last ? "Start" : "Next", "Enter", NextTour)); next.Padding = new Thickness(16, 7);
        var row = new DockPanel { Children = { Docked(next, Dock.Right) } }; if (!last) row.Children.Add(Docked(Btn("Skip", "Esc", EndTour), Dock.Right)); row.Children.Add(dots);
        _tour.Child = new StackPanel { Children = { Words(title, Look.ProjectSize(24), "IbInk", Look.Project), say, row } };
        var target = at(); _ring.IsVisible = target != null;
        if (target?.TranslatePoint(default, _overlay) is { } p)
        { Canvas.SetLeft(_ring, p.X - 6); Canvas.SetTop(_ring, p.Y - 6); _ring.Width = target.Bounds.Width + 12; _ring.Height = target.Bounds.Height + 12; }
    }
}
