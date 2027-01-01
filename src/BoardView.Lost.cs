namespace IdeasBoard;

public sealed partial class BoardView
{
    /// The place on the PC that a card stands for. Cards in a linked folder follow that folder, so for them it is the folder's.
    public static (Note Card, string Path)? PlaceOf(Note n)
    {
        while (IsReal(n)) n = n.Parent!;
        return Sets.FolderOf(n) is { } f ? (n, f) : n.Kind == ElementKind.File && n.FilePath is { } p ? (n, p) : null;
    }
    public List<(Note Card, string Path)> Places() => Everything().Where(n => !IsReal(n)).Select(PlaceOf).OfType<(Note, string)>().ToList();
    public bool Has(Func<Note, bool> what) => Everything().Any(what);
    public Note? CardOf(string path) => Everything().FirstOrDefault(n => n.Kind == ElementKind.File && path.Equals(n.FilePath, StringComparison.OrdinalIgnoreCase));

    /// These cards now stand for files and folders in another place. One step to undo.
    public void Reconnect(IReadOnlyList<(string Id, string Path)> moved)
    {
        var all = moved.Select(m => (Card: Root.Find(m.Id), m.Path)).Where(m => m.Card != null).ToList(); if (all.Count == 0) return;
        Push(Snapshot()); foreach (var (n, path) in all) { if (Sets.FolderOf(n!) is { } was) Follow(n!, was, path); else Repoint(n!, path); Forget(n!); Measure(n!); }
        Note.CountVersion++; Changed(all[0].Card!);
    }
    static void Repoint(Note n, string path)
    {
        var name = System.IO.Path.GetFileName(path); if (n.Title == n.FileName) n.Title = name; n.FileName = name; n.FilePath = path;
        try { if (new System.IO.FileInfo(path) is { Exists: true } f && (n.Body == "" || n.Body.Contains(" · "))) n.Body = Sets.KindOf(name, f.Length); } catch (System.IO.IOException) { }
    }
    /// A linked folder takes along everything that is shown of it.
    static void Follow(Note n, string from, string to)
    {
        string Now(string p) => Lost.After(p, from, to) ?? p;
        if (n.Shelf is { } s && Sets.FolderOf(n) is { } f)
        {
            string a = System.IO.Path.GetFileName(f), b = System.IO.Path.GetFileName(Now(f)); if (n.Title == a) n.Title = b;
            n.Shelf = new ShelfInfo { Of = Sets.Mark + Sets.Folder + ":" + Now(f), Had = s.Had.Select(Now).ToList() };
        }
        if (n.Thing is { Of: Sets.Folder } t) n.Thing = new ThingInfo { Of = t.Of, Id = Now(t.Id), Fact = t.Fact, On = t.On };
        if (n.FilePath is { } p) n.FilePath = Now(p);
        foreach (var c in n.Children) Follow(c, from, to);
    }
}
