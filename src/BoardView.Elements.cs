using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

/// Everything about the elements that are more than text: how they are made, laid out, drawn and clicked.
public sealed partial class BoardView
{
    public event Action<Note?, Point>? MenuRequested;   // right click: on a note, or on the empty board
    public event Action<Note>? PictureRequested;        // a picture, to look at closely
    public event Action<Note>? OpenRequested;           // a link or a file
    bool _rightClick;
    static readonly Cursor Hand = new(StandardCursorType.Hand), Corner_ = new(StandardCursorType.BottomRightCorner), Cross = new(StandardCursorType.Cross);
    static Typeface ProjectFace => new(Look.Project);
    static Typeface ButtonFace => new(Look.Buttons);

    // ---------- making and changing ----------

    /// Where the mouse is, or the middle when it is not over the board.
    public Point DropPoint => _pointerHere ? _mouse : new Point(CX, VH / 2);

    /// Puts new elements on the board, the first one with its middle at p. inside: into the project that is there, if any. One step to undo.
    public void AddElements(IReadOnlyList<Note> list, Point p, bool record = true, bool middle = true, bool inside = true, string did = "created")
    {
        if (Busy || list.Count == 0) return;
        StepTo(p); OutOfAuto(); Push(Snapshot());
        var board = Current; var cam = _cam;
        if (record && inside && ChildAt(p) is { IsProject: true } into && !IsFolder(into) && CanHold(into, list)) { board = into; cam = _cam.ToChild(into); }
        double x = (p.X - cam.TX) / cam.S, y = (p.Y - cam.TY) / cam.S, left = x, high = 0; int i = 0, across = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(list.Count)));
        foreach (var n in list)
        {
            n.Parent = board; Measure(n); n.FitPicture();
            if (i == 0) { left = x -= middle ? n.W / 2 : 24; y -= middle ? n.H / 2 : 18; }
            else if (i % across == 0) { x = left; y += high + 30; high = 0; }
            (n.X, n.Y) = Beside(board, n, x, y); x = n.X; y = n.Y;
            n.VK = n.K; n.Appear = 0.6;
            x += n.W + 30; high = Math.Max(high, n.H); i++;
            AddTo(board, n);
            if (record) Activity.Add(did, n);
        }
        Selected = board == Current ? list[^1] : board;
        Changed(list[^1]);
        if (!inside) { BringIntoView(); if (_fly != null) PickAll([list[^1]]); }
    }

    /// The place nearest to where something should go where it does not lie on anything else.
    static (double X, double Y) Beside(Note board, Note n, double x, double y)
    {
        // Something that is still to be written needs a little room to grow.
        double w = n.W, h = Math.Max(n.H, n.HasSteps || n.Kind == ElementKind.Link ? 150 : 60);
        bool Free(double px, double py) { var r = new Rect(px - 10, py - 10, w + 20, h + 20); foreach (var o in board.Children) if (o != n && o.Box.Intersects(r)) return false; foreach (var (m, on) in MarksOn(board)) if (on != n && m.Room.Translate(OriginOf(on)).Intersects(r)) return false; return true; }
        if (Free(x, y)) return (x, y);
        for (double d = 30; d < 3000; d += 30)
            for (int k = 0; k < 16; k++)
            {
                double a = k * Math.PI / 8, px = x + Math.Cos(a) * d, py = y + Math.Sin(a) * d;
                if (Free(px, py)) return (px, py);
            }
        return (x, y);
    }

    /// A new element that is written in right away.
    public void Begin(ElementKind kind, Point? at = null)
    {
        if (Busy) return;
        var n = new Note { Kind = kind };
        if (n.HasSteps) n.Items = new(); if (kind == ElementKind.Table) { n.Table = Tables.Empty(); n.W = 420; }
        AddElements([n], at ?? FreeSpot(), false, at == null);
        if (n.Parent == Current) EditRequested?.Invoke(n, true);
    }

    /// Nothing of the current board is in this part of the window.
    public bool IsFree(Rect r) { foreach (var n in Current.Children) if (CardRect(n, _cam).Intersects(r)) return false; return true; }

    public Point FreeSpot() => new(CX, VH / 2 - 40);

    /// Takes back a new note that was left empty.
    public void Discard(Note n)
    {
        if (n.Parent == null) return;
        foreach (var o in n.Parent.Children) { o.Arrows?.RemoveAll(a => a.To == n.Id); if (o.Arrows?.Count == 0) o.Arrows = null; }
        Leave(n.Parent, n);
        if (_undo.Count > 0) _undo.RemoveAt(_undo.Count - 1);
        if (Selected == n) Selected = null;
        _hover = null; Changed(Current);
    }

    public void SetText(Note n, string title, string body, List<CheckItem>? items, string? url, bool isNew)
    {
        bool same = n.Title == title && n.Body == body && n.Url == url && (items == null || (n.Items != null && items.Select(i => (i.Text, i.Done)).SequenceEqual(n.Items.Select(i => (i.Text, i.Done)))));
        if (same && !isNew) return;
        if (!isNew) Push(Snapshot());
        n.Title = title; n.Body = body; if (items != null) n.Items = items;
        if (n.Url != url) { n.Url = url; n.Media = null; n.Film = null; n.Book = null; n.Repo = null; n.Thing = null; n.CoverShape = 0; }
        Note.CountVersion++; Forget(n);
        Measure(n); if (isNew && n.Parent != null) n.MakeRoom(); else n.Parent?.Refit();
        Activity.Add(isNew ? "created" : "edited", n);
        Changed(n);
    }

    /// The name and picture of a page arrive a little later than the link. This is not a step to undo.
    public void SetPreview(string id, string url, Web.Page page)
    {
        bool put = Root.Find(id) == null; if ((Root.Find(id) ?? Drawer.Find(id)?.Note) is not { } n || n.Url != url) return;
        if (page.By != null) n.Body = page.By;
        n.CoverShape = page.Shape;
        if (n.Title == "" && page.Title != null) n.Title = page.Title;
        if (page.File != null) { Pictures.Again(page.File); n.Media = page.File; n.MediaW = page.W; n.MediaH = page.H; }
        if (put) { Forget(n); Measure(n); Drawer.Renewed(); return; }
        Forget(n); Measure(n); n.MakeRoom(); LayOpen();
        ContentChanged?.Invoke(); Wake(); ViewChanged?.Invoke();
    }

    /// The preview of a file, once Windows has made it.
    public void SetPreview(string id, (string File, double W, double H) p)
    {
        bool put = Root.Find(id) == null; if ((Root.Find(id) ?? Drawer.Find(id)?.Note) is not { } n) return;
        n.Media = p.File; n.MediaW = p.W; n.MediaH = p.H; if (put) { Forget(n); Measure(n); Drawer.Renewed(); return; }
        Forget(n); Measure(n); n.MakeRoom(); LayOpen();
        ContentChanged?.Invoke(); Wake(); ViewChanged?.Invoke();
    }

    void Toggle(Note n, int i)
    {
        n = Real(n); if (n.Items == null || i >= n.Items.Count || Blocks(n)) return;
        Push(Snapshot());
        var items = n.Items!; bool on = !items[i].Done; var next = Dues.Check(n, items[i], on, Dues.Today); Forget(n);
        if (items[i].Id != null) StepTicked?.Invoke(n, items[i], on);
        if (on) Activity.Add("checked", n, items[i].Text); else Activity.Add("edited", n);
        Changed(n); if (next is { } day) CameBack?.Invoke(items[i].Due == day ? items[i].Text : Search.TitleOf(n), day);
    }

    static void Forget(Note n) { if (n.Text is { } t) { t.Title?.Dispose(); t.Title = null; } }

    /// Copies a note with everything in it.
    public static Note Copy(Note n)
    {
        var c = JsonSerializer.Deserialize(JsonSerializer.Serialize(n, Compact.Note), Compact.Note)!;
        var ids = new Dictionary<string, string>();
        void Fresh(Note k) { var was = k.Id; k.Id = Guid.NewGuid().ToString("N"); k.MirrorOf = null; k.Created = k.Modified = DateTimeOffset.Now; ids[was] = k.Id; if (Sets.FolderOf(k) == null) k.Shelf = null; k.Items?.ForEach(i => i.Id = null); foreach (var x in k.Children) Fresh(x); }
        // Arrows inside the copy go between the copies.
        void Lead(Note k) { k.Arrows?.RemoveAll(a => !ids.ContainsKey(a.To)); k.Arrows?.ForEach(a => a.To = ids[a.To]); if (k.Arrows?.Count == 0) k.Arrows = null; if (k.Live?.To is { } follows) k.Live.To = ids.GetValueOrDefault(follows, follows); if (k.Links != null) k.Links = k.Links.Select(l => ids.GetValueOrDefault(l, l)).ToList(); foreach (var x in k.Children) Lead(x); }
        Fresh(c); Lead(c); c.Link(); MeasureAll(c);
        return c;
    }

    public void Open(Note n)
    {
        if (Blocks(n)) return; if (n.Live != null) { LiveOpened?.Invoke(Real(n)); return; }
        if (n.MirrorOf != null && n.Kind is ElementKind.Text or ElementKind.Checklist or ElementKind.Roadmap or ElementKind.Table) { Reveal(Real(n)); return; }
        switch (n.Kind)
        {
            case ElementKind.Checklist or ElementKind.Roadmap or ElementKind.Table: EditRequested?.Invoke(n, false); break;
            case ElementKind.Image: PictureRequested?.Invoke(n); break;
            case ElementKind.Link or ElementKind.File: OpenRequested?.Invoke(n); break;
            case ElementKind.Text when n.Album != null: ToggleAlbum(n); break;
            default: FlyTo(n); break;
        }
    }

    /// Puts a template on the board, whole, and asks for its name.
    public void AddTemplate(Note n, Point? at)
    {
        if (Current.Parent == null) n.SetBox(new Rect(0, 0, Math.Max(n.W, Note.NewCircle), Math.Max(n.W, Note.NewCircle)));   // it gets its outline here
        AddElements([n], at ?? FreeSpot(), inside: at != null);
        if (n.Parent == null) return;
        if (n.Parent.Parent == null || n.IsProject) { n.Frame(); n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY; }
        if (n.Parent != Current) return;
        if (_fly == null) BringIntoView();
        PickAll([n]); EditRequested?.Invoke(n, false);
    }

    /// After a change of theme, lettering or pictures.
    public void Restyle()
    {
        void Walk(Note n) { foreach (var c in n.Children) { if (c.Kind == ElementKind.Image) c.FitPicture(); else Measure(c); Walk(c); } }
        Walk(Root); LayOpen(); Wake();
    }

    // ---------- pictures ----------

    /// The whole picture, in the size in which it fills this note's box.
    internal static Rect FullPicture(Note n, Rect box)
    {
        if (n.MediaW <= 0 || n.MediaH <= 0) return box;
        double f = Math.Max(box.Width / n.MediaW, box.Height / n.MediaH), w = n.MediaW * f, h = n.MediaH * f;
        return new Rect(box.Center.X - w / 2, box.Center.Y - h / 2, w, h);
    }

    /// The note whose picture is open over the board; its place stays empty meanwhile.
    public Note? Lent { get => _lent; set { _lent = value; Wake(); } } Note? _lent;
    public bool Looking => _lent != null;
    /// Where the whole of a picture lies on screen, and how round its corners are. Null while it cannot be seen.
    public PhotoView.Place? PictureOnScreen(Note n)
    {
        if (n.Kind != ElementKind.Image || n.Parent is not { } p || p != Current && !(p.Album is { Open: true } && p.Parent == Current)) return null; var box = ScreenRect(n);
        return box.Width > 4 && box.Intersects(new Rect(0, 0, VW, VH)) ? new(FullPicture(n, box), box, n.Cut is Shape.Circle or Shape.Pill ? box.Height / 2 : 12, Settings.Now.PicturesInColor ? 1 : n.Color01) : null;
    }
    /// What was drawn on a picture, over the picture as it is shown now.
    public void DrawOnPicture(DrawingContext g, Note n, Rect at)
    {
        if (n.Pins == null || n.IsRoundPicture || n.Parent is not { Album: null } p || n.W <= 0) return; var whole = FullPicture(n, n.Box); double s = at.Width / whole.Width;
        DrawPins(g, n, new Camera(p, s, at.X - whole.X * s, at.Y - whole.Y * s), at.Inflate(4000), 1);
    }

    void DrawPicture(DrawingContext g, Note n, Rect r, double s)
    {
        if (n == _lent) return; double small = Math.Min(r.Width, r.Height), corner = n.Cut is Shape.Circle or Shape.Pill ? small / 2 : Math.Min(Rounds.Value(Rounds.Panel) * s, small * 0.3); var full = FullPicture(n, r); var window = r;
        bool missing = true; var image = n.Media == null ? null : Pictures.Get(n.Media, Math.Max(full.Width, full.Height) * Scaling, out missing);
        Draw();
        void Draw() { if (image != null) g.Custom(new PictureOperation(image, full, window, corner, n.Color01, Smooth(0.5, 1, n.Appear))); else g.DrawRectangle(B(Palette.Mix(Palette.Panel, Palette.Edge, 0.4)), null, new RoundedRect(window, corner)); }
        if (image == null)
        {
            if (missing && s > 0.3) Label(g, "Picture not found", window.Center.X, window.Center.Y, Math.Min(1.4, s), Math.Max(80, r.Width / s - 20), false);
        }
        if (n.Title != "" && s > 0.28)
            Label(g, n.Title, window.Center.X, window.Bottom - (n.Cut is Shape.Circle ? 0.12 * r.Height : 24 * Math.Min(1.4, s)), Math.Min(1.4, s), Math.Max(60, window.Width / Math.Min(1.4, s) - 24), true);
    }
    double Scaling => Ui.Sharp(this);

    /// A caption on its own small plate.
    void Label(DrawingContext g, string text, double x, double y, double s, double most, bool plate)
    {
        using var t = new TextLayout(text, TextFace, 13, B(Palette.Ink), TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Min(most, 360), maxLines: 1);
        double w = t.WidthIncludingTrailingWhitespace;
        using (g.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(x, y)))
        {
            var p = new Rect(-w / 2 - 11, -t.Height / 2 - 5, w + 22, t.Height + 10);
            if (plate) g.DrawRectangle(B(Palette.Fade(Palette.Panel, 0.95)), null, p, p.Height / 2, p.Height / 2);
            t.Draw(g, new Point(-w / 2, -t.Height / 2));
        }
    }

    void DrawThumbnail(DrawingContext g, Note n, TextCache t, Rect at, double ts)
    {
        double w = t.Width - Pad * 2;
        var box = new Rect(at.X + Pad * ts, at.Y + Pad * ts, w * ts, t.PicH * ts); double corner = FromSpotify(n) ? Math.Min(8, Rounds.Value(Rounds.Item) * ts) : Rounds.Value(Rounds.Item) * ts;
        if (IsTile(n)) { DrawTile(g, n, box, corner, Smooth(0.5, 1, n.Appear)); return; }
        bool missing = true; var image = n.Media == null ? null : Pictures.Get(n.Media, Math.Max(box.Width, box.Height) * Scaling, out missing);
        if (missing && (n.Thing != null || FromSpotify(n))) PosterWanted?.Invoke(n);
        if (n.IsCard && missing) { FilmCover(g, n, box, corner, ts); PosterWanted?.Invoke(n); return; }
        if (missing) { PlainCover(g, n, box, corner); return; }
        if (image == null) { g.DrawRectangle(B(Palette.Mix(Palette.Panel, Palette.Edge, 0.4)), null, new RoundedRect(box, corner)); return; }
        // Posters and covers are always in color; the setting is about your own pictures.
        bool color = Settings.Now.PicturesInColor || n.Kind == ElementKind.Link || IsPicked(n) || n == _hover || Held(n);
        g.Custom(new PictureOperation(image, FullPicture(n, box), box, corner, color ? 1 : 0, Smooth(0.5, 1, n.Appear)));
    }

    /// The cover of a link without a picture: the first letter of its site, in the note's color.
    static void PlainCover(DrawingContext g, Note n, Rect box, double corner)
    {
        g.DrawRectangle(B(Palette.Mix(Palette.Root, Palette.Card(n), n.Color == 0 && n.CustomHue == null ? 0.7 : 0.5)), null, new RoundedRect(box, corner));
        if (box.Height < 12) return;
        using var t = new TextLayout(n.Thing is { } own ? own.Mark ?? (n.Title == "" ? "?" : n.Title[..1].ToUpperInvariant()) : Web.Site(n.Url ?? "?")[..1].ToUpperInvariant(), ProjectFace, Look.ProjectSize(box.Height * 0.62), B(Palette.Led(n)));
        t.Draw(g, new Point(box.Center.X - t.WidthIncludingTrailingWhitespace / 2, box.Center.Y - t.Height / 2));
    }

    // ---------- laying out ----------

    const double RowLeft = 24;

    /// Lays out the words. Anything but a project or a picture is exactly as high as its words.
    internal static TextCache Measure(Note n)
    {
        var t = n.Text ??= new TextCache(); if (n.Live is { } live) return MeasureLive(n, live, t);
        bool project = n.IsProject, lit = !project && (n.Color != 0 || n.CustomHue != null);
        var progress = project ? n.Progress : default;
        // Dates are said relative to today, so a new day lays them out again.
        int when = n.Due == null && n.Items?.Any(i => i.Due != null) != true ? 0 : Dues.Today.DayNumber * 2 + (n.DueDone ? 1 : 0) + (n.Due?.DayNumber ?? 0) * 4096;
        var key = (n.Title, n.Body, n.W, project, lit, Look.Version + when, progress.Done, progress.All, project || n.Parent?.Album != null ? 0 : n.Least, n.Tags == null ? null : string.Join(' ', n.Tags));
        if (t.Title != null && t.Key == key) return t;
        t.Title?.Dispose(); t.Body?.Dispose(); t.Side?.Dispose(); t.Extra?.Dispose(); t.Due?.Dispose(); t.Due = null; t.Tags?.Dispose(); t.Tags = null; t.TagParts = null; foreach (var row in t.Rows) row.Text.Dispose(); foreach (var cell in t.Cells) cell.Text.Dispose(); t.Cells.Clear(); t.Across.Clear(); t.Down.Clear(); t.Summed = false;
        t.Body = t.Side = t.Extra = null; t.Rows.Clear(); foreach (var bar in t.Bars) { bar.Name.Dispose(); bar.Count.Dispose(); } t.Bars.Clear(); t.PicH = t.Left = 0; t.Links = null; t.Key = key;
        bool named = n.Title.Length > 0 || !n.Holds;
        string title = Search.TitleOf(n); bool body = !string.IsNullOrWhiteSpace(n.Body);
        IBrush ink = B(named ? Palette.Ink : Palette.Fade(Palette.SoftInk, 0.8)), soft = B(Palette.SoftInk), text = B(Palette.Mix(Palette.SoftInk, Palette.Ink, 0.5));
        if (project)
        {
            // All of it stands in the strip at the top: the name, how much is done, and one quiet line under them.
            var head = Shapes.Head(n.Form, n.ProjectBox); bool mid = Shapes.Middle(n.Form); double w = head.Width, size = Look.ProjectSize(Math.Min(25, body || n.Due != null || n.Tags is { Count: > 0 } || mid && progress.All > 0 ? Math.Max(13, (head.Height - 16) / 1.14) : head.Height * 0.7)), side2 = 0;
            if (progress.All > 0) { t.Side = new TextLayout($"{progress.Done}/{progress.All}", ButtonFace, 12.5, soft, lineHeight: mid ? 15 : 17); if (!mid) side2 = t.Side.WidthIncludingTrailingWhitespace + 14; }
            double room = Math.Max(20, w - side2); int lines = 1;
            using (var whole = new TextLayout(title, ProjectFace, size, ink)) if (whole.WidthIncludingTrailingWhitespace is var long_ && long_ > room) { double by2 = Math.Max(0.72, (room - 1) / long_); size *= by2; double two = size * 2.28; if (long_ * by2 > room && two <= head.Height && (two + 16 <= head.Height + 1 || n.Due == null && n.Tags is not { Count: > 0 })) lines = 2; }
            double line = size * 1.14; t.Title = new TextLayout(title, ProjectFace, size, ink, mid ? TextAlignment.Center : TextAlignment.Left, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: room, maxLines: lines, lineHeight: line);
            double y2 = t.Title.Height + 1, x2 = 0; var under = new List<(TextLayout Text, double X)>();
            void Under(TextLayout l) { if (x2 > 0) x2 += 10; under.Add((l, x2)); x2 += l.WidthIncludingTrailingWhitespace; }
            if (y2 + 15 <= head.Height + 1)
            {
                if (mid && t.Side != null) Under(t.Side);
                if (n.Due is { } by) { bool ok = Dues.IsDone(n); Under(t.Due = new TextLayout(Dues.Say(by, ok, n.DueAt, n.Again), ButtonFace, 12.5, Dues.Presses(by, ok) ? B(Palette.Accent) : soft, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: w, maxLines: 1, lineHeight: 15)); }
                if (n.Tags is { Count: > 0 } marked && w - x2 > 50) Under(t.Tags = Tags.Lay(marked, w - x2 - 10, ButtonFace, 12.5, TextAlignment.Left, out t.TagParts, 1));
                if (body && w - x2 > 50) Under(t.Body = new TextLayout(Rich.Plain(n.Body).Split('\n')[0], TextFace, 12.5, soft, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: w - x2 - 10, maxLines: 1, lineHeight: 15));
            }
            t.Width = w; t.Height = t.Title.Height + (under.Count > 0 ? 16 : 0); t.UnderY = y2;
            t.Under = under.Select(u => (u.Text, u.X + (mid ? (w - x2) / 2 : 0))).ToList();
            return t;
        }

        double wide = Math.Max(20, n.W - Pad * 2), y = Pad;
        if (n.IsCard) t.PicH = wide * 1.5;
        else if (n.Thing != null && n.Kind == ElementKind.Link) t.PicH = wide * n.CoverShape;
        else if (IsTile(n)) t.PicH = wide * TileShape;
        else if (n.Kind is ElementKind.Link or ElementKind.File && n.Media != null && n.MediaW > 0) t.PicH = wide * Math.Clamp(n.CoverShape > 0 ? n.CoverShape : n.MediaH / n.MediaW, 0.3, 1.5);
        else if (n.Kind == ElementKind.Link && n.Url != null) t.PicH = wide * 0.42;
        if (t.PicH > 0) y += t.PicH + 8;
        t.Left = n.Kind == ElementKind.File && !IsTile(n) ? 38 : lit ? LedRoom : 0;
        double side = 0;
        if (n.HasSteps && n.Items is { Count: > 0 } all)
        {
            t.Side = new TextLayout($"{all.Count(i => i.Done)}/{all.Count}", ButtonFace, 12.5, soft, lineHeight: 21);
            side = t.Side.WidthIncludingTrailingWhitespace + 10;
        }
        t.Title = new TextLayout(title, TitleFace, 16, ink, TextAlignment.Left, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, wide - t.Left - side), maxLines: n.IsCard || n.Thing != null ? 2 : 3, lineHeight: 21);
        if (n.Table != null && n.Title == "") { t.Title.Dispose(); t.Title = new TextLayout("", TitleFace, 16, ink); t.Left = 0; }   // it says what it is by itself
        double titleY = y; if (n.Table == null || n.Title != "") y += t.Title.Height + (n.Table != null ? 7 : 0);
        if (n.Film is { } film) y = MeasureFilm(film, t, wide, y, soft);
        else if (n.Book is { } book) y = MeasureBook(book, t, wide, y, soft);
        else if (n.Thing is { } thing && n.Kind == ElementKind.Link) y = MeasureThing(thing, t, wide, y, soft);
        else if (n.Repo is { } repo) y = MeasureRepo(n, repo, t, wide, y, soft, text);
        else if (n.Kind is ElementKind.Link or ElementKind.File)
        {
            string line = n.Kind == ElementKind.Link ? (n.Body != "" ? n.Body + " · " : "") + Web.Site(n.Url ?? "") : n.Body;
            t.Body = new TextLayout(line, ButtonFace, 12, soft, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, wide - t.Left - 18), maxLines: 1, lineHeight: 17);
            t.BodyY = y + 2; y += t.Body.Height + 2;
            if (n.Kind == ElementKind.File && !IsTile(n)) y = Math.Max(y, titleY + 40);
        }
        else if (n.Table is { } table) y = MeasureTable(table, t, wide, y, ink, soft, text);
        else if (n.HasSteps)
        {
            bool road = n.Kind == ElementKind.Roadmap; int now = road ? n.Items!.FindIndex(i => !i.Done) : -1, k = 0;
            foreach (var i in n.Items!)
            {
                y += road ? 9 : 6;
                bool quiet = i.Done || (road && k != now);
                bool now2 = i.Due is { } dd && Dues.Presses(dd, i.Done); string words = i.Due is { } on ? i.Text + "  " + Dues.Say(on, i.Done, i.At, i.Again) : i.Text;
                var part = i.Due == null ? null : new[] { new Avalonia.Utilities.ValueSpan<TextRunProperties>(i.Text.Length, words.Length - i.Text.Length, new GenericTextRunProperties(ButtonFace, 12, null, now2 ? B(Palette.Accent) : soft)) };
                var row = new TextLayout(words, k == now ? TitleFace : TextFace, 14, quiet ? soft : text, TextAlignment.Left, TextWrapping.Wrap, TextTrimming.None,
                    textDecorations: i.Done && !road ? TextDecorations.Strikethrough : null, maxWidth: Math.Max(20, wide - RowLeft), lineHeight: 19, textStyleOverrides: part);
                t.Rows.Add((row, y, i.Done)); y += row.Height; k++;
            }
        }
        if (n.Hint != null && !body && n.Items is not { Count: > 0 })
        {
            t.Body = new TextLayout(n.Hint, TextFace, 14, B(Palette.Fade(Palette.SoftInk, 0.62)), TextAlignment.Left, TextWrapping.Wrap, maxWidth: wide, lineHeight: 19);
            t.BodyY = y + 4; y += t.Body.Height + 4;
        }
        else if (body && n.Holds)
        {
            var (words, runs) = Rich.Read(n.Body); t.Links = runs.Any(r => r.Link != null) ? runs.Where(r => r.Link != null).ToList() : null;
            t.Body = new TextLayout(words, TextFace, 14, text, TextAlignment.Left, TextWrapping.Wrap, maxWidth: wide, lineHeight: 19, textStyleOverrides: Rich.Dress(runs, Look.Text, 14, text, ink, B(Palette.Accent)));
            t.BodyY = y + 4; y += t.Body.Height + 4;
        }
        if (n.Due is { } due)
        {
            bool ok = Dues.IsDone(n);
            t.Due = new TextLayout(Dues.Say(due, ok, n.DueAt, n.Again), ButtonFace, 12.5, Dues.Presses(due, ok) ? B(Palette.Accent) : soft, TextAlignment.Left, TextWrapping.Wrap, maxWidth: wide - 15, lineHeight: 17);
            t.DueY = y + 6; y += t.Due.Height + 6;
        }
        if (n.Tags is { Count: > 0 } tags) { t.Tags = Tags.Lay(tags, wide, ButtonFace, 12.5, TextAlignment.Left, out t.TagParts); t.TagsY = y + 5; y += t.Tags.Height + 5; }
        t.Width = n.W; t.Height = y + Pad;
        if (n.Kind != ElementKind.Image) n.H = t.Height = Math.Max(t.Height, n.Parent?.Album != null ? 0 : n.Least);
        return t;
    }

    // ---------- drawing, in the note's own units ----------

    static void DrawPlain(DrawingContext g, Note n, TextCache t)
    {
        double top = Pad + (t.PicH > 0 ? t.PicH + 8 : 0); bool lit = t.Key.Item5; var led = Palette.Led(n);
        if (IsTile(n)) { }
        else if (n.Kind == ElementKind.File) DotIcon.Draw(g, n.Body == "Folder" ? "folder" : "file", new Rect(Pad, top + 3, 28, 28), led, Palette.Accent);
        else if (lit && !(n.Table != null && n.Title == "")) g.DrawEllipse(B(led), null, new Point(Pad + 4.5, top + 10.5), 4.5, 4.5);
        t.Title!.Draw(g, new Point(Pad + t.Left, top));
        t.Side?.Draw(g, new Point(t.Width - Pad - t.Side.WidthIncludingTrailingWhitespace, top));
        t.Body?.Draw(g, new Point(Pad + (n.Kind == ElementKind.File ? t.Left : 0), t.BodyY));
        if (FromSpotify(n)) SpotifyLogo(g, new Rect(t.Width - Pad - 14, t.BodyY + 1.5, 14, 14)); else if (n.Kind == ElementKind.Link) DotIcon.Draw(g, "out", new Rect(t.Width - Pad - 11, t.BodyY + 3, 11, 11), Palette.SoftInk, Palette.Accent);

        if (t.Due != null)
        {   // A ring in front of the date, filled once it is done.
            bool ok = Dues.IsDone(n); var ink = B(Dues.Presses(n.Due!.Value, ok) ? Palette.Accent : Palette.SoftInk); var at = new Point(Pad + 4.5, t.DueY + 8.5);
            if (ok) g.DrawEllipse(ink, null, at, 4, 4); else g.DrawEllipse(null, new ImmutablePen((IImmutableBrush)ink, 1.4), at, 3.6, 3.6);
            t.Due.Draw(g, new Point(Pad + 15, t.DueY));
        }
        if (n.Table != null) DrawTable(g, t, n.Color == 0 && n.CustomHue == null ? Palette.Ink : led);
        t.Tags?.Draw(g, new Point(Pad, t.TagsY));
        t.Extra?.Draw(g, new Point(Pad + t.ExtraX, t.ExtraY));
        DrawBars(g, n, t);
        if ((n.Film?.MyRating ?? n.Book?.MyRating) is { } mine) DrawRating(g, mine, Pad, t.ExtraY + 8.5);

        bool road = n.Kind == ElementKind.Roadmap, waiting = true; Point? before = null; int step = 0;
        foreach (var (text, y, done) in t.Rows)
        {
            bool doing = !road && n.Items is { } steps && step < steps.Count && steps[step].Doing; step++;
            text.Draw(g, new Point(Pad + RowLeft, y));
            var at = new Point(Pad + 7, y + 9.5);
            if (road && before is { } b)
                if (Look.Glass) g.DrawLine(new ImmutablePen((IImmutableBrush)B(done ? led : Palette.Fade(Palette.SoftInk, 0.4)), 1.4), new Point(at.X, b.Y + 8), new Point(at.X, at.Y - 8)); else for (double d = b.Y + 10; d < at.Y - 8; d += 4.2) g.DrawEllipse(B(done ? led : Palette.Fade(Palette.SoftInk, 0.5)), null, new Point(at.X, d), 0.9, 0.9);
            if (done) g.DrawEllipse(B(led), null, at, 5.5, 5.5);
            else if (doing) DrawStage(g, Stage.Doing, at, 6, led);
            else if (road && waiting) { waiting = false; g.DrawEllipse(B(Palette.Accent), null, at, 2.6, 2.6); g.DrawEllipse(null, new ImmutablePen(new ImmutableSolidColorBrush(Palette.Accent), 1.6), at, 6, 6); }
            else g.DrawEllipse(null, new ImmutablePen(new ImmutableSolidColorBrush(Palette.Mix(Palette.SoftInk, Palette.Root, 0.2)), 1.4), at, 5.3, 5.3);
            before = at;
        }
    }

    /// The step whose small circle is at p.
    int? ItemAt(Note n, Point p)
    {
        if (!n.HasSteps || n.Text is not { } t || _cam.S < 0.45) return null;
        var r = CardRect(n, _cam); double x = (p.X - r.X) / _cam.S, y = (p.Y - r.Y) / _cam.S;
        if (x < 0 || x > Pad + RowLeft - 2) return null;
        for (int i = 0; i < t.Rows.Count; i++) if (Math.Abs(y - t.Rows[i].Y - 9.5) < 11) return i;
        return null;
    }
}
