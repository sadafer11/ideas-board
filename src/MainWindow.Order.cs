using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Keeping order: sending notes to another project, tidying up, and more than one board.
public sealed partial class MainWindow
{
    // ---------- send to ----------

    void ShowSend(List<Note> list)
    {
        if (list.Count == 0) return; var from = list[0].Parent; string what = list.Count == 1 ? "“" + Search.TitleOf(list[0]) + "”" : list.Count + " notes";
        var all = new List<Note>(); void Walk(Note n) { foreach (var c in n.Children) { if (list.Contains(c)) continue; if (BoardView.CanHold(c, list)) all.Add(c); if (c.Album == null) Walk(c); } } Walk(_board.Root);
        void Send(Note to)
        {
            CloseSearch(); _board.SendTo(list, to); if (Sets.FolderOf(to) != null) return;
            Tell(what + (list.Count == 1 ? " is" : " are") + " now in “" + (to.Parent == null ? Boards.Open.Name : Search.TitleOf(to)) + "”. Ctrl+Z brings " + (list.Count == 1 ? "it" : "them") + " back.", true);
        }
        ShowList("Send to", "Send " + what + " to…", query =>
        {
            var words = Search.Words(query);
            void Place(Note n) => AddRow(n.Album != null ? "album" : n.IsProject ? "board" : "text", Marked(Search.TitleOf(n), words, 15), null, Search.PathOf(n.Parent), n.IsProject ? Count(n.Children.Count, "item") : "", () => Send(n));
            var fits = all.Where(n => n != from && Search.Has(Search.TitleOf(n), words)).ToList();
            var projects = fits.Where(n => n.IsProject).OrderByDescending(n => n.Modified).Take(30).ToList();
            if (from?.Parent != null && Search.Has(Boards.Open.Name, words)) AddRow("board", Marked(Boards.Open.Name, words, 15), null, null, "", () => Send(_board.Root));
            if (projects.Count > 0) { Heading("Projects"); foreach (var n in projects) Place(n); }
            // A plain note can take something in too, but there are many of them, so only by name.
            var plain = words.Length == 0 ? [] : fits.Where(n => !n.IsProject && n.Title != "").Take(10).ToList();
            if (plain.Count > 0) { Heading("Notes that would become a project"); foreach (var n in plain) Place(n); }
            var boards = Boards.All.Where(b => b != Boards.Open && Search.Has(b.Name, words)).ToList();
            if (boards.Count > 0 && list.All(n => n.Shelf == null)) { Heading("Other boards"); foreach (var b in boards) AddRow("board", Marked(b.Name, words, 15), null, null, "", () => SendAway(list, b)); }
            if (query.Trim() is { Length: > 0 } name) { Heading("New"); AddRow("plus", Marked("New project “" + name + "”", [], 15), null, null, "", () => { CloseSearch(); _board.SendToNew(list, name); }); }
            else if (_rows.Count == 0) Heading("Type a name to make a new project");
        });
    }

    /// Albums to put something in. Films that are in a self-filling album stay there too.
    void ShowAlbums(List<Note> list)
    {
        if (list.Count == 0) return; string what = list.Count == 1 ? "“" + Search.TitleOf(list[0]) + "”" : list.Count + " things"; var from = list[0].Parent;
        var all = new List<Note>(); void Walk(Note n) { foreach (var c in n.Children) { if (list.Contains(c)) continue; if (c.Album == null) Walk(c); else if (c != from && BoardView.CanHold(c, list)) all.Add(c); } } Walk(_board.Root);
        ShowList("Put in an album", "Put " + what + " in an album", query =>
        {
            var words = Search.Words(query); var fits = all.Where(n => Search.Has(Search.TitleOf(n), words)).OrderByDescending(n => n.Modified).ToList(); string name = query.Trim();
            foreach (var n in fits) AddRow("album", Marked(Search.TitleOf(n), words, 15), null, Search.PathOf(n.Parent), Count(n.Children.Count, "item"), () => { CloseSearch(); _board.SendTo(list, n); if (Sets.FolderOf(n) == null) InAlbumNow(list.Count, n); });
            AddRow("plus", Marked(name == "" ? "New album" : "New album “" + name + "”", [], 15), null, null, "", () => { CloseSearch(); _board.NewAlbum(name == "" ? null : name, list); });
        });
    }
    void InAlbumNow(int many, Note album) => Tell((many == 1 ? "It is" : "They are") + " in “" + Search.TitleOf(album) + "” now. Ctrl+Z takes " + (many == 1 ? "it" : "them") + " out again.", true);

    void MovedNow(IReadOnlyList<Note> list, Note? to)
    {
        if (to == null && _board.Current == _board.Root || to != null && Sets.FolderOf(to) != null) return;
        var what = list.Count == 1 ? "“" + Search.TitleOf(list[0]) + "” is" : list.Count + " things are";
        Tell(what + (to == null ? " on the main board now." : " in “" + Search.TitleOf(to) + "” now."), true, ("Go there", () => _board.FlyTo(to ?? _board.Root)));
    }

    void SendAway(List<Note> list, BoardEntry b)
    {
        CloseSearch();
        try { Boards.Send(b, list.Select(BoardView.Copy).ToList()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Tell("Nothing was moved: " + e.Message); return; }
        string what = list.Count == 1 ? "“" + Search.TitleOf(list[0]) + "” is" : list.Count + " notes are";
        _board.Delete(list.Where(n => !BoardView.IsReal(n)).ToList()); Tell(what + " now on the board “" + b.Name + "”.", true);
    }

    // ---------- tidy up ----------

    void ShowTidy(Note board, List<Note>? only, Point? at = null)
    {
        FinishEdit(true); if ((only?.Count ?? board.Children.Count) < 2) { Tell("There is nothing to tidy up here yet.", true); return; }
        if (board.Album != null)
        {
            var rows = new StackPanel { MinWidth = 180 }; var top = Words("Rows by", 12.5, "IbSoft"); top.Margin = new Thickness(13, 6, 0, 4); rows.Children.Add(top);
            foreach (var (key, name) in BoardView.AlbumOrders(board)) rows.Children.Add(Row(name, null, () => { ClosePop(); _board.OrderAlbum(board, key); if (!board.Album.Open) _board.FlyTo(board); }));
            Pop(rows, at is { } q ? q + new Vector(4, 4) : new Point(Bounds.Width / 2, 120), center: at == null); return;
        }
        var menu = new StackPanel { MinWidth = 230 }; var head = Words(only != null ? "Tidy up " + only.Count + " notes" : "Tidy up", 14, "IbInk", Look.Title); head.Margin = new Thickness(13, 7, 0, 5); menu.Children.Add(head);
        for (int i = 0; i < BoardView.Ways.Length; i++) { int way = i; menu.Children.Add(Row(BoardView.Ways[i], null, () => { ClosePop(); _board.Tidy(board, way, only); })); }
        if (only == null)
        {
            var keep = Words("New things find their place", 12.5, "IbSoft"); keep.Margin = new Thickness(13, 9, 0, 4); menu.Children.Add(keep);
            menu.Children.Add(Choice(["When I ask", "By themselves"], board.Tidy ? 1 : 0, i => { ClosePop(); _board.KeepTidy(board, i == 1); }));
        }
        Pop(menu, at is { } p ? p + new Vector(4, 4) : new Point(Bounds.Width / 2, 120), center: at == null);
    }

    // ---------- boards ----------

    void NameBoard() => _name.Text = Boards.All.Count > 1 ? Boards.Open.Name : "Ideas Board";

    /// stay: the panel at the right stays open.
    void OpenBoard(BoardEntry b, bool stay = false)
    {
        if (b == Boards.Open) return;
        FinishEdit(true); ClosePop(); CloseSearch(); CloseLog(); if (!stay) { CloseWeek(); CloseDay(); } CloseWork();
        _board.CancelLift(); _save.Stop(); if (!SaveNow()) return;   // never leave a board that is not saved
        Boards.Choose(b); var file = Store.Load(out var problem); Activity.Load(); Trash.Load();
        int quick = problem == null ? Drawer.TakeInbox(file) : 0; _toolsFor = null; _crumbFor = null; NameBoard(); _board.Show(file); if (quick > 0) { SaveSoon(); Tell(QuickWords, true); } if (problem != null) Tell(problem);
        if (Films.Library.Films.Count > 0) Shelve(false); _board.RefreshFilms(); _board.RefreshUpcoming(); Sync(); _board.Focus(); if (stay) { RefillDays(); LookAcross(RefillDays); }
    }

    void NewBoard()
    {
        string name = "New board"; for (int i = 2; Boards.All.Any(b => b.Name == name); i++) name = "New board " + i;
        try { OpenBoard(Boards.Add(name)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Tell("The board could not be made: " + e.Message); return; }
        ShowBoards(true);
    }

    void ShowBoards() => ShowBoards(false);
    void ShowBoards(bool naming)
    {
        FinishEdit(true); string sure = "?"; var page = new StackPanel { Width = 300, Margin = new Thickness(2) }; TextBox? box = null; bool rename = naming;
        void KeepName() { if (box == null) return; var typed = (box.Text ?? "").Trim(); box = null; if (typed != "" && typed != Boards.Open.Name) { Boards.Rename(Boards.Open, typed); _board.Root.Title = typed; _crumbFor = null; NameBoard(); SaveSoon(); Sync(); } }
        void Fill()
        {
            page.Children.Clear(); box = null;
            foreach (var b in Boards.All)
            {
                bool on = b == Boards.Open; var light = new Avalonia.Controls.Shapes.Ellipse { Width = 9, Height = 9, Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center }.Use(Avalonia.Controls.Shapes.Shape.FillProperty, on ? "IbAccent" : "IbEdge");
                if (on && rename)
                {
                    box = new TextBox { Text = b.Name, FontSize = 14, MaxLength = 40, Padding = new Thickness(11, 8), Margin = new Thickness(0, 1) }; var mine = box; box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; ClosePop(); } };
                    page.Children.Add(new Border { Child = box, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field) }.Use(Border.BackgroundProperty, "IbGround")); Dispatcher.UIThread.Post(() => { mine.Focus(); mine.SelectAll(); }, DispatcherPriority.Input);
                    continue;
                }
                var name = Words(b.Name, 14, "IbInk"); name.TextTrimming = TextTrimming.CharacterEllipsis;
                var go = Btn(new DockPanel { Children = { Docked(light, Dock.Left), name } }, on ? "You are here" : "Open " + b.Name, () => { if (!on) OpenBoard(b); else ClosePop(); });
                go.HorizontalAlignment = HorizontalAlignment.Stretch; go.HorizontalContentAlignment = HorizontalAlignment.Stretch; go.Padding = new Thickness(12, 9);
                Button side = on ? Btn("Rename", "Give this board another name", () => { rename = true; Fill(); })
                    : b.Id == "" ? null! : sure == b.Id ? Strong(Btn("Remove?", "Click again. Its files stay in the data folder", () => { sure = "?"; try { Boards.Remove(b); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Tell("The board could not be removed: " + e.Message); } NameBoard(); Fill(); }))
                    : IconBtn("close", "Remove this board", () => { sure = b.Id; Fill(); });
                var line = new DockPanel(); if (side != null) line.Children.Add(Docked(side, Dock.Right)); line.Children.Add(go); page.Children.Add(line);
            }
            var add = Btn(new DockPanel { Children = { Docked(new Icon("plus", 12, true) { Margin = new Thickness(-1, 0, 10, 0) }, Dock.Left), new TextBlock { Text = "New board" } } }, "A separate board, with its own log and trash", () => { ClosePop(); NewBoard(); });
            add.HorizontalAlignment = HorizontalAlignment.Stretch; add.HorizontalContentAlignment = HorizontalAlignment.Stretch; add.Padding = new Thickness(12, 9); page.Children.Add(add);
            if (Boards.All.Count == 1) { var tip = Words("One board can hold everything. Add another only if you want to keep things apart, like work and home.", 12.5, "IbSoft", Look.Text); tip.TextWrapping = TextWrapping.Wrap; tip.Margin = new Thickness(12, 4, 8, 7); page.Children.Add(tip); }
        }
        Fill(); Pop(page, new Point(14, BarHeight), closed: KeepName);
    }
}
