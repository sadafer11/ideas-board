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

    (double S, double X, double Y) Fit() { double top = 22 * _grown, s = Math.Max(1e-6, Math.Min((Width - 16) / _all.Width, (Height - 16 - top) / _all.Height)); return (s, Width / 2 - s * _all.Center.X, (Height + top) / 2 - s * _all.Center.Y); }
    static Rect Place(Note n, (double S, double X, double Y) f) => new(f.X + f.S * n.X, f.Y + f.S * n.Y, Math.Max(2, n.W * f.S), Math.Max(2, n.H * f.S));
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

    public override void Render(DrawingContext g)
    {
        var box = new Rect(0, 0, Width, Height); var f = Fit(); var (s, x, y) = f;
        g.FillRectangle(Brushes.Transparent, box);   // glass alone lets the pointer through
        if (Look.Glass) Glass.Draw(g, box, Rounds.Value(Rounds.Panel)); else g.DrawRectangle(new SolidColorBrush(Palette.Panel), new Pen(new SolidColorBrush(Palette.Edge), 1), new RoundedRect(box.Deflate(0.5), Rounds.Value(Rounds.Panel)), new BoxShadows(new BoxShadow { OffsetY = 6, Blur = 26, Color = Color.FromArgb((byte)(70 * _grown), 0, 0, 0) }));
        using var clip = g.PushClip(new RoundedRect(box.Deflate(1), Rounds.Value(Rounds.Panel) - 1)); var near = _held is { } h ? h.Fits ? h.To : null : _pan ? null : _over; double names = Math.Clamp(_grown * 2 - 1, 0, 1);
        foreach (var n in _board.Root.Children)
        {
            var r = Place(n, f); var c = new SolidColorBrush(Tint(n)); bool lit = n == near; Form(g, n, r, c, null);
            if (names > 0 && IsPlace(n) && n.Album == null && r.Width > 30) using (g.PushOpacity(names * 0.55)) Inside(g, new Camera(_board.Root, s, x, y).ToChild(n), r);
            if (lit) Form(g, n, r.Inflate(3), null, new Pen(new SolidColorBrush(Palette.Accent), 2));
        }
        if (_held == null)
        {
            var v = _board.ViewOnMain; var w = new Rect(x + s * v.X, y + s * v.Y, v.Width * s, v.Height * s);
            if (w.Width < 8) g.DrawEllipse(new SolidColorBrush(Palette.Accent), new Pen(new SolidColorBrush(Palette.Panel), 1.5), w.Center, 4.5, 4.5);
            else g.DrawRectangle(new SolidColorBrush(Palette.Fade(Palette.Accent, 0.08)), new Pen(new SolidColorBrush(Palette.Accent), 1.5), w.Intersect(box.Deflate(2)), 5, 5);
        }
        if (names > 0) using (g.PushOpacity(names))
        {
            foreach (var n in _board.Root.Children) if (IsPlace(n)) Label(g, n, Place(n, f), box);
            var said = Say(box.Width - 28); g.DrawText(said, new Point(14, 8));
        }
        if (_held is { } d)
        {
            double k = 0; foreach (var n in _board.Carried)
            {
                double wide = Math.Clamp(n.W * s, 12, 60), high = Math.Clamp(n.H * s, 9, 60); var r = new Rect(d.P.X + 8 + k, d.P.Y + 8 + k, wide, high);
                g.DrawRectangle(new SolidColorBrush(Tint(n)), new Pen(new SolidColorBrush(d.Fits ? Palette.Accent : Palette.SoftInk), 1.5), r, 4, 4); if ((k += 4) > 12) break;
            }
        }
    }

    static Color Tint(Note n) => n.Color == 0 && n.CustomHue == null ? Palette.Mix(Palette.Edge, Palette.SoftInk, 0.25) : Palette.Mix(Palette.Card(n), Palette.Led(n), 0.35);
    static void Form(DrawingContext g, Note n, Rect r, IBrush? fill, IPen? line)
    {
        if (n.Outline is { } form) Shapes.Draw(g, form, fill, line, r, 0.3); else g.DrawRectangle(fill, line, r, Math.Min(3, r.Height / 3), Math.Min(3, r.Height / 3));
    }
    /// The arrangement within a project, very small.
    static void Inside(DrawingContext g, Camera c, Rect r)
    {
        var fill = new SolidColorBrush(Palette.Panel);
        foreach (var k in c.Board.Children.Take(80)) { var q = new Rect(c.TX + c.S * k.X, c.TY + c.S * k.Y, k.W * c.S, k.H * c.S).Intersect(r); if (q.Width > 1.5 && q.Height > 1) Form(g, k, q, fill, null); }
    }
    static FormattedText Text(string t, double size, Color c, double most, FontWeight weight = FontWeight.Normal) => new(t, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Look.Text, FontStyle.Normal, weight), size, new SolidColorBrush(c)) { MaxTextWidth = Math.Max(1, most), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
    static void Label(DrawingContext g, Note n, Rect r, Rect box)
    {
        var t = Text(Search.TitleOf(n), 10.5, Palette.Ink, Math.Max(70, r.Width + 16), FontWeight.SemiBold); double w = t.Width + 8, h = t.Height + 2;
        var at = new Rect(Math.Clamp(r.Center.X - w / 2, 4, Math.Max(4, box.Width - w - 4)), Math.Clamp(r.Center.Y - h / 2, 28, Math.Max(28, box.Height - h - 4)), w, h);
        g.DrawRectangle(new SolidColorBrush(Palette.Fade(Palette.Panel, 0.82)), null, at, 6, 6); g.DrawText(t, new Point(at.X + 4, at.Y + 1));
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
