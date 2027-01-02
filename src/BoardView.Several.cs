using Avalonia.Media.Immutable;
using Avalonia;
using Avalonia.Media;

namespace IdeasBoard;

/// Working with several notes at once, lining them up, and the map's view of the board.
public sealed partial class BoardView
{
    bool _single;                    // a press on one of several selected notes that has not become a drag yet
    List<Note> _framed = new();
    static Rect Between(Point a, Point b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    /// Adds a note to the selection, or takes it out.
    void Pick(Note n)
    {
        var now = Picked;
        if (!now.Remove(n)) now.Add(n);
        PickAll(now);
    }

    void PickAll(IEnumerable<Note> list)
    {
        var all = list.Distinct().ToList();
        Selected = all.Count > 0 ? all[0] : null; _others.AddRange(all.Skip(1));
        Wake(); ViewChanged?.Invoke();
    }
    public void SelectEverything() { if (Current.Album is not { Listed: true }) PickAll(Current.Children.ToList()); }

    /// The part of the window that everything selected takes up.
    public Rect PickedRect() { Rect? all = null; foreach (var n in Picked) { var r = ScreenRect(n); all = all?.Union(r) ?? r; } return all ?? default; }

    public void SetColor(IReadOnlyList<Note> list, int c)
    {
        list = Reals(list); if (list.All(n => n.Color == c && n.CustomHue == null)) return;
        Push(Snapshot());
        foreach (var n in list) { n.Color = c; n.CustomHue = null; Activity.Add("edited", n); Changed(n); }
    }

    /// Dragging a slider is one step to undo, so only its first change is recorded.
    public void SetCustomColor(IReadOnlyList<Note> list, double hue, double strength, bool first)
    {
        list = Reals(list); if (first) { Push(Snapshot()); foreach (var n in list) Activity.Add("edited", n); }
        foreach (var n in list) { n.CustomHue = hue; n.CustomStrength = strength; Changed(n); }
    }

    /// Into the trash, from where they can be put back.
    public void Delete(IReadOnlyList<Note> list)
    {
        if (Busy || list.Count == 0 || list.Any(n => n.Parent == null) || Refuses(list)) return;
        Push(Snapshot());
        foreach (var n in list) { Activity.Add("deleted", n); Trash.Add(n); Leave(n.Parent!, n); }
        Selected = null; _hover = null;
        Changed(Current);
    }

    /// Takes notes, with their contents, out of this board and puts them beside it.
    public void MoveOut(IReadOnlyList<Note> list)
    {
        if (Busy || list.Count == 0 || list[0].Parent is not { Parent: { } outer } board || Refuses(list)) return;
        Push(Snapshot());
        foreach (var was in list)
        {
            var n = Take(was);
            n.Parent = outer; (n.X, n.Y) = Beside(outer, n, board.X + board.W + 30, board.Y);
            outer.Add(n);
            Activity.Add("moved", n); n.Modified = DateTimeOffset.Now;
        }
        CloseAlbum(board, false); Changed(outer);
        FlyTo(outer);
    }

    /// Makes a new project out of notes, in the arrangement they have.
    public void PutTogether(IReadOnlyList<Note> list)
    {
        if (Busy || list.Count == 0 || Refuses(list)) return;
        if (Current.Album != null) { NewAlbum(null, list); return; }
        Push(Snapshot());
        double x0 = list.Min(n => n.X), y0 = list.Min(n => n.Y), x1 = list.Max(n => n.X + n.W), y1 = list.Max(n => n.Y + n.H);
        var into = new Note { Appear = 0.6 }; into.VK = into.K;
        foreach (var n in list) Current.Children.Remove(n);
        into.Parent = Current; Measure(into);
        into.X = (x0 + x1) / 2 - into.W / 2; into.Y = (y0 + y1) / 2 - into.H / 2;
        Current.Add(into);
        foreach (var n in list) { n.X -= x0 - 60; n.Y -= y0 - 60; into.Add(n); Activity.Add("moved", n); }
        into.MakeRoom(); into.VK = into.K; into.VIX = into.IX; into.VIY = into.IY;
        Selected = into; Changed(into);
        EditRequested?.Invoke(into, true);
    }

    public void Duplicate(IReadOnlyList<Note> list)
    {
        if (Busy || list.Count == 0 || list[0].Parent is not { IsAuto: false } board) return;
        Push(Snapshot());
        double dx = list.Max(n => n.X + n.W) - list.Min(n => n.X) + 24; var made = new List<Note>();
        foreach (var n in list)
        {
            var c = Copy(n); c.Parent = board; c.Appear = 0.6;
            (c.X, c.Y) = Beside(board, c, n.X + dx, n.Y);
            AddTo(board, c); Activity.Add("created", c); made.Add(c);
        }
        PickAll(made); Changed(made[0]); BringIntoView(); PickAll(made); // flying lets go of the selection
    }

    /// Moves the view just enough to show what is selected.
    void BringIntoView()
    {
        if (Current.Album is { Open: true } && Selected is { } shown && shown.Parent == Current) { RollInto(shown.Y, shown.H, Current); ViewChanged?.Invoke(); Wake(); return; }
        var r = PickedRect(); var room = new Rect(30, 110, VW - 60, VH - 210);
        double z = Math.Min(1, Math.Min(room.Width / r.Width, room.Height / r.Height));
        if (z < 1) { Fly(_cam with { S = _cam.S * z, TX = room.Center.X - (r.Center.X - _cam.TX) * z, TY = room.Center.Y - (r.Center.Y - _cam.TY) * z }, null); return; }
        double dx = r.X < room.X ? room.X - r.X : r.Right > room.Right ? room.Right - r.Right : 0, dy = r.Y < room.Y ? room.Y - r.Y : r.Bottom > room.Bottom ? room.Bottom - r.Bottom : 0;
        if (dx != 0 || dy != 0) Fly(_cam with { TX = _cam.TX + dx, TY = _cam.TY + dy }, null);
    }

    /// Puts copied notes down around a point.
    public void Paste(IReadOnlyList<Note> list, Point p)
    {
        if (Busy || list.Count == 0) return;
        OutOfAuto(); if (!CanHold(Current, list)) CloseAlbum(Current, false); Push(Snapshot());
        double x0 = list.Min(n => n.X), y0 = list.Min(n => n.Y), x1 = list.Max(n => n.X + n.W), y1 = list.Max(n => n.Y + n.H);
        double dx = (p.X - _cam.TX) / _cam.S - (x0 + x1) / 2, dy = (p.Y - _cam.TY) / _cam.S - (y0 + y1) / 2;
        foreach (var n in list)
        {
            n.Parent = Current; n.Appear = 0.6; (n.X, n.Y) = Beside(Current, n, n.X + dx, n.Y + dy);
            AddTo(Current, n); Activity.Add("created", n);
        }
        PickAll(list); Changed(list[0]);
    }

    /// Puts a note from the trash back on the board it was on, or on the main board when that is gone.
    public void Restore(Note n, string boardId)
    {
        if (Busy) return;
        if (Root.Find(n.Id) is { } there) { Reveal(there); return; }
        Push(Snapshot());
        var board = Root.Find(boardId) is { Holds: true } b && (b.IsAuto || CanHold(b, [n])) ? b : Root;
        n.Link(); MeasureAll(n); n.Parent = board; Measure(n); (n.X, n.Y) = Beside(board, n, n.X, n.Y);
        AddTo(board, n); Activity.Add("restored", n); Changed(n); Reveal(n);
    }

    // ---------- lining up ----------

    readonly List<(Point A, Point B)> _guides = new();

    /// Pulls what is being dragged onto the edges and middles of the notes around it.
    void Align(Lift l)
    {
        l.SX = l.SY = 0; _guides.Clear();
        if (!Settings.Now.Guides || l.Over != null || _zoomLeft != 0 || Math.Abs(l.Scale / _cam.S - 1) > 0.01) return;
        var cam = Held(l); Rect? all = null;
        foreach (var k in l.All) { var c = CardRect(k.N, cam); all = all?.Union(c) ?? c; }
        var r = all!.Value; var view = new Rect(0, 0, VW, VH); const double reach = 6;
        double bestX = reach, bestY = reach; (Rect Near, double At)? gx = null, gy = null;
        foreach (var n in Current.Children)
        {
            var o = CardRect(n, _cam); if (!o.Intersects(view)) continue;
            void X(double mine, double at) { double d = at - mine; if (Math.Abs(d) < Math.Abs(bestX)) { bestX = d; gx = (o, at); } }
            void Y(double mine, double at) { double d = at - mine; if (Math.Abs(d) < Math.Abs(bestY)) { bestY = d; gy = (o, at); } }
            X(r.Center.X, o.Center.X); X(r.X, o.X); X(r.Right, o.Right);
            Y(r.Center.Y, o.Center.Y); Y(r.Y, o.Y); Y(r.Bottom, o.Bottom);
        }
        if (gx is { } a) { l.SX = bestX; }
        if (gy is { } b) { l.SY = bestY; }
        r = r.Translate(new Vector(l.SX, l.SY));
        if (gx is { } v) _guides.Add((new Point(v.At, Math.Min(r.Y, v.Near.Y) - 14), new Point(v.At, Math.Max(r.Bottom, v.Near.Bottom) + 14)));
        if (gy is { } h) _guides.Add((new Point(Math.Min(r.X, h.Near.X) - 14, h.At), new Point(Math.Max(r.Right, h.Near.Right) + 14, h.At)));
    }

    void DrawGuides(DrawingContext g) { foreach (var (a, b) in _guides) Dotted(g, a, b); }

    static void Dotted(DrawingContext g, Point a, Point b)
    {
        var brush = B(Palette.Accent); double length = Math.Max(1, Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)));
        if (Look.Glass) { g.DrawLine(new ImmutablePen(new ImmutableSolidColorBrush(Palette.Accent), 1.2), a, b); return; }
        for (double d = 0; d <= length; d += 6) g.DrawEllipse(brush, null, a + (b - a) * (d / length), 1.3, 1.3);
    }

    void DrawFrame(DrawingContext g)
    {
        var r = Between(_pressAt, _mouse);
        g.DrawRectangle(B(Palette.Fade(Palette.Accent, 0.08)), null, r, 6, 6);
        Dotted(g, r.TopLeft, r.TopRight); Dotted(g, r.BottomLeft, r.BottomRight); Dotted(g, r.TopLeft, r.BottomLeft); Dotted(g, r.TopRight, r.BottomRight);
    }

    // ---------- the map ----------

    /// What the window shows, in units of the main board.
    public Rect ViewOnMain { get { var c = _cam.RelativeTo(Root); return new Rect(-c.TX / c.S, -c.TY / c.S, VW / c.S, VH / c.S); } }

    /// Shows a point of the main board in the middle. smooth: fly there.
    public void LookAt(double x, double y, bool smooth)
    {
        if (_lift != null) return;
        double s = Current == Root ? _cam.S : Math.Max(FitCamera(Root).S, 0.5);
        var to = new Camera(Root, s, CX - x * s, VH / 2 - y * s);
        if (smooth) Fly(to, null); else { _fly = null; SetCam(to); }
    }
}
