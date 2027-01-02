using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace IdeasBoard;

/// Arrows between notes on the same board, and due dates.
public sealed partial class BoardView
{
    public event Action<Note, Arrow, Point>? ArrowMenuRequested;
    Note? _from;                                   // an arrow is being drawn from here
    bool _fromDrag;
    (Note From, Arrow Arrow)? _arrow;              // the arrow that is selected
    public bool Linking => _from != null;

    // ---------- making ----------

    /// The next click says where the arrow goes.
    public void BeginArrow(Note n) { if (n.Parent != Current) return; _from = n; _fromDrag = false; Focus(); Wake(); ViewChanged?.Invoke(); }
    public bool CancelArrow() { if (_from == null) return false; _from = null; Wake(); ViewChanged?.Invoke(); return true; }

    static Point LinkHandleAt(Note n, Rect r) => new(r.Right + RingRoom, r.Center.Y);
    bool OnLinkHandle(Point p)
    {
        if (Selected is not { Album: null } s || s.Parent != Current || Current.Album != null || _others.Count > 0) return false;
        var c = LinkHandleAt(s, CardRect(s, _cam)); return Math.Abs(p.X - c.X) < 11 && Math.Abs(p.Y - c.Y) < 11;
    }

    void EndArrow(Point p)
    {
        if (_from is not { } a) return;
        _from = null; var to = ChildAt(p); if (to == a || a.Parent != Current) { Wake(); ViewChanged?.Invoke(); return; }
        if (to != null) { Connect(a, to); return; }
        // On empty space: a new note at the end of the arrow. Both are one step to undo.
        var n = new Note();
        AddElements([n], p + new Vector(130 * _cam.S, 0), false, true, false);
        (a.Arrows ??= new()).Add(new Arrow { To = n.Id });
        if (n.Parent == Current) EditRequested?.Invoke(n, true);
    }

    public void Connect(Note a, Note b)
    {
        if (a == b || a.Arrows?.Any(x => x.To == b.Id) == true) return;
        Push(Snapshot()); (a.Arrows ??= new()).Add(new Arrow { To = b.Id });
        Activity.Add("edited", a); Changed(a);
    }

    // ---------- changing ----------

    public void SetArrowText(Note from, Arrow a, string text) { text = text.Trim(); if ((a.Text ?? "") == text) return; Push(Snapshot()); a.Text = text == "" ? null : text; Changed(from); }

    public void TurnArrow(Note from, Arrow a)
    {
        if (from.Parent?.Children.Find(n => n.Id == a.To) is not { } to) return;
        Push(Snapshot()); from.Arrows!.Remove(a); if (from.Arrows.Count == 0) from.Arrows = null;
        (to.Arrows ??= new()).RemoveAll(x => x.To == from.Id); to.Arrows.Add(new Arrow { To = from.Id, Text = a.Text }); _arrow = null; Changed(from);
    }

    public void RemoveArrow(Note from, Arrow a) { Push(Snapshot()); from.Arrows!.Remove(a); if (from.Arrows.Count == 0) from.Arrows = null; _arrow = null; Changed(from); }
    public bool RemoveSelectedArrow() { if (_arrow is not { } a || a.From.Arrows?.Contains(a.Arrow) != true) return false; RemoveArrow(a.From, a.Arrow); return true; }
    bool PickArrow((Note, Arrow)? a) { if (_arrow == null && a == null) return false; _arrow = a; Wake(); return a != null; }

    // ---------- where they run ----------

    readonly record struct Curve(Point A, Point M, Point B)
    {
        public Point At(double t) => new((1 - t) * (1 - t) * A.X + 2 * t * (1 - t) * M.X + t * t * B.X, (1 - t) * (1 - t) * A.Y + 2 * t * (1 - t) * M.Y + t * t * B.Y);
    }

    /// Where a line from the middle of a note towards a point leaves it.
    static Point EdgeOf(Note n, Rect r, Point to, double room)
    {
        var c = r.Center; double dx = to.X - c.X, dy = to.Y - c.Y, d = Math.Sqrt(dx * dx + dy * dy); if (d < 1) return c;
        double w = r.Width / 2 + room, h = r.Height / 2 + room;
        if (n.Outline is { } form) return Shapes.Edge(form, r.Inflate(room), to);
        double t = Math.Min(Math.Abs(dx) < 0.01 ? 1e9 : w / Math.Abs(dx), Math.Abs(dy) < 0.01 ? 1e9 : h / Math.Abs(dy));
        return new Point(c.X + dx * Math.Min(t, 0.98), c.Y + dy * Math.Min(t, 0.98));
    }

    /// An arrow that leaves a project downwards begins under its name.
    static Point PastName(Note n, Rect r, Point at, Point to, double s)
    {
        if (n.Foot == 0) return at; var name = WordsRect(n, r, s).Inflate(6 * Math.Min(1.4, s)); double dx = to.X - at.X, dy = to.Y - at.Y; if (name.Contains(to)) return at;
        for (int i = 0; i <= 60; i++) { var p = new Point(at.X + dx * i / 60, at.Y + dy * i / 60); if (!name.Contains(p)) continue; while (i < 60 && name.Contains(p)) { i++; p = new Point(at.X + dx * i / 60, at.Y + dy * i / 60); } return p; }
        return at;
    }

    static Curve Between(Note a, Rect ra, Note? b, Rect rb, double s)
    {
        // A slight bend, always to the same side, so that two arrows there and back do not cover each other.
        var p = ra.Center; var q = rb.Center; double dx = q.X - p.X, dy = q.Y - p.Y;
        var m = new Point((p.X + q.X) / 2 - dy * 0.05, (p.Y + q.Y) / 2 + dx * 0.05); double room = 11 * Math.Min(1.4, s);
        var from = EdgeOf(a, ra, m, room); var to = b == null ? q : EdgeOf(b, rb, m, room);
        from = PastName(a, ra, from, to, s); if (b != null) to = PastName(b, rb, to, from, s);
        return new Curve(from, new Point((from.X + to.X) / 2 - (to.Y - from.Y) * 0.12, (from.Y + to.Y) / 2 + (to.X - from.X) * 0.12), to);
    }

    /// Every arrow on a board whose two ends are both there. Notes being dragged count where they are.
    IEnumerable<(Note From, Arrow Arrow, Note To, Curve Line)> ArrowsOn(Camera c)
    {
        bool lifting = _lift != null && _lift.From == c.Board; var all = c.Board.Children; bool any = false;
        foreach (var n in all) if (n.Arrows != null) { any = true; break; }
        if (!any && !(lifting && _lift!.All.Any(k => k.N.Arrows != null))) yield break;
        var at = new Dictionary<string, (Note N, Rect R)>(all.Count);
        foreach (var n in all) at[n.Id] = (n, CardRect(n, c));
        if (lifting) { var held = Held(_lift!); foreach (var k in _lift!.All) at[k.N.Id] = (k.N, CardRect(k.N, held)); }
        foreach (var (n, r) in at.Values)
            if (n.Arrows != null) foreach (var a in n.Arrows)
                if (at.TryGetValue(a.To, out var b)) yield return (n, a, b.N, Between(n, r, b.N, b.R, c.S));
    }

    (Note, Arrow)? ArrowAt(Point p)
    {
        foreach (var (from, arrow, _, line) in ArrowsOn(_cam))
            for (int i = 0; i <= 40; i++) { var q = line.At(i / 40.0); if (Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y) < 12) return (from, arrow); }
        return null;
    }

    // ---------- drawing ----------

    void DrawArrows(DrawingContext g, in Camera c, Rect view, double strength)
    {
        if (c.S < 0.03 || strength < 0.02) return;
        foreach (var (from, arrow, _, line) in ArrowsOn(c))
        {
            if (!new Rect(line.A, line.B).Normalize().Inflate(80).Intersects(view)) continue;
            bool on = _arrow is { } x && x.Arrow == arrow;
            DrawArrow(g, line, on ? Palette.Accent : Palette.Fade(from.Color == 0 && from.CustomHue == null ? Palette.SoftInk : Palette.Led(from), 0.9 * strength), c.S);
            if (arrow.Text != null && c.S > 0.35) {   // On a short arrow the words stand above it, so that the arrow stays in sight.
                var m = line.At(0.5); double run = Math.Sqrt(Math.Pow(line.B.X - line.A.X, 2) + Math.Pow(line.B.Y - line.A.Y, 2)) / Math.Min(1.3, c.S);
                if (run < arrow.Text.Length * 7.5 + 80) m = m.WithY(Math.Min(m.Y, Math.Min(line.A.Y, line.B.Y)) - 20 * Math.Min(1.3, c.S));
                Label(g, arrow.Text, m.X, m.Y, Math.Min(1.3, c.S), 220, true); }
        }
    }

    static void DrawArrow(DrawingContext g, Curve l, Color color, double s)
    {
        double length = Math.Sqrt((l.B.X - l.A.X) * (l.B.X - l.A.X) + (l.B.Y - l.A.Y) * (l.B.Y - l.A.Y)); if (length < 4) return;
        double wide = Math.Clamp(2.2 * s, 0.8, 3), head = Math.Min(Math.Clamp(11 * s, 3, 15), length * 0.4);
        var pen = new ImmutablePen(new ImmutableSolidColorBrush(color), wide, null, PenLineCap.Round, PenLineJoin.Round);
        var line = new StreamGeometry();
        using (var o = line.Open())
        {
            o.BeginFigure(l.A, false); o.QuadraticBezierTo(l.M, l.B); o.EndFigure(false);
            double a = Math.Atan2(l.B.Y - l.M.Y, l.B.X - l.M.X);
            Point Side(double by) => new(l.B.X - head * Math.Cos(a + by), l.B.Y - head * Math.Sin(a + by));
            o.BeginFigure(Side(0.55), false); o.LineTo(l.B); o.LineTo(Side(-0.55)); o.EndFigure(false);
        }
        g.DrawGeometry(null, pen, line);
        g.DrawEllipse(new ImmutableSolidColorBrush(color), null, l.A, wide * 1.3, wide * 1.3);   // it starts with a dot
    }

    /// The arrow that is being drawn, and the note it would go to.
    void DrawNewArrow(DrawingContext g)
    {
        if (_from is not { } a || a.Parent != Current) return;
        var to = ChildAt(_mouse); if (to == a) return;
        DrawArrow(g, Between(a, CardRect(a, _cam), to, to == null ? new Rect(_mouse, new Size(0, 0)) : CardRect(to, _cam), _cam.S), Palette.Accent, Math.Max(0.7, _cam.S));
        if (to == null) return;
        var r = CardRect(to, _cam); var pen = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Accent), 2);
        if (to.Outline is { } form) Shapes.Draw(g, form, null, pen, r.Inflate(RingRoom), _cam.S); else g.DrawRectangle(null, pen, r.Inflate(RingRoom), 12, 12);
    }

    // ---------- due dates ----------

    /// Something that repeats was done: its name, and the day it is due again.
    public event Action<string, DateOnly>? CameBack;
    /// Gives notes, or one step of a list, a date, a time on it and how often it comes back. null takes the date away, and the rest with it.
    public void SetDue(IReadOnlyList<Note> list, int? step, DateOnly? on, TimeOnly? at = null, Every? every = null)
    {
        list = Reals(list); if (list.Count == 0) return; Push(Snapshot());
        foreach (var n in list)
        {
            if (step is { } k && (n.Items == null || k >= n.Items.Count)) continue; Dues.Set(n, step, on, at, every);
            Forget(n); if (!n.IsProject) Measure(n); Activity.Add("edited", n); Changed(n);
        }
        list[0].Parent?.Refit();
    }

    /// Checks something off from the calendar, or takes that back.
    public void SetDone(Due d, bool on)
    {
        if (Root.Find(d.Note.Id) is not { } n) return;
        if (d.Step != null) { int i = n.Items!.IndexOf(d.Step); if (i >= 0 && d.Step.Done != on) Toggle(n, i); return; }
        Push(Snapshot()); var next = Dues.Check(n, null, on, Dues.Today); Forget(n); if (!n.IsProject) Measure(n);
        Activity.Add(on ? "checked" : "edited", n, on ? Search.TitleOf(n) : null); Changed(n); if (next is { } day) CameBack?.Invoke(Search.TitleOf(n), day);
    }

    public int? StepAt(Note n, Point p)
    {
        if (!n.HasSteps || n.Text is not { } t || n.Parent != Current) return null;
        double y = (p.Y - CardRect(n, _cam).Y) / _cam.S;
        for (int i = 0; i < t.Rows.Count; i++) if (y >= t.Rows[i].Y - 3 && y <= t.Rows[i].Y + t.Rows[i].Text.Height + 3) return i;
        return null;
    }
}
