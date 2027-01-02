using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using static IdeasBoard.Ui;

namespace IdeasBoard;

static class Tree { public static IEnumerable<Visual> GetSelfAndVisualDescendants2(this Visual v) => v.GetSelfAndVisualDescendants(); }

/// Menus, the element menu, colors, and everything that comes in from outside: drops, pastes and files.
public sealed partial class MainWindow
{
    readonly Border _shade = new() { Background = Brushes.Transparent, IsVisible = false };
    readonly Canvas _popLayer = new() { IsVisible = false };
    readonly Pane _pop = Panel(new Panel(), 22);
    Action? _popClosed;

    void BuildPop()
    {
        _pop.Padding = new Thickness(7); _popLayer.Children.Add(_pop);
        _shade.PointerPressed += (_, e) => { ClosePop(); e.Handled = true; };
    }

    /// Shows a small panel next to a point. above: grow upwards from it.
    void Pop(Control content, Point at, bool above = false, bool center = false, Action? closed = null)
    {
        ClosePop(); _popClosed = closed;
        _pop.Child = content; _shade.IsVisible = _popLayer.IsVisible = true; _tools.IsVisible = false;
        _pop.Measure(Size.Infinity); var z = _pop.DesiredSize; double most = Bounds.Height - 20, frame = _pop.Padding.Top + _pop.Padding.Bottom + 4;
        if (z.Height > most)
        {   // What is taller than the window scrolls.
            if (content is ScrollViewer own) own.MaxHeight = most - frame; else { _pop.Child = null; _pop.Child = new ScrollViewer { Content = content, MaxHeight = most - frame, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }; }
            _pop.Measure(Size.Infinity); z = _pop.DesiredSize;
        }
        if (_anchor is { } b && b.TranslatePoint(default, _frame) is { } o)
        {   // Next to its button: above it at the bottom of the window, below it at the top.
            above = o.Y > Bounds.Height / 2; center = above; at = above ? new Point(o.X + b.Bounds.Width / 2, o.Y - 12) : new Point(o.X + b.Bounds.Width - z.Width + 5, o.Y + b.Bounds.Height + 12);
        }
        Canvas.SetLeft(_pop, Clamp(center ? at.X - z.Width / 2 : at.X, 10, Bounds.Width - z.Width - 10));
        Canvas.SetTop(_pop, Clamp(above ? at.Y - z.Height : at.Y, 10, Bounds.Height - z.Height - 10));
    }

    void ClosePop()
    {
        if (!_popLayer.IsVisible) return;
        _shade.IsVisible = _popLayer.IsVisible = false; _pop.Child = null;
        var c = _popClosed; _popClosed = null; c?.Invoke();
        _board.Focus(); Sync();
    }

    // ---------- adding ----------

    void ShowAdd()
    {
        FinishEdit(true);
        var p = _dock.TranslatePoint(new Point(_dock.Bounds.Width / 2, 0), _frame) ?? default;
        Pop(AddMenu(null), p - new Vector(0, 10), true, true);
    }

    /// The elements a board can hold. at: where on the board the new one goes.
    Control AddMenu(Point? at)
    {
        var all = new StackPanel(); UniformGrid grid = null!;
        void Group(string name) { var t = Words(name, 12.5, "IbSoft"); t.Margin = new Thickness(13, all.Children.Count == 0 ? 7 : 9, 0, 3); all.Children.Add(t); all.Children.Add(grid = new UniformGrid { Columns = 4 }); }
        void Tile(string icon, string name, string tip, Action act)
        {
            var b = Btn(new StackPanel { Spacing = 9, Children = { new Icon(icon, 28), new TextBlock { Text = name, HorizontalAlignment = HorizontalAlignment.Center } } }, tip, () => { ClosePop(); act(); });
            b.Width = 96; b.Height = 78; b.HorizontalContentAlignment = HorizontalAlignment.Center; b.VerticalContentAlignment = VerticalAlignment.Center; b.Margin = new Thickness(2, 1); b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item);
            grid.Children.Add(b);
        }
        Group("Write");
        Tile("text", "Text", "A note. Put things inside it and it becomes a project (Ctrl+N)", () => _board.Begin(ElementKind.Text, at));
        Tile("check", "Checklist", "Things to do, to check off", () => _board.Begin(ElementKind.Checklist, at));
        Tile("road", "Roadmap", "Steps in order, with the current one marked", () => _board.Begin(ElementKind.Roadmap, at));
        Tile("table", "Table", "Rows and columns, for a budget, a comparison or a shot list", () => _board.Begin(ElementKind.Table, at));
        Tile("kit", "Template", "A project with its first notes already in it (Ctrl+T)", () => ShowTemplates(at));
        Tile("sticky", "Sticky note", "A small paper that sticks to what you put it on", () => { if (at is { } spot) { StartDrawing(Tool.Move); if (Drawing) _board.PutSticky(spot); } else StartDrawing(Tool.Sticky); });
        Tile("draw", "Draw", "Arrows, lines, shapes and a pen", () => StartDrawing(Tool.Arrow));
        Group("Live");
        Tile("clock", "Countdown", "The days until a date", () => NewCountdown(at));
        Tile("part", "Progress", "How far a project or a list is, wherever it lies", () => ChooseProgress(null, at));
        Tile("music", "Song", "The song that is playing, with its buttons", () => AddSongCard(at));
        Group("Bring in");
        Tile("image", "Picture", "Pictures from this PC", () => PickFiles(true, at));
        Tile("out", "Link", "A web page, with its name and picture", () => _board.Begin(ElementKind.Link, at));
        Tile("file", "File", "Any file on this PC. It opens in its usual app", () => PickFiles(false, at));
        Tile("paste", "Paste", "What you copied: words, pictures, links or files (Ctrl+V)", () => PasteAny(at));
        Group("Collect"); bool On(string app) => AddIns.On(app);
        if (On(AddIns.Tmdb) || On(AddIns.Letterboxd)) Tile("film", "Film", "Any film, with its poster and score", () => ShowFilms(at));
        if (On(AddIns.Books)) Tile("book", "Book", "Any book, with its cover", () => ShowBooks(at));
        if (On(AddIns.Steam)) Tile("game", "Games", "Your Steam library, with covers and hours played", () => ShowThings(Sets.Steam));
        if (On(AddIns.YouTube)) Tile("run", "Videos", "A YouTube playlist or channel, as an album", () => ShowThings(Sets.YouTube));
        if (On(AddIns.Spotify)) Tile("music", "Music", "Your Spotify albums, playlists and liked songs", () => ShowThings(Sets.Spotify));
        if (On(AddIns.Trakt)) Tile("tv", "Series", "What you watch, from Trakt, with the episodes you have seen", () => ShowThings(Sets.Trakt));
        if (On(AddIns.Folders)) Tile("folder", "Folder", "Any folder on this PC, also in OneDrive or Google Drive. It opens here, like an album", () => _ = PickFolder(at));
        if (On(AddIns.Notion)) Tile("page", "Pages", "The Notion pages you changed last", () => ShowThings(Sets.Notion));
        Tile("album", "Album", "A pile of covers that opens into rows. For films, pictures, links or anything else", () => _board.NewAlbum(null, [], at));
        Tile("smart", "Smart album", "An album that fills itself: by tag, kind, date or words", () => ShowRule(null, at));
        if (On(AddIns.Calendar)) Tile("week", "Calendar", "Your next events, from Google Calendar or another one", () => AddUpcoming(at));
        if (On(AddIns.Todoist)) Tile("tasks", "Tasks", "Your Todoist tasks, as checklists", ShowTasks);
        Tile("plus", "More apps", "Choose which apps have a button here", ShowConnections);
        return all;
    }

    void ShowMenu(Note? n, Point p)
    {
        FinishEdit(true);
        if (n == null && SongsOpen) { ShowListMenu(p); return; }
        if (n == null)
        {
            var all = new StackPanel { Children = { AddMenu(p) } };
            void Also(string text, string? keys, Action act) => all.Children.Add(Row(text, keys, () => { ClosePop(); act(); }));
            all.Children.Add(Gap());
            if (_board.Current.Children.Count > 1) Also(_board.Current.Album != null ? "Rows by…" : "Tidy up…", "Ctrl+L", () => ShowTidy(_board.Current, null, p));
            if (_board.Current.Children.Count > 0) { Also("Select all", "Ctrl+A", _board.SelectEverything); Also("Export…", "Ctrl+E", () => ShowExport(_board.Current, p)); }
            if (all.Children[^1] is Border) all.Children.RemoveAt(all.Children.Count - 1);
            Pop(all, p + new Vector(4, 4));
            return;
        }
        var menu = new StackPanel { MinWidth = 232 }; var several = _board.Picked; bool inAlbum = _board.Current.Album != null; var rare = new StackPanel { MinWidth = 232 };
        void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); })); void Line() => Part(menu);
        void Put(Control all) => Pop(new ScrollViewer { Content = all, MaxHeight = Math.Max(200, Bounds.Height - 40), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }, p + new Vector(4, 4));
        // What is needed less often waits behind the last line.
        void Rare(string text, string? keys, Action act) => rare.Children.Add(Row(text, keys, () => { ClosePop(); act(); })); void RareLine() => Part(rare);
        void Show() { if (rare.Children.Count > 0) { if (rare.Children[^1] is Border) rare.Children.RemoveAt(rare.Children.Count - 1); Line(); var b = Row("More", null, () => Put(rare)); ((DockPanel)b.Content!).Children.Insert(0, Docked(new Icon("right", 13, true) { Opacity = 0.6 }, Dock.Right)); menu.Children.Add(b); } Put(menu); }
        // How it looks and when it is due: a row of icons at the top.
        void Icons(params (Control Icon, string Name, Action Act)?[] some)
        {
            var row = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 2) };
            foreach (var (icon, name, act) in some.OfType<(Control, string, Action)>())
            {
                var word = Words(name, 11.5, "IbSoft"); word.HorizontalAlignment = HorizontalAlignment.Center; var b = Btn(new StackPanel { Spacing = 5, Children = { new Border { Height = 20, Child = icon }, word } }, name, () => { ClosePop(); act(); });
                ToolTip.SetTip(b, null); b.Padding = new Thickness(4, 8, 4, 6); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Center; row.Children.Add(b);
            }
            if (row.Children.Count == 0) return; menu.Children.Insert(0, row); menu.Children.Insert(1, Gap());
        }
        (Control, string, Action)? One(bool on, string icon, string name, Action act) => on ? (new Icon(icon, 18, true), name, act) : null; (Control, string, Action)? Color_(List<Note> list) => (Dot(BoardView.DotOf(list[0]), false, 18), "Color", () => ShowColors(list));

        if (_board.Current.Rule != null && n != _board.Current) { Icons(Color_(several), One(true, "week", "Date", () => AskDate(several, null, p))); MirrorMenu(several, p, Add, Line); Show(); return; }
        if (several.Count > 1)
        {
            Icons(Color_(several), One(!inAlbum && _board.Sizable(several), "fit", "Size", () => ShowSizes(several, p)), One(several.Any(BoardView.Shaped), "round", "Shape", () => ShowShapes(several, p)), One(true, "week", "Date", () => AskDate(several, null, p)));
            Add("Tags…", null, () => ShowTags(several, p)); if (!inAlbum) Add("Tidy up…", "Ctrl+L", () => ShowTidy(_board.Current, several, p));
            Line(); if (!inAlbum) Add("Put in a new project", "Ctrl+G", () => _board.PutTogether(several)); Add("Put in an album…", null, () => ShowAlbums(several)); Add("Send to…", "Ctrl+M", () => ShowSend(several)); Add("Put in the drawer", null, () => PutAside(several));
            if (TracksOn(several) is { Count: > 0 }) { Line(); Add("Play these", null, () => Play(TracksOn(several), 0)); Add("Add them to the queue", null, () => Queue(TracksOn(several), false)); }
            Line(); Add("Copy", "Ctrl+C", () => CopyNotes(several)); Add("Duplicate", "Ctrl+D", () => _board.Duplicate(several)); Add("Delete " + several.Count + " notes", "Del", () => Delete(several));
            if (n.Parent?.Parent != null) Rare("Move out", null, () => _board.MoveOut(several)); Show(); return;
        }
        if (_board.LockedBy(n) is { } off)
        {   // Only what has nothing to do with the add-in.
            Icons(Color_([n])); Add("Turn on " + off, null, () => TurnOn(off)); Add("Tags…", null, () => ShowTags([n], p)); Add("Links…", LinkCount(n), () => ShowLinks(n, p));
            Line(); Add("Send to…", "Ctrl+M", () => ShowSend([n])); Add("Put in the drawer", null, () => PutAside([n])); if (!inAlbum) Add("Arrow to…", null, () => _board.BeginArrow(n)); if (n.Parent?.Parent != null) Add("Move out", null, () => _board.MoveOut([n])); Add("Delete", "Del", () => Delete([n])); Show(); return;
        }
        if (n.Live is { } live)
        {
            Icons(Color_([n]), One(!inAlbum && _board.Sizable([n]), "fit", "Size", () => ShowSizes([n], p))); foreach (var (name, _, act) in LiveActions(n, live)) Add(name, null, act); Add("Tags…", null, () => ShowTags([n], p)); Add("Links…", LinkCount(n), () => ShowLinks(n, p));
            Line(); Add("Send to…", "Ctrl+M", () => ShowSend([n])); Add("Put in the drawer", null, () => PutAside([n])); if (!inAlbum) { Add("Duplicate", "Ctrl+D", () => _board.Duplicate([n])); Add("Arrow to…", null, () => _board.BeginArrow(n)); } if (n.Parent?.Parent != null) Add("Move out", null, () => _board.MoveOut([n])); Add("Delete", "Del", () => Delete([n])); Show(); return;
        }
        if (n.Album != null)
        {
            Icons(Color_([n]), One(n.Children.Count > 1, "tidy", "Rows", () => ShowTidy(n, null, p)), One(n.Children.Count > 1, "search", "Search", () => SearchIn(n)), One(n.Children.Count > 0, "export", "Export", () => ShowExport(n, p)));
            Add(n.Album.Open ? "Close" : "Open", "Enter", () => _board.ToggleAlbum(n)); if (Sets.FolderOf(n) != null && IsLost(n)) Add("Find it…", null, () => FindIt(n)); else if (Sets.FolderOf(n) is { } folder) { Add("Open in Windows", null, () => OpenFolder(folder)); Add("Add files…", null, () => _ = ChooseFilesFor(n)); if (_board.HiddenIn(n) is > 0 and var away) Rare("Show " + away + " hidden", null, () => _board.ShowHidden(n)); }
            Add("Links…", LinkCount(n), () => ShowLinks(n, p)); if (n.Rule != null) Add("What it shows…", null, () => ShowRule(n, p)); Add("Rename", "F2", () => StartEdit(n, false));
            if (TracksOn([n]) is { Count: > 0 }) { Line(); Add("Play its songs", null, () => Play(TracksOn([n]), 0)); Add("Play them mixed", null, () => { var all = TracksOn([n]); Play(all, Random.Shared.Next(all.Count), true); }); Add("Add them to the queue", null, () => Queue(TracksOn([n]), false)); }
            Line(); Add("Send to…", "Ctrl+M", () => ShowSend([n])); Add("Put in the drawer", null, () => PutAside([n])); if (!n.IsAuto) Add("Duplicate", "Ctrl+D", () => _board.Duplicate([n])); Add("Delete", "Del", () => Delete([n]));
            if (n.Rule != null) Rare("Keep as it is now", null, () => { _toolsFor = null; _board.KeepAsIs(n); }); if (!n.IsAuto) Rare("Turn into a project", null, () => { _toolsFor = null; _board.AsBoard(n); }); Show(); return;
        }
        Icons(n.Kind != ElementKind.Image ? Color_([n]) : null, One(!inAlbum && _board.Sizable([n]), "fit", "Size", () => ShowSizes([n], p)), One(BoardView.Shaped(n), "round", "Shape", () => ShowShapes([n], p)), One(true, "week", n.Due is { } nd ? Dues.Short(nd) : "Date", () => AskDate([n], null, p)));
        if (HasSongs(n)) Add("Show its songs", "Enter", () => ShowSongs(n)); bool plays = Settings.Now.PlayInside && Floats(n); if (Floats(n) || Looks(n)) Add(Looks(n) ? "Keep in a window" : FloatWord(n), plays && !HasSongs(n) ? "Enter" : null, () => { if (!Float(n)) OpenElsewhere(n); });
        if (Track.Of(n) is { } song) { Add("Play next", null, () => QueueWhole(song, true)); Add("Add to the queue", null, () => QueueWhole(song, false)); }
        Add(n.Kind switch { ElementKind.Image => "Look at it", ElementKind.Link => n.Film != null ? "Open on Letterboxd" : n.Book != null ? "Open on Goodreads" : n.Thing != null ? (OtherApps.InSteam(n) != null && OtherApps.Has("steam") ? "Open in " : "Open on ") + Sets.NameOf(n.Thing.Of) : n.Repo != null ? "Open on GitHub" : "Open in browser", ElementKind.File => "Open file", ElementKind.Checklist or ElementKind.Roadmap or ElementKind.Table => "Edit", _ => "Go inside" }, plays ? null : "Enter", () => { if (plays) OpenElsewhere(n); else _board.Open(n); });
        if (n.Thing is { Of: Sets.Steam } game && int.TryParse(game.Id, out var app)) Add("Play", null, () => Start("steam://run/" + app));
        if (n.Kind == ElementKind.Link && n.Url != null && YouTube.Knows(n.Url) && AddIns.On(AddIns.YouTube)) Add("Get its videos", null, () => BringVideos(n.Url));
        if (AddIns.On(AddIns.Spotify) && n.Url != null && Spotify.PlaylistFrom(n.Url) is { } songs) Add("Get its songs", null, () => BringSongs(songs));
        if (n.Kind == ElementKind.File && IsLost(n)) Add("Find it…", null, () => FindIt(n)); if (n.Kind == ElementKind.File && System.IO.File.Exists(n.FilePath)) Add("Show in folder", null, () => ShowInFolder(n.FilePath!));
        if (!n.HasSteps && n.Table == null) Add(n.Kind == ElementKind.Image ? "Caption" : "Edit", "F2", () => StartEdit(n, false)); Add("Tags…", null, () => ShowTags([n], p)); Add("Links…", LinkCount(n), () => ShowLinks(n, p)); FilmActions(n, p, Add);
        if (_board.StepAt(n, p) is { } step && n.Items![step] is var it) Add("Date for “" + (it.Text.Length > 24 ? it.Text[..22].TrimEnd() + "…" : it.Text) + "”", it.Due is { } sd ? Dues.Short(sd) : null, () => AskDate([n], step, p));
        if (n.Kind == ElementKind.Checklist && n.MirrorOf == null) Add("As a task board", null, () => ShowWork(n));
        if (n.Due != null && !(n.Progress.All > 0)) Add(n.DueDone ? "Not done yet" : "Done", null, () => _board.SetDone(new Due(n, null, n.Due.Value, n.DueDone), !n.DueDone));
        Line(); Add("Send to…", "Ctrl+M", () => ShowSend([n])); Add("Put in the drawer", null, () => PutAside([n])); Add("Copy", "Ctrl+C", () => CopyNotes([n])); if (!_board.Current.IsAuto) Add("Duplicate", "Ctrl+D", () => _board.Duplicate([n])); Add("Delete", "Del", () => Delete([n]));

        if (n.Url != null && OtherApps.InSteam(n) != null && OtherApps.Has("steam")) Rare("Open in browser", null, () => Start(n.Url));
        if (n.Kind == ElementKind.Link && !n.IsCard && n.Thing == null && n.Url != null) Rare(n.Repo != null ? "Read it again" : "Get the picture again", null, () => { FetchPreview(n); });
        if (!inAlbum) Rare("Arrow to…", null, () => _board.BeginArrow(n)); Rare("Put in an album…", null, () => ShowAlbums([n])); if (n.Parent?.Parent != null) Rare("Move out", null, () => _board.MoveOut([n]));
        if (n.IsProject)
        {
            RareLine(); if (n.Children.Count > 0) { if (HasLists(n)) Rare("Task board", null, () => ShowWork(n)); if (n.Children.Count > 1) Rare("Tidy up inside…", null, () => ShowTidy(n, null, p)); Rare("Search in here", null, () => SearchIn(n)); Rare("Export…", "Ctrl+E", () => ShowExport(n, p)); }
            if (n.Shelf == null) { RareLine(); if (!n.Children.Any(c => c.Album != null)) Rare("Turn into an album", null, () => { _toolsFor = null; _board.AsAlbum(n); }); Rare("Save as template", null, () => KeepTemplate(n)); }
        }
        Show();
    }

    string? LinkCount(Note n) { var (to, from) = _board.LinksOf(n); return to.Count + from.Count == 0 ? null : (to.Count + from.Count).ToString(); }

    void BuildTools(List<Note> several)
    {
        var n = several[0];
        _toolsMark = null; _toolsFor = n; _toolsParent = n.Parent; _toolsCount = several.Count;
        _toolRow.Children.Clear();
        if (_board.Current.Rule != null) { MirrorTools(several); return; }
        if (several.Count > 1)
        {
            var count = Words(several.Count + " notes", 13, "IbSoft"); count.Margin = new Thickness(12, 0, 6, 0); _toolRow.Children.Add(count);
            _toolRow.Children.Add(Btn("Color", "Give them all one color", () => ShowColors(_board.Picked)));
            _toolRow.Children.Add(Btn("Tags", "Words that hold things together", () => ShowTags(_board.Picked)));
            if (_board.Current.Album == null) _toolRow.Children.Add(Btn("Size", "Give them all the same size", () => ShowSizes(_board.Picked)));
            if (_board.Current.Album != null) _toolRow.Children.Add(Btn("Put in an album", "One you have, or a new one", () => ShowAlbums(_board.Picked)));
            else _toolRow.Children.Add(Btn("Put in a project", "Make a new project with these in it (Ctrl+G)", () => _board.PutTogether(_board.Picked)));
            _toolRow.Children.Add(Btn("Send to", "Move them to another project (Ctrl+M)", () => ShowSend(_board.Picked)));
            if (_board.Current.Album == null) _toolRow.Children.Add(Btn("Tidy up", "Put these in order (Ctrl+L)", () => { var r = _board.PickedRect(); ShowTidy(_board.Current, _board.Picked, new Point(r.Right + 14, r.Y)); }));
            _toolRow.Children.Add(Btn("Delete", "Move them to the trash (Delete)", () => Delete(_board.Picked))); More();
            return;
        }
        if (_board.LockedBy(n) is { } off)
        {
            _toolRow.Children.Add(Btn("Turn on " + off, "It is turned off, so this cannot be used", () => TurnOn(off))); _toolRow.Children.Add(Btn("Color", "Change the color", () => ShowColors([n]))); _toolRow.Children.Add(Btn("Tags", "Words that hold things together, wherever they are", () => ShowTags([n])));
            _toolRow.Children.Add(Btn("Links", "Link it to anything else on this board, and see what links to it", () => ShowLinks(n))); _toolRow.Children.Add(Btn("Send to", "Move it to another project (Ctrl+M)", () => ShowSend([n]))); _toolRow.Children.Add(Btn("Delete", "Move it to the trash (Delete)", () => Delete([n]))); More(); return;
        }
        if (n.Live is { } live)
        {
            foreach (var (name, tip, act) in LiveActions(n, live)) _toolRow.Children.Add(Btn(name, tip, act)); _toolRow.Children.Add(Btn("Color", "Change the color", () => ShowColors([n]))); _toolRow.Children.Add(Btn("Tags", "Words that hold things together, wherever they are", () => ShowTags([n])));
            _toolRow.Children.Add(Btn("Links", "Link it to anything else on this board, and see what links to it", () => ShowLinks(n))); _toolRow.Children.Add(Btn("Send to", "Move it to another project (Ctrl+M)", () => ShowSend([n]))); _toolRow.Children.Add(Btn("Delete", "Move it to the trash (Delete)", () => Delete([n]))); More(); return;
        }
        if (HasSongs(n)) _toolRow.Children.Add(Btn("Songs", "A list of its songs (Enter)", () => ShowSongs(n)));
        bool plays = Settings.Now.PlayInside && Floats(n); if (plays) _toolRow.Children.Add(Btn(FloatWord(n), (Playable.From(n)?.Kind == Playable.Music ? "At the right of the board" : "In a window you can move around") + (HasSongs(n) ? "" : " (Enter)"), () => { if (!HasSongs(n)) _board.Open(n); else if (!Float(n)) OpenElsewhere(n); })); if (plays && Track.Of(n) is { } song) _toolRow.Children.Add(Btn("Add to queue", "It plays after what is in the queue", () => QueueWhole(song, false)));
        if (!n.HasSteps && n.Table == null) _toolRow.Children.Add(plays ? Btn(n.Kind == ElementKind.Link ? "In browser" : "Open outside", n.Kind == ElementKind.Link ? "Open in your browser" : "Open in its usual app", () => OpenElsewhere(n)) : Btn("Open", n.Kind switch { ElementKind.Image => "Look at the whole picture (Enter)", ElementKind.Link => OtherApps.InSteam(n) != null && OtherApps.Has("steam") ? "Open in Steam (Enter)" : "Open in your browser (Enter)", ElementKind.File => Looks(n) ? "Look at the whole picture (Enter)" : "Open in its usual app (Enter)", _ => n.Album != null ? "Open the album (Enter)" : "Go inside (Enter)" }, () => _board.Open(n)));
        if (Looks(n)) _toolRow.Children.Add(Btn("In a window", "Keep it in view while you look at other things", () => { if (!Float(n)) TellLost(n); }));
        if (n.Thing is { Of: Sets.Steam } game && int.TryParse(game.Id, out var app)) _toolRow.Children.Add(Btn("Play", "Starts it in Steam", () => Start("steam://run/" + app)));
        if (n.Kind == ElementKind.Link && n.Url != null && YouTube.Knows(n.Url) && AddIns.On(AddIns.YouTube)) _toolRow.Children.Add(Btn("Get videos", "Its videos in an album that keeps itself up to date", () => BringVideos(n.Url)));
        if (AddIns.On(AddIns.Spotify) && n.Url != null && Spotify.PlaylistFrom(n.Url) is { } songs) _toolRow.Children.Add(Btn("Get songs", "Its songs in an album that keeps itself up to date", () => BringSongs(songs)));
        if (Sets.FolderOf(n) is { } folder) _toolRow.Children.Add(Btn("Open in Windows", "Shows the folder in File Explorer", () => OpenFolder(folder))); if (Sets.FolderOf(n) != null) _toolRow.Children.Add(Btn("Add files", "Copies them into the real folder", () => _ = ChooseFilesFor(n)));
        _toolRow.Children.Add(Btn(n.Kind == ElementKind.Image ? "Caption" : "Edit", "Change the text (F2)", () => StartEdit(n, false)));
        if (n.Kind != ElementKind.Image)
        {
            var color = Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Children = { Dot(BoardView.DotOf(n), false, 16), new TextBlock { Text = "Color" } } }, "Change the color", () => ShowColors([n]));
            _toolRow.Children.Add(color);
        }
        if (n.Rule != null) _toolRow.Children.Add(Btn("What it shows", "Choose what this album fills itself with", () => ShowRule(n, null))); else _toolRow.Children.Add(Btn("Tags", "Words that hold things together, wherever they are", () => ShowTags([n])));
        if (n.Rule == null) _toolRow.Children.Add(Btn("Links", "Link it to anything else on this board, and see what links to it", () => ShowLinks(n)));
        if (_board.Sizable([n])) _toolRow.Children.Add(Btn("Size", "Ready-made sizes, so that things match", () => ShowSizes([n])));
        if (n.Kind == ElementKind.Image && BoardView.Shaped(n)) _toolRow.Children.Add(Btn("Shape", "A circle, a square, a pill, or the whole picture", () => ShowShapes([n])));
        if (_board.Current.Album != null) _toolRow.Children.Add(Btn("Album", "Put it in another album", () => ShowAlbums([n])));
        if (n.Album == null) _toolRow.Children.Add(Btn("Date", "When it is due", () => AskDate([n], null, new Point(_board.PickedRect().Right + 18, _board.PickedRect().Y))));
        if (_board.Current.Album == null) _toolRow.Children.Add(Btn("Arrow", "Draw an arrow from here to another note. You can also drag the red dot on its right", () => _board.BeginArrow(n)));
        _toolRow.Children.Add(Btn("Send to", "Move it to another project (Ctrl+M)", () => ShowSend([n]))); if (BoardView.IsReal(n)) _toolRow.Children.Add(Btn("Remove", "To the Recycle Bin, or only out of sight here", () => Delete([n]))); More();
        void More() { OfferMore(); if (several.Count == 1) OfferFind(n); }
        void OfferMore() => _toolRow.Children.Add(IconBtn("more", "Everything else", () =>
        {
            var p = _tools.TranslatePoint(new Point(_tools.Bounds.Width - 46, _tools.Bounds.Height), _frame) ?? default;
            ShowMenu(n, p);
        }));
    }

    static Ellipse Dot(Color c, bool chosen, double size = 20) => new() { Width = size, Height = size, Fill = new SolidColorBrush(c),
        Stroke = new SolidColorBrush(chosen ? Palette.Accent : Palette.Edge), StrokeThickness = chosen ? 2.5 : 1 };

    void ShowColors(List<Note> several)
    {
        var n = several[0]; var r = _board.PickedRect();
        var grid = new UniformGrid { Columns = 5 }; var dots = new List<Ellipse>();
        void Mark()
        {
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = n.CustomHue == null && n.Color == i;
                dots[i].Stroke = new SolidColorBrush(on ? Palette.Accent : Palette.Edge); dots[i].StrokeThickness = on ? 2.5 : 1;
            }
        }
        for (int i = 0; i < Palette.Names.Length; i++)
        {
            int c = i;
            dots.Add(Dot(several.All(BoardView.IsFolder) ? Palette.FolderSwatch(c) : Palette.Swatch(c), false, 26));
            var b = Btn(dots[c], Palette.Names[c], () => { _board.SetColor(several, c); Mark(); });
            b.Padding = new Thickness(7);
            grid.Children.Add(b);
        }
        bool first = true;
        var hue = new DotSlider(0, 360, n.CustomHue ?? 200); var strength = new DotSlider(0, 1, n.CustomStrength);
        hue.ColorAt = h => Palette.Custom(h, 0.9); strength.ColorAt = s => Palette.Custom(hue.Value, s);
        void Custom(double _) { _board.SetCustomColor(several, hue.Value, strength.Value, first); first = false; strength.InvalidateVisual(); Mark(); }
        hue.Changed += Custom; strength.Changed += Custom;
        TextBlock Label(string t) { var l = Words(t, 12.5, "IbSoft"); l.Margin = new Thickness(8, 6, 0, -2); return l; }
        Mark();
        var grey = Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Dot(Palette.Swatch(Palette.Grey), false, 16), new TextBlock { Text = "Back to grey" } } }, "Takes the color away", () => { ClosePop(); _board.SetColor(several, Palette.Grey); _toolsFor = null; Sync(); ShowColors(several); }); grey.HorizontalAlignment = HorizontalAlignment.Stretch; grey.HorizontalContentAlignment = HorizontalAlignment.Center;
        Pop(new StackPanel { Children = { grid, grey, Label("Your own color"), hue, Label("Strength"), strength } }, new Point(r.Right + 18, r.Y), closed: () => _toolsFor = null);
    }

    void ShowSizes(List<Note> several, Point? at = null)
    {
        var list = several.Where(k => _board.Sizable([k])).ToList(); if (list.Count == 0) return; var n = list[0]; int now = BoardView.SizeOf(n); if (list.Any(k => BoardView.SizeOf(k) != now)) now = -1;
        var more = new List<(string, string, Action)>(); if (list.Count > 1) more.Add(("All like the largest", "Makes every one of them as large as the largest", () => _board.SameSize(list)));
        if (list.Any(k => !k.IsProject && k.Least > 0)) more.Add(("Only as tall as the words", "Takes the empty room away", () => _board.FitWords(list)));
        ShowSizes(now, i => _board.SetSize(list, i), n.IsProject ? n.Form is Shape.Circle or Shape.Square : n.Kind == ElementKind.Image, n.IsCircle || n.IsRoundPicture, _board.PickedRect(), at, more);
    }
    /// Four sizes, each shown as a small drawing of itself.
    void ShowSizes(int now, Action<int> take, bool even, bool round, Rect r, Point? at = null, List<(string Text, string Tip, Action Act)>? more = null)
    {
        var row = new UniformGrid { Columns = 4 };
        for (int i = 0; i < BoardView.Sizes.Length; i++)
        {
            int k = i; double w = new[] { 16, 24, 33, 44 }[i], h = even ? w : w * 0.64; bool on = i == now;
            var box = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(round ? w : 4), BorderThickness = new Thickness(on ? 2.5 : 1.5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }.Use(Border.BorderBrushProperty, on ? "IbAccent" : "IbSoft");
            var name = Words(BoardView.Sizes[i], 12, on ? "IbInk" : "IbSoft"); name.HorizontalAlignment = HorizontalAlignment.Center;
            var b = Btn(new StackPanel { Width = 66, Spacing = 4, Children = { new Border { Height = 48, Child = box }, name } }, BoardView.Sizes[i], () => { ClosePop(); take(k); _toolsFor = null; _toolsMark = null; Sync(); }); ToolTip.SetTip(b, null); b.Padding = new Thickness(4, 6); b.Focusable = true; if (on) b.Use(Button.BackgroundProperty, "IbChosen"); row.Children.Add(b);
        }
        var head = Words("Size", 12.5, "IbSoft"); head.Margin = new Thickness(13, 6, 0, 4); var all = new StackPanel { Children = { head, row } };
        foreach (var (text, tip, act) in more ?? []) { var b = Row(text, null, () => { ClosePop(); act(); _toolsFor = null; Sync(); }); ToolTip.SetTip(b, tip); all.Children.Add(b); }
        Pop(all, at is { } p ? p + new Vector(4, 4) : new Point(r.Right + 18, r.Y));
    }

    // ---------- opening things in other apps ----------

    void OpenOutside(Note n) { if (ShowSongs(n)) return; if (Settings.Now.PlayInside && PhotoPath(n) != null && ShowPhoto(n)) return; if (!Settings.Now.PlayInside || !Floats(n) || !Float(n)) OpenElsewhere(n); }
    void OpenElsewhere(Note n)
    {
        if (n.Kind == ElementKind.Link)
        {
            if (OtherApps.InSteam(n) is { } steam && OtherApps.Has("steam")) Start(steam); else if (n.Url != null && Web.Address(n.Url) is { } u) Start(u); else StartEdit(n, false);
            return;
        }
        if (n.FilePath is not { } f || (!System.IO.File.Exists(f) && !Directory.Exists(f))) { TellLost(n); return; }
        if (Directory.Exists(f)) { _board.AsFolder(n, f); SaveSoon(); if (n.Album != null) _board.FlyTo(n); return; }
        Start(f);
    }

    void Start(string what)
    {
        try { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { Tell("Windows could not open " + what + ": " + e.Message); }
    }

    void ShowInFolder(string path)
    {
        if (!OperatingSystem.IsWindows()) { Start(System.IO.Path.GetDirectoryName(path)!); return; }
        try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\""))?.Dispose(); } catch (System.ComponentModel.Win32Exception) { }
    }

    // ---------- coming in ----------

    /// A picture, on the board or in a folder.
    static bool Looks(Note n) => n.Kind is ElementKind.Image or ElementKind.File && Playable.From(n)?.Kind == Playable.Picture;

    async void PickFiles(bool pictures, Point? at)
    {
        var p = at ?? _board.FreeSpot();
        var got = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = pictures ? "Choose pictures" : "Choose files", AllowMultiple = true,
            FileTypeFilter = pictures ? [new FilePickerFileType("Pictures") { Patterns = Pictures.Types.Concat(Foreign.Types.Where(t => t != ".psd")).Select(t => "*" + t).ToList() }] : null,
        });
        if ((at == null ? _board.OpenFolder : _board.FolderAt(p)) is { } folder) { await PutInto(got.Select(f => f.TryGetLocalPath()), folder); return; }
        await AddFiles(got.Select(f => f.TryGetLocalPath()), p, at != null);
    }

    async Task AddFiles(IEnumerable<string?> paths, Point p, bool inside = true)
    {
        paths = paths.ToList();
        if (paths.OfType<string>().FirstOrDefault(f => System.IO.Path.GetFileName(f) is { } z && z.StartsWith("letterboxd", StringComparison.OrdinalIgnoreCase) && z.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) is { } export)
        { await ImportLetterboxd(export); paths = paths.Where(f => f != export); }
        if (paths.OfType<string>().FirstOrDefault(Books.IsExport) is { } books) { await ImportBooks(books); paths = paths.Where(f => f != books).ToList(); }
        if (!paths.Any()) return;
        var list = await FromFiles(paths);
        _board.AddElements(list, p, inside: inside);
        foreach (var n in list.Where(n => Sets.FolderOf(n) != null)) _ = ReadInto(n, false);
        foreach (var n in list.Where(n => n.Kind == ElementKind.File && System.IO.File.Exists(n.FilePath)))
            if (await Thumbnails.Any(n.FilePath!) is { } preview) _board.SetPreview(n.Id, preview);
    }

    /// Pictures and files, as notes that are on no board yet.
    async Task<List<Note>> FromFiles(IEnumerable<string?> paths)
    {
        var list = new List<Note>(); int failed = 0;
        foreach (var given in paths.OfType<string>().Take(200))
        {
            var path = given;
            var name = System.IO.Path.GetFileName(path.TrimEnd('/', '\\'));
            if (Pictures.IsPicture(path) && !Foreign.Works(path) && System.IO.File.Exists(path))
            {
                if (await Task.Run(() => Pictures.Import(path)) is { } i) { list.Add(PictureNote(i, name)); continue; }
                failed++;
            }
            // What comes straight out of a zip file lies in a place for a moment only.
            if (Unpack.IsPassing(path)) { if (await Task.Run(() => Unpack.Lasting(path)) is not { } stays) { Tell("“" + name + "” could not be taken out of the zip file."); continue; } path = stays; name = System.IO.Path.GetFileName(path); }
            if (Directory.Exists(path)) { list.Add(Sets.FolderNote(System.IO.Path.TrimEndingDirectorySeparator(path))); continue; }
            string about;
            {
                long size; try { size = new FileInfo(path).Length; } catch (IOException) { continue; }
                var type = System.IO.Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
                about = (type == "" ? "File" : type) + " · " + (size >= 1_000_000_000 ? FormattableString.Invariant($"{size / 1e9:0.0} GB") : size >= 1_000_000 ? FormattableString.Invariant($"{size / 1e6:0.0} MB") : $"{Math.Max(1, size / 1000)} KB");
            }
            list.Add(new Note { Kind = ElementKind.File, Title = name, FileName = name, FilePath = path, Body = about });
        }
        if (failed > 0) Tell(failed == 1 ? "One picture could not be read, so it was added as a file." : failed + " pictures could not be read, so they were added as files.");
        return list;
    }

    internal static Note PictureNote((string File, double W, double H) i, string? name) =>
        new() { Kind = ElementKind.Image, Media = i.File, MediaW = i.W, MediaH = i.H, FileName = name, W = i.H > i.W * 1.4 ? 200 : 260 };

    async void FetchPreview(Note n)
    {
        if (n.Url is not { } url || !Settings.Now.LinkPreviews) return;
        if (Figma.KeyFrom(url) != null && await LookAtFigma(n, url)) return;
        bool repo = GitHub.NameFrom(url) != null; if (repo) _ = ReadRepo(n, true);
        if (await Web.Look(url) is { } page) { if (repo && page.Title?.StartsWith("GitHub - ") == true) page = page with { Title = GitHub.NameFrom(url) }; _board.SetPreview(n.Id, url, page); }
    }

    void AddText(string text, Point p)
    {
        if (FromText(text) is not { } n) return;
        _board.AddElements([n], p); if (n.Kind == ElementKind.Link) FetchPreview(n);
    }

    static Note? FromText(string text)
    {
        text = text.Replace("\r\n", "\n").Trim();
        if (text == "") return null;
        if (Web.Address(text) is { } url && (text.Contains("://") || text.StartsWith("www.")))
            return new Note { Kind = ElementKind.Link, Url = url };
        // A short first line is the title, the rest is the text.
        int cut = text.IndexOf('\n'); string head = cut < 0 ? text : text[..cut].Trim();
        return head.Length <= 90 ? new Note { Title = head, Body = cut < 0 ? "" : text[(cut + 1)..].Trim() } : new Note { Title = "Pasted text", Body = text, W = 340 };
    }

    List<Note>? _copied; string _copiedText = "";
    async void CopyNotes(IReadOnlyList<Note> list)
    {
        _copied = list.Select(BoardView.Copy).ToList();
        _copiedText = string.Join("\n\n", list.Select(n =>
        {
            var parts = new List<string> { Search.TitleOf(n) };
            if (n.Body != "") parts.Add(n.Body);
            if (n.Url != null) parts.Add(n.Url);
            if (n.Items != null) parts.AddRange(n.Items.Select(i => "- " + i.Text));
            return string.Join("\n", parts);
        }));
        if (Clipboard is { } c) try { await c.SetTextAsync(_copiedText); } catch (Exception e) when (e is TimeoutException or System.Runtime.InteropServices.COMException) { }
    }

    async void PasteAny(Point? at = null)
    {
        var p = at ?? _board.DropPoint;
        if (Clipboard is not { } c) return;
        try
        {
            var text = await c.TryGetTextAsync();
            // The clipboard still holds the words of the note copied here, so the note itself is meant.
            if (_copied != null && text != null && text.Replace("\r\n", "\n") == _copiedText) { if (_board.OpenFolder is { } into && _copied.All(n => BoardView.FileOf(n) != null)) { await CopyInto(_copied.Select(BoardView.FileOf).OfType<(string, string)>().ToList(), into); return; } _board.Paste(_copied.Select(BoardView.Copy).ToList(), p); return; }
            if (await c.TryGetFilesAsync() is { Length: > 0 } files) { if (_board.OpenFolder is { } into) { await PutInto(files.Select(f => f.TryGetLocalPath()), into); return; } await AddFiles(files.Select(f => f.TryGetLocalPath()), p); return; }
            if (text != null && Tables.FromText(text) is { } cells) { _board.AddElements([new Note { Kind = ElementKind.Table, Table = cells, W = BoardView.TableWidth(cells) }], p); return; }   // from a spreadsheet
            if (!string.IsNullOrWhiteSpace(text)) { AddText(text, p); return; }
            if (await c.TryGetBitmapAsync() is { } bitmap)
            {
                using (bitmap)
                {
                    using var m = new MemoryStream(); bitmap.Save(m, new PngBitmapEncoderOptions()); m.Position = 0;
                    if (Pictures.Import(m, "pasted", ".png") is { } i) _board.AddElements([PictureNote(i, "Pasted picture")], p);
                }
            }
        }
        catch (Exception e) when (e is TimeoutException or IOException or System.Runtime.InteropServices.COMException) { Tell("The clipboard could not be read. Please try again."); }
    }

    void PrepareDrop()
    {
        DragDrop.SetAllowDrop(_board, true);
        DragDrop.AddDragLeaveHandler(_board, (_, _) => _board.Aim(null));
        DragDrop.AddDragOverHandler(_board, (_, e) =>
        {
            NearDrawer(e.GetPosition(_board), true);
            _board.Aim(e.DataTransfer.Contains(DataFormat.File) ? _board.FolderAt(e.GetPosition(_board)) : null);
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) || e.DataTransfer.Contains(DataFormat.Text) ? DragDropEffects.Copy : DragDropEffects.None;
        });
        DragDrop.AddDropHandler(_board, async (_, e) =>
        {
            FinishEdit(true);
            var p = e.GetPosition(_board); var files = e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).ToList(); var text = e.DataTransfer.TryGetText();
            e.Handled = true; _board.Aim(null); if (files is { Count: > 0 } && _board.FolderAt(p) is { } folder) { Activate(); await PutInto(files, folder); return; }
            if (files is { Count: > 0 } && files.Any(f => f != null)) await AddFiles(files, p);
            else if (text != null) AddText(text, p);
            Activate();
        });
    }
}
