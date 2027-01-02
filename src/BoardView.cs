using SkiaSharp;
using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

public sealed class TextCache
{
    public TextLayout? Title, Body;
    public (string, string, double, bool, bool, int, int, int, double, string?) Key;
    public List<(TextLayout Text, double Y, bool Done)> Rows = new();
    public List<(TextLayout Name, TextLayout Count, double Y, double Part)> Bars = new();
    public TextLayout? Side, Extra, Due, Tags; public double DueY, TagsY; public List<(int From, int Length, string Tag)>? TagParts; public double PicH, Left, BodyY, ExtraX, ExtraY;
    public List<Rich.Run>? Links;
    // A table: its words, and where its columns and rows begin and end.
    public readonly List<(TextLayout Text, double X, double Y)> Cells = new(); public List<double> Across = new(), Down = new(); public bool Summed;
    public double Width, Height;          // of the whole block, in the note's own units
    // Where a project's name stands inside it: a free spot, as near to the middle as possible.
    public long SpotKey; public Point Spot, ShownSpot; public bool SpotKnown;
}

/// Draws the whole tree of boards as one continuous space and handles the mouse.
public sealed partial class BoardView : Control
{
    const double Pad = 8, LedRoom = 16, NoteCap = 1.5, ProjectCap = 1.7, EnterAt = 0.62, LeaveAt = 0.5, MaxOpenZoom = 2.5;
    static readonly Typeface TitleFace = new(Look.Title), TextFace = new(Look.Text);

    public BoardFile File { get; private set; }
    Camera _cam;
    public Note Root => File.Root;
    public Note Current => _cam.Board;
    /// The one note that is selected, or the first of several.
    public Note? Selected { get => _selected; private set { _selected = value; _others.Clear(); } }
    Note? _selected; readonly List<Note> _others = new();
    public List<Note> Picked => _selected == null ? [] : [_selected, .. _others];
    bool IsPicked(Note n) => n == _selected || _others.Contains(n);
    public bool Busy => _fly != null || _lift != null || _resizing != null || _slide != null;

    public event Action? ViewChanged;        // camera, selection or board changed
    public event Action? ContentChanged;     // something worth saving
    public event Action<Note, bool>? EditRequested;

    (Camera from, Camera to, double start, double length)? _fly;
    double _zoomLeft; Point _zoomAt;
    bool _ticking; double _last;
    static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    bool _placed, _pointerHere; Point _glow; double _glowPower;
    readonly List<string> _undo = new(), _redo = new();

    // mouse state
    enum Press { None, Pan, Note, Resize, Frame, Arrow, Shelf, Draw, Mark }
    Press _press; Point _pressAt, _mouse; Note? _pressNote, _hover, _resizing;
    sealed class Lift { public required Note N; public required Note From; public double GX, GY, Scale, SX, SY; public required List<(Note N, int Index, double X, double Y)> All; public Note? Over; public double OverSince; public bool Into, Out, New, Drawer; public MapSpot? Map; public required string Before; }
    Lift? _lift;
    string? _resizeBefore; Rect _resizeStart;

    public BoardView(BoardFile file)
    {
        File = file; _cam = new Camera(file.Root, 1, 0, 0);
        Focusable = true; ClipToBounds = true;
        MeasureAll(file.Root);
        if (file.Version < 2) { file.Root.UpgradeFromBoxes(); file.View = null; }
        file.Version = 3;
        if (Settings.Now.StartOnMain) file.View = null;
        CatchUp(file);
        Pictures.Loaded += Wake;
    }

    double VW => Math.Max(1, Bounds.Width);
    /// Where the free part ends: a panel at the right side may lie over the rest. CX is the middle of what is free.
    public double Free => VW - _side > 420 ? VW - _side : VW;
    double FW => Free - Lead; double Lead => Free - _left > 420 ? _left : 0; double CX => Lead + FW / 2;
    double _side, _left;
    /// A panel opens or closes at the right side.
    public double Side { get => _side; set => MakeRoom(_left, value); }
    /// The drawer, at the left side.
    public double Left { get => _left; set => MakeRoom(value, _side); }
    /// What was seen as a whole is seen as a whole again; else the view moves along.
    void MakeRoom(double left, double side)
    {
        if (_side == side && _left == left) return; if (!_placed || VW < 11) { (_left, _side) = (left, side); SizeAlbums(); return; }
        EndSlide(); var c = _fly?.to ?? _cam; var fit = FitCamera(c.Board).RelativeTo(c.Board); double was = FW, at = CX, mid = (at - c.TX) / c.S, mid2 = (at - fit.TX) / fit.S;
        bool whole = Math.Abs(c.S / fit.S - 1) < 0.03 && Math.Abs(mid - mid2) * c.S < 24; (_left, _side) = (left, side); if (FW == was && CX == at) return; SizeAlbums();
        var keep = Selected; Fly(whole ? FitCamera(c.Board) : c with { TX = c.TX + CX - at }, keep); Selected = keep;
    }
    double VH => Math.Max(1, Bounds.Height);

    /// How large the app's own buttons and words are. The board lies in the same frame as they do, so it takes that back: notes stay as large as they were.
    public double Unit { get; private set; } = 1; (double S, double X, double Y, bool Whole)? _resized;
    public void SetUnit(double unit)
    {
        if (unit == Unit) return; double by = Unit / unit; Unit = unit; if (!_placed || VW < 11) return;
        EndSlide(); var c = _fly?.to ?? _cam; var fit = FitCamera(c.Board).RelativeTo(c.Board); double x = (CX - c.TX) / c.S, y = (VH / 2 - c.TY) / c.S, x2 = (CX - fit.TX) / fit.S;
        _resized = (c.S * by, x, y, c.Board.Album != null || Math.Abs(c.S / fit.S - 1) < 0.03 && Math.Abs(x - x2) * c.S < 24);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e); if (VW > 10) SizeAlbums();
        if (!_placed && VW > 10)
        {
            _placed = true;
            if (File.View is { } v && Root.Find(v.BoardId) is { } b && double.IsFinite(v.Scale) && v.Scale > 0)
            {
                OpenPath(b); foreach (var a in _opens) a.Album!.Shown = 1;
                double at = v.Scale / Unit; SetCam(new Camera(b, at, CX - v.CenterX * at, VH / 2 - v.CenterY * at));
            }
            else SetCam(FitCamera(Root));
        }
        else if (_placed && e.PreviousSize.Width > 1)
        {
            _fly = null; if (_resized is { } r) { _resized = null; SetCam(r.Whole ? FitCamera(_cam.Board).RelativeTo(_cam.Board) : new Camera(_cam.Board, r.S, CX - r.X * r.S, VH / 2 - r.Y * r.S)); return; }
            SetCam(_cam with { TX = _cam.TX + (VW - e.PreviousSize.Width) / 2, TY = _cam.TY + (VH - e.PreviousSize.Height) / 2 });
        }
    }

    public void RememberView()
    {
        if (!_placed) return;
        EndSlide();
        // If the app closes mid-flight, remember where the flight was going.
        var c = _fly?.to ?? _cam; while (c.Board.Guest) c = c.ToParent();
        File.View = new SavedView { BoardId = c.Board.Id, Scale = c.S * Unit, CenterX = (CX - c.TX) / c.S, CenterY = (VH / 2 - c.TY) / c.S };
    }

    // ---------- geometry ----------

    static Rect CardRect(Note n, in Camera parent) =>
        new(parent.TX + parent.S * n.X, parent.TY + parent.S * n.Y, n.W * parent.S, n.H * parent.S);

    static Rect AreaRect(Note n, in Camera parent) { var a = n.Area; return new(parent.TX + parent.S * a.X, parent.TY + parent.S * a.Y, a.Width * parent.S, a.Height * parent.S); }

    /// Where a note is on screen, from any depth.
    public Rect ScreenRect(Note n) => n.Parent == null ? new Rect(0, 0, VW, VH) : CardRect(n, _cam.RelativeTo(n.Parent));

    /// 1 when a note is as large as it gets on going inside it.
    const double TopRoom = 70, BottomRoom = 82;
    double Coverage(Rect r) => Math.Max(r.Width / Math.Max(1, FW - 56), r.Height / Math.Max(1, VH - TopRoom - BottomRoom));
    bool Fills(Rect r, double at) => Coverage(r) >= at && r.Contains(new Point(CX, VH / 2));

    /// Decides which board you are "in": the deepest note that fills most of the window.
    void SetCam(Camera c)
    {
        while (c.Board.Parent != null)
        {
            var up = c.ToParent();
            // An open album stays the board one is in for as long as it can be seen well.
            if (c.Board.Album != null ? _opens.Contains(c.Board) && Coverage(AreaRect(c.Board, up)) > 0.3 && AreaRect(c.Board, up).Intersects(new Rect(Lead + 40, TopRoom, FW - 80, VH - TopRoom - BottomRoom)) : Fills(Room(c.Board, up), LeaveAt)) break;
            c = up;
        }
        for (bool again = true; again;)
        {
            again = false;
            for (int i = c.Board.Children.Count - 1; i >= 0; i--)
            {
                var k = c.Board.Children[i];
                if (!k.Holds || k.Album != null || !Fills(AreaRect(k, c), EnterAt)) continue;
                c = c.ToChild(k); again = true; break;
            }
        }
        if (c.Board != _cam.Board && Selected != null && Selected.Parent != c.Board) Selected = null;
        _cam = c; CloseLeft();
        Redraw();
        ViewChanged?.Invoke();
    }

    public Camera FitCamera(Note n)
    {
        const double top = TopRoom, side = 28, bottom = BottomRoom;
        double w = FW - side * 2, h = VH - top - bottom;
        if (n.Parent == null)
        {
            if ((n.ContentBounds() ?? MarkBounds(n)) is not { } b) return new Camera(n, 1, CX, VH / 2);
            double s = Math.Min(1.25, Math.Min(w / (b.x1 - b.x0 + 60), h / (b.y1 - b.y0 + 60)));
            return new Camera(n, s, CX - s * (b.x0 + b.x1) / 2, top + h / 2 - s * (b.y0 + b.y1) / 2);
        }
        if (n.Album is { } album)
        {
            // A page lies between the bars of the window, as wide as the page of a playlist.
            if (album.Open) { var page = n.Area; double wide = PageWide / page.Width; return new Camera(n.Parent, wide, CX - wide * page.Center.X, PageTop - wide * page.Y).ToChild(n); }
            var o = n.Box; double f = Math.Min(1.25, h / o.Height), high = o.Height * f;
            return new Camera(n.Parent, f, CX - f * o.Center.X, top + Math.Max(0, h - high) / 2 - f * o.Y);
        }
        if (!n.Holds)
        {   // Pictures fill the window; other elements come close enough to read.
            var p = n.Kind == ElementKind.Image ? FullPicture(n, n.Box) : n.Box; double k = Math.Min(w / p.Width, h / p.Height);
            if (n.Kind != ElementKind.Image) k = Math.Min(k, 1.6);
            return new Camera(n.Parent, k, CX - k * p.Center.X, top + h / 2 - k * p.Center.Y);
        }
        var a = n.Area; double z = Math.Min(w / a.Width, h / a.Height);
        return new Camera(n.Parent, z, CX - z * a.Center.X, top + h / 2 - z * a.Center.Y).ToChild(n);
    }

    public void FlyTo(Note n)
    {
        if (_lift != null) return; Passed(n);
        if (n.Parent != null && Known(n.Id) == n) { if (n.Album is { Open: false }) _openedAt = Now; OpenPath(n); }
        Fly(FitCamera(n), null);
    }

    /// Goes to a note wherever it is, and selects it.
    public void Reveal(Note n)
    {
        if (n.Parent is not { } board) { FlyTo(n); return; }
        OpenPath(board); if (board.Album != null) { Fly(ViewOf(n), n); return; }
        var cam = FitCamera(board);
        if (cam.Board != board) cam = cam.RelativeTo(board);
        // On a very large board, come closer than the whole board, until the note can be read.
        double want = n.IsProject ? 0.6 : 0.8;
        if (cam.S < want) { var c = n.Box.Center; cam = new Camera(board, want, CX - want * c.X, VH / 2 - want * c.Y); }
        Fly(cam, n);
    }

    Note? _after, _goal;
    void Fly(Camera to, Note? select)
    {
        if (_lift != null) return;
        _goal = to.Board;
        // Work relative to the deeper of the two boards, where numbers stay small.
        var deep = to.Board.Depth > _cam.Board.Depth ? to.Board : _cam.Board;
        var from = _cam.RelativeTo(deep); to = to.RelativeTo(deep);
        _zoomLeft = 0;
        _fly = (from, to, Now, Look.ZoomSeconds);
        Selected = null; _after = select;
        Wake();
    }

    /// Adds a note. When that makes the board you are in grow, and you were looking at all of it,
    /// the view eases back to show all of it again, title included.
    void AddTo(Note board, Note n)
    {
        double k = board.K;
        bool whole = board == Current && board.Parent != null && new Rect(-8, -8, VW + 16, VH + 16).Contains(AreaRect(board, _cam.RelativeTo(board.Parent)));
        bool first = !board.IsProject && board.Parent != null;
        board.Add(n);
        if (first) board.MakeRoom();
        if (!whole || board.K == k) return;
        var shown = (board.VK, board.VIX, board.VIY);
        (board.VK, board.VIX, board.VIY) = (board.K, board.IX, board.IY);
        var to = FitCamera(board);
        (board.VK, board.VIX, board.VIY) = shown;
        _goal = board; _zoomLeft = 0; _fly = (_cam, to, Now, Look.ZoomSeconds);
    }

    public string ZoomPercent => Math.Round(_cam.S * Unit * 100) + "%";

    public void ZoomOut() { if (_fly != null && _goal is { Parent: { } from } g && g != Current && Within(g, Current) && Known(g.Id) == g) FlyTo(from); else if (Current.Album != null && _opens.Contains(Current)) CloseAlbum(Current, true); else if (Current.Parent != null) FlyTo(Current.Parent); else FlyTo(Root); }

    // ---------- animation ----------

    void Wake()
    {
        Redraw();
        if (_ticking || TopLevel.GetTopLevel(this) is not { } window) return;
        _ticking = true; _last = Now;
        window.RequestAnimationFrame(Tick);
    }

    void Tick(TimeSpan _)
    {
        double now = Now, dt = Math.Min(0.05, now - _last); _last = now;
        bool more = false;
        if (_fly is { } f)
        {
            double t = Math.Clamp((now - f.start) / f.length, 0, 1);
            double e = 1 - Math.Pow(1 - t, 3);
            if (t >= 1) _fly = null; else more = true;
            SetCam(Camera.Between(f.from, f.to, e));
            // An album is a place one goes to on purpose: coming from another project, one is in it on arrival.
            if (t >= 1 && _goal is { Album: not null } g && g != Current && _opens.Contains(g) && _opens[^1] == g) SetCam(_cam.RelativeTo(g));
            // Going somewhere else on purpose, like to the main board, leaves nothing open behind.
            if (t >= 1 && _goal is { } there && _opens.Count > 0 && !Within(there, _opens[0])) CloseAlbum(_opens[0], false);
            if (t >= 1 && _after is { } a) { _after = null; if (a.Parent == Current) Select(a); }
            if (t >= 1) Been();
        }
        else if (_zoomLeft != 0)
        {
            double step = _zoomLeft * (1 - Math.Exp(-dt * 20));
            if (Math.Abs(_zoomLeft - step) < 0.0015) step = _zoomLeft;
            _zoomLeft -= step;
            ApplyZoom(step);
            more |= _zoomLeft != 0;
        }
        else more |= RollOn(dt);
        more |= SlideOn(); more |= EaseAlbums(1 - Math.Exp(-dt * 14));
        if (_lift is { } l)
        {
            UpdateLiftTarget(now);
            double want = l.Map != null ? Math.Min(_cam.S, l.Map.Scale) : l.Into && l.Over != null ? _cam.ToChild(l.Over).S : _cam.S;
            l.Scale *= Math.Pow(want / l.Scale, 1 - Math.Exp(-dt * 18));
            more = true;
        }
        Stayed(now);
        double near = 1 - Math.Exp(-dt * 14), power = _pointerHere ? 1 : 0;
        if (_glowPower < 0.01 || Look.Glass) _glow = _mouse; if (Look.Glass) _glowPower = power;
        _glow += (_mouse - _glow) * near; _glowPower += (power - _glowPower) * near;
        if (Math.Abs(_mouse.X - _glow.X) + Math.Abs(_mouse.Y - _glow.Y) > 0.3 || Math.Abs(power - _glowPower) > 0.01) more = true;
        else { _glow = _mouse; _glowPower = power; }
        more |= Ease(Root, 1 - Math.Exp(-dt * 16));
        Redraw(); Stepped?.Invoke();
        if (more) TopLevel.GetTopLevel(this)?.RequestAnimationFrame(Tick);
        else { _ticking = false; Been(); ViewChanged?.Invoke(); }
    }

    /// The board has moved a little, or something on it has.
    public event Action? Stepped;

    static bool EaseIn(Note n, double a) { if (n.Appear >= 1) return false; n.Appear += (1 - n.Appear) * a; if (n.Appear > 0.995) n.Appear = 1; return true; }
    bool Ease(Note n, double a)
    {
        bool more = false;
        if (n.Kind == ElementKind.Image)
        {
            double want = Settings.Now.PicturesInColor || IsPicked(n) || n == _hover || Held(n) ? 1 : 0;
            if (Math.Abs(n.Color01 - want) > 0.01) { n.Color01 += (want - n.Color01) * a * 0.6; more = true; } else n.Color01 = want;
        }
        if (n.Album is { } pile)
        {
            double want = n == _hover ? 1 : 0; if (Math.Abs(pile.Fan - want) > 0.01) { pile.Fan += (want - pile.Fan) * a * 0.7; more = true; } else pile.Fan = want;
            if (!pile.Open && pile.Shown == 0) return more | EaseIn(n, a);
        }
        if (n.VK != n.K || n.VIX != n.IX || n.VIY != n.IY)
        {
            n.VK += (n.K - n.VK) * a; n.VIX += (n.IX - n.VIX) * a; n.VIY += (n.IY - n.VIY) * a;
            if (Math.Abs(n.VK / n.K - 1) < 0.001 && Math.Abs(n.VIX - n.IX) + Math.Abs(n.VIY - n.IY) < 0.2) { n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY; }
            else more = true;
        }
        if (n.Text is { SpotKnown: true } t && t.ShownSpot != t.Spot)
        {
            t.ShownSpot += (t.Spot - t.ShownSpot) * (a * 0.7);
            if (Math.Abs(t.Spot.X - t.ShownSpot.X) + Math.Abs(t.Spot.Y - t.ShownSpot.Y) < 0.1) t.ShownSpot = t.Spot; else more = true;
        }
        if (n.Appear < 1) { n.Appear += (1 - n.Appear) * a; if (n.Appear > 0.995) n.Appear = 1; else more = true; }
        foreach (var c in n.Children) more |= Ease(c, a);
        return more;
    }

    void ApplyZoom(double logStep)
    {
        double f = Math.Exp(logStep);
        var under = f > 1 ? UnderMouse(_zoomAt) : null;
        if (f > 1 && under is { Kind: ElementKind.Image })
        {
            // As far as it fills the window. To look closer there is the photo viewer, which has a zoom of its own.
            double most = Math.Max(MaxOpenZoom, _cam.S / Math.Max(1e-9, Coverage(FullPicture(under, CardRect(under, _cam)))));
            if (_cam.S >= most) { _zoomLeft = 0; return; }
            f = Math.Min(f, most / _cam.S);
        }
        else if (f > 1 && (under is not { Holds: true } || under.Album != null))
        {   // Empty space: there is nothing further in, so stop at a comfortable size.
            if (_cam.S >= MaxOpenZoom) { _zoomLeft = 0; return; }
            f = Math.Min(f, MaxOpenZoom / _cam.S);
        }
        if (f < 1 && Current.Parent == null)
        {
            double min = Math.Min(0.25, FitCamera(Root).S * 0.6);
            if (_cam.S <= min) { _zoomLeft = 0; return; }
            f = Math.Max(f, min / _cam.S);
        }
        SetCam(_cam.ZoomAt(_zoomAt.X, _zoomAt.Y, f));
    }

    public void ZoomStep(double amount, Point? at = null)
    {
        _fly = null;
        _zoomAt = at ?? new Point(CX, VH / 2);
        _zoomLeft = Math.Clamp(_zoomLeft + amount, -2.5, 2.5);
        Wake();
    }

    // ---------- editing ----------

    static readonly BoardJson Compact = new(new JsonSerializerOptions(BoardJson.Default.Options) { WriteIndented = false });
    string Snapshot() => JsonSerializer.Serialize(Root, Compact.Note);
    void Push(string before)
    {
        _undo.Add(before); _redo.Clear();
        while (_undo.Count > 60 || (_undo.Count > 5 && _undo.Sum(u => (long)u.Length) > 80_000_000)) _undo.RemoveAt(0);
    }
    void Changed(Note n) { Note.CountVersion++; n.Modified = DateTimeOffset.Now; LayOpen(); ContentChanged?.Invoke(); Wake(); ViewChanged?.Invoke(); if (!_quiet) TidySoon(n); }

    public bool CanUndo => _undo.Count > 0; public bool CanRedo => _redo.Count > 0;
    public void Undo() => Step(_undo, _redo);
    public void Redo() => Step(_redo, _undo);
    void Step(List<string> from, List<string> to)
    {
        if (from.Count == 0 || _slide != null || _lift != null || _resizing != null) return;
        to.Add(Snapshot()); Drawn? moved = _drawn.TryGetValue(from[^1], out var with) ? with : null; if (moved != null) _drawn.Add(to[^1], new(moved.Out, moved.In));
        var root = JsonSerializer.Deserialize(from[^1], BoardJson.Default.Note)!;
        from.RemoveAt(from.Count - 1);
        root.Link(); if (moved != null) PutBack(moved, Root);
        // The usual outline may have been changed in between.
        foreach (var n in root.Children) if (n.Shape == null && n.IsProject && n.Album == null) { var z = Shapes.Fit(n.Form, n.W, n.H, true); if (Math.Abs(z.Width - n.W) + Math.Abs(z.Height - n.H) > 1) n.Reshape(); else n.Refit(); n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY; }
        Note.CountVersion++; _hover = null; _after = null; _from = null; _arrow = null; _mark = null; _draft = null;
        var c = _cam; _fly = null; _zoomLeft = 0;
        while (c.Board.Parent != null && root.Find(c.Board.Id) == null) c = c.ToParent();
        var keep = Selected?.Id;
        File.Root = root; _smartAt = -1; FillSmart();
        // What was open stays open.
        var open = _opens.ToList(); _opens.Clear(); _shown.Clear(); _sliding = null;
        foreach (var o in open)
        {
            if (root.Find(o.Id) is not { Album: { } now } a) break;
            (now.Open, now.Shown, now.Wide, now.Slides, now.Roll, now.RollWant) = (true, 1, o.Album!.Wide, o.Album.Slides, o.Album.Roll, o.Album.Roll); if (now.By != o.Album.By) { now.Wide.Clear(); now.Slides.Clear(); }
            Lay(a); _opens.Add(a); _shown.Add(a);
        }
        _cam = c with { Board = root.Find(c.Board.Id) ?? root };
        Selected = keep == null ? null : Current.Children.Find(n => n.Id == keep);
        SetCam(_cam);
        ContentChanged?.Invoke();
    }

    public void CreateAt(Point p)
    {
        if (Busy) return;
        if (Current.IsAuto) return;
        Push(Snapshot());
        var n = new Note { X = (p.X - _cam.TX) / _cam.S - 24, Y = (p.Y - _cam.TY) / _cam.S - 18, Appear = 0.6 };
        Measure(n);
        n.VK = n.K;
        AddTo(Current, n);
        Selected = n;
        Changed(n);
        EditRequested?.Invoke(n, true);
    }

    public void CreateInMiddle()
    {
        // Step aside until the new note does not sit exactly on another one.
        var p = new Point(CX, VH / 2 - 40);
        for (int i = 0; i < 12 && ChildAt(p) != null; i++) p += new Vector(36, 36);
        CreateAt(p);
    }

    static void Leave(Note board, Note n) { board.Remove(n); if (board.Album != null) OutOf(n); if (!board.IsProject) Measure(board); }

    public void Select(Note? n) { if (Selected == n && _others.Count == 0) return; if (n != null) _mark = null; Selected = n; Redraw(); ViewChanged?.Invoke(); }

    // ---------- mouse ----------

    Note? ChildAt(Point p) => ChildAt(p, _cam);
    Note? ChildAt(Point p, in Camera cam)
    {
        var all = cam.Board.Children; if (cam.Board.Album is { Open: true } && !RowsRect(cam.Board, cam).Contains(p)) return null;
        for (int i = all.Count - 1; i >= 0; i--)
            if (Touches(all[i], p, cam)) return all[i];
        return null;
    }

    /// A circle is hit on the circle; the empty corners around it belong to the board.
    bool Touches(Note n, Point p, in Camera cam)
    {
        var r = CardRect(n, cam);
        return n.Outline is { } form ? Shapes.Contains(form, r, p) : r.Inflate(5).Contains(p);
    }

    static Point HandleAt(Note n, Rect r) => n.Outline is Shape.Pill ? Shapes.Edge(n.Outline.Value, r.Inflate(RingRoom), r.BottomRight + new Vector(20, 20)) : n.IsCircle || n.IsRoundPicture
        ? r.Center + new Vector(1, 1) * (r.Width / 2 + RingRoom) * 0.7071 : r.BottomRight + new Vector(RingRoom, RingRoom);
    const double RingRoom = 7;

    bool OnHandle(Point p)
    {
        if (Selected is not { Album: null } s || s.Parent != Current || Current.Album != null || _others.Count > 0) return false;
        var c = HandleAt(s, CardRect(s, _cam));
        return Math.Abs(p.X - c.X) < 11 && Math.Abs(p.Y - c.Y) < 11;
    }

    /// Where the words of the board you are in stand on screen.
    public Rect TitleOnScreen()
    {
        if (Current.Parent == null) return default;
        if (Current.Album != null) { var p = PanelRect(Current); return new Rect(p.X + (AlbumSide + 174) * _cam.S, p.Y + Math.Max(0, 104 - Current.Album.Roll) * _cam.S, 380 * _cam.S, 54 * _cam.S); }
        var up = _cam.RelativeTo(Current.Parent); return WordsRect(Current, CardRect(Current, up), up.S);
    }
    bool OnCurrentTitle(Point p) => Current.Parent != null && TitleOnScreen().Inflate(8).Contains(p);

    Note? _outside;
    /// Set while a press only puts away a panel or ends writing: then it closes nothing more.
    public bool PutsAway;
    /// The album that is open, when p lies beside it.
    Note? Outside(Point p) => _opens.Count > 0 && PanelAt(p) != _opens[^1] ? _opens[0] : null;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (_lift != null || _press != Press.None || e.GetCurrentPoint(this).Properties.PointerUpdateKind is PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton2Pressed) return;
        var pt = e.GetCurrentPoint(this); var p = pt.Position;
        // The second half of a double-click on a pile, while it is opening.
        _outside = null; if (Now - _openedAt < 0.45) return;
        var open = Outside(p);
        _pressAt = _mouse = p; _fly = null; EndSlide(); StepTo(p);
        if (pt.Properties.IsLeftButtonPressed && _from == null && PressAlbum(p)) { if (_press == Press.Shelf) e.Pointer.Capture(this); return; }
        e.Pointer.Capture(this);
        if (!pt.Properties.IsLeftButtonPressed) { _press = Press.Pan; _rightClick = pt.Properties.IsRightButtonPressed; return; }

        if (_from != null) { _press = Press.Arrow; return; }
        if (Tool is not (Tool.None or Tool.Move) && PressDraw(p)) return;
        if (OnLinkHandle(p) && !OnHandle(p)) { _press = Press.Arrow; _from = Selected; _fromDrag = true; ViewChanged?.Invoke(); return; }
        if (OnHandle(p))
        {
            _press = Press.Resize; _resizing = Selected; _resizeBefore = Snapshot();
            _resizeStart = Selected!.Box;
            return;
        }
        if (LinkMarkAt(p) is { } linked) { _press = Press.None; e.Pointer.Capture(null); Select(linked); LinksRequested?.Invoke(linked, p + new Vector(8, 14)); return; }
        if (PressMark(p, e)) return;
        var hit = ChildAt(p);
        if (hit != null && ItemAt(hit, p) is { } item)
        {
            _press = Press.None; e.Pointer.Capture(null);
            Toggle(hit, item);
            return;
        }
        if (hit == null && ArrowAt(p) is { } line)
        {
            _press = Press.None; e.Pointer.Capture(null); Select(null); PickArrow(line);
            if (e.ClickCount == 2) ArrowMenuRequested?.Invoke(line.Item1, line.Item2, p);
            return;
        }
        PickArrow(null);
        if (e.ClickCount == 2)
        {
            _press = Press.None; e.Pointer.Capture(null);
            if (hit != null) Open(hit);
            else if (OnCurrentTitle(p)) EditRequested?.Invoke(Current, false);
            return;
        }
        bool several = e.KeyModifiers.HasFlag(KeyModifiers.Shift) || e.KeyModifiers.HasFlag(KeyModifiers.Control);
        _pressNote = hit;
        if (several)
        {   // Shift or Ctrl: add to what is selected, or draw a frame around several.
            _framed = Picked;
            if (hit == null) { _press = Press.Frame; return; }
            _press = Press.Note; Pick(hit); return;
        }
        _press = hit != null ? Press.Note : Press.Pan; if (!PutsAway) _outside = open;
        // Pressing one of several selected notes may be the start of moving them all.
        if (hit == null || !IsPicked(hit)) Select(hit); else _single = _others.Count > 0;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this); var d = p - _mouse; _mouse = p; _pointerHere = true;
        // Only the dots follow the pointer. Everywhere else a move that changes nothing draws nothing.
        if (!_ticking && !Look.Glass) Wake();
        switch (_press)
        {
            case Press.Pan:
                if (_rightClick && Math.Abs(p.X - _pressAt.X) + Math.Abs(p.Y - _pressAt.Y) < 5) { _mouse = p - d; break; }
                _rightClick = false; _zoomLeft = 0;
                SetCam(_cam with { TX = _cam.TX + d.X, TY = _cam.TY + d.Y });
                break;
            case Press.Frame:
                var frame = Between(_pressAt, p);
                PickAll([.. _framed, .. Current.Children.Where(k => frame.Intersects(CardRect(k, _cam)) && (Current.Album == null || InSight(CardRect(k, _cam))))]);
                Redraw();
                break;
            case Press.Note when _lift == null && _pressNote is { } n && IsPicked(n):
                if (Math.Abs(p.X - _pressAt.X) + Math.Abs(p.Y - _pressAt.Y) < 5) break;
                if (Refuses(Picked)) { _press = Press.Pan; break; }
                var r = CardRect(n, _cam);
                _single = false;
                _lift = new Lift { N = n, From = Current, All = Picked.Select(k => (k, Current.Children.IndexOf(k), k.X, k.Y)).OrderBy(k => k.Item2).ToList(),
                    GX = (_pressAt.X - r.X) / _cam.S, GY = (_pressAt.Y - r.Y) / _cam.S, Scale = _cam.S, Before = Snapshot() };
                _hover = null;
                Current.Emptying = Current.Parent != null && Current.Children.Count == _lift.All.Count;
                foreach (var k in _lift.All) Current.Children.Remove(k.N);
                ViewChanged?.Invoke();
                PlaceTray(); Wake();
                break;
            case Press.Resize when _resizing is { } z:
                double rx = (p.X - _pressAt.X) / _cam.S, ry = (p.Y - _pressAt.Y) / _cam.S; var s0 = _resizeStart;
                if (z.IsProject && z.Album == null && z.Form is Shape.Circle or Shape.Square)
                {
                    double size = Math.Max(Note.MinCircle, s0.Width + (rx + ry) * 1.0);
                    z.SetBox(new Rect(s0.Center.X - size / 2, s0.Center.Y - size / 2, size, size));
                }
                else if (z.IsProject) z.SetBox(new Rect(s0.X, s0.Y, Math.Max(z.Form == Shape.Pill ? Math.Max(200, Math.Max(114, s0.Height + ry) * 1.6) : 180, s0.Width + rx), Math.Max(114, s0.Height + ry)));
                else if (z.Kind == ElementKind.Image)
                {   // Grows evenly around its middle, whichever way the corner is pulled.
                    z.W = Math.Clamp(s0.Width + (z.IsRoundPicture ? rx + ry : Math.Max(rx, ry * s0.Width / s0.Height) * 2), 60, 4000);
                    z.H = s0.Height * z.W / s0.Width; z.X = s0.Center.X - z.W / 2; z.Y = s0.Center.Y - z.H / 2;
                }
                else { z.W = Math.Max(Note.MinW, s0.Width + rx); if (z.Least > 0 || Math.Abs(p.Y - _pressAt.Y) > 14) z.Least = Math.Max(1, s0.Height + ry); Measure(z); if (z.H > z.Least + 0.5) z.Least = 0; }
                Redraw();
                break;
            case Press.Arrow: Wake(); break;
            case Press.Draw: DrawOn(p); break;
            case Press.Mark: PullMark(p); break;
            case Press.Shelf: SlideShelf(p); break;
            case Press.None:
                if (_from != null) Wake();
                var h = UnderMouse(p); if (OnAlbumPart(p)) h = null;
                if (h != _hover) { _hover = h; Wake(); }
                // In an open folder a button lights up under the pointer, and its bar for scrolling comes.
                if (_opens.Count > 0) { var part = (_hits.FirstOrDefault(k => k.R.Contains(p)).R, Rolls(p)); if (part != _under) { _under = part; Wake(); } }
                Cursor = _from != null || Tool is not (Tool.None or Tool.Move) ? Cross : GripAt(p) >= 0 ? Corner_ : MarkAt(p) != null ? Hand : h != null && (WebAt(h, p) != null || TagAt(h, p) != null) ? Hand : OnAlbumPart(p) || h?.Album != null ? Hand : OnHandle(p) ? Corner_ : OnLinkHandle(p) ? Cross : h == null && ArrowAt(p) != null ? Hand : h != null && ItemAt(h, p) != null ? Hand : Cursor.Default;
                break;
        }
    }

    (Rect, Note?) _under;
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); _pointerHere = false; _under = default; _hover = null; Wake(); }

    void UpdateLiftTarget(double now)
    {
        var l = _lift!; if (OverDrawer(l) || OverMap(l)) return;
        bool chip = false; l.New = false; if (_zoomLeft != 0) _tray.Clear();
        foreach (var (r, a) in _tray) if (r.Contains(_mouse)) { chip = true; l.New = a == null; l.Over = a; l.Into = a != null; }
        l.Out = !chip && _opens.Count > 0 && Current == _opens[^1] && PanelAt(_mouse) != Current; if (chip) return;
        var over = _zoomLeft != 0 ? null : _opens.Count > 0 && Current == _opens[^1].Parent && PanelAt(_mouse) is { } open ? open : UnderMouse(_mouse);
        if (over != null && !CanHold(over, l.All.Select(k => k.N))) over = null;
        if (over != l.Over) { l.Over = over; l.OverSince = now; l.Into = false; }
        // A short pause over a note means "put it in there"; just passing by does not.
        else if (over != null && !l.Into && (over.Album != null || now - l.OverSince > 0.35)) l.Into = true;
        if (Current.Album == null) Align(l); else { l.SX = l.SY = 0; _guides.Clear(); }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_single && _lift == null && _pressNote is { } one) Select(one);
        _single = false;
        if (_press == Press.Note && _lift == null && _pressNote is { Album: not null } pile && _others.Count == 0 && e.KeyModifiers == KeyModifiers.None)
        { _press = Press.None; _pressNote = null; e.Pointer.Capture(null); ToggleAlbum(pile); return; }
        if (_outside is { } leave && _lift == null && _resizing == null && Math.Abs(_mouse.X - _pressAt.X) + Math.Abs(_mouse.Y - _pressAt.Y) < 5)
        {   // A click beside what is open closes it. The rest of a double-click is not for the board.
            _outside = null; bool empty = _pressNote == null; _press = Press.None; _pressNote = null; e.Pointer.Capture(null); _openedAt = Now;
            if (_opens.Contains(leave)) CloseAlbum(leave, empty); return;
        }
        // Letting go of the pointer reports a lost capture, which cancels a drag, so finish first.
        if (_lift != null) Drop();
        else if (_resizing is { } z)
        {
            if (z.Box != _resizeStart) { Push(_resizeBefore!); z.Refit(); z.Parent!.Refit(); }
            _resizing = null; Changed(z);
        }
        if (_press == Press.Draw) EndDraw(); else if (_press == Press.Mark) EndPull();
        else if (_press == Press.Note && _pressNote is { } linked && Math.Abs(_mouse.X - _pressAt.X) + Math.Abs(_mouse.Y - _pressAt.Y) < 5 && e.KeyModifiers == KeyModifiers.None && WebAt(linked, _mouse) is { } url) WebRequested?.Invoke(url);
        else if (_press == Press.Note && _pressNote is { } tagged && Math.Abs(_mouse.X - _pressAt.X) + Math.Abs(_mouse.Y - _pressAt.Y) < 5 && e.KeyModifiers == KeyModifiers.None && TagAt(tagged, _mouse) is { } tag) TagRequested?.Invoke(tag);
        bool menu = _press == Press.Pan && _rightClick;
        if (_press == Press.Arrow)
        {   // A click on the handle, without dragging, lets the next click choose the end.
            if (_fromDrag && Math.Abs(_mouse.X - _pressAt.X) + Math.Abs(_mouse.Y - _pressAt.Y) < 8) _fromDrag = false;
            else { _press = Press.None; e.Pointer.Capture(null); EndArrow(_mouse); return; }
        }
        if (menu && _from != null) { CancelArrow(); menu = false; }
        _press = Press.None; _pressNote = null; _rightClick = false;
        e.Pointer.Capture(null);
        ViewChanged?.Invoke();
        if (menu) { if (_pressAt != default) StepTo(_mouse); var on = ChildAt(_mouse); if (on == null && ArrowAt(_mouse) is { } line) { Select(null); PickArrow(line); ArrowMenuRequested?.Invoke(line.Item1, line.Item2, _mouse); return; } PickArrow(null); Select(on); MenuRequested?.Invoke(on, _mouse); }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_lift != null) CancelLift(); if (_press is Press.Draw or Press.Mark) CancelDraw();
        _single = false; if (_press == Press.Arrow && _fromDrag) _from = null; Redraw();
        if (_resizing != null) { if (_resizing.IsProject) _resizing.SetBox(_resizeStart); else if (_resizing.Kind == ElementKind.Image) (_resizing.X, _resizing.Y, _resizing.W, _resizing.H) = (_resizeStart.X, _resizeStart.Y, _resizeStart.Width, _resizeStart.Height); else { _resizing.W = _resizeStart.Width; Measure(_resizing); } _resizing = null; }
        _press = Press.None;
    }

    void Drop()
    {
        if (_lift!.Drawer) { DropInDrawer(); return; }
        if (_lift!.Map is { } spot) { DropOnMap(spot); return; }
        if (_lift is { Into: true, Over: { } real } && IsFolder(real)) { var list = Carried; CancelLift(); PickAll(list); if (real != list[0].Parent) FilesDropped?.Invoke(list, real); return; }
        var l = _lift!; _lift = null; _tray.Clear(); var home = l.From;
        if (home.Album != null && !l.New && !l.Out && !(l.Into && l.Over != null) && Current == home)
        {   // Within its album: only one without rows can be put in another order.
            _press = Press.None; home.Emptying = false;
            if (home.IsAuto || ByOf(home) != "") { foreach (var k in l.All) home.Children.Insert(Math.Min(k.Index, home.Children.Count), k.N); Lay(home); PickAll(l.All.Select(k => k.N)); return; }
            Push(l.Before); Reorder(l); foreach (var k in l.All) k.N.Appear = 0.6; Changed(l.N); PickAll(l.All.Select(k => k.N)); return;
        }
        // Films stay in the album that fills itself; a second card goes along.
        if (home.IsAuto && home.Album != null) foreach (var k in l.All) home.Children.Insert(Math.Min(k.Index, home.Children.Count), k.N);
        Note Goes(Note n) { if (!home.IsAuto || home.Album == null) return n; var c = Copy(n); c.Parent = home; return c; }
        if (home.Album != null && (l.New || l.Into && l.Over?.Album != null))
        {
            Push(l.Before); home.Emptying = false; bool made = l.New; var into = l.New ? Added(Under(home), "New album", null) : l.Over!;
            foreach (var k in l.All.AsEnumerable().Reverse()) { var c = Goes(k.N); into.Add(c); Activity.Add("moved", c); c.Modified = DateTimeOffset.Now; }
            Selected = null; Changed(into); if (made) EditRequested?.Invoke(into, false); else Dropped?.Invoke(l.All.Count, into); return;
        }
        var cam = l.Into && l.Over != null ? (Current == l.Over.Parent ? _cam.ToChild(l.Over) : Around(_cam).ToChild(l.Over)) : l.Out ? Around(_cam) : _cam;
        double x = (_mouse.X + l.SX - cam.TX) / cam.S - l.GX, y = (_mouse.Y + l.SY - cam.TY) / cam.S - l.GY, dx = x - l.N.X, dy = y - l.N.Y;
        Push(l.Before); var gone = l.All.Select(k => (N: Goes(k.N), k.Index, k.X, k.Y)).ToList(); if (home.IsAuto) l.All = gone;
        foreach (var k in l.All)
        {
            k.N.X = k.X + dx; k.N.Y = k.Y + dy;
            AddTo(cam.Board, k.N);
            if (cam.Board != l.From) Activity.Add("moved", k.N);
        }
        if (l.From.Emptying) { l.From.Emptying = false; if (l.From.Children.Count == 0) Leave(l.From, l.N); }
        if (cam.Board == Current) PickAll(l.All.Select(k => k.N)); else Selected = cam.Board.Parent == Current ? cam.Board : null;
        foreach (var k in l.All) k.N.Modified = DateTimeOffset.Now;
        Changed(l.All[0].N);
    }
    /// So many things were dropped into an album.
    public event Action<int, Note>? Dropped;

    public bool CancelLift()
    {
        if (_lift is not { } l) return false;
        _lift = null; _press = Press.None; _tray.Clear(); OverLeft?.Invoke(null);
        l.From.Emptying = false;
        foreach (var k in l.All) { k.N.X = k.X; k.N.Y = k.Y; l.From.Children.Insert(Math.Min(k.Index, l.From.Children.Count), k.N); }
        if (l.From.Album is { Open: true }) Lay(l.From);
        Redraw();
        return true;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        e.Handled = true;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) || Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y))
        {
            double dx = e.Delta.X != 0 ? e.Delta.X : e.Delta.Y;
            if (SlideUnder(e.GetPosition(this), dx * 300)) return;
            SetCam(_cam with { TX = _cam.TX + dx * 60 });
            return;
        }
        // In an album the wheel goes up and down its rows, like in any list. With Ctrl it zooms there too.
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && Rolls(e.GetPosition(this)) is { } album) { if (_fly == null) Roll(album, -e.Delta.Y * 110); return; }
        ZoomStep(e.Delta.Y * 0.26, e.GetPosition(this));
    }

    // ---------- drawing ----------

    static readonly bool Timing = Environment.GetEnvironmentVariable("IDEASBOARD_TIMING") == "1";
    double _frameAt;

    public override void Render(DrawingContext g)
    {
        double t0 = Now;
        Draw(g);
        if (Timing) { Console.WriteLine(FormattableString.Invariant($"{(Now - t0) * 1000:F2} {(t0 - _frameAt) * 1000:F1}")); _frameAt = t0; }
    }

    /// The panels over the board show what is behind them, so they follow it.
    void Redraw() { InvalidateVisual(); if (Look.Liquid) Glass.Touch(); }

    /// Lies over a picture in the dots look: its own color, a little darker or lighter, so that small words stay easy to read.
    public const double Veil = 0.64; public static Color VeilColor => Palette.Dark ? Palette.Mix(Palette.Root, Colors.Black, 0.4) : Palette.Mix(Palette.Root, Colors.White, 0.35);
    /// How solid the ground is: less than 1 while the desktop shows through the window.
    public static double Solid = 1;
    /// What is left of the ground while the desktop shows through it.
    public static double SolidNow => 0.9 - 0.55 * Math.Clamp(Settings.Now.SeeMuch, 0, 1);
    /// How solid the glass on it is then: never so clear that words get hard to read.
    public static double Through => Solid >= 1 ? 1 : 0.32 + 0.6 * Solid;
    /// The plain ground of a board, or as much of it as strength says.
    static void Ground(DrawingContext g, Note board, Rect view, double strength)
    {
        if (!Look.Glass)
        {   // Words stand right on the ground here, so a picture is drawn faintly.
            bool main = board.Parent == null, plain = Wall.IsPlain(Settings.Now.WallNow); if (!plain) g.Custom(new WallOperation(view, Wall.Of(Settings.Now.WallNow, Palette.Dark).Image, strength));
            g.FillRectangle(B(Palette.Fade(main ? plain ? Palette.Root : VeilColor : Palette.Board(board), strength * (plain ? 1 : main ? Veil : 0.75))), view); return;
        }
        // Minimal takes only the color of the background.
        if (Look.Flat) g.FillRectangle(B(Palette.Fade(Palette.Root, strength)), view); else g.Custom(new WallOperation(view, Wall.Of(Settings.Now.WallNow, Palette.Dark).Image, strength)); var room = Glass.Room(board); if (room.A > 0) g.FillRectangle(B(Palette.Fade(room, strength)), view);
    }

    /// What the glass panels show of the board: its colors, out of focus.
    void Shine(in Camera c, Rect view)
    {
        var s = new Scene(Wall.Of(Settings.Now.WallNow, Palette.Dark).Image, VW, VH); if (Glass.Room(c.Board) is { A: > 0 } room) s.Parts.Add((view, 0, Sk(room), null)); Colors_(c, view, s, 0);
        foreach (var o in _shown)
        {
            if (o.Album!.Shown < 0.5) continue; var i = PanelCam(o, _cam.RelativeTo(o.Parent!)); s.Parts.Add((PanelRect(o), 18, Sk(Palette.Panel), null)); if (o.Album.Shown > 0.9) Colors_(i, view, s, 9);
        }
        Glass.Scaling = Scaling; Glass.Now = s;
    }
    static SKColor Sk(Color c) => new(c.R, c.G, c.B, c.A);
    void Colors_(in Camera c, Rect view, Scene s, int deep)
    {
        if (c.Board.Album is { Open: true }) view = view.Intersect(RowsRect(c.Board, c));
        foreach (var n in c.Board.Children)
        {
            var r = CardRect(n, c); if (r.Width < 14 || !r.Intersects(view)) continue; double wash = n.Holds && n.Album == null ? Wash(Room(n, c)) : 0;
            if (wash > 0.5) { s.Parts.Add((view, 0, Sk(Palette.Fade(Glass.Room(n), wash)), null)); Colors_(c.ToChild(n), view, s, deep + 1); continue; }
            var picture = n.Media == null || n.Album != null ? null : Pictures.Get(n.Media, 60, out _);
            if (picture != null) { var t = n.Kind == ElementKind.Image ? r : new Rect(r.X, r.Y, r.Width, Math.Min(r.Height, (n.Text?.PicH ?? r.Height) * c.S)); s.Parts.Add((t, 0, SKColors.White, picture)); if (n.Kind == ElementKind.Image) continue; }
            else if (n.Album == null) s.Parts.Add((r, n.IsCircle ? r.Width / 2 : 14 * c.S, Sk(Glass.Tint(n, n.IsProject)), null));
            if (n.IsProject && n.Album == null && r.Width > 120 && deep < 3) Colors_(c.ToChild(n), view, s, deep + 1);
        }
    }

    void Draw(DrawingContext g)
    {
        if (_paper != null) { DrawPaper(g); return; }
        var view = new Rect(0, 0, VW, VH); _hits.Clear(); _ledges.Clear();
        // Start from the nearest board that fills the window; anything further out is hidden.
        var c = _cam;
        while (c.Board.Parent != null)
        {
            var up = c.ToParent();
            if (c.Board.Album == null && Wash(Room(c.Board, up)) > 0.999) break;
            c = up;
        }
        Ground(g, c.Board, view, Solid); if (Look.Liquid && !LiquidOperation.Works) Shine(c, view); Glass.Deep = 0; Glass.Behind = Look.Liquid && _paper == null ? (Wall.Of(Settings.Now.WallNow, Palette.Dark).Image, view, Glass.Room(c.Board)) : null;
        DrawInside(g, c, view, 1, _glowPower);
        if (c.Board.Parent != null)
        {   // An open album covers the name of the board it lies on.
            var up = c.ToParent(); var at = CardRect(c.Board, up); double hide = 0; var words = WordsRect(c.Board, at, up.S);
            foreach (var o in _shown) if (o.Parent == c.Board && AreaRect2(o, c).Intersects(words)) hide = o.Album!.Shown;
            if (hide < 0.5) using (g.PushOpacity(1 - 2 * hide)) DrawWords(g, c.Board, at, up.S, 1);
        }
        if (_lift is { } l)
        {
            var held = Held(l);
            if (!l.Drawer) using (g.PushOpacity(0.94)) foreach (var k in l.All) { DrawNote(g, k.N, held, view, 1); DrawPins(g, k.N, held, view, 1); }
            DrawGuides(g); DrawTray(g);
        }
        DrawNewArrow(g); DrawDraft(g);
        if (_press == Press.Frame) DrawFrame(g);
    }

    Camera Held(Lift l) => new(l.From, l.Scale, _mouse.X + l.SX - l.GX * l.Scale - l.N.X * l.Scale, _mouse.Y + l.SY - l.GY * l.Scale - l.N.Y * l.Scale);
    bool Held(Note n) { if (_lift is { } l) foreach (var k in l.All) if (k.N == n) return true; return false; }

    /// 0 = a note seen from outside, 1 = inside it. Follows the zoom, so the color never jumps.
    double Wash(Rect area)
    {
        if (_paper != null) return 0;
        double x = Math.Min(CX - area.X, area.Right - CX), y = Math.Min(VH / 2 - area.Y, area.Bottom - VH / 2);
        return Smooth(0.5, 0.8, Coverage(area)) * Smooth(0, 0.2, Math.Min(x / area.Width, y / area.Height));
    }

    /// One board: its projects' discs, the dots that bend around everything, then the notes themselves.
    void DrawInside(DrawingContext g, in Camera c, Rect view, double strength, double mouse)
    {
        Note? entering = null; double wash = 0;
        var things = new List<Thing>(c.Board.Children.Count + 2);
        foreach (var n in c.Board.Children)
        {
            var r = CardRect(n, c);
            double w = n.Holds && n.Album == null ? Wash(Room(n, c)) : 0;
            if (w > wash) { wash = w; entering = n; }
            if (r.Inflate(r.Width * 1.5 + 60).Intersects(view)) things.Add(ThingOf(n, r, c.S));
        }
        if (c.Board.Parent != null)
        {
            var up = c.ToParent(); var t = WordsRect(c.Board, CardRect(c.Board, up), up.S).Inflate(4);
            things.Add(new Thing { X = t.Center.X, Y = t.Center.Y, A = Math.Max(1, t.Width / 2), B = Math.Max(1, t.Height / 2) });
        }
        if (_lift is { } l && c.Board == Current) { var held = Held(l); foreach (var k in l.All) things.Add(ThingOf(k.N, CardRect(k.N, held), l.Scale)); }

        foreach (var n in c.Board.Children) if (n.IsProject && n.Album == null) DrawDisc(g, n, c, view);
        if (strength > 0.02 && !Look.Glass) g.Custom(Dots.Build(view, c.TX, c.TY, c.S, things, strength, _glow, mouse));
        DrawArrows(g, c, view, strength);
        foreach (var n in c.Board.Children)
        {
            if (n == entering) continue;
            DrawNote(g, n, c, view, strength);
        }
        DrawMarks(g, c, view, strength, entering, wash);
        foreach (var o in _shown) if (o.Parent == c.Board) DrawPanel(g, o, c, view, mouse);
        if (entering == null) return;

        // Going into a note turns everything around it that note's color.
        if (Solid < 1 && _paper == null) { g.Custom(new WipeOperation(view, wash)); Ground(g, entering, view, wash * Solid); } else Ground(g, entering, view, wash);
        DrawNote(g, entering, c, view, strength, wash, mouse);
    }

    static Thing ThingOf(Note n, Rect r, double s)
    {
        double pad = (n.IsProject ? 3 : n.IsRoundPicture ? 6 : 11) * s;
        return new Thing { X = r.Center.X, Y = r.Center.Y, A = r.Width / 2 + pad, B = r.Height / 2 + pad, Round = n.IsCircle || n.IsRoundPicture,
            Light = n.IsProject || (n.Color == 0 && n.CustomHue == null) ? null : Palette.Led(n) };
    }


    void DrawDisc(DrawingContext g, Note n, in Camera c, Rect view, double wash = 0)
    {
        var r = CardRect(n, c);
        if (r.Width < 2 || !r.Intersects(view)) return;
        if (Look.Glass)
        {
            bool over = n == _hover && _lift == null, held = Held(n); var tint = Glass.Tint(n, true); double left = 1 - wash; if (left < 0.01) return;
            Glass.Slab(g, r, n.IsCircle ? r.Width / 2 : Shapes.Radius(n.Form, r, c.S), tint, left, held, over, r.Width > 40 && r.Width < VW * 1.3 && _paper == null);
            return;
        }
        var fill = Palette.Mix(Palette.Disc(n), Palette.Board(n), wash);
        if (n == _hover && _lift == null) fill = Palette.Mix(fill, Palette.Card(n), 0.18);
        Shapes.Draw(g, n.Form, B(fill), null, r, c.S);
    }

    /// A table that is being written in its own box, which stands in its place.
    public Note? Edited { get => _edited; set { _edited = value; InvalidateVisual(); } } Note? _edited;
    void DrawNote(DrawingContext g, Note n, in Camera parent, Rect view, double strength, double wash = 0, double mouse = 0)
    {
        if (n == Edited) return;
        var r = CardRect(n, parent); double s = parent.S;
        if (r.Width < 2 || (wash == 0 && !r.Inflate(12 * s + 12).Intersects(view))) return;
        bool held = Held(n), sel = IsPicked(n) && !held && n.Parent == Current, target = _lift is { Into: true } l && l.Over == n || Aimed == n;

        if (n.Album != null) DrawPile(g, n, r, s);
        else if (n.IsProject || wash > 0)
        {
            if (n.IsProject && (held || wash > 0)) DrawDisc(g, n, parent, view, wash);
            // The project's own grid is there before you go in; going in, it spreads over the whole window.
            var inside = parent.ToChild(n);
            double grow = Math.Max(r.Width, r.Height) * wash * 1.4;
            var part = r.Inflate(grow).Intersect(view);
            if (wash <= 0.98) Glass.Deep++;
            if (r.Width > 90 || wash > 0)
            {
                if (wash > 0.98) DrawInside(g, inside, view, 1, mouse);
                else if (n.IsCircle || !n.IsProject)
                {
                    double k = Math.Max(1, Math.Max(r.Width, r.Height) / 2 - 5 * Math.Min(1, s) + grow);
                    using (g.PushGeometryClip(new EllipseGeometry(new Rect(r.Center.X - k, r.Center.Y - k, 2 * k, 2 * k)))) DrawInside(g, inside, part, n.IsProject ? 1 : wash, mouse);
                }
                else using (Shapes.Clip(g, n.Form, r.Inflate(grow - 5 * Math.Min(1, s)), s)) DrawInside(g, inside, part, 1, mouse);
            }
            else foreach (var k in n.Children) DrawNote(g, k, inside, part, strength);
            if (wash <= 0.98) Glass.Deep--; else if (Glass.Behind is { } behind) Glass.Behind = behind with { Room = Glass.Room(n) };
            if (Look.Glass)
            {   // One line around it, lit as far as its work is done.
                if (n.IsProject && wash < 0.98 && n.Progress is { All: > 0 } work) { double w = Math.Clamp(r.Width * 0.011, 1.2, 4); g.Custom(new EdgeOperation(r.Deflate(w / 2), n.Form, Shapes.Radius(n.Form, r, s), Palette.Led(n) is var led && n.Color == 0 && n.CustomHue == null ? Palette.Accent : led, w, (double)work.Done / work.All, 1 - wash)); }
            }
            else if (n.IsProject && r.Width < 60)
            {   // Separate dots would run together at this size.
                var line = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Palette.Led(n), 0.5)), 1);
                Shapes.Draw(g, n.Form, null, line, r, s);
            }
            else if (n.IsProject && wash < 0.98)
                g.Custom(Dots.Ring(r, n.Form, Shapes.Radius(n.Form, r, s), 2 * s, Palette.Led(n), 1 - wash,
                    n.Progress is { All: > 0 } done ? (double)done.Done / done.All : null));
        }
        if (!Look.Glass && Solid < 1 && Glass.Deep == 0 && _paper == null && !n.IsProject && n.Album == null && n.Kind != ElementKind.Image && n.Parent?.Album == null && wash < 0.99) g.DrawRectangle(B(Palette.Fade(Palette.Panel, 0.82 * (1 - wash) * Smooth(0.5, 0.9, n.Appear))), null, new RoundedRect(r.Inflate(5 * s), Rounds.Value(Rounds.Panel) * s));
        bool bare = n.Parent?.Album != null && IsCover(n); if (bare && n == _hover && _lift == null && !held) g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.07)), null, new RoundedRect(r, Rounds.Value(Rounds.Panel) * s));
        if (Look.Glass && !bare && !n.IsProject && n.Album == null && n.Kind != ElementKind.Image && wash < 0.99) Glass.Slab(g, r.Inflate(3 * s), Rounds.Value(Rounds.Panel) * s, Glass.Tint(n, false), (1 - wash) * Smooth(0.5, 0.9, n.Appear), held, n == _hover && _lift == null, _paper == null && r.Width > 40 && r.Width < VW);
        if (n.Album != null) { } else if (n.Kind == ElementKind.Image) DrawPicture(g, n, r, s); else DrawWords(g, n, r, s, n.Appear);
        if (wash < 0.5) DrawLinkMark(g, n, r, s);

        if (sel || target)
        {
            var pen = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Accent), target ? 3 : 2);
            if (n.Outline is { } form) Shapes.Draw(g, form, null, pen, r.Inflate(RingRoom), s);
            else g.DrawRectangle(null, pen, r.Inflate(RingRoom), Rounds.Value(Rounds.Panel) + 2, Rounds.Value(Rounds.Panel) + 2);
            if (n.Album != null || n.Parent?.Album != null) return;
            if (sel && _others.Count == 0) g.DrawEllipse(B(Palette.Panel), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Accent), 2), HandleAt(n, r), 5, 5);
            if (sel && _others.Count == 0) g.DrawEllipse(B(Palette.Accent), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Panel), 1.5), LinkHandleAt(n, r), 5, 5);
        }
        else if (!Look.Glass && !bare && n == _hover && !n.IsProject && n.Kind != ElementKind.Image && _lift == null)
            g.DrawRectangle(null, new ImmutablePen(new ImmutableSolidColorBrush(Palette.Edge), 1), r.Inflate(RingRoom), 12, 12);
    }

    // ---------- words ----------

    static void MeasureAll(Note n) { foreach (var c in n.Children) { Measure(c); MeasureAll(c); } }

    /// Finds a free place for a project's name, so it never lies over the ideas.
    static void FindSpot(Note n, TextCache t)
    {
        var h = new HashCode(); h.Add(t.Width); h.Add(t.Height); h.Add(n.W); h.Add(n.H); h.Add(n.K); h.Add(n.IX); h.Add(n.IY);
        foreach (var k in n.Children) h.Add(k.Box);
        if (n.Marks != null) foreach (var m in n.Marks) h.Add(m.Room);
        long key = h.ToHashCode();
        if (t.SpotKnown && t.SpotKey == key) return;
        var a = n.Area.Translate(new Vector(-n.X, -n.Y));
        var taken = n.Children.Select(k => new Rect(a.X + (k.X - n.IX) * n.K, a.Y + (k.Y - n.IY) * n.K, k.W * n.K, k.H * n.K).Inflate(5)).ToList();
        if (n.Marks != null) taken.AddRange(n.Marks.Where(m => m.Kind == MarkKind.Sticky).Select(m => new Rect(a.X + (m.Room.X - n.IX) * n.K, a.Y + (m.Room.Y - n.IY) * n.K, m.Room.Width * n.K, m.Room.Height * n.K).Inflate(3)));
        var mid = new Point(n.W / 2, n.H / 2); var best = mid; double near = double.MaxValue;
        for (double y = t.Height / 2 + 8; y <= n.H - t.Height / 2 - 8; y += 6)
            for (double x = t.Width / 2 + 8; x <= n.W - t.Width / 2 - 8; x += 6)
            {
                double dx = Math.Abs(x - mid.X), dy = Math.Abs(y - mid.Y), d = dx * dx + dy * dy * 1.5;
                if (d >= near) continue;
                if (n.Form is Shape.Pill && !Shapes.Contains(n.Form, new Rect(0, 0, n.W, n.H).Deflate(6), new Point(mid.X + dx + t.Width / 2, mid.Y + dy + t.Height / 2))) continue;
                if (n.IsCircle) { double ex = dx + t.Width / 2, ey = dy + t.Height / 2; if (ex * ex + ey * ey > n.W * n.W * 0.22) continue; }
                var box = new Rect(x - t.Width / 2, y - t.Height / 2, t.Width, t.Height); bool free = true;
                foreach (var k in taken) if (k.Intersects(box)) { free = false; break; }
                if (free) { near = d; best = new Point(x, y); }
            }
        if (taken.All(k => !k.Intersects(new Rect(mid.X - t.Width / 2, mid.Y - t.Height / 2, t.Width, t.Height)))) best = mid;
        t.Spot = best; t.SpotKey = key;
        if (!t.SpotKnown) t.ShownSpot = best;
        t.SpotKnown = true;
    }

    /// Text grows with a note up to a comfortable size, then stays there.
    static double WordScale(Note n, double s) => n.Holds ? Math.Min(s, n.IsProject ? ProjectCap : NoteCap) : s;

    static Rect WordsRect(Note n, Rect r, double s)
    {
        var t = Measure(n); double ts = WordScale(n, s);
        if (!n.IsProject) { t.SpotKnown = false; return new Rect(r.X, r.Y, t.Width * ts, t.Height * ts); }
        FindSpot(n, t);
        var c = new Point(r.X + t.ShownSpot.X * s, r.Y + t.ShownSpot.Y * s);
        return new Rect(c.X - t.Width * ts / 2, c.Y - t.Height * ts / 2, t.Width * ts, t.Height * ts);
    }

    void DrawWords(DrawingContext g, Note n, Rect r, double s, double appear)
    {
        var at = WordsRect(n, r, s); var t = n.Text!; double ts = WordScale(n, s);
        double seen = s * Unit, show = (n.IsProject ? Smooth(0.28, 0.42, seen) : Smooth(0.3, 0.45, seen)) * Smooth(0.6, 0.95, appear);
        if (show < 0.3 && r.Width > 10)
        {   // Too small to read: a short line stands in for the words, so nothing disappears.
            double w = Math.Min(at.Width * 0.8, Math.Max(4, n.Title.Length * (n.IsProject ? 14 : 8) * s)), high = Math.Max(1.4, (n.IsProject ? 9 : 5) * s);
            double x = n.IsProject ? at.Center.X - w / 2 : at.X + Pad * s, y = n.IsProject ? at.Center.Y - high / 2 : at.Y + 14 * s;
            g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.45 * (1 - show / 0.3))), null, new Rect(x, y, w, high), high / 2, high / 2);
        }
        if (t.PicH > 0) DrawThumbnail(g, n, t, at, ts);
        if (show <= 0 || !at.Intersects(new Rect(0, 0, VW, VH))) return;
        using (g.PushOpacity(show))
        using (g.PushTransform(Matrix.CreateScale(ts, ts) * Matrix.CreateTranslation(at.X, at.Y)))
        {
            if (n.IsProject)
            {
                double left = (t.Width - n.W * 0.46) / 2;
                t.Title!.Draw(g, new Point(left, 0));
                t.Body?.Draw(g, new Point(left, t.Title.Height + 5));
                t.Side?.Draw(g, new Point(left, t.Height - t.Side.Height - (t.Due?.Height ?? 0) - (t.Tags?.Height ?? 0)));
                t.Due?.Draw(g, new Point(left, t.Height - t.Due.Height - (t.Tags?.Height ?? 0)));
                t.Tags?.Draw(g, new Point(left, t.Height - t.Tags.Height));
            }
            else DrawPlain(g, n, t);
        }
    }

    static IBrush B(Color c) => new ImmutableSolidColorBrush(c);
    static double Smooth(double a, double b, double v) { v = Math.Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }
}
