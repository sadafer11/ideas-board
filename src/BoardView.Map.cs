using Avalonia;

namespace IdeasBoard;

/// Dragging things from the board onto the small map.
public sealed partial class BoardView
{
    /// A spot on the map: the project there or null, the same spot on the main board, and how small the map is.
    public sealed record MapSpot(Note? To, Point At, double Scale, bool Fits);
    public Func<Point?, IReadOnlyList<Note>, MapSpot?>? Map;
    /// Things were moved by way of the map. Null: they lie on the main board.
    public event Action<IReadOnlyList<Note>, Note?>? MovedByMap;

    public bool Carrying => _lift != null;
    public IReadOnlyList<Note> Carried => _lift?.All.Select(k => k.N).ToList() ?? [];
    /// Whether letting go over that project moves what is held.
    public bool Leaves(Note to) => _lift == null || _lift.From != to;

    bool OverMap(Lift l)
    {
        l.Map = Map?.Invoke(_mouse, l.All.Select(k => k.N).ToList()); if (l.Map == null) return false;
        l.Over = null; l.Into = l.Out = l.New = false; l.SX = l.SY = 0; _guides.Clear(); return true;
    }

    /// Lets go of what is held over the map.
    void DropOnMap(MapSpot spot)
    {
        var list = Carried; bool same = spot.To != null && !Leaves(spot.To); CancelLift(); Map?.Invoke(null, []);
        if (same || !spot.Fits) { PickAll(list); return; }
        if (spot.To != null) SendTo(list, spot.To); else PutOnMain(list, spot.At);
        MovedByMap?.Invoke(list, spot.To);
    }

    /// Puts notes on the main board with their middle at a point, or as near to it as there is room.
    public void PutOnMain(IReadOnlyList<Note> list, Point at)
    {
        if (Busy || list.Count == 0 || list.Any(n => n.Parent == null)) return;
        Push(Snapshot()); Selected = null; list = list.Select(Take).ToList();
        double x0 = list.Min(n => n.X), y0 = list.Min(n => n.Y), x1 = list.Max(n => n.X + n.W), y1 = list.Max(n => n.Y + n.H), dx = at.X - (x0 + x1) / 2, dy = at.Y - (y0 + y1) / 2;
        foreach (var n in list)
        {
            n.Parent = Root; Measure(n); (n.X, n.Y) = Beside(Root, n, n.X + dx, n.Y + dy); AddTo(Root, n); n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY;
            Activity.Add("moved", n); n.Modified = DateTimeOffset.Now;
        }
        if (Current == Root) PickAll(list); Changed(list[0]);
    }
}
