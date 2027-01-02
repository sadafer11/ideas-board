using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace IdeasBoard;

/// The whole main board in a corner, with a frame around the part in the window. It grows under the pointer;
/// a click on a project goes there, and what is dragged onto it moves there.
public sealed class MiniMap : Control
{
    public const double SmallW = 208, SmallH = 136;
    readonly BoardView _board; bool _press, _pan, _ticking; Rect _all; Point _from; Point? _mouse; double _grown; long _at; Note? _over;
    /// Things being dragged over the map: where, and what they would move into. Null: the main board itself.
    (Point P, Note? To, bool Fits)? _held;
    public MiniMap(BoardView board) { _board = board; Width = SmallW; Height = SmallH; Cursor = new Cursor(StandardCursorType.Hand); board.Map = Carried; }

    /// Something larger covers the board, so there is nothing to find on it.
    public bool Away;
    public void Refresh()
    {
        var root = _board.Root; bool show = false; int want = Settings.Now.Map; if (!_board.Carrying) _held = null;
        if (want != 2 && root.ContentBounds() is { } b)
        {
            var all = new Rect(b.x0, b.y0, b.x1 - b.x0, b.y1 - b.y0);
            // What is held is not on the board, but the map stays as it was.
            if (!_board.Carrying || _all.Width == 0) _all = all.Inflate(Math.Max(all.Width, all.Height) * 0.03 + 20);
            // Useful once there is something on the main board that is not in the window.
            show = want == 1 || (_board.Current == root ? root.Children.Count > 3 && !_board.Looking && !_board.ViewOnMain.Inflate(4).Contains(all)
                : root.Children.Count > 1 && !_board.Looking && (_board.Current.Album == null || _board.Carrying));
        }
        show &= !Away; if (IsVisible && !show) { _grown = 0; _mouse = null; _press = false; Fix(); }
        IsVisible = show; if (show) InvalidateVisual();
    }

    // ---------- growing ----------

    bool Wide => _held != null || _mouse != null || _press;
    void Wake() { InvalidateVisual(); if (_ticking || TopLevel.GetTopLevel(this) is not { } top) return; _ticking = true; _at = System.Diagnostics.Stopwatch.GetTimestamp(); top.RequestAnimationFrame(Tick); }
    void Tick(TimeSpan _)
    {
        double dt = Math.Min(0.15, System.Diagnostics.Stopwatch.GetElapsedTime(_at).TotalSeconds); _at = System.Diagnostics.Stopwatch.GetTimestamp(); double want = IsVisible && Wide ? 1 : 0;
        _grown += (want - _grown) * (1 - Math.Exp(-dt * 13)); if (Math.Abs(want - _grown) < 0.004) _grown = want; Fix(); InvalidateVisual();
        if (_grown != want) TopLevel.GetTopLevel(this)?.RequestAnimationFrame(Tick); else _ticking = false;
    }
    void Fix()
    {
        var room = _board.Bounds.Size; double w = Math.Max(SmallW, Math.Min(440, room.Width * 0.42)), h = Math.Max(SmallH, Math.Min(290, room.Height * 0.44));
        Width = SmallW + (w - SmallW) * _grown; Height = SmallH + (h - SmallH) * _grown; ZIndex = _grown > 0 ? 1 : 0;   // large, it lies over the bar at the bottom
    }

    // ---------- where things are ----------

    (double S, double X, double Y) Fit() { double top = 24 * _grown, s = Math.Max(1e-6, Math.Min((Width - 20) / _all.Width, (Height - 20 - top) / _all.Height)); return (s, Width / 2 - s * _all.Center.X, (Height + top) / 2 - s * _all.Center.Y); }
    static Rect Place(Note n, (double S, double X, double Y) f) => new(f.X + f.S * n.X, f.Y + f.S * n.Y, Math.Max(2, n.W * f.S), Math.Max(2, n.H * f.S));
    /// The part of the main board that is in the window.
    Rect Seen((double S, double X, double Y) f) { var v = _board.ViewOnMain; return new Rect(f.X + f.S * v.X, f.Y + f.S * v.Y, v.Width * f.S, v.Height * f.S); }
    static bool IsPlace(Note n) => n.IsProject && n.Holds;
    /// What lies at a point of the map: projects and albums first, with a little room around them.
    public Note? At(Point p, bool places)
    {
        var f = Fit(); var all = _board.Root.Children;
        for (int i = all.Count - 1; i >= 0; i--) if (IsPlace(all[i]) && Place(all[i], f).Inflate(3).Contains(p)) return all[i];
        if (!places) for (int i = all.Count - 1; i >= 0; i--) if (!IsPlace(all[i]) && Place(all[i], f).Inflate(1).Contains(p)) return all[i];
        return null;
    }
    Point OnBoard(Point p) { var (s, x, y) = Fit(); return new Point((p.X - x) / s, (p.Y - y) / s); }

    // ---------- things dragged from the board ----------

    /// The board asks this for everything that is being dragged. p is null when nothing is any more.
    BoardView.MapSpot? Carried(Point? p, IReadOnlyList<Note> list)
    {
        if (p == null || !IsVisible || _board.TranslatePoint(p.Value, this) is not { } q || !new Rect(0, 0, Width, Height).Contains(q)) { if (_held != null) { _held = null; Wake(); } return null; }
        var to = At(q, true); bool fits = to == null || BoardView.CanHold(to, list); _held = (q, to, fits); Wake();
        return new BoardView.MapSpot(to, OnBoard(q), Fit().S, fits);
    }

    // ---------- drawing ----------

    /// A map is quiet: thin shapes on the ground, with the part in the window framed.
    public override void Render(DrawingContext g)
    {
        var box = new Rect(0, 0, Width, Height); var f = Fit(); var (s, x, y) = f; double round = Rounds.Value(Rounds.Panel);
        g.FillRectangle(Brushes.Transparent, box);   // glass alone lets the pointer through
        if (Look.Glass) Glass.Draw(g, box, round); else g.DrawRectangle(new SolidColorBrush(Palette.Panel), new Pen(new SolidColorBrush(Palette.Edge), 1), new RoundedRect(box.Deflate(0.5), round), new BoxShadows(new BoxShadow { OffsetY = 6, Blur = 26, Color = Color.FromArgb((byte)(70 * _grown), 0, 0, 0) }));
        using var clip = g.PushClip(new RoundedRect(box.Deflate(1), round - 1)); var near = _held is { } h ? h.Fits ? h.To : null : _pan ? null : _over; double names = Math.Clamp(_grown * 2 - 1, 0, 1);
        var here = _board.Current; while (here.Parent is { Parent: not null } up) here = up;
        var said = Names(f, box, near, _held != null ? null : Seen(f)); var named = said.Where(l => l.N != near).Select(l => l.N).ToHashSet();
        foreach (var n in _board.Root.Children)
        {
            var r = Place(n, f); bool lit = n == near, strong = lit || n == here; var c = Tint(n);
            if (n.Album != null) Stack(g, r, c, strong);
            else
            {
                double more = c == Palette.Ink ? 1 : 1.9; Form(g, n, r, Fill(c, (strong ? 0.3 : 0.15) * more), new Pen(Fill(c, Math.Min(1, (strong ? 0.8 : 0.34) * more)), 1));
                // Its name, or what it holds when there is no room for that: never both on top of each other.
                if (names > 0 && IsPlace(n) && r.Width > 30 && !named.Contains(n)) using (g.PushOpacity(names)) Inside(g, new Camera(_board.Root, s, x, y).ToChild(n), r);
                else if (!IsPlace(n) && n.Kind != ElementKind.Image && r.Width > 16 && r.Height > 6) g.DrawRectangle(Fill(Palette.Ink, 0.4), null, new Rect(r.X + r.Width * 0.12, r.Y + Math.Min(r.Height * 0.3, 5), Math.Min(r.Width * 0.5, 22), 1.5), 0.75, 0.75);
            }
        }
        if (_held == null)
        {
            var w = Seen(f);
            if (w.Width < 12) g.DrawEllipse(new SolidColorBrush(Palette.Accent), new Pen(new SolidColorBrush(Palette.Panel), 1.5), w.Center, 4, 4);
            else if (!w.Contains(box))
            {
                w = w.Intersect(box.Deflate(3)); double corner = Math.Min(7, Math.Min(w.Width, w.Height) / 3);
                if (w.Width > 0 && w.Height > 0) g.DrawRectangle(Fill(Palette.Accent, 0.06), new Pen(new SolidColorBrush(Palette.Accent), 1.25), w, corner, corner);
            }
        }
        if (names > 0) using (g.PushOpacity(names))
        {
            foreach (var l in said)
            {
                if (l.N == near) g.DrawRectangle(new SolidColorBrush(Palette.Panel), new Pen(Fill(Palette.Ink, 0.2), 1), l.At.Inflate(new Thickness(5, 2)), 6, 6);
                g.DrawText(l.Text, l.At.Position);
            }
            g.DrawText(Say(box.Width - 32), new Point(16, 11));
        }
        if (_held is { } d)
        {
            double k = 0; foreach (var n in _board.Carried)
            {
                double wide = Math.Clamp(n.W * s, 12, 60), high = Math.Clamp(n.H * s, 9, 60); var r = new Rect(d.P.X + 8 + k, d.P.Y + 8 + k, wide, high);
                g.DrawRectangle(new SolidColorBrush(Palette.Mix(Palette.Panel, Tint(n), 0.5)), new Pen(new SolidColorBrush(d.Fits ? Palette.Accent : Palette.SoftInk), 1.5), r, 4, 4); if ((k += 4) > 12) break;
            }
        }
    }

    static IBrush Fill(Color c, double much) => new SolidColorBrush(Palette.Fade(c, much));
    static Color Tint(Note n) => n.Color == 0 && n.CustomHue == null ? Palette.Ink : Palette.Led(n);
    static void Form(DrawingContext g, Note n, Rect r, IBrush? fill, IPen? line)
    {
        double k = Math.Min(n.IsProject ? 9 : 5, Math.Min(r.Width, r.Height) * 0.24); if (n.Outline is Shape.Circle or Shape.Pill) Shapes.Draw(g, n.Outline.Value, fill, line, r, 0.3); else g.DrawRectangle(fill, line, r, k, k);
    }
    /// An album: a few cards, like on the board.
    static void Stack(DrawingContext g, Rect r, Color c, bool strong)
    {
        double w = r.Width * 0.38, h = Math.Min(w * 1.42, r.Height * 0.66); var mid = new Point(r.Center.X, r.Y + r.Height * 0.37); var line = new Pen(Fill(c, strong ? 0.8 : 0.38), 1);
        foreach (var (turn, side) in new[] { (10.0, 1.0), (-10, -1), (0, 0) })
            using (g.PushTransform(Matrix.CreateRotation(turn * Math.PI / 180) * Matrix.CreateTranslation(mid.X + side * r.Width * 0.2, mid.Y)))
            { var card = new Rect(-w / 2, -h / 2, w, h); double k = Math.Min(4, w / 5); g.DrawRectangle(new SolidColorBrush(Palette.Panel), null, card, k, k); g.DrawRectangle(Fill(c, strong ? 0.34 : 0.18), line, card, k, k); }
    }
    /// The arrangement within a project, very small.
    static void Inside(DrawingContext g, Camera c, Rect r)
    {
        foreach (var k in c.Board.Children.Take(80)) { var q = new Rect(c.TX + c.S * k.X, c.TY + c.S * k.Y, k.W * c.S, k.H * c.S).Intersect(r); if (q.Width > 1.5 && q.Height > 1) Form(g, k, q, Fill(Tint(k), 0.28), null); }
    }
    static FormattedText Text(string t, double size, Color c, double most, FontWeight weight = FontWeight.Normal) => new(t, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(weight == FontWeight.Normal ? Look.Text : Look.Title), size, new SolidColorBrush(c)) { MaxTextWidth = Math.Max(1, most), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };

    public readonly record struct Name(Note N, FormattedText Text, Rect At);
    /// The names on the large map. Each stands in its own shape, or under it when there is room; one that would lie over something else waits for the pointer.
    public List<Name> Names((double S, double X, double Y) f, Rect box, Note? near, Rect? seen = null)
    {
        var list = new List<Name>(); if (_grown <= 0.5) return list;
        var all = _board.Root.Children; var shapes = all.Select(n => (N: n, R: Place(n, f))).ToList(); var free = new Rect(8, 30, Math.Max(1, box.Width - 16), Math.Max(1, box.Height - 36));
        foreach (var (n, r) in shapes.Where(p => IsPlace(p.N) || p.N == near).OrderByDescending(p => p.N == near).ThenByDescending(p => p.R.Width * p.R.Height))
        {
            bool mine = n == near; double full = Text(Search.TitleOf(n), 10.5, Palette.Ink, 400, FontWeight.SemiBold).Width; var ink = mine ? Palette.Ink : Palette.Mix(Palette.SoftInk, Palette.Ink, 0.6);
            if (mine)
            {   // The one under the pointer is always said in full, above everything.
                var t = Text(Search.TitleOf(n), 10.5, ink, 200, FontWeight.SemiBold); double w = Math.Min(200, t.Width) + 1; double by = r.Bottom + 5 + t.Height < box.Height - 6 ? r.Bottom + 5 : r.Y - t.Height - 5;
                list.Add(new(n, t, new Rect(Math.Clamp(r.Center.X - w / 2, 12, Math.Max(12, box.Width - w - 12)), Math.Clamp(by, 30, Math.Max(30, box.Height - t.Height - 8)), w, t.Height))); continue;
            }
            // In the middle of its shape, in as many lines as fit; an album has it below. Words are not broken.
            bool pile = n.Album != null; double inner = pile ? r.Width + 2 : r.Width * (Shapes.Middle(n.Form) ? 0.88 : 1) - 8, high = pile ? 28 : r.Height * (n.IsCircle ? 0.75 : 1) - 6, size = 10.5;
            FormattedText Lines() { var l = Text(Search.TitleOf(n), size, ink, inner, FontWeight.SemiBold); l.MaxLineCount = Math.Max(1, (int)(high / (size * 1.25))); l.TextAlignment = TextAlignment.Center; return l; }
            double longest = Search.TitleOf(n).Split(' ').Max(k => Text(k, size, ink, 400, FontWeight.SemiBold).Width); if (longest > inner - 1) size = 9; if (longest * size / 10.5 > inner - 1 && inner < 40 || high < 11) continue;
            var name = Lines(); double left = r.Center.X - inner / 2; double wide = Math.Min(inner, name.Width), y0 = pile ? r.Y + r.Height * 0.74 : r.Center.Y - name.Height / 2;
            // The frame of the window does not run through the words: they step aside a little, within their shape.
            bool Cut(double top) => seen is { } v && v.X < left + inner && v.Right > left && (Crosses(v.Y, top) || Crosses(v.Bottom, top)); bool Crosses(double line, double top) => line > top - 2 && line < top + name.Height + 1;
            double spare = pile ? 0 : Math.Max(0, (r.Height * (n.IsCircle ? 0.94 : 1) - 4 - name.Height) / 2), best = Enumerable.Range(0, (int)spare * 2 + 1).Select(i => (i + 1) / 2 * (i % 2 == 0 ? 1.0 : -1)).FirstOrDefault(d => !Cut(y0 + d));
            var at = new Rect(r.Center.X - wide / 2, y0 + best, wide, name.Height); name.MaxTextWidth = wide + 1;
            if (!free.Contains(at) || list.Any(l => l.At.Intersects(at)) || shapes.Any(p => p.N != n && p.R.Deflate(2).Intersects(at.Deflate(2)) && (p.N.Album == null || !pile))) continue;
            list.Add(new(n, name, at));
        }
        list.Reverse(); return list;   // the one under the pointer is drawn last
    }
    /// What a click or letting go would do.
    public string Saying => _held is { } h ? h.To == null ? "Put here on the main board" : h.Fits ? _board.Leaves(h.To) ? "Move to " + Search.TitleOf(h.To) : "Already in " + Search.TitleOf(h.To) : Search.TitleOf(h.To) + " fills itself"
        : _over != null && !_pan ? "Go to " + Search.TitleOf(_over) : "Click a place, or drag to look around";
    FormattedText Say(double most) => Text(Saying, 11.5, _over != null || _held != null ? Palette.Ink : Palette.SoftInk, most);

    // ---------- the pointer ----------

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e); e.Handled = true; if (_board.Carrying || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _press = true; _pan = false; _from = e.GetPosition(this); _mouse = _from; _over = At(_from, false); e.Pointer.Capture(this); Wake();
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e); var p = e.GetPosition(this); if (_board.Carrying) return; _mouse = p;
        if (_press && !_pan && Math.Abs(p.X - _from.X) + Math.Abs(p.Y - _from.Y) > 5) _pan = true;
        if (_pan) { var q = OnBoard(p); _board.LookAt(q.X, q.Y, false); } else if (!_press) _over = At(p, false);
        Wake();
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e); bool click = _press && !_pan; _press = _pan = false; e.Pointer.Capture(null); var p = e.GetPosition(this); if (!new Rect(0, 0, Width, Height).Contains(p)) _mouse = null;
        if (click) Click(p); Wake();
    }
    public void Click(Point p)
    {
        if (At(p, false) is { } n) { if (IsPlace(n)) _board.FlyTo(n); else _board.Reveal(n); return; }
        var q = OnBoard(p); _board.LookAt(q.X, q.Y, true);
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); _press = _pan = false; Wake(); }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); if (_press) return; _mouse = null; _over = null; Wake(); }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e) { base.OnPointerWheelChanged(e); e.Handled = true; _board.ZoomStep(e.Delta.Y * 0.26); }

    public Point PointOf(Note n) => Place(n, Fit()).Center;
}
