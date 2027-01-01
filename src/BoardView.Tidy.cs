using Avalonia;

namespace IdeasBoard;

/// Bringing order into a board, and sending notes elsewhere.
public sealed partial class BoardView
{
    public static readonly string[] Ways = ["As they lie now", "By kind", "By color", "By name", "Newest first"];

    /// Something is being written, so notes had better stay where they are.
    public Func<bool>? Writing;

    // ---------- where everything goes ----------

    /// A place for each note: projects first, then the rest in columns; in groups when sorted by kind or color.
    static Dictionary<Note, Point> Arrange(List<Note> list, int way)
    {
        // From top to bottom in bands, then left to right, as one reads.
        double band = Math.Max(120, list.Select(n => n.H).Order().ElementAt(list.Count / 2));
        IEnumerable<Note> sorted = way switch
        {
            3 => list.OrderBy(n => Search.Fold(Search.TitleOf(n)), StringComparer.Ordinal),
            4 => list.OrderByDescending(n => n.Created),
            _ => list.OrderBy(n => Math.Floor(n.Box.Center.Y / band)).ThenBy(n => n.Box.Center.X),
        };
        static int Kind(Note n) => n.IsProject ? 0 : n.IsCard ? 5 : n.Kind switch { ElementKind.Text => 1, ElementKind.Checklist or ElementKind.Roadmap => 2, ElementKind.Image => 3, ElementKind.Link => 4, _ => 6 };
        var groups = (way switch
        {
            1 => sorted.GroupBy(Kind).OrderBy(g => g.Key).Select(g => g.ToList()),
            2 => sorted.GroupBy(n => n.CustomHue is { } h ? 100 + (int)(h / 24) : n.Color).OrderBy(g => g.Key == 0 ? 1000 : g.Key).Select(g => g.ToList()),
            _ => sorted.GroupBy(n => n.IsProject ? 0 : 1).OrderBy(g => g.Key).Select(g => g.ToList()),
        }).ToList();
        var blocks = groups.Select(g => Block(g)).ToList(); var at = new Dictionary<Note, Point>();
        // Groups go next to each other, or below when that would get too wide.
        foreach (var (spot, k) in Rows(blocks.Select(b => b.Size).ToList(), groups.Count > 1 ? 110 : 0, false))
            foreach (var (n, p) in blocks[k].At) at[n] = p + spot;
        return at;
    }

    static (Size Size, Dictionary<Note, Point> At) Block(List<Note> list)
    {
        var at = new Dictionary<Note, Point>(); double narrow = list.Min(n => n.W), wide = list.Max(n => n.W);
        if (!list.Any(n => n.IsProject) && wide <= narrow * 1.6 && list.Count > 3)
        {   // Notes of about one width: columns, each new note under the shortest one.
            const double gapX = 44, gapY = 38; double area = list.Sum(n => (n.H + gapY) * (wide + gapX));
            int columns = Math.Clamp((int)Math.Round(Math.Sqrt(area * 1.6) / (wide + gapX)), 1, list.Count); var high = new double[columns];
            foreach (var n in list) { int c = 0; for (int i = 1; i < columns; i++) if (high[i] < high[c] - 1) c = i; at[n] = new Point(c * (wide + gapX), high[c]); high[c] += n.H + gapY; }
            return (new Size(columns * (wide + gapX) - gapX, high.Max() - gapY), at);
        }
        foreach (var (spot, k) in Rows(list.Select(n => new Size(n.W, n.H)).ToList(), 46, true)) at[list[k]] = new Point(spot.X, spot.Y);
        return (new Size(at.Max(p => p.Value.X + p.Key.W), at.Max(p => p.Value.Y + p.Key.H)), at);
    }

    /// Boxes in rows, together about as wide as a window. middle: line up the middles of each row.
    static List<(Vector Spot, int Index)> Rows(List<Size> boxes, double gap, bool middle)
    {
        double most = Math.Max(boxes.Max(b => b.Width), Math.Sqrt(boxes.Sum(b => (b.Width + gap) * (b.Height + gap)) * 1.75)); var spots = new List<(Vector, int)>();
        double y = 0; for (int i = 0; i < boxes.Count;)
        {
            int from = i; double x = 0; while (i < boxes.Count && (i == from || x + boxes[i].Width <= most)) x += boxes[i++].Width + gap;
            double high = boxes.Skip(from).Take(i - from).Max(b => b.Height); x = 0;
            for (int k = from; k < i; k++) { spots.Add((new Vector(x, y + (middle ? (high - boxes[k].Height) / 2 : 0)), k)); x += boxes[k].Width + gap; }
            y += high + gap;
        }
        return spots;
    }

    // ---------- moving there ----------

    List<(Note N, Point From, Point To)>? _slide; double _slideAt; const double SlideSeconds = 0.42;

    /// Arranges a whole board, or only some of the notes on the current one.
    public void Tidy(Note board, int way, IReadOnlyList<Note>? only = null)
    {
        if (Busy || board.Album != null) return;
        var list = (only ?? board.Children).ToList(); if (list.Count < 2) return;
        Push(Snapshot()); Slide(board, list, way, only != null, true); Activity.Add("edited", board.Parent == null ? list[0] : board);
    }

    /// Notes that are added to such a board, or change their size, get their place by themselves.
    public void KeepTidy(Note board, bool on) { if (board.Album != null) return; Push(Snapshot()); board.Tidy = on; Changed(board); if (on && board.Children.Count > 1) Slide(board, board.Children.ToList(), 0, false, true); }

    void Slide(Note board, List<Note> list, int way, bool part, bool look)
    {
        double x0 = list.Min(n => n.X), y0 = list.Min(n => n.Y); var to = Arrange(list, way);
        if (part)
        {   // The rest of the board stays: find the nearest place where the new arrangement fits.
            var whole = new Note { W = to.Max(p => p.Value.X + p.Key.W), H = to.Max(p => p.Value.Y + p.Key.H) };
            var others = new Note(); others.Children.AddRange(board.Children.Where(c => !list.Contains(c))); (x0, y0) = Beside(others, whole, x0, y0);
        }
        var moves = list.Select(n => (n, new Point(n.X, n.Y), to[n] + new Vector(x0, y0))).Where(m => Math.Abs(m.Item2.X - m.Item3.X) + Math.Abs(m.Item2.Y - m.Item3.Y) > 0.5).ToList();
        if (moves.Count == 0) return;
        foreach (var (n, _, p) in moves) { n.X = p.X; n.Y = p.Y; }
        if (!part && board.Parent != null) board.Frame(); else board.Refit();
        if (board == Current) { board.VK = board.K; board.VIX = board.IX; board.VIY = board.IY; }   // nothing jumps: one is inside
        if (look && board == Current && !part) Fly(FitCamera(board), null);
        Changed(board);
        foreach (var (n, p, _) in moves) { n.X = p.X; n.Y = p.Y; }
        _slide = moves; _slideAt = Now; Wake();
    }

    bool SlideOn()
    {
        if (_slide is not { } all) return false;
        double t = Math.Clamp((Now - _slideAt) / SlideSeconds, 0, 1), e = 1 - Math.Pow(1 - t, 3);
        foreach (var (n, from, to) in all) { n.X = from.X + (to.X - from.X) * e; n.Y = from.Y + (to.Y - from.Y) * e; }
        if (t < 1) return true;
        EndSlide(); return false;
    }
    public void EndSlide() { if (_slide is not { } all) return; _slide = null; foreach (var (n, _, to) in all) { n.X = to.X; n.Y = to.Y; } }

    readonly HashSet<string> _untidy = new(); bool _tidying;
    /// A little after a change, boards that keep themselves tidy do so.
    void TidySoon(Note changed)
    {
        for (var b = changed; b != null; b = b.Parent) if (b.Tidy) _untidy.Add(b.Id);
        if (Current.Tidy) _untidy.Add(Current.Id);
        if (_untidy.Count > 0 && !_tidying) { _tidying = true; Avalonia.Threading.DispatcherTimer.RunOnce(TidyNow, TimeSpan.FromMilliseconds(350)); }
    }
    void TidyNow()
    {
        if (Busy || _press != Press.None || Writing?.Invoke() == true) { Avalonia.Threading.DispatcherTimer.RunOnce(TidyNow, TimeSpan.FromMilliseconds(350)); return; }
        _tidying = false; var boards = _untidy.Select(id => id == Root.Id ? Root : Root.Find(id)).OfType<Note>().Where(b => b.Tidy && b.Children.Count > 1).ToList(); _untidy.Clear();
        // One at a time: moving takes a moment, and the others follow after it.
        if (boards.Count == 0) return;
        _quiet = true; try { Slide(boards[0], boards[0].Children.ToList(), 0, false, false); } finally { _quiet = false; }
        foreach (var b in boards.Skip(1)) TidySoon(b);
    }
    bool _quiet;

    // ---------- sending ----------

    /// Puts notes into another project or on the main board. The view stays where it is.
    public void SendTo(IReadOnlyList<Note> list, Note target)
    {
        list = Reals(list); if (Busy || !CanHold(target, list)) return; if (IsFolder(target)) { FilesDropped?.Invoke(list, target); return; }
        list = list.Where(n => n.Parent != null && n.Parent != target && !Within(target, n)).ToList(); if (list.Count == 0) return;
        Push(Snapshot()); Selected = null;
        list = list.Select(Take).ToList();
        if (target.Parent != null && !target.IsProject) { var first = list[0]; first.X = first.Y = 0; AddTo(target, first); PutBelow(target, list.Skip(1).ToList(), false); } else PutBelow(target, list, false);
        foreach (var n in list) { Activity.Add("moved", n); n.Modified = DateTimeOffset.Now; }
        Changed(target); if (_untidy.Count == 0) ViewChanged?.Invoke();
    }
    /// The same, into a new project beside where they are.
    public void SendToNew(IReadOnlyList<Note> list, string name)
    {
        list = Reals(list); if (Busy || list.Count == 0 || list[0].Parent is not { } board) return;
        // From an album, the new project lies on the board around it.
        if (board.Album != null) { var a = board; while (a.Parent!.Album != null) a = a.Parent; board = a.Parent!; Push(Snapshot()); var at = a.Box; list = list.Select(Take).ToList(); CloseAlbum(a, false); foreach (var n in list) { n.X = at.X; n.Y = at.Bottom + 40; } _undo.RemoveAt(_undo.Count - 1); foreach (var n in list) n.Parent = null; }
        Push(Snapshot()); double x = list.Min(n => n.X), y = list.Min(n => n.Y); Selected = null;
        var into = new Note { Title = name, Appear = 0.6, Parent = board }; foreach (var n in list) if (n.Parent != null) Leave(n.Parent, n);
        Measure(into); (into.X, into.Y) = Beside(board, into, x, y); AddTo(board, into);
        PutBelow(into, list, false); into.Frame(); into.MakeRoom(); into.VK = into.K; into.VIX = into.IX; into.VIY = into.IY;
        Activity.Add("created", into); foreach (var n in list) Activity.Add("moved", n);
        if (board == Current) Selected = into; Changed(into);
    }
    /// Puts new notes in a project without going there: "" is the main board, null (or a project that is gone) the quick notes.
    public Note Capture(IReadOnlyList<Note> list, string? into)
    {
        CancelLift(); CancelArrow(); EndSlide(); _fly = null; _resizing = null; Push(Snapshot());
        var target = into == "" ? Root : into != null && Root.Find(into) is { Holds: true, IsAuto: false } t ? t : File.Inbox != null && Root.Find(File.Inbox) is { Holds: true, IsAuto: false } i ? i : null; bool made = target == null; Rect spot = default;
        if (target == null)
        {
            target = new Note { Title = "Quick notes", Color = 7, Appear = 0.6, Parent = Root, Tidy = true }; File.Inbox = target.Id; double x = 0, y = 0; if (Root.ContentBounds() is { } b) { x = b.x0; y = b.y1 + 60; }
            var z = Shapes.Fit(target.Form, Note.NewCircle, Note.NewCircle, true); target.W = z.Width; target.H = z.Height; (x, y) = Beside(Root, target, x, y); spot = new Rect(x, y, z.Width, z.Height);
            target.W = Note.DefaultW; target.X = x; target.Y = y; Measure(target); AddTo(Root, target);
        }
        foreach (var n in list) { Measure(n); n.Appear = 0.6; }
        PutBelow(target, list); foreach (var n in list) { n.FitPicture(); Activity.Add("created", n); }
        if (made) { target.SetBox(spot); target.Frame(); target.VK = target.K; target.VIX = target.IX; target.VIY = target.IY; } else if (target.Parent != null && target.Children.Count == list.Count) { target.Frame(); target.MakeRoom(); }
        Changed(target); if (list.Count > 0 && target.Tidy) TidySoon(list[0]);
        return target;
    }
    public static bool Within(Note n, Note outer) { for (var p = n; p != null; p = p.Parent) if (p == outer) return true; return false; }

    /// Lays notes beside or below what a board holds, whichever keeps it closer to the shape of a window.
    public static void PutBelow(Note board, IReadOnlyList<Note> list, bool measure = true)
    {
        if (list.Count == 0) return;
        if (board.Album != null) { foreach (var n in list.Reverse()) { MeasureAll(n); n.Parent = board; Measure(n); board.Add(n); n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY; } return; }
        if (measure) foreach (var n in list) MeasureAll(n);
        foreach (var n in list) { n.Parent = board; Measure(n); }
        // Films go on in the rows that are there.
        if (list.All(n => n.IsCard) && board.Children.Count > 0 && board.Children.All(c => c.IsCard)) { PlaceInRows(board, list.ToList()); foreach (var n in list) board.Add(n); return; }
        var spots = list.Count == 1 ? new Dictionary<Note, Point> { [list[0]] = default } : Block(list.ToList()).At; double x = 0, y = 0;
        if (board.ContentBounds() is { } b) { double w = b.x1 - b.x0, h = b.y1 - b.y0; (x, y) = w > h * 1.5 ? (b.x0, b.y1 + 60) : (b.x1 + 60, b.y0); }
        foreach (var n in list) { (n.X, n.Y) = Beside(board, n, x + spots[n].X, y + spots[n].Y); board.Add(n); n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY; }
    }

    // ---------- films together ----------

    /// Everything about films in one project on the main board. The first time, shelves and loose film cards there move into it.
    public Note FilmsProject()
    {
        if (ShelfOf(Films.Group) is { } there) return there;
        var all = Root.Children.Where(n => n.Shelf?.Of is Films.Watched or Films.Watchlist).ToList(); var loose = Root.Children.Where(n => n.Film != null).ToList();
        var box = new Note { Title = "Films", Color = 4, Shelf = new ShelfInfo { Of = Films.Group }, W = 460, H = 460, Appear = 0.6 };
        double x = 0, y = -230; if (all.Count > 0) { x = all[0].X; y = all[0].Y; } else if (Root.ContentBounds() is { } b) { x = b.x1 + 60; y = (b.y0 + b.y1) / 2 - 230; }
        foreach (var n in all.Concat(loose)) Root.Children.Remove(n);
        box.Parent = Root; Measure(box); (box.X, box.Y) = Beside(Root, box, x, y);
        double at = 0; foreach (var s in all.OrderBy(s => s.Shelf!.Of == Films.Watchlist ? 0 : 1)) { s.X = at; s.Y = 0; Into(box, s); at = s.X + s.W + 60; }
        if (loose.Count > 0) PutBelow(box, loose);
        Root.Children.Add(box); box.Reshape(); box.VK = box.K; box.VIX = box.IX; box.VIY = box.IY;
        Activity.Add("created", box); Changed(box);
        return box;
    }

    /// The two sets of films that fill themselves are albums, side by side. Shelves from before are turned into them.
    public void AlbumsOfFilms()
    {
        if (ShelfOf(Films.Group) is not { } group) return;
        var old = group.Children.Where(c => c.Shelf?.Of is Films.Watched or Films.Watchlist && c.Album == null).ToList(); if (old.Count == 0) return;
        foreach (var s in old) MakeAlbum(s, s.Shelf!.Of == Films.Watched ? "year" : "");
        var all = group.Children.Where(c => c.IsAuto).OrderBy(c => c.Shelf!.Of == Films.Watched ? 0 : 1).ToList(); double x = all.Min(c => c.X), y = all.Min(c => c.Y);
        foreach (var a in all) { a.X = -1e6; a.Y = 0; } foreach (var a in all) { (a.X, a.Y) = Beside(group, a, x, y); x = a.X + a.W + 40; }
        group.Frame(); group.VK = group.K; group.VIX = group.IX; group.VIY = group.IY; Changed(group);
    }

    /// Cards of films that are no longer on the watchlist leave its shelf, into the trash.
    public void SyncWatchlist()
    {
        if (ShelfOf(Films.Watchlist) is not { } shelf || Films.Library.Films.Count == 0) return;
        var keys = Films.Keyed().Where(f => !f.Film.OnWatchlist).ToDictionary(f => f.Film, f => f.Key);
        var gone = shelf.Children.Where(c => c.Film != null && Films.Of(c) is { } f && keys.ContainsKey(f)).ToList(); if (gone.Count == 0) return;
        foreach (var c in gone) { shelf.Shelf!.Had.Remove(keys[Films.Of(c)!]); Trash.Add(c); Leave(shelf, c); }
        if (gone.Contains(_selected!)) Selected = null; _hover = null; Changed(shelf);
    }
    /// A film that was taken off its shelf by hand may come back.
    public void ForgetHad(Film f) { if (Films.Keyed().Find(k => k.Film == f) is { Key: { } key }) ShelfOf(Films.Watchlist)?.Shelf!.Had.Remove(key); }

    static void Into(Note box, Note n) { double x = n.X, y = n.Y; box.Add(n); n.X = x; n.Y = y; n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY; }

    // ---------- outlines ----------

    /// The usual outline was changed while this board was closed.
    static void CatchUp(BoardFile file) { if (file.Shape == Settings.Now.Shape) return; file.Shape = Settings.Now.Shape; ReshapeUsual(file.Root); }
    static void ReshapeUsual(Note root) { foreach (var n in root.Children) if (n.Shape == null && n.IsProject && n.Album == null) { n.Reshape(); n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY; Forget(n); } }

    /// Another usual outline for the projects on the main board. Those with one of their own keep it.
    public void UseShape(Shape f)
    {
        if (Settings.Now.Shape == f || Busy) return;
        while (_opens.Count > 0) CloseAlbum(_opens[0], false);
        Settings.Now.Shape = f; CatchUp(File); MeasureAll(Root); if (Current != Root) FlyTo(Current); Wake();
    }

    public void SetShape(IReadOnlyList<Note> list, Shape f)
    {
        list = list.Where(n => n.IsProject && n.Album == null && n.Form != f).ToList(); if (Busy || list.Count == 0) return;
        Push(Snapshot());
        foreach (var n in list)
        {
            n.Shape = null; if (n.Form != f) n.Shape = f;
            n.Reshape(); n.MakeRoom(); n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY; Forget(n); Activity.Add("edited", n);
        }
        Changed(list[0]);
    }

    // ---------- another board ----------

    /// Shows another board. What could be undone on the one before is forgotten.
    public void Show(BoardFile file)
    {
        CancelLift(); CancelArrow(); EndSlide(); _fly = null; _zoomLeft = 0; _hover = null; _after = null; _arrow = null; _press = Press.None; _undo.Clear(); _redo.Clear(); _untidy.Clear();
        _opens.Clear(); _shown.Clear(); File = file; Selected = null; Note.CountVersion++; MeasureAll(file.Root); CatchUp(file); file.Version = 3; _smartAt = -1; FillSmart(); _cam = new Camera(file.Root, 1, FW / 2, VH / 2);
        if (file.View is { } v && file.Root.Find(v.BoardId) is { } b && double.IsFinite(v.Scale) && v.Scale > 0) { OpenPath(b); foreach (var a in _opens) a.Album!.Shown = 1; SetCam(new Camera(b, v.Scale, FW / 2 - v.CenterX * v.Scale, VH / 2 - v.CenterY * v.Scale)); }
        else SetCam(FitCamera(file.Root));
        // It comes a little closer, so that one sees the board change.
        var to = _cam; _cam = _cam.ZoomAt(FW / 2, VH / 2, 0.86); Fly(to, null); Wake();
    }
}
