using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

/// Games, videos and music that a connection brings, each set in an album of its own.
public sealed partial class BoardView
{
    /// A free place on the main board that keeps it closest to the shape of a window, instead of one long row.
    Point RoomFor(double w, double h)
    {
        if (Root.ContentBounds() is not { } b) return new(-w / 2, -h / 2); const double gap = 60, step = 90;
        var taken = Root.Children.Select(c => c.Box.Inflate(gap)).ToList(); Point best = new(b.x1 + gap, b.y0); double least = double.MaxValue;
        for (double y = b.y0; y <= b.y1 + gap + step; y += step) for (double x = b.x0; x <= b.x1 + gap + step; x += step)
        {
            var at = new Rect(x, y, w, h); double wide = Math.Max(b.x1, at.Right) - b.x0, high = Math.Max(b.y1, at.Bottom) - b.y0, cost = Math.Max(wide / 1.7, high) + 0.02 * (x - b.x0) + 0.04 * (y - b.y0);
            if (cost < least && !taken.Any(t => t.Intersects(at))) { least = cost; best = at.Position; }
        }
        return best;
    }

    /// Games, Videos or Music: a project on the main board with the albums of one service.
    Note HomeFor(string of)
    {
        string mark = Sets.Mark + of; if (ShelfOf(mark) is { } there) return there; var (name, color) = Sets.HomeOf(of);
        var box = new Note { Title = name, Color = color, Shelf = new ShelfInfo { Of = mark }, W = 460, H = 460, Appear = 0.6, Parent = Root };
        Measure(box); var at = RoomFor(460, 460); (box.X, box.Y) = Beside(Root, box, at.X, at.Y); box.W = box.H = 460;
        Root.Children.Add(box); Activity.Add("created", box); return box;
    }

    /// Brings an album up to date with what was read. Cards the person deleted stay away. make: also when there is no album yet.
    public int FillSet(ThingSet s, bool make)
    {
        if (s.Of == Sets.Folder && ShelfOf(s.Shelf) != null) return FillFolder(s);
        if (ShelfOf(s.Shelf) is { } shelf)
        {
            var keys = s.Things.Select(t => t.Info.Id).ToHashSet();
            if (s.Whole) foreach (var c in shelf.Children.Where(c => c.Thing != null && !keys.Contains(c.Thing.Id)).ToList()) { if (_selected == c) Selected = null; Leave(shelf, c); }
            if (s.Whole) shelf.Shelf!.Had.RemoveAll(k => !keys.Contains(k));
        }
        int added = Fill(s.Shelf, s.Title, Sets.HomeOf(s.Of).Color, s.Of == Sets.Steam ? "hours" : s.Of == Sets.Trakt && s.Id == "watched" ? "part" : "", s.Things.DistinctBy(t => t.Info.Id).Select(t => (t.Info.Id, (Func<Note>)(() => Sets.Card(t)))), make, () => HomeFor(s.Of));
        var now = s.Things.DistinctBy(t => t.Info.Id).ToDictionary(t => t.Info.Id, t => t.Info);
        foreach (var n in Everything()) if (n.Thing is { } i && i.Of == s.Of && now.TryGetValue(i.Id, out var info) && !i.Same(info)) { n.Thing = info; if (n.Kind == ElementKind.File) n.Body = info.Fact ?? ""; Forget(n); Measure(n); }
        Note.CountVersion++; _hover = null; LayOpen(); ContentChanged?.Invoke(); Wake(); return added;
    }

    /// Shows a project at the size it has grown to, before going there.
    public void SettleHome(string of) { if (ShelfOf(Sets.Mark + of) is not { } h) return; h.Frame(); h.VK = h.K; h.VIX = h.IX; h.VIY = h.IY; Wake(); }

    /// Takes the albums of a service off the board, and its project when nothing else is in it.
    public void RemoveSets(string of)
    {
        Push(Snapshot()); string mark = Sets.Mark + of; var all = Everything().Where(n => n.Shelf?.Of.StartsWith(mark + ":", StringComparison.Ordinal) == true && n.Parent != null).ToList(); var home = ShelfOf(mark);
        if (_opens.Any(all.Contains) || all.Any(a => Within(Current, a))) CloseAlbum(_opens[^1], false);
        if (home?.Parent != null && Within(Current, home)) _cam = FitCamera(home.Parent);
        Selected = null; _hover = null; foreach (var a in all) Leave(a.Parent!, a);
        if (home is { Parent: not null } && home.Children.Count == 0) Leave(home.Parent, home);
        Changed(Current);
    }

    static bool FromSpotify(Note n) => n.Thing?.Of == Sets.Spotify || n.Thing == null && n.Kind == ElementKind.Link && n.Url?.StartsWith("https://open.spotify.com/", StringComparison.OrdinalIgnoreCase) == true;
    static readonly Geometry SpotifyMark = Geometry.Parse(Sets.SpotifyLogo);
    static void SpotifyLogo(DrawingContext g, Rect r) { using (g.PushTransform(Matrix.CreateScale(r.Width / 24, r.Height / 24) * Matrix.CreateTranslation(r.X, r.Y))) g.DrawGeometry(B(Palette.Ink), null, SpotifyMark); }

    /// Four covers beside each other: Spotify wants them whole, with nothing on top.
    void MusicPile(DrawingContext g, List<Note> all, Point mid, double s, double fan)
    {
        var top = all.DistinctBy(n => n.Media ?? n.Id).Take(4).ToList(); bool one = top.Count < 4; double side = (one ? 164 : 82 + 2 * fan) * s, gap = (6 + 3 * fan) * s;
        for (int i = 0; i < (one ? 1 : 4); i++)
        {
            var box = one ? new Rect(mid.X - side / 2, mid.Y - side / 2, side, side) : new Rect(mid.X + (i % 2 == 0 ? -side - gap / 2 : gap / 2), mid.Y + (i < 2 ? -side - gap / 2 : gap / 2), side, side); double corner = Math.Min(8, 8 * s); var n = top[i];
            bool missing = true; var image = n.Media == null ? null : Pictures.Get(n.Media, side * Scaling, out missing);
            if (image != null) g.Custom(new PictureOperation(image, FullPicture(n, box), box, corner, 1, 1));
            else { g.DrawRectangle(B(Palette.Mix(Palette.Panel, Palette.Edge, 0.4)), null, new RoundedRect(box, corner)); if (missing) PosterWanted?.Invoke(n); }
        }
    }

    static string Hours(double h) => h < 1 ? "under an hour" : h < 10 ? $"{h:0.#} hours" : $"{h:0} hours";
    /// By whom, and under it what there is to know.
    static double MeasureThing(ThingInfo i, TextCache t, double wide, double y, IBrush soft)
    {
        TextLayout Say(string s, double w) => new(s, ButtonFace, 12, soft, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, w), maxLines: 1, lineHeight: 17);
        string first = i.Hours is { } h ? h > 0 ? Hours(h) : "Not played yet" : i.By ?? Sets.NameOf(i.Of);
        if (i.Of == Sets.Trakt && i.Part is { } part)
        {
            t.Body = Say(string.Join(" · ", new[] { i.By, i.On is { } seen ? Shortly(seen) : null }.OfType<string>().DefaultIfEmpty("Series")), wide - 18); t.BodyY = y + 2; y += t.Body.Height + 5;
            var count = Say(i.Fact ?? "", wide); t.Bars.Add((Say("Seen", wide - count.WidthIncludingTrailingWhitespace - 8), count, y, part)); return y + 27;
        }
        var more = new List<string>(); if (i.Fact != null) more.Add(i.Fact); if (i.On is { } d) more.Add((i.Of == Sets.Steam ? "Played " : i.Of == Sets.Spotify ? "Saved " : i.Of == Sets.Notion ? "Changed " : "") + Shortly(d));
        t.Body = Say(first, wide - 18); t.BodyY = y + 2; y += t.Body.Height + 2; if (more.Count == 0) return y;
        t.Extra = Say(string.Join(" · ", more), wide); t.ExtraX = 0; t.ExtraY = y + 1; return y + 18;
    }

    /// The rows an album of things can be in.
    static List<(string Key, string Name)> ThingOrders(Note a) => IsOf(a, Sets.Steam)
        ? [("hours", "Hours played"), ("last", "Last played"), ("", "All together")] : a.Shelf?.Of == Sets.Mark + Sets.Spotify + ":" + Sets.Lists ? [("", "All together"), ("by", "By whom")] : IsOf(a, Sets.Trakt) ? a.Children.Any(c => c.Thing?.Part != null) ? [("part", "How far you are"), ("last", "Last watched"), ("", "All together")] : [("", "All together"), ("by", "Year")] : IsOf(a, Sets.Folder) ? [("", "All together"), ("type", "Kind"), ("out", "Year")] : IsOf(a, Sets.Notion) ? [("", "All together"), ("out", "Year")] : [("", "All together"), ("by", "By whom"), ("out", a.Shelf?.Of.StartsWith(Sets.Mark + Sets.Spotify, StringComparison.Ordinal) == true ? "Year saved" : "Year")];
    static bool IsOf(Note a, string of) => a.Shelf?.Of.StartsWith(Sets.Mark + of, StringComparison.Ordinal) == true || a.Children.Count > 0 && a.Children.All(c => c.Thing?.Of == of);
    static (int Order, string Name) ThingRow(string by, Note n)
    {
        var i = n.Thing; if (i == null) return (-9, "Other things");
        return by switch
        {
            "hours" => i.Hours switch { >= 100 => (5, "100 hours and more"), >= 20 => (4, "20 to 100 hours"), >= 5 => (3, "5 to 20 hours"), > 0 => (2, "Under 5 hours"), _ => (1, "Not played yet") },
            "last" => i.On is { } d ? d > DateOnly.FromDateTime(DateTime.Now).AddDays(-31) ? (9999, "In the last month") : (d.Year, d.Year.ToString()) : i.Hours > 0 ? (0, "No date") : (-1, i.Of == Sets.Steam ? "Not played yet" : "Not watched yet"),
            "part" => i.Part switch { null => (0, "Not known"), <= 0 => (1, "Not started"), >= 1 => (2, "Seen all"), _ => (3, "Watching") },
            "type" => i.Fact == "Folder" ? (9, "Folders") : System.IO.Path.GetExtension(i.Id).TrimStart('.').ToLowerInvariant() switch { "png" or "jpg" or "jpeg" or "gif" or "webp" or "bmp" or "heic" or "svg" or "psd" => (8, "Pictures"), "mp4" or "mov" or "mkv" or "avi" or "webm" => (7, "Videos"), "mp3" or "wav" or "flac" or "m4a" or "ogg" => (6, "Sound"), "pdf" or "doc" or "docx" or "txt" or "md" or "odt" or "rtf" or "gdoc" => (5, "Documents"), "xls" or "xlsx" or "csv" or "gsheet" => (4, "Sheets"), "ppt" or "pptx" or "key" or "gslides" => (3, "Slides"), _ => (1, "Other files") },
            "by" => (0, i.By ?? "Unknown"),
            _ => i.On is { } o ? (o.Year, o.Year.ToString()) : (0, "No date"),
        };
    }
    static List<Note> InSet(Note a)
    {
        if (ByOf(a) == "hours") return a.Children.OrderByDescending(c => c.Thing?.Hours ?? -1).ToList();
        if (ByOf(a) is "last" or "out") return a.Children.OrderByDescending(c => c.Thing?.On ?? DateOnly.MinValue).ToList();
        return Sets.ByShelf(a.Shelf?.Of) is { } s ? a.Children.OrderBy(c => c.Thing == null ? int.MaxValue : s.PlaceOf(c.Thing.Id)).ToList() : a.Children.ToList();
    }
}
