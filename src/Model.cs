using System.Text.Json;
using Avalonia;
using System.Text.Json.Serialization;

namespace IdeasBoard;

public enum ElementKind { Text, Checklist, Roadmap, Image, Link, File, Table }

public sealed class CheckItem
{
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    /// The task this is in Todoist.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Id { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateOnly? Due { get; set; }
    /// The time on that day, and how often it comes back.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TimeOnly? At { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Repeat? Again { get; set; }
    /// Someone is at it: it stands under Doing on the task board.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Doing { get; set; }
    /// The same step with other words.
    public CheckItem Renamed(string text) { var i = (CheckItem)MemberwiseClone(); i.Text = text; return i; }
}

/// Rows of words and numbers. The first row names the columns. Sum: a last row adds up the columns that hold numbers.
public sealed class TableInfo
{
    public List<List<string>> Rows { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Sum { get; set; }
}

/// From the note that holds it to another note on the same board. When one of them moves away it waits, and shows again once they are together.
public sealed class Arrow
{
    public string To { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Text { get; set; }
}

/// A note is also a board. X/Y/W/H are in the parent board's units. The inside of
/// the note has its own units: K parent units per inside unit, with (IX, IY) at the
/// top left of its content area. Moving a note never touches what is inside it.
/// A note with notes in it is a project: a circle on the main board, a soft
/// rectangle inside another project. A note without any is just its words.
public sealed class Note
{
    public const double DefaultW = 260, DefaultK = 0.3, MinW = 120, MinCircle = 200, NewCircle = 340;
    const double GrowMargin = 40;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = DefaultW;
    public double H { get; set; } = 40;
    public double K { get; set; } = DefaultK;
    public double IX { get; set; }
    public double IY { get; set; }
    public int Color { get; set; }
    public double? CustomHue { get; set; }      // 0 to 360; when set, it is used instead of Color
    public double CustomStrength { get; set; } = 0.6;
    public DateTimeOffset Created { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset Modified { get; set; } = DateTimeOffset.Now;
    // What kind of element this is. Only a text note can have other notes inside it.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public ElementKind Kind { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<CheckItem>? Items { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateOnly? Due { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool DueDone { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TimeOnly? DueAt { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Repeat? Again { get; set; }        // how often it comes back after it was done
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TableInfo? Table { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public LiveInfo? Live { get; set; }       // a card that keeps itself up to date
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Links { get; set; }  // other things on this board, wherever they lie. Seen from both ends
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Arrow>? Arrows { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Hint { get; set; }      // what a starter note is for, shown in grey while it is empty
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Media { get; set; }     // a file in the media folder: the picture, or a link's thumbnail
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double MediaW { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double MediaH { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? FileName { get; set; }  // what a dropped picture or file was called
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? FilePath { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double CoverShape { get; set; }   // height of a cover per width, when it is not the picture's own
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Url { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FilmInfo? Film { get; set; }       // a link that is a film
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public BookInfo? Book { get; set; }       // a link that is a book
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public ThingInfo? Thing { get; set; }     // a link that is a game, a video or music from a connection
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public RepoInfo? Repo { get; set; }       // a link to a GitHub project
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public ShelfInfo? Shelf { get; set; }     // a project that a connection fills
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Tidy { get; set; }          // keeps what is in it arranged
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public AlbumInfo? Album { get; set; }     // a pile of covers that opens into rows, instead of a board
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Tags { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SmartRule? Rule { get; set; }      // an album that fills itself with whatever this finds
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? MirrorOf { get; set; }     // a card in such an album: the thing it shows
    [JsonIgnore] public string? Look, LiesIn;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Shape? Shape { get; set; }         // the outline as a project or of a picture, when it is not the usual one
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Whole { get; set; }         // a picture that is shown as it is where others are round
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Least { get; set; }       // a note is at least this high, even when its words need less
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Mark>? Marks { get; set; }    // drawn on the board inside this note
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Mark>? Pins { get; set; }     // drawn on or around this note; they go wherever it goes
    public List<Note> Children { get; set; } = new();
    /// What is really in here. The cards of a smart album only show what lies elsewhere.
    [JsonIgnore] public IEnumerable<Note> Own => Rule != null ? [] : Children;

    /// Fills itself: every film you have watched, or everything on your watchlist.
    [JsonIgnore] public bool IsAuto => Guest || Rule != null || Shelf?.Of is Films.Watched or Films.Watchlist or Books.Read or Books.Now or Books.Want or Books.Own || Album != null && Shelf?.Of.StartsWith(Sets.Mark, StringComparison.Ordinal) == true;
    /// A film or a book: a cover with a few facts under it.
    [JsonIgnore] public bool IsCard => Film != null || Book != null;
    [JsonIgnore] public Note? Parent;
    /// A page that is open but lies on no board: the songs of a playlist that is only a card, or only in the library.
    [JsonIgnore] public bool Guest;
    [JsonIgnore] public TextCache? Text;
    // What is on screen right now; eases towards K/IX/IY when a board grows.
    [JsonIgnore] public double VK, VIX, VIY;
    [JsonIgnore] public double Appear = 1;
    [JsonIgnore] public double Color01 = Settings.Now.PicturesInColor ? 1 : 0;          // a grey picture turns to color as this goes to 1

    [JsonIgnore] public bool Holds => Kind == ElementKind.Text && Live == null;
    /// What a picture on a board is cut to, or null when all of it is shown. The file stays as it is.
    [JsonIgnore] public Shape? Cut => Kind != ElementKind.Image || Parent?.Album != null ? null : Shape ?? (!Whole && OnMain && Settings.Now.RoundPictures ? IdeasBoard.Shape.Circle : null);
    [JsonIgnore] public bool IsRoundPicture => Cut == IdeasBoard.Shape.Circle;
    /// The outline of what is more than a plain box: of projects, and of pictures that are cut to one.
    [JsonIgnore] public Shape? Outline => IsProject && Album == null ? Form : Cut is IdeasBoard.Shape.Circle or IdeasBoard.Shape.Pill ? Cut : null;
    /// How high a picture is for its width.
    [JsonIgnore] public double Tall => Cut switch { IdeasBoard.Shape.Circle or IdeasBoard.Shape.Square => 1, IdeasBoard.Shape.Pill => 0.5, IdeasBoard.Shape.Rectangle => MediaH > MediaW ? 1.5 : 0.667, _ => MediaW <= 0 ? 1 : MediaH / MediaW };
    [JsonIgnore] public bool HasSteps => Kind is ElementKind.Checklist or ElementKind.Roadmap;

    // How much is checked off in here, at any depth. Counted again only after a change.
    public static int CountVersion;
    (int version, int done, int all) _count = (-1, 0, 0);
    [JsonIgnore] public (int Done, int All) Progress
    {
        get
        {
            if (_count.version == CountVersion) return (_count.done, _count.all);
            int done = 0, all = 0;
            if (HasSteps && Items != null) { all = Items.Count; done = Items.Count(i => i.Done); }
            foreach (var c in Own) { var p = c.Progress; done += p.Done; all += p.All; }
            _count = (CountVersion, done, all);
            return (done, all);
        }
    }

    /// A picture has the height that its shape asks for. Its middle stays where it is.
    public void FitPicture()
    {
        if (Kind != ElementKind.Image) return;
        double h = W * Tall;
        Y += (H - h) / 2; H = h;
    }

    [JsonIgnore] public bool IsProject => Children.Count > 0 || Emptying || Album != null;
    /// True while its last note is being dragged out: it keeps its shape until the note is let go.
    [JsonIgnore] public bool Emptying;
    [JsonIgnore] public bool OnMain => Parent is { Parent: null };
    [JsonIgnore] public bool IsCircle => IsProject && Album == null && Form == IdeasBoard.Shape.Circle;
    /// The outline it has, or would have as a project. The usual one can be chosen for the main board; deeper down it is a rectangle.
    [JsonIgnore] public Shape Form => Shape ?? (OnMain ? Settings.Now.Shape : IdeasBoard.Shape.Rectangle);
    [JsonIgnore] public Rect Box => new(X, Y, W, H);
    /// The room under a project that its name takes.
    public const double NameRoom = 58;
    [JsonIgnore] public double Foot => IsProject && Album == null ? NameRoom : 0;
    /// The box with the name under it.
    [JsonIgnore] public Rect Full => new(X, Y, W, H + Foot);

    /// The room this note takes as a project. For a plain note: what it will take once it gets its first note.
    [JsonIgnore] public Rect ProjectBox
    {
        get
        {
            if (IsProject) return Box;
            var c = Box.Center; double w = Math.Max(OnMain ? NewCircle : 300, W), h = Math.Max(190, H); if (OnMain || Form != IdeasBoard.Shape.Rectangle) { var z = Shapes.Fit(Form, w, w, OnMain); (w, h) = (z.Width, z.Height); }
            return new Rect(c.X - w / 2, c.Y - h / 2, w, h);
        }
    }

    /// Where the inside of this note lies on the parent board.
    [JsonIgnore] public Rect Area => Album is { } a ? a.Open ? a.Panel : Box : Shapes.Room(Form, ProjectBox);

    void Place(Rect r) { X = r.X; Y = r.Y; W = r.Width; H = r.Height; }

    /// Fits the inside closely around what is in it, however small that is.
    public void Frame()
    {
        if (Album != null || ContentBounds() is not { } b) return;
        double w = b.x1 - b.x0 + 2 * GrowMargin, h = b.y1 - b.y0 + 2 * GrowMargin;
        K = Math.Min(0.6, Math.Min(Area.Width / w, Area.Height / h));
        IX = (b.x0 + b.x1 - Area.Width / K) / 2; IY = (b.y0 + b.y1 - Area.Height / K) / 2;
    }

    /// Changes the size of a project. Its contents scale along, like a picture.
    public void SetBox(Rect r) { if (Album != null) return; double old = Area.Width; Place(r); Scale(Area.Width / old); }
    void Scale(double f) { K *= f; VK *= f; }
    [JsonIgnore] public int Depth { get { int d = 0; for (var p = Parent; p != null; p = p.Parent) d++; return d; } }

    public void Link()
    {
        Refit(); VK = K; VIX = IX; VIY = IY;   // names of projects in here may need more room than they had
        foreach (var c in Children) { c.Parent = this; c.Link(); }
    }

    public void Add(Note n)
    {
        if (!IsProject && Parent != null) Place(ProjectBox);
        double before = n.IsProject ? n.Area.Width : 0;
        n.Parent = this; if (Album != null) Children.Insert(0, n); else Children.Add(n); n.FitPicture();
        if (n.IsProject) n.FitShape(before);
        Refit();
    }

    /// Takes a note out. A project that has lost its last note is a plain note again.
    public void Remove(Note n)
    {
        Children.Remove(n);
        if (Children.Count > 0 || Parent == null || Album != null) return;
        var c = Box.Center; W = DefaultW; H = 40; Least = 0; X = c.X - W / 2; Y = c.Y - H / 2;
    }

    /// Gives a project the outline it should have, around the same middle, with everything in it fitted again.
    public void Reshape()
    {
        if (!IsProject || Album != null) return;
        var z = Shapes.Fit(Form, W, H, OnMain); var c = Box.Center; Place(new Rect(c.X - z.Width / 2, c.Y - z.Height / 2, z.Width, z.Height)); Frame();
    }

    /// The outline of the board it came to.
    void FitShape(double areaWidthBefore)
    {
        if (Album != null) return;
        var c = Box.Center; var (w, h) = Shapes.Fit(Form, W, H, OnMain);
        Place(new Rect(c.X - w / 2, c.Y - h / 2, w, h));
        if (areaWidthBefore > 0) Scale(Area.Width / areaWidthBefore);
        Refit();
    }

    /// Notes made with versions 0.1 and 0.2 had another shape. What is inside keeps its arrangement.
    public void UpgradeFromBoxes()
    {
        foreach (var c in Children.ToList())
        {
            c.UpgradeFromBoxes();
            if (c.IsProject) c.FitShape(c.W);
        }
        for (int pass = 0; pass < 80; pass++)
        {
            bool moved = false;
            for (int i = 0; i < Children.Count; i++)
                for (int j = i + 1; j < Children.Count; j++) moved |= Children[i].Part(Children[j], 0.5);
            if (!moved) break;
        }
        foreach (var c in Children) c.Link();
        Refit(); VK = K; VIX = IX; VIY = IY;
    }

    /// Moves two overlapping notes apart. share: how much of the move this note makes.
    bool Part(Note o, double share)
    {
        const double gap = 16;
        double dx = o.Box.Center.X - Box.Center.X, dy = o.Full.Center.Y - Full.Center.Y;
        double ox = (W + o.W) / 2 + gap - Math.Abs(dx), oy = (Full.Height + o.Full.Height) / 2 + gap - Math.Abs(dy);
        if (ox <= 0.5 || oy <= 0.5) return false;
        if (ox < oy) { double s = dx < 0 ? -ox : ox; X -= s * share; o.X += s * (1 - share); }
        else { double s = dy < 0 ? -oy : oy; Y -= s * share; o.Y += s * (1 - share); }
        return true;
    }

    /// Up to version 1.4 a project had its name inside. What lies right under one moves down, and all that is below it along with it, so the arrangement stays.
    public void Space()
    {
        foreach (var c in Children) c.Space(); if (Album != null) return;
        foreach (var p in Children.Where(c => c.Foot > 0).OrderBy(c => c.Y + c.H).ToList())
        {
            var name = new Rect(p.X, p.Y + p.H, p.W, p.Foot); var hit = Children.Where(o => o != p && o.Y > p.Box.Center.Y && o.Y > name.Y - 30 && o.Box.Intersects(name)).ToList(); if (hit.Count == 0) continue;
            double from = hit.Min(o => o.Y), by = name.Bottom - from; foreach (var o in Children) if (o != p && o.Y >= from) o.Y += by;
            if (Marks != null) foreach (var m in Marks) if (m.Room.Y >= from) m.Y += by;
        }
        Refit(); VK = K; VIX = IX; VIY = IY;
    }

    /// Before this is put on a board: not on the name of a project there, nor with its own name on something.
    public void OffNames(Note board)
    {
        if (board.Album != null) return;
        foreach (var o in board.Children.Where(o => o != this && o.Foot > 0).OrderBy(o => o.Y)) if (Box.Intersects(new Rect(o.X, o.Y + o.H, o.W, o.Foot)) && Y > o.Box.Center.Y) Y = o.Y + o.H + o.Foot;
        if (Foot > 0 && board.Children.Where(o => o != this && o.Y > Box.Center.Y && o.Box.Intersects(new Rect(X, Y + H, W, Foot))).Select(o => o.Y).DefaultIfEmpty(double.NaN).Min() is var top && !double.IsNaN(top)) Y = top - H - Foot;
    }

    /// A note that turned into a project needs more room: whatever is in the way steps aside.
    public void MakeRoom()
    {
        if (Parent == null || Parent.Album != null) return;
        foreach (var o in Parent.Children) if (o != this) Part(o, 0);
        Parent.Refit();
    }

    public Note? Find(string id)
    {
        if (Id == id) return this;
        foreach (var c in Children) if (c.Find(id) is { } f) return f;
        return null;
    }

    public (double x0, double y0, double x1, double y1)? ContentBounds()
    {
        if (Children.Count == 0) return null;
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        void With(Rect r) { x0 = Math.Min(x0, r.X); y0 = Math.Min(y0, r.Y); x1 = Math.Max(x1, r.Right); y1 = Math.Max(y1, r.Bottom); }
        foreach (var c in Children) { With(c.Full); if (c.Pins != null && Album == null) foreach (var m in c.Pins) With(m.Room.Translate(c.Box.Center - default(Point))); }
        if (Marks != null) foreach (var m in Marks) With(m.Room);
        return (x0, y0, x1, y1);
    }

    /// Makes the inside bigger when its notes no longer fit. The note keeps its
    /// size on the outer board, so a board never runs out of room.
    public void Refit()
    {
        if (Parent == null || Album != null || ContentBounds() is not { } b) return;
        double aw = Area.Width, ah = Area.Height;
        double w = aw / K, h = ah / K;
        double x0 = b.x0 - GrowMargin, y0 = b.y0 - GrowMargin, x1 = b.x1 + GrowMargin, y1 = b.y1 + GrowMargin;
        if (x0 >= IX && y0 >= IY && x1 <= IX + w && y1 <= IY + h) return;

        // Use the full space only as far as needed, keeping the current area visible.
        x0 = Math.Min(x0, IX); y0 = Math.Min(y0, IY);
        x1 = Math.Max(x1, IX + w); y1 = Math.Max(y1, IY + h);
        double nw = Math.Max(x1 - x0, (y1 - y0) * aw / ah), nh = nw * ah / aw;
        IX = x0 - (nw - (x1 - x0)) / 2;
        IY = y0 - (nh - (y1 - y0)) / 2;
        K = aw / nw;
    }
}

public sealed class SavedView
{
    public string BoardId { get; set; } = "";
    public double CenterX { get; set; }
    public double CenterY { get; set; }
    public double Scale { get; set; } = 1;
}

public sealed class BoardFile
{
    public int Version { get; set; } = 4;   // 4: the names of projects stand under them
    public bool Dark { get; set; }
    /// The usual outline of projects when it was saved. Another board may have changed that since.
    public Shape Shape { get; set; }
    public SavedView? View { get; set; }
    /// The project with the quick notes of earlier versions. What was in it goes to the drawer.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Inbox { get; set; }
    public Note Root { get; set; } = new();
}

[JsonSourceGenerationOptions(WriteIndented = true, MaxDepth = 4000, UseStringEnumConverter = true)]
[JsonSerializable(typeof(BoardFile))]
[JsonSerializable(typeof(Note))]
public partial class BoardJson : JsonSerializerContext { }

public static class Store
{
    public static readonly string Folder = Environment.GetEnvironmentVariable("IDEASBOARD_DATA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IdeasBoard");
    public static string Media => Path.Combine(Folder, "media");
    static string Main => Path.Combine(Boards.Folder, "board.json");
    static string Backup => Path.Combine(Boards.Folder, "board.previous.json");

    /// Nothing was saved yet: this is the first start.
    public static bool Fresh { get; private set; }

    public static BoardFile Load(out string? problem)
    {
        problem = null;
        foreach (var path in new[] { Main, Backup })
        {
            if (!File.Exists(path)) continue;
            try
            {
                var f = JsonSerializer.Deserialize(File.ReadAllText(path), BoardJson.Default.BoardFile)
                        ?? throw new JsonException("empty file");
                f.Root.Link();
                if (f.Version == 3) try { File.Copy(path, Path.Combine(Boards.Folder, "board.from-1.4.json"), false); } catch (IOException) { }
                if (f.Version < 3) try { File.Copy(path, Path.Combine(Folder, f.Version < 2 ? "board.from-0.2.json" : "board.from-0.3.json"), false); } catch (IOException) { }
                return f;
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
            {
                problem = "Your saved board could not be read, so an earlier copy was opened. The unreadable file was kept in " + Folder + ".";
                // Keep the bad file: never overwrite something that might be recoverable.
                try { File.Copy(path, path + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unreadable", true); } catch (IOException) { }
            }
        }
        if (problem != null) problem = "Your saved board could not be read. The file was kept in " + Folder + ".";
        Fresh = problem == null && Boards.Open.Id == "";
        var fresh = new BoardFile { Root = Boards.Open.Id == "" ? Sample() : new Note { Title = Boards.Open.Name } };
        fresh.Root.Link();
        return fresh;
    }

    public static void Save(BoardFile f) => Write(f, Boards.Folder);
    public static void Write(BoardFile f, string folder)
    {
        Directory.CreateDirectory(folder); string main = Path.Combine(folder, "board.json"), tmp = main + ".tmp";
        using (var to = File.Create(tmp)) JsonSerializer.Serialize(to, f, BoardJson.Default.BoardFile);
        if (File.Exists(main)) File.Replace(tmp, main, Path.Combine(folder, "board.previous.json")); else File.Move(tmp, main);
    }

    /// Another board than the open one. null when it cannot be read; an unused one is empty.
    public static BoardFile? Read(BoardEntry b)
    {
        var path = Path.Combine(Boards.FolderFor(b), "board.json");
        if (!File.Exists(path)) return new BoardFile { Root = new Note { Title = b.Name } };
        try { var f = JsonSerializer.Deserialize(File.ReadAllText(path), BoardJson.Default.BoardFile); f?.Root.Link(); return f; }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }

    static Note Sample()
    {
        var root = new Note { Title = "Main board" };
        root.Link();
        Note N(Note p, string t, string b, int c, double x, double y, double w = Note.DefaultW)
        {
            var n = new Note { Title = t, Body = b, Color = c, X = x, Y = y, W = w };
            n.VK = n.K; p.Add(n); return n;
        }
        void Steps(Note n, ElementKind kind, params string[] lines)
        {
            n.Kind = kind; n.Items = lines.Select(l => new CheckItem { Text = l.TrimStart('+'), Done = l[0] == '+' }).ToList();
            n.Created = n.Modified;
        }
        // A project gets its place after its first note has turned it into one.
        void At(Note n, double x, double y, double w, double h) { n.SetBox(new Rect(x, y, w, h)); n.IX = n.IY = 0; n.Refit(); }
        N(root, "Start here", "Press Add at the bottom for a note, a picture, a link, a checklist and more, or right-click where it should go.\nDouble-click a note to go inside it, Esc to come back out.\nPress Ctrl+F to search everything.", 1, -470, -190, 330);
        var video = N(root, "Garden video", "", 5, -90, -210);
        N(video, "Hook", "This whole salad grew on one windowsill.", 0, 40, 60);
        At(video, -90, -210, 400, 400);
        var script = N(video, "Script", "", 0, 700, 380);
        N(script, "Opening line", "The first ten seconds", 1, 60, 60);
        N(script, "Main point", "", 0, 640, 80);
        N(script, "Ending", "", 0, 360, 440);
        At(script, 740, 420, 330, 210);
        Steps(N(video, "Shots to film", "", 2, 800, 60), ElementKind.Checklist, "+Wide view of the desk", "+Hands close up", "The salad after a week");
        N(video, "Music", "Something with a slow guitar", 7, 60, 520);
        var learn = N(root, "Learn Blender", "", 9, -470, 60);
        Steps(N(learn, "Road to the lamp", "", 0, 60, 60), ElementKind.Roadmap, "+Learn the shortcuts", "Model the lamp", "Light the scene");
        At(learn, -460, 60, 300, 300);
        N(learn, "Next project", "Model my desk lamp from three photos", 5, 620, 400);
        N(root, "Night train idea", "Two nights by the sea, then the slow line home", 0, -60, 260, 280);
        return root;
    }
}
