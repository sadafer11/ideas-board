using System.Text.Json;
using Avalonia;

namespace IdeasBoard;

/// A project that opens with a few notes already in it.
public sealed record Template(string Name, string About, Func<Note> Make, bool Yours = false);

/// The templates that come with the app, and your own in templates.json.
public static class Templates
{
    /// The words a starter note shows in grey until something is written in it.
    static Note Text(string title, string hint) => new() { Title = title, Hint = hint, W = 300 };
    static Note List(string title, string hint, params string[] items) => new() { Kind = ElementKind.Checklist, Title = title, Hint = hint, W = 300, Items = items.Select(i => new CheckItem { Text = i }).ToList() };
    static Note Road(params string[] steps) => new() { Kind = ElementKind.Roadmap, Title = "Stages", W = 260, Items = steps.Select(i => new CheckItem { Text = i }).ToList() };
    static Note Group(string title, params Note[] notes) => Project(title, 0, notes.Select(n => new[] { n }).ToArray());

    /// Columns of notes, each as high as its words, together in one project.
    static Note Project(string title, int color, params Note[][] columns)
    {
        // Laid out as it would lie inside another project; the main board makes a circle of it.
        var n = new Note { Title = title, Color = color, W = 360, H = 260 }; double x = 0;
        foreach (var column in columns)
        {
            double y = 0;
            foreach (var c in column) { c.Parent = n; BoardView.Measure(c); c.X = x; c.Y = y; c.Color = c.Color == 0 && c.Kind == ElementKind.Roadmap ? color : c.Color; n.Children.Add(c); y += c.H + 46; }
            x += column.Max(c => c.W) + 56;
        }
        n.Frame(); n.Link();
        return n;
    }

    public static readonly Template[] Starters =
    [
        new("Video", "From idea to published", () => Project("New video", 9,
            [Text("Concept", "The idea in one sentence, who it is for, and how long it is"), Text("References", "Drop pictures, links and colors in here")],
            [Road("Idea", "Script", "Shoot", "Edit", "Publish"), Text("Script", "The opening, the scenes in order, the ending")],
            [List("Shot list", "One shot per line"), Text("Assets", "Clips, music and pictures"), Text("Publish", "Where, when, the title and the caption")])),
        new("Learning", "A subject, one concept at a time", () => Project("New subject", 5,
            [Text("Goal", "What you want to be able to do, and why"), Text("Resources", "Videos, books and links")],
            [Group("Key concepts", Text("First concept", "Explain it in one line"), Text("Second concept", "Give each concept its own note")), List("Practice", "One exercise per line")],
            [Text("Questions", "What you do not understand yet"), Text("In my own words", "A short summary. Rewrite it as you improve")])),
        new("Project", "Anything with a goal and an end", () => Project("New project", 7,
            [Text("Goal", "The result you want, and how you will know it is done"), List("Tasks", "The next steps, one per line")],
            [Road("Plan", "Build", "Review", "Done"), Group("Parts", Text("First part", "Every part is a board of its own"), Text("Second part", "Add as many as you need"))],
            [Text("Decisions", "What you decided, and when"), Text("Files and references", "Drop pictures, documents and links in here")])),
        new("To-do list", "Now, next and later", () => Project("To do", 1,
            [List("Now", "What you are doing today, one per line")], [List("Next", "What comes after that")], [List("Later", "What can wait")])),
        new("Brainstorm", "One question, many ideas", () => Project("Brainstorm", 13,
            [Text("The question", "What do you want ideas for?")], [Group("Ideas", Text("An idea", "Anything goes"), Text("Another one", "Double-click beside it for more"))], [Text("Best ones", "Drag your favorites in here")])),
        new("Moodboard", "A look and a feeling", () => Project("Moodboard", 10,
            [Text("Pictures", "Drop or paste pictures in here")], [Text("Colors", "Colors that belong to it")], [Text("Words", "Three words for how it should feel")])),
        new("Decision", "Options side by side", () => Project("Decision", 11,
            [Text("The question", "What do you have to decide?")], [Text("Option A", "What speaks for it, what against it"), Text("Option B", "What speaks for it, what against it")], [Text("The choice", "What you chose, and why")])),
        new("Week", "Seven days and one focus", () => Project("This week", 6,
            [Text("Focus", "The one thing that matters most"), List("Carry over", "What is left for next week")],
            [List("Monday", "One thing per line"), List("Tuesday", "One thing per line"), List("Wednesday", "One thing per line"), List("Thursday", "One thing per line")],
            [List("Friday", "One thing per line"), List("Saturday", "One thing per line"), List("Sunday", "One thing per line")])),
        new("Trip", "Bookings, days and packing", () => Project("New trip", 12,
            [Text("Dates and place", "Where, when and with whom"), List("Bookings", "Trains, beds and tickets")],
            [Group("Day by day", Text("Day 1", "Where you want to go"), Text("Day 2", "Where you want to go"))], [List("Packing", "What to bring, one per line")])),
        new("Meeting", "Notes and next steps", () => Project("Meeting", 8,
            [Text("Who and when", "Names and date")], [Text("Notes", "What was said")], [List("Next steps", "Who does what, one per line")])),
    ];

    // ---------- your own ----------

    static string FilePath => Path.Combine(Store.Folder, "templates.json");
    static Note _yours = new(); static bool _changed;

    public static IEnumerable<Template> Yours => _yours.Children.Select(n => new Template(Search.TitleOf(n), "Your own", () => BoardView.Copy(n), true));

    public static void Load()
    {
        _yours = new(); _changed = false;
        if (!File.Exists(FilePath)) return;
        try { _yours = JsonSerializer.Deserialize(File.ReadAllText(FilePath), BoardJson.Default.Note) ?? new(); foreach (var n in _yours.Children) n.Link(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        { try { File.Copy(FilePath, FilePath + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unreadable", true); } catch (IOException) { } }
    }

    /// Keeps a copy with nothing checked off. A name that is taken gets a number. Returns the name.
    public static string Keep(Note n)
    {
        var c = BoardView.Copy(n);
        void Clear(Note k) { k.Items?.ForEach(i => i.Done = false); foreach (var x in k.Children) Clear(x); } Clear(c);
        string name = Search.TitleOf(n); var taken = _yours.Children.Select(k => k.Title).ToHashSet();
        c.Title = name; for (int i = 2; taken.Contains(c.Title); i++) c.Title = name + " " + i;
        c.X = c.Y = 0; _yours.Children.Add(c); _changed = true;
        return c.Title;
    }

    public static void Remove(string name) { if (_yours.Children.RemoveAll(n => Search.TitleOf(n) == name) > 0) _changed = true; }

    public static void Save()
    {
        if (!_changed) return;
        Directory.CreateDirectory(Store.Folder); var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_yours, BoardJson.Default.Note)); File.Move(tmp, FilePath, true);
        _changed = false;
    }
}
