using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

public enum Tool { None, Move, Arrow, Line, Box, Round, Sticky, Pen, Erase }

/// Drawing on the board: arrows, shapes, sticky notes and a pen. What is drawn on a note sticks to it and goes along with it.
public sealed partial class BoardView
{
    Tool _tool; public Tool Tool { get => _tool; set { _tool = value; _draft = null; if (value is not (Tool.None or Tool.Move)) { Select(null); PickMark(null); PickArrow(null); } Wake(); ViewChanged?.Invoke(); } }
    public int InkColor, PaperColor = 1; public double InkWidth = 3.5;   // what the next thing is drawn with; the width in pixels
    /// The tool that is chosen did its work once, and the pointer moves things again.
    public event Action? ToolDone;
    public event Action<Mark, bool>? MarkTextRequested;
    public event Action<string>? WebRequested;
    public bool CanDraw => Current.Album == null && _lent == null;

    // ---------- where they are ----------

    Mark? _mark, _draft; Point _draftAt; List<Point>? _stroke; int _grip; string? _markBefore; Rect _markStart; bool _pulled, _erased;
    public Mark? PickedMark => _mark;
    public void PickMark(Mark? m) { if (_mark == m) return; _mark = m; if (m != null) { Select(null); _arrow = null; } Wake(); ViewChanged?.Invoke(); }

    static IEnumerable<(Mark M, Note? On)> MarksOn(Note board)
    {
        foreach (var n in board.Children) if (n.Pins != null) foreach (var m in n.Pins) yield return (m, n);
        if (board.Marks != null) foreach (var m in board.Marks) yield return (m, null);
    }
    static (double x0, double y0, double x1, double y1)? MarkBounds(Note board)
    {
        if (board.Marks is not { Count: > 0 } all) return null;
        return (all.Min(m => m.Room.X), all.Min(m => m.Room.Y), all.Max(m => m.Room.Right), all.Max(m => m.Room.Bottom));
    }
    public Note? StuckTo(Mark m) => Current.Children.Find(n => n.Pins?.Contains(m) == true);
    static Vector OriginOf(Note? on) => on == null ? default : on.Box.Center - default(Point);
    static Rect OnScreen(Rect r, in Camera c) => new(c.TX + c.S * r.X, c.TY + c.S * r.Y, r.Width * c.S, r.Height * c.S);
    static Point OnScreen(Point p, in Camera c) => new(c.TX + c.S * p.X, c.TY + c.S * p.Y);
    Point OnBoard(Point p) => new((p.X - _cam.TX) / _cam.S, (p.Y - _cam.TY) / _cam.S);
    public Rect MarkRect(Mark m) => OnScreen(m.Room.Translate(OriginOf(StuckTo(m))), _cam);

    static double Away(Point p, Point a, Point b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, d = dx * dx + dy * dy, t = d < 1e-9 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / d, 0, 1);
        double x = p.X - a.X - t * dx, y = p.Y - a.Y - t * dy; return Math.Sqrt(x * x + y * y);
    }
    static IEnumerable<Point> PathOf(Mark m, Vector o, Camera c) { for (int i = 0; i + 1 < m.Path!.Count; i += 2) yield return OnScreen(new Point(m.X + m.Path[i] * m.W, m.Y + m.Path[i + 1] * m.H) + o, c); }

    bool Hits(Mark m, Note? on, Point p, double room)
    {
        var o = OriginOf(on); double reach = room + m.Thick * _cam.S / 2; var r = OnScreen(m.Room.Translate(o), _cam); if (!r.Inflate(reach).Contains(p)) return false;
        if (m.IsLine) return Away(p, OnScreen(new Point(m.X, m.Y) + o, _cam), OnScreen(new Point(m.X + m.W, m.Y + m.H) + o, _cam)) <= reach;
        if (m.Kind == MarkKind.Sticky || m.HasText && m.Text != null) return true;
        if (m.Kind == MarkKind.Box) return !r.Deflate(Math.Min(reach, Math.Min(r.Width, r.Height) / 2)).Contains(p) || m == _mark;
        if (m.Kind == MarkKind.Round)
        {
            if (m == _mark) return true; double a = Math.Max(1, r.Width / 2), b = Math.Max(1, r.Height / 2), x = p.X - r.Center.X, y = p.Y - r.Center.Y;
            return Math.Abs(Math.Sqrt(x * x / (a * a) + y * y / (b * b)) - 1) * Math.Min(a, b) <= reach;
        }
        Point? last = null; foreach (var q in PathOf(m, o, _cam)) { if (last is { } l && Away(p, l, q) <= reach) return true; last = q; }
        return false;
    }
    Mark? MarkAt(Point p, double room = 6)
    {
        if (!CanDraw || _opens.Count > 0) return null; Mark? hit = null; foreach (var (m, on) in MarksOn(Current)) if (Hits(m, on, p, room)) hit = m; return hit;
    }

    Point[] Grips(Mark m)
    {
        var o = OriginOf(StuckTo(m)); if (m.IsLine) return [OnScreen(new Point(m.X, m.Y) + o, _cam), OnScreen(new Point(m.X + m.W, m.Y + m.H) + o, _cam)];
        var r = OnScreen(m.Room.Translate(o), _cam); return [r.BottomRight + new Vector(5, 5)];
    }
    int GripAt(Point p) { if (_mark == null) return -1; var g = Grips(_mark); for (int i = g.Length - 1; i >= 0; i--) if (Math.Abs(p.X - g[i].X) < 11 && Math.Abs(p.Y - g[i].Y) < 11) return i; return -1; }

    // ---------- sticking ----------

    /// What a drawing belongs to: the note under it, the one an arrow points at, or the only one a shape goes around.
    Note? Under(Mark m, Vector o)
    {
        if (m.Loose) return null;
        if (m.IsLine) return ChildAt(OnScreen(new Point(m.X + m.W, m.Y + m.H) + o, _cam)) ?? ChildAt(OnScreen(new Point(m.X, m.Y) + o, _cam));
        var r = m.Room.Translate(o);
        if (m.Kind is MarkKind.Box or MarkKind.Round) { var inside = Current.Children.Where(n => r.Inflate(2).Contains(n.Box)).Take(2).ToList(); if (inside.Count > 0) return inside.Count == 1 ? inside[0] : null; }
        if (ChildAt(OnScreen(r.Center, _cam)) is { } mid) return mid;
        // Or whatever it covers most of all, if that is a good part of it.
        var (most, best) = (0.12 * Math.Max(1e-9, r.Width * r.Height), (Note?)null);
        foreach (var n in Current.Children) { var x = r.Intersect(n.Box); if (x.Width > 0 && x.Height > 0 && x.Width * x.Height > most) { most = x.Width * x.Height; best = n; } }
        return best;
    }
    void Off(Mark m)
    {
        if (StuckTo(m) is { } n) { var o = OriginOf(n); n.Pins!.Remove(m); if (n.Pins.Count == 0) n.Pins = null; m.X += o.X; m.Y += o.Y; }
        else if (Current.Marks?.Remove(m) == true && Current.Marks.Count == 0) Current.Marks = null;
    }
    /// Takes a mark that is on nothing, with places on the board, and puts it where it belongs.
    void Settle(Mark m)
    {
        if (Under(m, default) is { } n) { var o = OriginOf(n); m.X -= o.X; m.Y -= o.Y; (n.Pins ??= new()).Add(m); } else (Current.Marks ??= new()).Add(m);
        Current.Refit();
    }

    // ---------- drawing with the pointer ----------

    bool PressDraw(Point p)
    {
        if (!CanDraw || Busy) return false; _press = Press.Draw; _draftAt = p; _markBefore = Snapshot();
        if (Tool == Tool.Erase) { _erased = false; EraseAt(p); return true; }
        var kind = Tool switch { Tool.Arrow => MarkKind.Arrow, Tool.Line => MarkKind.Line, Tool.Box => MarkKind.Box, Tool.Round => MarkKind.Round, Tool.Sticky => MarkKind.Sticky, _ => MarkKind.Pen };
        var at = OnBoard(p); _draft = new Mark { Kind = kind, X = at.X, Y = at.Y, Thick = InkWidth / _cam.S, Color = kind == MarkKind.Sticky ? PaperColor : InkColor };
        _stroke = kind == MarkKind.Pen ? [at] : null; Wake(); return true;
    }
    void DrawOn(Point p)
    {
        if (Tool == Tool.Erase) { var from = _draftAt; int steps = 1 + (int)(Math.Sqrt(Math.Pow(p.X - from.X, 2) + Math.Pow(p.Y - from.Y, 2)) / 6); for (int i = 1; i <= steps; i++) EraseAt(from + (p - from) * ((double)i / steps)); _draftAt = p; return; }
        if (_draft is not { } m) return; var a = OnBoard(_draftAt); var b = OnBoard(p);
        if (_stroke != null) { var l = _stroke[^1]; if (Math.Abs(b.X - l.X) + Math.Abs(b.Y - l.Y) > 2 / _cam.S) _stroke.Add(b); }
        else if (m.IsLine) { m.W = b.X - a.X; m.H = b.Y - a.Y; }
        else { m.X = Math.Min(a.X, b.X); m.Y = Math.Min(a.Y, b.Y); m.W = Math.Abs(b.X - a.X); m.H = Math.Abs(b.Y - a.Y); if (m.Kind == MarkKind.Sticky) { m.W = m.H = Math.Max(m.W, m.H); if (b.X < a.X) m.X = a.X - m.W; if (b.Y < a.Y) m.Y = a.Y - m.H; } }
        Wake();
    }
    void EraseAt(Point p)
    {
        if (MarkAt(p, 8) is not { } m) return; if (_mark == m) _mark = null; Off(m); _erased = true; Wake();
    }
    void EndDraw()
    {
        if (Tool == Tool.Erase) { if (_erased) { Push(_markBefore!); Changed(Current); } return; }
        if (_draft is not { } m) return; _draft = null; double s = _cam.S; bool click = Math.Abs(_mouse.X - _pressAt.X) + Math.Abs(_mouse.Y - _pressAt.Y) < 8;
        if (_stroke is { } path)
        {
            _stroke = null; if (path.Count < 2) { Wake(); return; }
            path = Smoothed(path, 0.7 / s); double x0 = path.Min(q => q.X), y0 = path.Min(q => q.Y), w = Math.Max(1 / s, path.Max(q => q.X) - x0), h = Math.Max(1 / s, path.Max(q => q.Y) - y0);
            (m.X, m.Y, m.W, m.H) = (x0, y0, w, h); m.Path = new(path.Count * 2); foreach (var q in path) { m.Path.Add(Math.Round((q.X - x0) / w, 4)); m.Path.Add(Math.Round((q.Y - y0) / h, 4)); }
        }
        else if (click)
        {   // One click is enough: it comes in a size that suits.
            if (m.IsLine) { m.W = 130 / s; m.H = m.Kind == MarkKind.Arrow ? -60 / s : 0; }
            else { (m.W, m.H) = m.Kind switch { MarkKind.Sticky => (116 / s, 116 / s), MarkKind.Round => (130 / s, 130 / s), _ => (170 / s, 110 / s) }; var c = OnBoard(_pressAt); m.X = c.X - m.W / 2; m.Y = c.Y - m.H / 2; }
        }
        else if (m.Kind == MarkKind.Arrow && ChildAt(_pressAt) is { } a && ChildAt(_mouse) is { } b && a != b)
        {   // From one note to another it is an arrow between the two, and follows both.
            Connect(a, b); ToolDone?.Invoke(); return;
        }
        Push(_markBefore!); Settle(m); Changed(Current);
        if (m.Kind == MarkKind.Pen) return;
        ToolDone?.Invoke(); PickMark(m); if (m.Kind == MarkKind.Sticky) MarkTextRequested?.Invoke(m, true);
    }
    /// A sticky note right there, from a menu.
    public void PutSticky(Point p)
    {
        if (!CanDraw || Busy) return; var c = OnBoard(p); double size = 116 / _cam.S; Push(Snapshot()); var m = new Mark { Kind = MarkKind.Sticky, X = c.X - size / 2, Y = c.Y - size / 2, W = size, H = size, Color = PaperColor };
        Settle(m); Changed(Current); PickMark(m); MarkTextRequested?.Invoke(m, true);
    }
    /// Leaves out the points that say nothing (Ramer, Douglas and Peucker), so that a long line stays small.
    static List<Point> Smoothed(List<Point> p, double off)
    {
        var keep = new bool[p.Count]; keep[0] = keep[^1] = true; var todo = new Stack<(int, int)>(); todo.Push((0, p.Count - 1));
        while (todo.Count > 0) { var (a, b) = todo.Pop(); double most = off; int at = -1; for (int i = a + 1; i < b; i++) { double d = Away(p[i], p[a], p[b]); if (d > most) { most = d; at = i; } } if (at > 0) { keep[at] = true; todo.Push((a, at)); todo.Push((at, b)); } }
        return p.Where((_, i) => keep[i]).ToList();
    }
    void CancelDraw()
    {
        if (_press == Press.Mark && _pulled && _markBefore != null) Back(_markBefore); else if (_press == Press.Draw && _erased && _markBefore != null) { Push(_markBefore); Changed(Current); }
        _draft = null; _stroke = null; _pulled = _erased = false; Wake();
    }
    void Back(string before) { Push(before); _pulled = false; Undo(); if (_redo.Count > 0) _redo.RemoveAt(_redo.Count - 1); }

    // ---------- moving and changing ----------

    bool PressMark(Point p, PointerPressedEventArgs e)
    {
        int grip = GripAt(p); var hit = grip >= 0 ? _mark : _arrow == null || MarkAt(p) != null ? MarkAt(p) : null;
        if (hit == null) { if (_mark != null) { _mark = null; ViewChanged?.Invoke(); } return false; }
        PickArrow(null); PickMark(hit); _grip = grip;
        if (e.ClickCount == 2 && hit.HasText && grip < 0) { _press = Press.None; e.Pointer.Capture(null); MarkTextRequested?.Invoke(hit, false); return true; }
        _press = Press.Mark; _pulled = false; _markBefore = null; return true;
    }
    void PullMark(Point p)
    {
        if (_mark is not { } m) return; if (!_pulled && Math.Abs(p.X - _pressAt.X) + Math.Abs(p.Y - _pressAt.Y) < 5) return;
        if (!_pulled) { _pulled = true; _markBefore = Snapshot(); Off(m); (Current.Marks ??= new()).Add(m); _markStart = new Rect(m.X, m.Y, 0, 0); _pullW = m.W; _pullH = m.H; }
        double dx = (p.X - _pressAt.X) / _cam.S, dy = (p.Y - _pressAt.Y) / _cam.S, least = 24 / _cam.S;
        if (_grip < 0) { m.X = _markStart.X + dx; m.Y = _markStart.Y + dy; }
        else if (m.IsLine) { if (_grip == 0) { m.X = _markStart.X + dx; m.Y = _markStart.Y + dy; m.W = _pullW - dx; m.H = _pullH - dy; } else { m.W = _pullW + dx; m.H = _pullH + dy; } }
        else if (m.Kind == MarkKind.Pen) { double f = Math.Max(0.1, Math.Max((_pullW + dx) / _pullW, (_pullH + dy) / _pullH)); m.W = _pullW * f; m.H = _pullH * f; }
        else { m.W = Math.Max(least, _pullW + dx); m.H = Math.Max(least, _pullH + dy); }
        Wake(); ViewChanged?.Invoke();
    }
    double _pullW, _pullH;
    void EndPull() { if (!_pulled || _mark is not { } m) return; _pulled = false; Push(_markBefore!); Off(m); Settle(m); Changed(Current); }

    /// Changes the chosen drawing as one step.
    public void ChangeMark(Mark m, Action<Mark> how) { if (!MarksOn(Current).Any(x => x.M == m)) return; Push(Snapshot()); how(m); Changed(Current); }
    public void SetLoose(Mark m, bool loose) => ChangeMark(m, x => { Off(x); x.Loose = loose; Settle(x); });
    public void SetMarkText(Mark m, string text, bool isNew) { string? t = text.Trim() == "" ? null : text.TrimEnd(); if (m.Text == t) return; if (!isNew) Push(Snapshot()); m.Text = t; Changed(Current); }
    public bool RemoveMark() { if (_mark is not { } m) return false; Push(Snapshot()); Off(m); _mark = null; Changed(Current); return true; }
    public void CopyMark(Mark m)
    {
        Push(Snapshot()); var o = OriginOf(StuckTo(m)); double by = 26 / _cam.S;
        var c = new Mark { Kind = m.Kind, X = m.X + o.X + by, Y = m.Y + o.Y + by, W = m.W, H = m.H, Thick = m.Thick, Color = m.Color, Text = m.Text, Path = m.Path?.ToList(), Loose = m.Loose }; Settle(c); Changed(Current); PickMark(c);
    }

    // ---------- links in notes ----------

    string? WebAt(Note n, Point p)
    {
        if (n.IsProject || n.Parent != Current || n.Text is not { Links: { } links, Body: { } body } t) return null;
        var r = CardRect(n, _cam); double s = WordScale(n, _cam.S); if (s < 0.45) return null;
        var at = body.HitTestPoint(new Point((p.X - r.X) / s - Pad, (p.Y - r.Y) / s - t.BodyY)); if (!at.IsInside) return null; int k = at.TextPosition;
        return links.Find(l => k >= l.From && k < l.From + l.Length)?.Link;
    }

    // ---------- showing ----------

    static readonly Dictionary<int, Note> Hues = new();
    public static Color InkOf(int color) => Palette.Led(Hues.TryGetValue(color, out var n) ? n : Hues[color] = new Note { Color = color });
    public static Color PaperOf(int color) => Palette.Swatch(color);

    void DrawPins(DrawingContext g, Note n, in Camera c, Rect view, double strength) { if (n.Pins == null || strength < 0.02 || c.Board.Album != null) return; var o = OriginOf(n); foreach (var m in n.Pins) DrawMark(g, m, o, c, view, strength); }
    void DrawMarks(DrawingContext g, in Camera c, Rect view, double strength, Note? entering, double wash)
    {
        if (c.Board.Album != null || strength < 0.02) return;
        // Going into a note, what sticks to its outside stays behind.
        foreach (var n in c.Board.Children) if (n.Pins != null && n != _lent) DrawPins(g, n, c, view, n == entering ? strength * (1 - Smooth(0, 0.5, wash)) : strength);
        if (c.Board.Marks != null) foreach (var m in c.Board.Marks) DrawMark(g, m, default, c, view, strength * (1 - Smooth(0.2, 0.9, wash)));
    }

    void DrawMark(DrawingContext g, Mark m, Vector o, in Camera c, Rect view, double strength)
    {
        double s = c.S; var r = OnScreen(m.Room.Translate(o), c); double wide = Math.Max(0.7, m.Thick * s); if (strength < 0.02 || !r.Inflate(wide * 4 + 14).Intersects(view) || Math.Max(r.Width, r.Height) < 2) return;
        var ink = new ImmutableSolidColorBrush(Palette.Fade(InkOf(m.Color), strength)); var pen = new ImmutablePen(ink, wide, null, PenLineCap.Round, PenLineJoin.Round);
        switch (m.Kind)
        {
            case MarkKind.Arrow or MarkKind.Line:
                var a = OnScreen(new Point(m.X, m.Y) + o, c); var b = OnScreen(new Point(m.X + m.W, m.Y + m.H) + o, c); double long_ = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2)); if (long_ < 1) break;
                g.DrawLine(pen, a, b); if (m.Kind == MarkKind.Line) break;
                double head = Math.Min(wide * 4.2 + 3, long_ * 0.45), way = Math.Atan2(b.Y - a.Y, b.X - a.X); var tip = new StreamGeometry();
                using (var t = tip.Open()) { t.BeginFigure(new(b.X - head * Math.Cos(way + 0.52), b.Y - head * Math.Sin(way + 0.52)), false); t.LineTo(b); t.LineTo(new(b.X - head * Math.Cos(way - 0.52), b.Y - head * Math.Sin(way - 0.52))); t.EndFigure(false); }
                g.DrawGeometry(null, pen, tip); break;
            case MarkKind.Box: double round = Math.Min(12 * wide / 3, Math.Min(r.Width, r.Height) / 4); g.DrawRectangle(null, pen, r, round, round); break;
            case MarkKind.Round: g.DrawEllipse(null, pen, r.Center, r.Width / 2, r.Height / 2); break;
            case MarkKind.Pen:
                if (m.Path is not { Count: >= 4 }) break; var line = new StreamGeometry(); var all = PathOf(m, o, c).ToArray();
                using (var t = line.Open()) { t.BeginFigure(all[0], false); for (int i = 1; i < all.Length - 1; i++) t.QuadraticBezierTo(all[i], new((all[i].X + all[i + 1].X) / 2, (all[i].Y + all[i + 1].Y) / 2)); t.LineTo(all[^1]); t.EndFigure(false); }
                g.DrawGeometry(null, pen, line); break;
            case MarkKind.Sticky:
                double corner = r.Width * 0.035, lift = r.Width * 0.03; var paper = Palette.Fade(PaperOf(m.Color), strength);
                g.DrawRectangle(new ImmutableSolidColorBrush(paper), null, new RoundedRect(r, corner), new BoxShadows(new BoxShadow { OffsetY = lift, Blur = lift * 4, Spread = -lift, Color = Color.FromArgb((byte)(90 * strength), 0, 0, 0) }));
                break;
        }
        if (m.HasText && m.Text != null && r.Width > 26) DrawMarkText(g, m, r, strength);
        if (m == _mark && _paper == null)
        {
            var line = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Accent), 1.5); if (!m.IsLine) g.DrawRectangle(null, line, r.Inflate(5), 6, 6);
            foreach (var q in Grips(m)) g.DrawEllipse(B(Palette.Panel), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Accent), 2), q, 5, 5);
        }
    }

    /// The words are laid out once on a sheet 140 wide, as large as they fit, and then drawn at any size.
    const double SheetW = 140, SheetPad = 11;
    static void DrawMarkText(DrawingContext g, Mark m, Rect r, double strength)
    {
        double high = SheetW * m.H / Math.Max(1e-9, m.W); var key = (m.Text!, Math.Round(high), 0.0, 0, Look.Version);
        if (m.Words == null || m.Key != key)
        {
            m.Words?.Dispose(); m.Key = key; var ink = B(Palette.Ink); var how = m.Kind == MarkKind.Sticky ? TextAlignment.Left : TextAlignment.Center; double room = SheetW - 2 * SheetPad, tall = Math.Max(8, high - 2 * SheetPad);
            if (m.Kind == MarkKind.Round) { room *= 0.76; tall *= 0.76; }
            for (double size = 17; ; size -= 1.5)
            {
                var t = new TextLayout(m.Text!, TextFace, size, ink, how, TextWrapping.Wrap, size <= 6.5 ? TextTrimming.CharacterEllipsis : TextTrimming.None, maxWidth: room, maxHeight: size <= 6.5 ? tall : double.PositiveInfinity, lineHeight: size * 1.3);
                if (size <= 6.5 || t.Height <= tall && t.Width <= room + 0.5) { m.Words = t; break; }
                t.Dispose();
            }
        }
        double k = r.Width / SheetW, show = Smooth(3, 6, 12 * k) * strength; if (show < 0.02) return; double wide = m.Kind == MarkKind.Round ? (SheetW - 2 * SheetPad) * 0.76 : SheetW - 2 * SheetPad, y = m.Kind == MarkKind.Sticky ? SheetPad : (high - m.Words.Height) / 2;
        using (g.PushOpacity(show)) using (g.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(r.X, r.Y))) m.Words.Draw(g, new Point((SheetW - wide) / 2, y));
    }

    void DrawDraft(DrawingContext g)
    {
        if (_draft is not { } m) { if (_press == Press.Mark && _pulled && _mark is { } held) Lands(g, Under(held, default)); return; } var view = new Rect(0, 0, VW, VH);
        if (_stroke is { } s)
        {
            var line = new StreamGeometry(); using (var t = line.Open()) { t.BeginFigure(OnScreen(s[0], _cam), false); foreach (var q in s.Skip(1)) t.LineTo(OnScreen(q, _cam)); t.EndFigure(false); }
            g.DrawGeometry(null, new ImmutablePen(new ImmutableSolidColorBrush(InkOf(m.Color)), InkWidth, null, PenLineCap.Round, PenLineJoin.Round), line); return;
        }
        if (m.Kind == MarkKind.Arrow && ChildAt(_pressAt) is { } a && ChildAt(_mouse) is { } b && a != b) { Lands(g, a); Lands(g, b); } else if (m.W != 0 || m.H != 0) Lands(g, Under(m, default));
        DrawMark(g, m, default, _cam, view, 1);
    }
    /// A line around the note it would stick to.
    void Lands(DrawingContext g, Note? n)
    {
        if (n == null) return; var r = CardRect(n, _cam).Inflate(RingRoom); var pen = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Palette.Accent, 0.75)), 2);
        if (n.IsProject && n.Album == null) Shapes.Draw(g, n.Form, null, pen, r, _cam.S); else if (n.IsRoundPicture) g.DrawEllipse(null, pen, r.Center, r.Width / 2, r.Height / 2); else g.DrawRectangle(null, pen, r, 12, 12);
    }
}
