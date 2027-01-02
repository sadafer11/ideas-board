using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace IdeasBoard;

/// How far a step of a checklist is.
public enum Stage { ToDo, Doing, Done }

/// The steps of the checklists, for the task board.
public sealed partial class BoardView
{
    public static Stage StageOf(CheckItem i) => i.Done ? Stage.Done : i.Doing ? Stage.Doing : Stage.ToDo;

    /// Every checklist in here, at any depth, in the order they are read on the board. A checklist itself is its only one.
    public static List<Note> ListsIn(Note at)
    {
        var all = new List<Note>(); void Walk(Note n) { if (n.Kind == ElementKind.Checklist && AddIns.Locked(n) == null) all.Add(n); foreach (var c in n.Own.OrderBy(c => Math.Round(c.Y / 40)).ThenBy(c => c.X)) Walk(c); } Walk(at); return all;
    }

    /// Moves a step to another stage. A step that repeats comes back to To do with its next day.
    public void MoveStep(Note n, CheckItem i, Stage to)
    {
        int at = n.Items?.IndexOf(i) ?? -1; if (at < 0 || StageOf(i) == to) return;
        if (to == Stage.Done) { Toggle(n, at); return; }
        bool was = i.Done; if (was) Toggle(n, at); else Push(Snapshot());
        i.Doing = to == Stage.Doing; Forget(n); if (!was) Activity.Add("edited", n); Changed(n);
    }

    /// A new step at the end of a list, before what is done. Without a list, one is made here.
    public void AddStep(Note? list, string text, Stage to)
    {
        if ((text = text.Trim()) == "") return; var i = new CheckItem { Text = text, Done = to == Stage.Done, Doing = to == Stage.Doing };
        if (list == null) { AddElements([new Note { Kind = ElementKind.Checklist, Title = "Tasks", Items = [i], W = 300 }], FreeSpot(), inside: false); return; }
        Push(Snapshot()); int at = list.Items!.FindLastIndex(k => !k.Done) + 1; list.Items.Insert(at, i); Grown(list); Activity.Add("edited", list); Changed(list);
    }
    public void RemoveStep(Note n, CheckItem i) { if (n.Items?.Contains(i) != true) return; Push(Snapshot()); n.Items.Remove(i); Grown(n); Activity.Add("edited", n); Changed(n); }
    public void RenameStep(Note n, CheckItem i, string text) { if ((text = text.Trim()) == "" || text == i.Text || n.Items?.Contains(i) != true) return; Push(Snapshot()); i.Text = text; Grown(n); Activity.Add("edited", n); Changed(n); }
    /// It may need more room than before.
    static void Grown(Note n) { Note.CountVersion++; Forget(n); double was = n.H; Measure(n); if (n.H > was + 1) n.MakeRoom(); else n.Parent?.Refit(); }

    /// The circle in front of a step.
    internal static void DrawStage(DrawingContext g, Stage at, Point mid, double r, Color ink)
    {
        if (at == Stage.Done)
        {
            g.DrawEllipse(B(ink), null, mid, r, r); var tick = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Mix(ink, Palette.Dark ? Colors.Black : Colors.White, 0.85)), 1.6, lineCap: PenLineCap.Round); double k = r / 7;
            g.DrawLine(tick, mid + new Vector(-2.9 * k, 0.2 * k), mid + new Vector(-0.8 * k, 2.3 * k)); g.DrawLine(tick, mid + new Vector(-0.8 * k, 2.3 * k), mid + new Vector(3.1 * k, -2.1 * k)); return;
        }
        g.DrawEllipse(null, new ImmutablePen(new ImmutableSolidColorBrush(at == Stage.Doing ? ink : Palette.Mix(Palette.SoftInk, Palette.Root, 0.2)), 1.5), mid, r - 0.7, r - 0.7);
        if (at == Stage.Doing) { var half = new StreamGeometry(); double q = r * 0.52; using (var c = half.Open()) { c.BeginFigure(mid + new Vector(0, -q), true); c.ArcTo(mid + new Vector(0, q), new Size(q, q), 0, false, SweepDirection.Clockwise); c.EndFigure(true); } g.DrawGeometry(B(ink), null, half); }
    }
}
