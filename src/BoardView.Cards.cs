using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

/// Books, GitHub projects and the card with what is next in the calendar.
public sealed partial class BoardView
{
    // ---------- books ----------

    /// Everything about books in one project on the main board.
    Note BooksProject()
    {
        if (ShelfOf(Books.Group) is { } there) return there;
        var box = new Note { Title = "Books", Color = 3, Shelf = new ShelfInfo { Of = Books.Group }, W = 460, H = 460, Appear = 0.6, Parent = Root };
        Measure(box); var at = RoomFor(460, 460); (box.X, box.Y) = Beside(Root, box, at.X, at.Y); box.W = box.H = 460;
        Root.Children.Add(box); Activity.Add("created", box); return box;
    }

    /// Puts books on their shelves, and takes them off when Goodreads has them elsewhere now. Returns how many cards are new.
    public int FillBooks()
    {
        var all = Books.Library.Books; int added = 0; if (all.Count == 0) return 0; bool first = ShelfOf(Books.Group) == null;
        foreach (var s in Books.Shelves)
        {
            if (ShelfOf(s.Of) is not { } shelf) continue;
            var keys = all.Where(b => b.Shelf == s.Shelf).Select(Books.KeyOf).ToHashSet();
            foreach (var c in shelf.Children.Where(c => c.Book != null && Books.Of(c) is { } b && b.Shelf != s.Shelf).ToList()) { if (_selected == c) Selected = null; Leave(shelf, c); }
            shelf.Shelf!.Had.RemoveAll(k => !keys.Contains(k));
        }
        foreach (var s in Books.Shelves)
            added += Fill(s.Of, s.Title, s.Color, s.By, all.Where(b => b.Shelf == s.Shelf).OrderByDescending(b => b.Finished ?? b.Added).DistinctBy(Books.KeyOf).Select(b => (Books.KeyOf(b), (Func<Note>)(() => Books.Card(b)))), true, BooksProject);
        if (first && ShelfOf(Books.Group) is { } group)
        {   // Two by two, so that the piles are as large as they can be.
            int k = 0; foreach (var a in group.Children) { a.X = k % 2 * (AlbumInfo.PileW + 50); a.Y = k / 2 * (AlbumInfo.PileH + 44); k++; }
            group.Frame(); group.VK = group.K; group.VIX = group.IX; group.VIY = group.IY;
        }
        bool any = false; foreach (var n in Everything()) if (n.Book != null && Books.Of(n) is { } b) any |= Renew(n, BookInfo.From(b));
        _hover = null; if (any) LayOpen(); ContentChanged?.Invoke(); Wake(); return added;
    }
    static bool Renew(Note n, BookInfo i) { if (n.Book!.Same(i)) return false; n.Book = i; Forget(n); Measure(n); Note.CountVersion++; return true; }

    public void SetCover(string id, (string File, double W, double H) p)
    {
        if (Root.Find(id) is not { } n || n.Book == null && n.Thing == null) return; Pictures.Again(p.File); n.Media = p.File; n.MediaW = p.W; n.MediaH = p.H; Wake();
    }

    static string StateOf(BookInfo b) => b.Shelf switch { BookShelf.Read => b.Finished is { } d ? (b.MyRating == null ? "Read " : "") + Shortly(d) : "Read", BookShelf.Reading => "Reading", BookShelf.ToRead => "To read", _ => "" };
    static double MeasureBook(BookInfo b, TextCache t, double wide, double y, IBrush soft)
    {
        var facts = new List<string>(); if (b.Author != null) facts.Add(b.Author); if (b.Year != null) facts.Add(b.Year.ToString()!);
        t.Body = new TextLayout(facts.Count == 0 ? "Book" : string.Join(" · ", facts), ButtonFace, 12, soft, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, wide - 18), maxLines: 1, lineHeight: 17);
        t.BodyY = y + 2; y += t.Body.Height + 2;
        string state = StateOf(b); if (state == "" && b.MyRating == null) return y;
        double left = b.MyRating == null ? 0 : 5 * 11 + 6;
        t.Extra = new TextLayout(state, ButtonFace, 12, soft, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, wide - left), maxLines: 1, lineHeight: 17);
        t.ExtraY = y + 1; t.ExtraX = left; return y + 18;
    }

    // ---------- GitHub ----------

    public IEnumerable<Note> RepoCards() => Everything().Where(n => n.Kind == ElementKind.Link && n.Url != null && GitHub.NameFrom(n.Url) != null);
    public void SetRepo(string id, string url, RepoInfo info)
    {
        if (Root.Find(id) is not { } n || n.Url != url) return;
        if (n.Title == "" || n.Title.StartsWith("GitHub - ", StringComparison.Ordinal)) n.Title = info.Name;
        double was = n.H; n.Repo = info; Forget(n); Note.CountVersion++; Measure(n); if (Math.Abs(n.H - was) > 1) n.MakeRoom(); LayOpen(); ContentChanged?.Invoke(); Wake(); ViewChanged?.Invoke();
    }

    /// The description, the numbers, and a dotted bar for every milestone.
    static double MeasureRepo(Note n, RepoInfo r, TextCache t, double wide, double y, IBrush soft, IBrush text)
    {
        var facts = new List<string>(); if (r.Language != null) facts.Add(r.Language); if (r.Stars > 0) facts.Add(r.Stars + (r.Stars == 1 ? " star" : " stars")); if (r.Goals.Count == 0) facts.Add(r.Open + " open"); if (r.Changed is { } c) facts.Add(Shortly(DateOnly.FromDateTime(c.LocalDateTime)));
        t.Body = new TextLayout(string.Join(" · ", facts), ButtonFace, 12, soft, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, wide - 18), maxLines: 1, lineHeight: 17);
        t.BodyY = y + 2; y += t.Body.Height + 2;
        if (r.About != null) { t.Extra = new TextLayout(r.About, TextFace, 14, text, TextAlignment.Left, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: wide, maxLines: 3, lineHeight: 19); t.ExtraX = 0; t.ExtraY = y + 5; y += t.Extra.Height + 5; }
        foreach (var g in r.Goals.Take(4))
        {
            string words = g.Title + (g.Due is { } d ? "  " + Dues.Short(d) : ""); int all = g.Open + g.Closed; y += 9;
            var name = new TextLayout(words, ButtonFace, 12, text, TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, wide - 56), maxLines: 1, lineHeight: 17); var count = new TextLayout($"{g.Closed}/{all}", ButtonFace, 12, soft, lineHeight: 17);
            t.Bars.Add((name, count, y, all == 0 ? 0 : (double)g.Closed / all)); y += 17 + 10;
        }
        return y;
    }
    static void DrawBars(DrawingContext g, Note n, TextCache t)
    {
        double wide = t.Width - 2 * Pad;
        foreach (var (name, count, y, part) in t.Bars)
        {
            name.Draw(g, new Point(Pad, y)); count.Draw(g, new Point(Pad + wide - count.WidthIncludingTrailingWhitespace, y)); int many = Math.Max(4, (int)(wide / 8)), on = part >= 1 ? many : Math.Clamp((int)Math.Round(part * many), part > 0 ? 1 : 0, many - 1);
            if (Look.Glass) { g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.12)), null, new RoundedRect(new Rect(Pad, y + 21, wide, 4), 2)); if (part > 0) g.DrawRectangle(B(Palette.Accent), null, new RoundedRect(new Rect(Pad, y + 21, Math.Max(4, wide * part), 4), 2)); continue; }
            for (int i = 0; i < many; i++) { var at = new Point(Pad + 2.5 + i * (wide - 5) / (many - 1), y + 23); g.DrawEllipse(B(i < on ? Palette.Accent : Palette.Fade(Palette.SoftInk, 0.4)), null, at, i < on ? 2.4 : 1.6, i < on ? 2.4 : 1.6); }
        }
    }

    // ---------- the calendar ----------

    public void AddUpcoming(Point? at)
    {
        if (ShelfOf(Calendars.Card) is { } there) { Reveal(there); return; }
        AddElements([new Note { Title = "Coming up", Color = 5, W = 300, Body = Calendars.Next(), Shelf = new ShelfInfo { Of = Calendars.Card } }], at ?? FreeSpot(), inside: at != null, middle: true);
    }
    public void RefreshUpcoming()
    {
        if (!AddIns.On(AddIns.Calendar) || ShelfOf(Calendars.Card) is not { } n || Calendars.Count == 0 || Calendars.ReadAt == null) return; var now = Calendars.Next(); if (n.Body == now) return;
        double was = n.H; n.Body = now; Forget(n); Measure(n); if (!n.IsProject && n.H > was + 1) n.MakeRoom(); LayOpen(); ContentChanged?.Invoke(); Wake();
    }
}
