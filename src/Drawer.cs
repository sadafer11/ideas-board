using System.Text.Json;
using System.Text.Json.Serialization;

namespace IdeasBoard;

public sealed class DrawerItem
{
    /// When it was put in the drawer.
    public DateTimeOffset At { get; set; }
    public Note Note { get; set; } = new();
}

public sealed class DrawerFile { public List<DrawerItem> Items { get; set; } = new(); }

[JsonSourceGenerationOptions(WriteIndented = false, MaxDepth = 4000, UseStringEnumConverter = true)]
[JsonSerializable(typeof(DrawerFile))]
public partial class DrawerJson : JsonSerializerContext { }

/// Things that wait for a place, in drawer.json. There is one drawer for all boards.
public static class Drawer
{
    static string FilePath => Path.Combine(Store.Folder, "drawer.json");
    static DrawerFile _file = new(); static bool _changed;
    /// Taken out since the last save. They stay in the file until the board they went to is saved.
    static readonly List<DrawerItem> Leaving = [];
    public static IReadOnlyList<DrawerItem> All => _file.Items;
    public static event Action? Changed;

    public static void Load()
    {
        _file = new(); _changed = false; Leaving.Clear();
        if (File.Exists(FilePath))
            try { _file = Read(File.ReadAllText(FilePath)); }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
            {   // Kept beside it, so that nothing in it is lost for good.
                try { File.Copy(FilePath, FilePath + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unreadable", true); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
            }
        Changed?.Invoke();
    }
    public static DrawerFile Read(string text) { var f = JsonSerializer.Deserialize(text, DrawerJson.Default.DrawerFile) ?? new(); f.Items.RemoveAll(i => i?.Note == null); foreach (var i in f.Items) i.Note.Link(); return f; }

    static void Touch() { _changed = true; Changed?.Invoke(); }
    /// Its content has changed, such as a picture that has come.
    public static void Renewed() => Touch();
    public static DrawerItem? Find(string id) => _file.Items.Find(i => i.Note.Id == id);

    public static DrawerItem Put(Note n, DateTimeOffset? at = null)
    {
        n.Parent = null; _file.Items.RemoveAll(i => i.Note.Id == n.Id); Leaving.RemoveAll(i => i.Note.Id == n.Id);
        var item = new DrawerItem { At = at ?? DateTimeOffset.Now, Note = n }; _file.Items.Add(item); Touch(); return item;
    }
    public static void Remove(IEnumerable<string> ids)
    {
        var gone = ids.ToHashSet(); var items = _file.Items.Where(i => gone.Contains(i.Note.Id)).ToList(); if (items.Count == 0) return;
        // As it is now: on the board it may become something else before it is saved.
        foreach (var i in items) { _file.Items.Remove(i); Leaving.Add(new DrawerItem { At = i.At, Note = JsonSerializer.Deserialize(JsonSerializer.Serialize(i.Note, BoardJson.Default.Note), BoardJson.Default.Note)! }); }
        Touch();
    }

    /// Before the board is saved, so that what went into the drawer is in a file before it leaves the other one.
    public static void Save() { if (_changed) Write(_file.Items.Concat(Leaving)); }
    /// After the board is saved: what went out of the drawer is there now.
    public static void Saved() { if (!_changed) return; if (Leaving.Count > 0) Write(_file.Items); Leaving.Clear(); _changed = false; }
    static void Write(IEnumerable<DrawerItem> items)
    {
        Directory.CreateDirectory(Store.Folder); var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(new DrawerFile { Items = items.ToList() }, DrawerJson.Default.DrawerFile)); File.Move(tmp, FilePath, true);
    }

    // ---------- order ----------

    public static string KindOf(Note n) => n.Album != null ? "Album" : n.IsProject ? "Project" : n.Film != null ? "Film" : n.Book != null ? "Book" : n.Kind switch { ElementKind.Image => "Picture", ElementKind.Link => "Link", ElementKind.File => "File", ElementKind.Checklist or ElementKind.Roadmap => "List", ElementKind.Table => "Table", _ => "Note" };
    static readonly (string Name, string[] Of)[] Kinds = [("Notes", ["Note", "List"]), ("Pictures", ["Picture"]), ("Links", ["Link", "Film", "Book"]), ("Files", ["File"]), ("Projects and albums", ["Project", "Album"])];

    /// by: 0 the newest first, under its day, 1 by what it is, 2 by name. One group alone has no heading.
    public static List<(string? Name, List<DrawerItem> Items)> Sorted(IEnumerable<DrawerItem> items, int by, DateTime today)
    {
        var all = items.OrderByDescending(i => i.At).ToList(); var groups = new List<(string? Name, List<DrawerItem> Items)>();
        void Add(string name, IEnumerable<DrawerItem> some) { var l = some.ToList(); if (l.Count > 0) groups.Add((name, l)); }
        if (by == 1) foreach (var (name, of) in Kinds) Add(name, all.Where(i => of.Contains(KindOf(i.Note))));
        else if (by == 2) Add("", all.OrderBy(i => Search.TitleOf(i.Note), StringComparer.CurrentCultureIgnoreCase));
        else
        {
            int Days(DrawerItem i) => (today.Date - i.At.LocalDateTime.Date).Days;
            Add("Today", all.Where(i => Days(i) <= 0)); Add("Yesterday", all.Where(i => Days(i) == 1)); Add("Last seven days", all.Where(i => Days(i) is > 1 and < 7)); Add("Earlier", all.Where(i => Days(i) >= 7));
        }
        if (groups.Count == 1) groups[0] = (null, groups[0].Items); return groups;
    }

    /// The quick notes of earlier versions come into the drawer. Returns how many. A project that got another name is an ordinary one by now.
    public static int TakeInbox(BoardFile f)
    {
        if (f.Inbox is not { } id) return 0; f.Inbox = null; if (f.Root.Find(id) is not { Parent: { } home, Album: null, Title: "Quick notes" } box) return 0;
        var all = box.Children.ToList(); foreach (var n in all) { box.Remove(n); Put(n, n.Created); }
        if (box.Body == "" && box.Marks is not { Count: > 0 } && box.Due == null) home.Remove(box); return all.Count;
    }
}
