using System.Runtime.CompilerServices;
using Avalonia;

namespace IdeasBoard;

/// Moving things from the board into the drawer, and out of it.
public sealed partial class BoardView
{
    /// Whether what is held is over the drawer at this point. Null: nothing is held any more.
    public Func<Point?, bool>? OverLeft;

    /// What a step put in the drawer and took out of it. It goes with the step when that is undone.
    sealed record Drawn(List<DrawerItem> In, List<DrawerItem> Out);
    readonly ConditionalWeakTable<string, Drawn> _drawn = new();

    bool OverDrawer(Lift l)
    {
        l.Drawer = OverLeft?.Invoke(_mouse) == true; if (!l.Drawer) return false;
        Map?.Invoke(null, []); l.Map = null; l.Over = null; l.Into = l.Out = l.New = false; l.SX = l.SY = 0; _guides.Clear(); _tray.Clear(); return true;
    }
    void DropInDrawer() { var list = Carried; CancelLift(); PutInDrawer(list); }

    /// Takes notes off the board, with everything in them. One step to undo.
    public void PutInDrawer(IReadOnlyList<Note> list)
    {
        list = Reals(list).Where(n => n.Parent != null).ToList(); list = list.Where(n => !list.Any(o => o != n && Within(n, o))).ToList(); if (Busy || list.Count == 0) return;
        Push(Snapshot()); Selected = null; _hover = null; var home = list[0].Parent!;
        var items = new List<DrawerItem>(); foreach (var n in list) { Activity.Add("moved", n); items.Add(Drawer.Put(Take(n))); } _drawn.Add(_undo[^1], new(items, [])); Changed(home);
    }

    /// Puts things from the drawer on the board, the first one with its middle at p.
    public bool TakeOut(IReadOnlyList<DrawerItem> items, Point p)
    {
        EndSlide(); _fly = null; if (Busy || items.Count == 0) return false; var list = new List<Note>();
        // A backup may have brought back the same thing in its old place.
        foreach (var i in items) list.Add(Root.Find(i.Note.Id) != null ? Copy(i.Note) : i.Note);
        StepTo(p); OutOfAuto(); if (!CanHold(Current, list)) CloseAlbum(Current, false); foreach (var n in list) MeasureAll(n);
        int before = _undo.Count; var last = before > 0 ? _undo[^1] : null; Drawer.Remove(items.Select(i => i.Note.Id)); AddElements(list, p, did: "moved");
        if (_undo.Count > 0 && !ReferenceEquals(_undo[^1], last)) _drawn.Add(_undo[^1], new([], list.Select((n, k) => new DrawerItem { At = items[k].At, Note = n }).ToList()));
        return true;
    }

    /// A new project with these things, beside what a board holds.
    public static void AddProject(Note board, string title, IReadOnlyList<Note> list)
    {
        var made = new Note { Title = title }; made.Parent = board; PutBelow(made, list); made.Frame(); PutBelow(board, [made]);
    }

    /// The project that would get something that is let go there.
    public Note? HolderAt(Point p, IReadOnlyList<Note> list) => ChildAt(p) is { IsProject: true } into && !IsFolder(into) && CanHold(into, list) ? into : null;

    /// A step was undone or done again: what it moved into the drawer leaves it, and what it took out comes back, as it was last.
    static void PutBack(Drawn moved, Note was)
    {
        Drawer.Remove(moved.In.Select(i => i.Note.Id));
        foreach (var i in moved.Out) Drawer.Put(was.Find(i.Note.Id) ?? i.Note, i.At);
    }
}
