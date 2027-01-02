namespace IdeasBoard;

/// Todoist on the board: one checklist for every project that has open tasks, together in Tasks.
public sealed partial class BoardView
{
    public const string Todo = "todoist", TodoList = "todoist:";
    /// A step that is a task in Todoist was checked off, or opened again, by hand.
    public event Action<Note, CheckItem, bool>? StepTicked;

    static CheckItem Step(TodoistTask t) => new() { Id = t.Id, Text = (t.ParentId == null ? "" : "· ") + t.Text, Due = t.Day, At = t.At is { } at ? TimeOnly.FromDateTime(at.DateTime) : null };

    /// Makes the checklists match what is open in Todoist. What was checked off stays below, at most ten of them. Returns how many lists are new.
    public int FillTasks(List<TodoistProject> projects, List<TodoistTask> tasks, bool make)
    {
        var home = ShelfOf(Todo); if (home == null && !make) return 0; int added = 0; bool any = false;
        if (home == null)
        {
            home = new Note { Title = "Tasks", Color = 5, Shelf = new ShelfInfo { Of = Todo }, W = 460, H = 460, Appear = 0.6, Parent = Root };
            Measure(home); var at = RoomFor(460, 460); (home.X, home.Y) = Beside(Root, home, at.X, at.Y); home.W = home.H = 460; Root.Children.Add(home); Activity.Add("created", home); any = true;
        }
        if (make) home.Shelf!.Had.Clear();
        var known = projects.ToDictionary(p => p.Id, p => p.Name); var fresh = new List<Note>();
        var open = tasks.Where(t => !t.Done).GroupBy(t => t.ProjectId).ToDictionary(g => g.Key, g => g.ToList());
        // A list whose project has nothing open any more is still brought up to date.
        var lists = Everything().Where(n => n.Shelf?.Of.StartsWith(TodoList, StringComparison.Ordinal) == true).ToDictionary(n => n.Shelf!.Of[TodoList.Length..]);
        foreach (var id in open.Keys.Union(lists.Keys).OrderBy(id => projects.FindIndex(p => p.Id == id)).ToList())
        {
            var mine = open.GetValueOrDefault(id) ?? []; var there = mine.Select(t => t.Id).ToHashSet(); var items = new List<CheckItem>();
            foreach (var t in mine.Where(t => t.ParentId == null || !there.Contains(t.ParentId))) With(t);
            void With(TodoistTask t) { if (items.Any(i => i.Id == t.Id)) return; items.Add(Step(t)); foreach (var k in mine.Where(k => k.ParentId == t.Id)) With(k); }
            if (lists.TryGetValue(id, out var n))
            {
                foreach (var i in items) i.Doing = n.Items!.Any(o => o.Id == i.Id && o.Doing);   // only this app knows what someone is at
                items.AddRange(n.Items!.Where(i => i.Done && (i.Id == null || !there.Contains(i.Id))).Take(10)); string title = known.GetValueOrDefault(id, n.Title);
                if (n.Title == title && n.Items!.Count == items.Count && n.Items.Zip(items).All(p => (p.First.Id, p.First.Text, p.First.Due, p.First.At, p.First.Done) == (p.Second.Id, p.Second.Text, p.Second.Due, p.Second.At, p.Second.Done))) continue;
                n.Title = title; n.Items = items; double was = n.H; Forget(n); Measure(n); if (n.H > was + 1) n.MakeRoom(); any = true;
            }
            else if (items.Count > 0 && !home.Shelf!.Had.Contains(id))
            {
                n = new Note { Kind = ElementKind.Checklist, Title = known.GetValueOrDefault(id, "Tasks"), W = 300, Items = items, Shelf = new ShelfInfo { Of = TodoList + id }, Parent = home }; Measure(n);
                home.Shelf.Had.Add(id); fresh.Add(n); added++; any = true;
            }
        }
        if (fresh.Count > 0)
        {
            foreach (var n in fresh) n.Parent = null;
            PutBelow(home, fresh); home.Frame(); home.VK = home.K; home.VIX = home.IX; home.VIY = home.IY;
        }
        if (any) { Note.CountVersion++; Changed(home); } return added;
    }

    /// Only shows that a step is open or done: Todoist did not take the change.
    public void PutBack(string id, bool done)
    {
        foreach (var n in Everything()) if (n.Items?.Find(i => i.Id == id) is { } i) { i.Done = done; Forget(n); Note.CountVersion++; Changed(n); }
    }

    /// Takes everything from Todoist off the board. Nothing changes in Todoist.
    public void RemoveTasks()
    {
        Push(Snapshot()); Selected = null; _hover = null; var home = ShelfOf(Todo); if (home?.Parent != null && Within(Current, home)) _cam = FitCamera(home.Parent);
        foreach (var n in Everything().Where(n => n.Shelf?.Of.StartsWith(TodoList, StringComparison.Ordinal) == true && n.Parent != null).ToList()) Leave(n.Parent!, n);
        if (home is { Parent: not null } && home.Children.Count == 0) Leave(home.Parent, home); Note.CountVersion++; Changed(Current);
    }
}
