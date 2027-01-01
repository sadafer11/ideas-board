using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

/// Film cards, and the projects that a connection fills with them.
public sealed partial class BoardView
{
    /// A film card without its poster has come into view.
    public event Action<Note>? PosterWanted;
    const double ShelfAcross = 212, ShelfDown = 386, Star = 4;

    IEnumerable<Note> Everything() { var todo = new Stack<Note>([Root]); while (todo.TryPop(out var n)) { yield return n; foreach (var c in n.Own) todo.Push(c); } }
    public Note? ShelfOf(string of) => Everything().FirstOrDefault(n => n.Shelf?.Of == of);

    /// Puts films on their shelf that were never on it before. Cards that are there stay as they are.
    /// make: create the shelf when there is none. Returns how many were added.
    public int FillShelf(string of, string title, int color, IEnumerable<(string Key, Film Film)> films, bool make) =>
        Fill(of, title, color, of == Films.Watched ? "year" : "", films.Select(f => (f.Key, (Func<Note>)(() => Films.Card(f.Film)))), make, FilmsProject);
    int Fill(string of, string title, int color, string by, IEnumerable<(string Key, Func<Note> Card)> films, bool make, Func<Note> home)
    {
        var shelf = ShelfOf(of); var had = (shelf?.Shelf?.Had ?? []).ToHashSet();
        var fresh = films.Where(f => !had.Contains(f.Key)).ToList();
        if (fresh.Count == 0 || (shelf == null && !make)) return 0;
        bool isNew = shelf == null;
        if (shelf == null) { shelf = new Note { Title = title, Color = color, Shelf = new ShelfInfo { Of = of } }; MakeAlbum(shelf, by); }
        var cards = fresh.Select(f => f.Card()).ToList();
        foreach (var c in cards) { c.Parent = shelf; c.VK = c.K; Measure(c); }
        if (shelf.Album == null) PlaceInRows(shelf, cards);
        shelf.Shelf!.Had.AddRange(fresh.Select(f => f.Key));
        if (isNew)
        {
            // The inside starts at the size of its cards, then the project gets its place among the other films.
            var group = home(); shelf.Children.AddRange(cards); shelf.Parent = group;
            double x = 0, y = 0; if (group.ContentBounds() is { } all) { x = all.x1 + 40; y = all.y0; if (group.Shelf?.Of.StartsWith(Sets.Mark, StringComparison.Ordinal) == true && group.Children.Count(c => c.Album != null) is var k) { x = all.x0 + k % 4 * (AlbumInfo.PileW + 40); y = all.y0 + k / 4 * (AlbumInfo.PileH + 44); } }
            (shelf.X, shelf.Y) = Beside(group, shelf, x, y); bool first = !group.IsProject;
            Into(group, shelf); group.Frame(); shelf.Appear = 0.6;
            if (first) { group.VK = group.K; group.VIX = group.IX; group.VIY = group.IY; }
            Activity.Add("created", shelf);
        }
        else if (shelf.Album != null) shelf.Children.InsertRange(0, cards);
        else
        {
            if (!shelf.IsProject) { var first = cards[0]; cards.RemoveAt(0); AddTo(shelf, first); }
            shelf.Children.AddRange(cards); shelf.Refit();
        }
        Changed(shelf);
        return fresh.Count;
    }
    public void BeforeFill() => Push(Snapshot());

    /// New cards take the free places at the end of the rows, then new rows.
    static void PlaceInRows(Note shelf, List<Note> cards)
    {
        double x0 = 0, y0 = 0, from = 0; int across = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(cards.Count * 1.58 * ShelfDown / ShelfAcross)));
        if (shelf.ContentBounds() is { } b)
        {
            (x0, y0) = (b.x0, b.y0); across = Math.Max(1, (int)Math.Round((b.x1 - b.x0 + 32) / ShelfAcross));
            from = Math.Max(0, Math.Floor((b.y1 - y0) / ShelfDown) - 1);
        }
        var taken = shelf.Children.Where(c => c.Y + c.H > y0 + from * ShelfDown - 20).Select(c => c.Box).ToList(); int i = 0;
        foreach (var c in cards)
            for (; ; i++)
            {
                var at = new Rect(x0 + i % across * ShelfAcross, y0 + (from + i / across) * ShelfDown, c.W, c.H);
                if (taken.Any(t => t.Intersects(at))) continue;
                c.X = at.X; c.Y = at.Y; i++; break;
            }
    }

    public static readonly string[] Orders = ["Title", "Year", "TMDB score", "Your rating", "Last watched"];
    /// Lays the film cards of a project out in rows again. Anything else in there moves to their right.
    public void Sort(Note project, int by)
    {
        if (Busy || project.Album != null) return;
        var films = project.Children.Where(c => c.Film != null).ToList(); if (films.Count == 0) return;
        Push(Snapshot());
        var rest = project.Children.Where(c => c.Film == null).ToList();
        string Name(Note n) => Search.Fold(n.Title);
        var inOrder = (by switch
        {
            1 => films.OrderByDescending(n => n.Film!.Year ?? 0).ThenBy(Name, StringComparer.Ordinal),
            2 => films.OrderByDescending(n => n.Film!.Rating ?? -1).ThenBy(Name, StringComparer.Ordinal),
            3 => films.OrderByDescending(n => n.Film!.MyRating ?? -1).ThenBy(Name, StringComparer.Ordinal),
            4 => films.OrderByDescending(n => n.Film!.WatchedOn ?? DateOnly.MinValue).ThenBy(Name, StringComparer.Ordinal),
            _ => films.OrderBy(Name, StringComparer.Ordinal),
        }).ToList();
        project.Children.Clear(); PlaceInRows(project, inOrder);
        if (rest.Count > 0)
        {
            double dx = inOrder.Max(c => c.X + c.W) + 60 - rest.Min(c => c.X), dy = inOrder.Min(c => c.Y) - rest.Min(c => c.Y);
            foreach (var r in rest) { r.X += dx; r.Y += dy; }
        }
        project.Children.AddRange(inOrder); project.Children.AddRange(rest);
        // The space is fitted again around the new arrangement.
        var b = project.ContentBounds()!.Value; if (project.Parent != null) { project.K = project.Area.Width / (b.x1 - b.x0 + 80); project.IX = b.x0 - 40; project.IY = b.y0 - 40; project.Refit(); }
        Activity.Add("edited", project); Changed(project);
        if (Current == project) FlyTo(project);
    }

    /// Brings every card of a film up to date. Not a step to undo.
    public void RefreshFilms()
    {
        bool any = false;
        foreach (var n in Everything()) if (n.Film != null && Films.Of(n) is { } f) any |= Renew(n, FilmInfo.From(f), f.LetterboxdUrl);
        if (any) { Note.CountVersion++; LayOpen(); ContentChanged?.Invoke(); Wake(); }
    }

    static bool Renew(Note n, FilmInfo i, string? url)
    {
        var o = n.Film!; i.TmdbId ??= o.TmdbId; i.TmdbSeriesId ??= o.TmdbSeriesId; i.Rating ??= o.Rating; if (i.RatingCount == 0) i.RatingCount = o.RatingCount;
        bool moved = url != null && url != n.Url; if (moved) n.Url = url;
        if ((o.Year, o.TmdbId, o.TmdbSeriesId, o.Rating, o.MyRating, o.Watched, o.WatchedOn, o.OnWatchlist) == (i.Year, i.TmdbId, i.TmdbSeriesId, i.Rating, i.MyRating, i.Watched, i.WatchedOn, i.OnWatchlist)) return moved;
        n.Film = i; Forget(n); Measure(n); Note.CountVersion++; return true;
    }

    public void SetPoster(string id, FilmInfo info, (string File, double W, double H)? poster)
    {
        if (Root.Find(id) is not { Film: not null } n) return;
        Renew(n, info, null);
        if (poster is { } p) { n.Media = p.File; n.MediaW = p.W; n.MediaH = p.H; }
        Wake();
    }

    // ---------- the card ----------

    static string Shortly(DateOnly d) => d.Day + " " + "JanFebMarAprMayJunJulAugSepOctNovDec".Substring(d.Month * 3 - 3, 3) + (d.Year == DateTime.Today.Year ? "" : " " + d.Year);

    /// The words under a film's title: year and TMDB score, then your own rating and whether you have seen it.
    static double MeasureFilm(FilmInfo f, TextCache t, double wide, double y, IBrush soft)
    {
        var facts = new List<string>(); if (f.Year != null) facts.Add(f.Year.ToString()!); if (f.Rating is { } r) facts.Add("TMDB " + FormattableString.Invariant($"{r:0.0}"));
        t.Body = new TextLayout(facts.Count == 0 ? "Film" : string.Join(" · ", facts), ButtonFace, 12, soft, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, wide - 18), maxLines: 1, lineHeight: 17);
        t.BodyY = y + 2; y += t.Body.Height + 2;
        string state = f.Watched ? f.WatchedOn is { } d ? (f.MyRating == null ? "Watched " : "") + Shortly(d) : "Watched" : f.OnWatchlist ? "To watch" : "";
        if (state == "" && f.MyRating == null) return y;
        double left = f.MyRating == null ? 0 : 5 * 11 + 6;
        t.Extra = new TextLayout(state, ButtonFace, 12, soft, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, wide - left), maxLines: 1, lineHeight: 17);
        t.ExtraY = y + 1; t.ExtraX = left;
        return y + 18;
    }

    /// Your rating as five dots, each worth a star.
    static void DrawRating(DrawingContext g, double rating, double x, double y)
    {
        IBrush on = B(Palette.Accent), off = B(Palette.Mix(Palette.Edge, Palette.SoftInk, 0.25));
        for (int i = 0; i < 5; i++)
        {
            var at = new Point(x + Star + i * 11, y);
            g.DrawEllipse(rating >= i + 1 ? on : off, null, at, Star, Star);
            if (rating >= i + 0.5 && rating < i + 1) using (g.PushClip(new Rect(at.X - Star, at.Y - Star, Star, Star * 2))) g.DrawEllipse(on, null, at, Star, Star);
        }
    }

    /// A film without a poster has its name on the cover, so that a shelf shows no gaps.
    static void FilmCover(DrawingContext g, Note n, Rect box, double corner, double ts)
    {
        bool plain = n.Color == 0 && n.CustomHue == null;
        g.DrawRectangle(B(Palette.Mix(Palette.Root, plain ? Palette.Ink : Palette.Led(n), plain ? 0.07 : 0.2)), null, new RoundedRect(box, corner));
        if (box.Width < 26) return;
        double w = box.Width / ts, size = Look.ProjectSize(19);
        using (var longest = new TextLayout(n.Title.Split(' ').MaxBy(x => x.Length)!, ProjectFace, size, null)) size *= Math.Clamp((w - 24) / Math.Max(1, longest.WidthIncludingTrailingWhitespace), 0.5, 1);
        using var t = new TextLayout(n.Title, ProjectFace, size, B(Palette.Mix(Palette.SoftInk, Palette.Ink, 0.4)), TextAlignment.Left, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: w - 22, maxLines: 6, lineHeight: 23);
        using (g.PushTransform(Matrix.CreateScale(ts, ts) * Matrix.CreateTranslation(box.X, box.Y)))
        {
            t.Draw(g, new Point(12, 12));
            for (int i = 0; i < 5; i++) g.DrawEllipse(B(i == 0 ? Palette.Accent : Palette.Fade(Palette.SoftInk, 0.6)), null, new Point(15 + i * 9, box.Height / ts - 15), 2, 2);
        }
    }
}
