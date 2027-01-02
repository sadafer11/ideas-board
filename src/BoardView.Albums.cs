using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

/// What makes a project an album. Only the order of its rows is saved; which one is open is not.
public sealed class AlbumInfo
{
    public const double PileW = 230, PileH = 282, Scale = 0.89;
    /// year, rating, decade or kind; empty for one grid without rows.
    public string By { get; set; } = "";
    /// An album of songs shows them as cards, like other albums, and not as a list.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Cards { get; set; }
    /// Its page is a list of songs, which the window lays over it. The page itself opens, moves and closes like any other.
    [JsonIgnore] public bool Listed;
    [JsonIgnore] public bool Open, Read;          // Read: what is in its folder is known
    [JsonIgnore] public Rect Panel;               // where it lies while open, in the units of the board around it
    /// Tall: how high everything in it is. Roll: how far its rows are moved up under its head, and RollWant where they are going. Whole: shown at full height, for paper. Hidden: files of its folder that were put out of sight here.
    [JsonIgnore] public double Tall, Roll, RollWant; [JsonIgnore] public bool Whole; [JsonIgnore] public int Hidden;
    [JsonIgnore] public double Shown, Fan;        // 0 is a pile, 1 is open; and how far the pile spreads under the mouse
    [JsonIgnore] public List<AlbumRow> Rows = new();
    [JsonIgnore] public HashSet<string> Wide = new();
    [JsonIgnore] public Dictionary<string, double> Slides = new();
    [JsonIgnore] public (int Version, int Count, string By, List<Note> List)? Sorted;
}

public sealed class AlbumRow
{
    public string Key = "", Name = "";
    public List<Note> Items = new(); public List<double> At = new();
    public bool Wide; public double Label, Top, High, Long, Slide, Want;
    public double Most => Wide ? 0 : Math.Max(0, Long - BoardView.AlbumRoom);
}

public sealed partial class BoardView
{
    // An open album is a page like that of a playlist: as wide, with a large head in its own color, and six cards beside each other. Its inside is drawn about as large as it is on screen.
    const double AlbumWide = 1040, AlbumSide = 28, AlbumGap = 20, CardGap = 2, AlbumHead = 274, AlbumTall = 230, PaperHead = 200;
    /// How wide a cover is in an album, and how far the head stays when the rows are moved up.
    public const double CardWide = 165, SmallHead = 56;
    static double HeadOf(Note a) => a.Album!.Whole ? PaperHead : AlbumHead;
    /// Things that are known by a picture stand there without a frame, all as wide as each other.
    internal static bool IsCover(Note n) => n.IsCard || IsTile(n) || n.Thing != null && n.Kind == ElementKind.Link;
    static double GapAfter(Note n) => IsCover(n) || n.Album != null ? CardGap : AlbumGap;
    /// Out of an album, things are as large again as they are on a board.
    static void OutOf(Note n) { if (n.Album != null) (n.W, n.H) = (AlbumInfo.PileW, AlbumInfo.PileH); else if (IsCover(n) && Math.Abs(n.W - CardWide) < 0.5) { n.W = 180; Measure(n); } }
    internal const double AlbumRoom = AlbumWide - 2 * AlbumSide;
    /// Open albums, each one inside the one before. The rest of the time there is at most one.
    readonly List<Note> _opens = new(); readonly List<Note> _shown = new(); double _openedAt = -9;
    readonly List<(Rect R, Action Act)> _hits = new(); readonly List<(Rect R, Note Album, AlbumRow Row)> _ledges = new();
    (Note Album, AlbumRow Row)? _sliding;

    // ---------- order ----------

    public static List<(string Key, string Name)> AlbumOrders(Note a) => a.Rule != null ? [("kind", "Kind"), ("tag", "Tag"), ("place", "Where it is"), ("", "All together")] : HasThings(a) ? ThingOrders(a) : a.Shelf?.Of == Films.Watchlist ? [("decade", "Decade"), ("", "All together")] : a.Shelf?.Of is Books.Now or Books.Want or Books.Own ? [("", "All together")] : a.Children.Count > 0 && a.Children.All(c => c.Book != null) ? [("year", "Year read"), ("rating", "Your rating"), ("decade", "Decade"), ("", "All together")] : a.Children.Count > 0 && a.Children.All(c => c.IsCard) || a.IsAuto
        ? [("year", "Year watched"), ("rating", "Your rating"), ("decade", "Decade"), ("", "All together")] : [("kind", "Kind"), ("", "All together")];
    static bool HasThings(Note a) => a.Rule == null && (a.Shelf?.Of.StartsWith(Sets.Mark, StringComparison.Ordinal) == true || a.Children.Count > 0 && a.Children.All(c => c.Thing != null));
    static string ByOf(Note a) { var all = AlbumOrders(a); return all.Any(o => o.Key == a.Album!.By) ? a.Album!.By : ""; }

    /// Newest first for films you have watched; otherwise the order the person gave them.
    public static List<Note> InAlbum(Note a)
    {
        var i = a.Album!; string by = ByOf(a);
        if (i.Sorted is { } was && was.Version == Note.CountVersion && was.Count == a.Children.Count && was.By == by) return was.List;
        var list = a.Rule != null ? a.Children.ToList() : HasThings(a) ? InSet(a) : by == "" && !a.IsAuto || a.Shelf?.Of == Films.Watchlist ? a.Children.ToList() : a.Children.OrderByDescending(c => c.Film?.WatchedOn ?? c.Book?.Finished ?? DateOnly.MinValue).ToList();
        i.Sorted = (Note.CountVersion, a.Children.Count, by, list); return list;
    }

    public static List<(string Key, string Name, List<Note> Items)> AlbumGroups(Note a)
    {
        var list = InAlbum(a); string by = ByOf(a); if (by == "") return [("", "", list)];
        static (int Order, string Name) Of(string by, Note n)
        {
            var f = n.Film; var k = n.Book; if (by is "hours" or "last" or "by" or "out" or "part" or "type") return ThingRow(by, n);
            switch (by)
            {
                case "tag": return n.Tags is { Count: > 0 } ts ? (1, "#" + ts[0]) : (0, "No tag");
                case "place": return (0, n.LiesIn ?? "");
                case "year": return (f?.WatchedOn ?? k?.Finished) is { } d ? (d.Year, d.Year.ToString()) : f?.Watched == true || k?.Shelf == BookShelf.Read ? (0, "No date") : (-1, k != null ? "Not read yet" : "Not watched yet");
                case "decade": return (f?.Year ?? k?.Year) is { } y ? (y / 10 * 10, y / 10 * 10 + "s") : (0, "Year unknown");
                case "rating": return (f?.MyRating ?? k?.MyRating) is not { } r ? (0, "Not rated") : r >= 4.5 ? (4, "Loved it") : r >= 3.5 ? (3, "Liked it") : r >= 2.5 ? (2, "It was fine") : (1, "Not for me");
                default: return n.IsProject ? (9, "Projects") : f != null ? (8, "Films") : k != null ? (8, "Books") : n.Kind switch { ElementKind.Image => (7, "Pictures"), ElementKind.Link => (6, "Links"), ElementKind.Checklist or ElementKind.Roadmap => (4, "Lists"), ElementKind.File => (3, "Files"), ElementKind.Table => (2, "Tables"), _ => (5, "Notes") };
            }
        }
        return list.GroupBy(n => Of(by, n)).OrderByDescending(g => g.Key.Order).Select(g => (g.Key.Name, g.Key.Name, g.ToList())).ToList();
    }

    // ---------- laying out ----------

    /// Gives everything in an open album its place, and the panel its size.
    public static void Lay(Note a)
    {
        var i = a.Album!; i.Listed = a.Guest || !i.Cards && AddIns.On(AddIns.Spotify) && IsSongs(a); bool within = a.Parent!.Album != null; a.K = a.VK = within ? 1 : AlbumInfo.Scale; a.IX = a.IY = a.VIX = a.VIY = 0; i.Rows.Clear(); double y = HeadOf(a);
        foreach (var c in a.Children)
        {
            // Nothing is higher than a film card, so that the rows stay rows.
            if (IsCover(c)) c.W = CardWide; Measure(c); double f = Math.Min(1, Math.Min(AlbumTall / c.H, 351 / c.W));
            if (f < 0.999 && c.Kind == ElementKind.Image) { c.W *= f; c.H *= f; } else if (f < 0.999 && c.IsProject && c.Album == null) c.SetBox(new Rect(0, 0, c.W * f, c.H * f));
            else if (c.W > 351) { c.W = 351; Measure(c); }
        }
        // A folder in a folder is as large as the files beside it.
        if (a.Children.Any(c => c.Album != null)) { double high = a.Children.Where(IsTile).Select(c => c.H).DefaultIfEmpty(CardWide * TileShape + 50).Min(); foreach (var c in a.Children) if (c.Album != null) (c.W, c.H) = (CardWide, high); }
        foreach (var (key, name, items) in AlbumGroups(a))
        {
            var row = new AlbumRow { Key = key, Name = name, Items = items, Wide = key == "" || i.Wide.Contains(key), Label = y };
            if (items.Count == 0) { y += 180; continue; }
            if (key != "") y += 40;
            row.Top = y; double x = 0;
            if (row.Wide)
            {
                for (int k = 0; k < items.Count;)
                {
                    int from = k; x = 0; while (k < items.Count && (k == from || x + items[k].W <= AlbumRoom + 2 * Pad + 1)) { row.At.Add(x); x += items[k].W + GapAfter(items[k]); k++; }
                    double high = items.Skip(from).Take(k - from).Max(n => n.H); for (int j = from; j < k; j++) { items[j].X = AlbumSide - Pad + row.At[j]; items[j].Y = y; }
                    row.Long = Math.Max(row.Long, x - GapAfter(items[k - 1])); y += high + 8;
                }
                row.High = y - 8 - row.Top;
            }
            else
            {
                row.High = items.Max(n => n.H); foreach (var n in items) { row.At.Add(x); x += n.W + GapAfter(n); n.Y = y; }
                row.Long = x - GapAfter(items[^1]); y += row.High + 18; row.Slide = row.Want = Math.Clamp(i.Slides.GetValueOrDefault(key), 0, row.Most); PutRow(row);
            }
            i.Rows.Add(row); y += 14;
        }
        // The page is as high as the window has room for, however little is in it.
        i.Tall = i.Listed && !i.Whole ? 0 : y + 14; double tall = i.Whole ? i.Tall : Tallest; if (IsFolder(a)) { var here = a.Children.Where(c => c.Thing != null).Select(c => c.Thing!.Id).ToHashSet(); i.Hidden = a.Shelf!.Had.Count(k => !here.Contains(k)); }
        // An album inside an open one takes its place.
        if (within) i.Panel = new Rect(0, 0, AlbumWide, Math.Max(tall, a.Parent.Album!.Panel.Height / (a.Parent.Parent?.Album != null ? 1 : a.Parent.K)));
        else Under_();
        double roll = Math.Min(i.Roll, MostRoll(a)); i.RollWant = Math.Clamp(i.RollWant, 0, MostRoll(a)); i.Roll = 0; PutRoll(a, roll);
        void Under_() {
        // Under the piles it lies next to, or under its own.
        var piles = a.Guest ? [] : a.Parent!.Children.Where(c => c.Album != null).ToList(); if (piles.Count == 0) piles.Add(a);
        var near = piles.Where(c => Math.Abs(c.Y - a.Y) < AlbumInfo.PileH).ToList();
        i.Panel = new Rect(near.Min(c => c.X), near.Max(c => c.Y + c.H) + 34, AlbumWide * a.K, tall * a.K);
        }
    }
    static void PutRow(AlbumRow r) { if (!r.Wide) for (int k = 0; k < r.Items.Count; k++) r.Items[k].X = AlbumSide - Pad + r.At[k] - r.Slide; }
    void LayOpen() { FillSmart(); foreach (var o in _opens) Lay(o); }

    static Camera PanelCam(Note a, in Camera parent) { var p = a.Album!.Panel; return new(a, parent.S * a.VK, parent.TX + parent.S * p.X, parent.TY + parent.S * p.Y); }
    static Rect AreaRect2(Note a, in Camera c) { var p = a.Album!.Panel; return new(c.TX + c.S * p.X, c.TY + c.S * p.Y, p.Width * c.S, p.Height * c.S); }
    /// Where the open album is on screen.
    Rect PanelRect(Note a) => AreaRect(a, _cam.RelativeTo(a.Parent!));
    Note? PanelAt(Point p) => _opens.Count > 0 && _opens[^1] is var o && (Current == o || Current == o.Parent) && PanelRect(o).Contains(p) ? o : null;

    /// The room a board takes, together with an open album that reaches beyond it.
    Rect Room(Note n, in Camera parent)
    {
        var r = AreaRect(n, parent);
        foreach (var o in _opens) if (Within(o.Parent!, n)) { var p = AreaRect(o, parent.RelativeTo(o.Parent!)); r = r.Union(p.Inflate(new Thickness(p.Width * 0.35, p.Height * 0.35))); }
        return r;
    }

    // ---------- opening and closing ----------

    public void ToggleAlbum(Note a) { if (a.Album!.Open) CloseAlbum(a, true); else if (!Blocks(a)) FlyTo(a); }
    /// An album with nothing but songs from Spotify is a list of them.
    public static bool IsSongs(Note a) => a.Album != null && a.Rule == null && a.Children.Count > 0 && a.Children.All(IsSong);
    static bool IsSong(Note n) => n.Kind == ElementKind.Link && SpotifyPlayer.Uri_(n.Url) is { } u && (u.StartsWith("spotify:track:", StringComparison.Ordinal) || u.StartsWith("spotify:episode:", StringComparison.Ordinal));

    readonly List<Note> _guests = new();
    /// A note that is there, or a page that is no longer on a board but that one can still go back to.
    Note? Known(string id) => Root.Find(id) ?? _guests.Find(g => g.Id == id && g.Parent is { } p && Root.Find(p.Id) == p);
    /// A page of songs for something that is no album on a board. It grows out of the card it belongs to, or out of the middle of the window.
    public Note Visit(string title, Note? card)
    {
        var home = card?.Parent; if (home == null || Root.Find(home.Id) != home) { home = Current; while (home.Parent != null && (home.Guest || home.Album is { Listed: true })) home = home.Parent; card = null; }
        var a = new Note { Title = title, Guest = true, Parent = home, Album = new AlbumInfo { Listed = true } };
        if (card != null) (a.X, a.Y, a.W, a.H) = (card.X, card.Y, card.W, card.H);
        else { var c = _cam.RelativeTo(home); double w = 200 / c.S, h = 130 / c.S; (a.X, a.Y, a.W, a.H) = ((CX - c.TX) / c.S - w / 2, (VH / 2 - c.TY) / c.S - h / 2, w, h); }
        _guests.Add(a); if (_guests.Count > 20) _guests.RemoveAt(0); FlyTo(a); return a;
    }
    /// The list of songs that is open, or on its way in or out: where its page is, what can be seen of it, and how much it is there.
    public (Note Of, Rect Page, Rect Seen, double Shown)? SongPage
    {
        get
        {
            if ((_shown.FindLast(o => o.Album is { Listed: true, Open: true }) ?? _shown.FindLast(o => o.Album is { Listed: true })) is not { Parent: { } up } a) return null;
            var c = _cam.RelativeTo(up); var full = AreaRect2(a, c); var pile = CardRect(a, c); double e = a.Album!.Shown; double Between(double x, double y) => x + (y - x) * e;
            return (a, full, new Rect(Between(pile.X, full.X), Between(pile.Y, full.Y), Between(pile.Width, full.Width), Between(pile.Height, full.Height)), e);
        }
    }
    /// How wide that page is when it is not zoomed, and how round.
    public double PageWidth => PageWide; public static double PageRound(double zoom) => Math.Min(Rounds.Value(Rounds.Big) * zoom, Rounds.Value(Rounds.Big));
    /// Shows the songs of an open album as a list, or as cards like those of other albums.
    public void SetCards(Note a, bool cards) { if (a.Album is not { } i || a.Guest || i.Cards == cards) return; i.Cards = cards; Selected = null; if (i.Open) Lay(a); Changed(a); }
    /// What the page of songs leaves to the board: presses beside its songs and buttons, and zooming.
    public void Take(PointerPressedEventArgs e) => OnPointerPressed(e); public void Take(PointerWheelEventArgs e) => OnPointerWheelChanged(e);

    /// Opens an album, and any it lies in. The view does not move yet.
    void OpenPath(Note n)
    {
        var path = new List<Note>(); for (var p = n; p != null; p = p.Parent) if (p.Album != null) path.Insert(0, p);
        while (_opens.Count > 0 && !path.Contains(_opens[^1])) CloseAlbum(_opens[^1], false);
        foreach (var a in path) if (!_opens.Contains(a)) { SizeAlbums(); a.Album!.Roll = a.Album.RollWant = 0; Lay(a); a.Album.Open = true; _opens.Add(a); if (!_shown.Contains(a)) _shown.Add(a); if (IsFolder(a)) FolderOpened?.Invoke(a); }
    }

    void CloseAlbum(Note a, bool look)
    {
        int at = _opens.IndexOf(a); if (at < 0) return;
        _fly = null; if (Within(_cam.Board, a)) { while (_cam.Board != a) _cam = _cam.ToParent(); _cam = _cam.ToParent(); Selected = null; }
        for (int i = _opens.Count - 1; i >= at; i--) { _opens[i].Album!.Open = false; _opens.RemoveAt(i); }
        _hover = null; if (look && a.Parent!.Album != null) Fly(ViewOf(a), null); else if (look) FlyTo(a.Parent!); else { ViewChanged?.Invoke(); Wake(); }
    }

    /// Going out of the board an album lies on folds it back.
    void CloseLeft()
    {
        if (_fly != null || _lift != null) return;
        while (_opens.Count > 0 && _opens[^1] is var o && !Within(Current, o) && Current != o.Parent) { o.Album!.Open = false; _opens.RemoveAt(_opens.Count - 1); Wake(); }
    }

    /// Things cannot be written or dropped among films that sort themselves; then the board around them is meant.
    void OutOfAuto() { if (Current.IsAuto && Current.Album != null) { var a = _opens.Count > 0 ? _opens[0] : Current; CloseAlbum(a, false); _cam = FitCamera(a.Parent!).RelativeTo(a.Parent!); } }

    bool EaseAlbums(double ease)
    {
        bool more = false;
        for (int i = _shown.Count - 1; i >= 0; i--)
        {
            var a = _shown[i].Album; if (a == null) { _shown.RemoveAt(i); continue; }
            if (a.Roll != a.RollWant && _shown[i] is var rolled) { double to = a.Roll + (a.RollWant - a.Roll) * Math.Min(1, ease * 1.25); if (Math.Abs(to - a.RollWant) < 0.5) to = a.RollWant; else more = true; PutRoll(rolled, to); ViewChanged?.Invoke(); }
            double want = a.Open ? 1 : 0; a.Shown += (want - a.Shown) * ease * (a.Open ? 0.55 : 0.8);
            if (Math.Abs(a.Shown - want) < 0.004) { a.Shown = want; if (want == 0) { _shown.RemoveAt(i); continue; } } else more = true;
            foreach (var r in a.Rows) if (r.Slide != r.Want)
                { r.Slide += (r.Want - r.Slide) * ease * 0.8; if (Math.Abs(r.Slide - r.Want) < 0.5) r.Slide = r.Want; else more = true; PutRow(r); }
        }
        return more;
    }

    void SlideRow(Note a, AlbumRow r, double to, bool now = false)
    {
        r.Want = Math.Clamp(to, 0, r.Most); if (now) { r.Slide = r.Want; PutRow(r); } a.Album!.Slides[r.Key] = r.Want; if (Selected != null) Selected = null; ViewChanged?.Invoke(); Wake();
    }

    /// Shows a card of an open album: slides its row, and gives the view in which it can be seen.
    Camera ViewOf(Note n)
    {
        var a = n.Parent!; if (a.Album!.Rows.Find(r => r.Items.Contains(n)) is { } row) { double at = row.At[row.Items.IndexOf(n)]; if (at < row.Slide || at + n.W > row.Slide + AlbumRoom) { row.Want = Math.Clamp(at - AlbumRoom / 2 + n.W / 2, 0, row.Most); a.Album.Slides[row.Key] = row.Want; row.Slide = row.Want; PutRow(row); } }
        RollInto(n.Y, n.H, a); return FitCamera(a);
    }
    void RollInto(double y, double high, Note a)
    {
        double room = PanelHigh(a), to = a.Album!.Roll; if (y < RowsFrom(a) + 8 || y + high > room - 8) to = Math.Clamp(a.Album.Roll + y - SmallHead - Math.Max(14, (room - SmallHead - high) / 2), 0, MostRoll(a));
        a.Album.RollWant = to; PutRoll(a, to);
    }
    // ---------- up and down a tall album ----------

    // The page keeps its size. Its head goes up with the rows, until a small one takes its place.

    /// What the page of an open album is high, in the units of its inside: as much as there is between the bars of the window.
    public static double Tallest = 667; static double RowsFrom(Note a) => Math.Max(SmallHead, HeadOf(a) - 14 - a.Album!.Roll);
    /// Where pages lie: from the bar at the top to just above the one at the bottom.
    /// Where the page that is open begins, from the left.
    public double PageAt => _opens.Count > 0 ? CX - PageWide / 2 : double.MaxValue;
    const double PageTop = MainWindow.BarHeight; double PageHigh => Math.Max(200, VH - PageTop - 75); double PageWide => Math.Min(AlbumWide, FW - 28);
    void SizeAlbums()
    {
        double most = Math.Clamp(PageHigh * AlbumWide / Math.Max(200, PageWide), 380, 3000);
        if (Math.Abs(most - Tallest) < 1) return; Tallest = most; LayOpen();
    }
    static double PanelHigh(Note a) => a.Album!.Panel.Height / (a.Parent?.Album != null ? 1 : a.K);
    static double MostRoll(Note a) => a.Album!.Whole ? 0 : Math.Max(0, a.Album.Tall - PanelHigh(a));
    static void PutRoll(Note a, double to)
    {
        var i = a.Album!; double by = i.Roll - to; if (by == 0) return; i.Roll = to;
        foreach (var r in i.Rows) { r.Label += by; r.Top += by; foreach (var n in r.Items) n.Y += by; }
    }
    /// The open album you are in, or point at.
    Note? Rolls(Point? p = null) => _opens.Count == 0 ? null : _opens[^1] is var o && (Current == o || p is { } q && PanelAt(q) == o) ? o : null;
    /// by: on screen, down the list when it is positive.
    void Roll(Note a, double by) { var i = a.Album!; _zoomLeft = 0; i.RollWant = Math.Clamp(i.RollWant + by / _cam.RelativeTo(a).S, 0, MostRoll(a)); Wake(); }
    /// Something held near the upper or lower edge of a long list moves it along.
    bool RollOn(double dt)
    {
        if (_lift == null || _opens.Count == 0 || Current != _opens[^1] || Current is not { } a || MostRoll(a) == 0 || !PanelRect(a).Contains(_mouse)) return false;
        var r = RowsRect(a, _cam); double near = Math.Max(0, 50 - (_mouse.Y - r.Y)) - Math.Max(0, 50 - (r.Bottom - _mouse.Y)); if (near == 0) return false;
        Roll(a, -near * 14 * dt); return true;
    }
    /// The part of an open album on screen in which its rows move. c: its inside.
    static Rect RowsRect(Note a, in Camera c) { double high = PanelHigh(a); double from = RowsFrom(a); return new(c.TX, c.TY + c.S * from, AlbumWide * c.S, Math.Max(0, (high - from) * c.S)); }
    /// Whether this can be seen, and is not rolled out of an open album.
    public bool InSight(Rect r) => new Rect(Bounds.Size).Intersects(Current.Album is { Open: true } ? RowsRect(Current, _cam).Deflate(new Thickness(0, 6)) is { Width: > 0, Height: > 0 } room && room.Intersects(r) ? r : default : r);
    public void RollBy(double steps) { if (_opens.Count > 0 && _fly == null) Roll(_opens[^1], steps * 110); }
    /// Arrow keys.
    public bool Nudge(int way) { if (_fly != null || _lift != null || Rolls() is not { } a) return false; Roll(a, way * 110); return true; }
    /// Where the window is along a tall album, and how much of it shows, from 0 to 1. Null when all of it does.
    public (double At, double Part)? Rolled
    {
        get
        {
            if (Rolls(_pointerHere ? _mouse : null) is not { } a || a.Album!.Shown < 0.9 || _fly != null || MostRoll(a) is not (> 2 and var most)) return null;
            double room = PanelHigh(a) - SmallHead; return (Math.Clamp(a.Album.Roll / most, 0, 1), Math.Clamp(room / (room + most), 0.05, 1));
        }
    }
    /// Where its scroll bar stands: along the right edge of its rows, or of the window when that comes first.
    public Rect RollPlace
    {
        get
        {
            if (_opens.Count == 0) return default; var a = _opens[^1]; var c = _cam.RelativeTo(a); var r = new Rect(c.TX, c.TY + c.S * (SmallHead + 4), AlbumWide * c.S, (PanelHigh(a) - SmallHead - 4) * c.S); double x = Math.Min(r.Right - 27, VW - 28), y0 = Math.Max(r.Y + 2, TopRoom - 20), y1 = Math.Min(r.Bottom - 14, VH - 12);
            return new(x, y0, 26, Math.Max(40, y1 - y0));
        }
    }
    public void RollTo(double at) { if (_opens.Count == 0) return; var a = _opens[^1]; a.Album!.RollWant = Math.Clamp(at, 0, 1) * MostRoll(a); PutRoll(a, a.Album.RollWant); ViewChanged?.Invoke(); Redraw(); }
    public void Page(int way) { if (_fly == null && _lift == null && Rolls() is { } a) Roll(a, way * RowsRect(a, _cam.RelativeTo(a)).Height * 0.85); }

    public void OrderAlbum(Note a, string by)
    {
        if (a.Album!.By == by) return; Push(Snapshot()); a.Album.By = by; a.Album.Slides.Clear(); a.Album.Wide.Clear(); Selected = null; if (a.Album.Open) Lay(a);
        Changed(a);
    }

    // ---------- making ----------

    /// Turns a project into an album, around the same middle.
    public static void MakeAlbum(Note n, string by)
    {
        var c = n.Box.Center; n.Album = new AlbumInfo { By = by }; n.Tidy = false; n.W = AlbumInfo.PileW; n.H = AlbumInfo.PileH; n.X = c.X - n.W / 2; n.Y = c.Y - n.H / 2;
        n.K = n.VK = AlbumInfo.Scale; n.IX = n.IY = n.VIX = n.VIY = 0; Forget(n);
    }
    public void AsAlbum(Note n) { if (Busy || n.Children.Any(c => c.Album != null)) return; Push(Snapshot()); MakeAlbum(n, n.Children.All(c => c.IsCard) ? "" : "kind"); Activity.Add("edited", n); Changed(n); }

    /// And back again: its things lie on a board of their own.
    public void AsBoard(Note n)
    {
        if (Busy || n.Album == null || n.IsAuto) return;
        CloseAlbum(n, false); Push(Snapshot()); _shown.Remove(n); n.Album = null; var c = n.Box.Center; Forget(n);
        if (n.Children.Count == 0) { n.W = Note.DefaultW; n.H = 40; Measure(n); }
        else
        {
            foreach (var k in n.Children) OutOf(k); if (n.Children.Count > 1) foreach (var (k, p) in Arrange(n.Children, 1)) { k.X = p.X; k.Y = p.Y; }
            n.W = n.OnMain ? Note.NewCircle : 300; n.H = n.OnMain ? n.W : 190; n.Reshape(); Measure(n); n.X = c.X - n.W / 2; n.Y = c.Y - n.H / 2; n.MakeRoom();
        }
        n.VK = n.K; n.VIX = n.IX; n.VIY = n.IY; Activity.Add("edited", n); Changed(n);
    }

    /// Something can go in there: albums hold no albums, and those with films from Letterboxd fill themselves.
    public static bool CanHold(Note into, IEnumerable<Note> list) => IsFolder(into) ? list.Any() && list.All(n => FileOf(n) != null) : into.Holds && (into.Album == null || !into.IsAuto && !list.Any(HasAlbum));
    static bool HasAlbum(Note n) => n.Album != null || n.Children.Any(HasAlbum);

    /// Takes a note along. A film in a self-filling album stays there, and a second card of it goes along.
    static Note Take(Note n) { if (n.Parent is { IsAuto: true, Album: not null }) { var c = Copy(n); return c; } Leave(n.Parent!, n); return n; }

    /// A new album beside the ones that are there, or at a point of the board.
    public void NewAlbum(string? name, IReadOnlyList<Note> list, Point? at = null)
    {
        if (Busy || list.Any(HasAlbum) || Refuses(list)) return;
        Push(Snapshot()); var here = Under(Current); bool within = Current.Album != null;
        var a = Added(here, name ?? "New album", at is { } p ? new Point((p.X - _cam.TX) / _cam.S - AlbumInfo.PileW / 2, (p.Y - _cam.TY) / _cam.S - AlbumInfo.PileH / 2)
            : list.Count > 0 && !within ? new Point(list.Min(n => n.X), list.Min(n => n.Y)) : null);
        foreach (var n in list.Reverse().ToList()) { var c = Take(n); a.Add(c); Activity.Add("moved", c); }
        Selected = null; if (here == Current) Selected = a; Changed(a);
        if (here == Current) { if (at == null) BringIntoView(); if (name == null) { _fly = null; EditRequested?.Invoke(a, true); } }
    }
    Note Added(Note here, string name, Point? at)
    {
        var a = new Note { Title = name, Appear = 0.6 }; MakeAlbum(a, ""); a.Parent = here; double x = 0, y = 0;
        if (at is { } p) (x, y) = (p.X, p.Y);
        else if (here.Children.Where(c => c.Album != null).ToList() is { Count: > 0 } row) { x = row.Max(c => c.X + c.W) + 40; y = row.MaxBy(c => c.X)!.Y; if (row.Count % 4 == 0) { x = row.Min(c => c.X); y = row.Max(c => c.Y + c.H) + 40; } }
        else { x = (CX - _cam.TX) / _cam.S - a.W / 2; y = (VH / 2 - _cam.TY) / _cam.S - a.H / 2; }
        (a.X, a.Y) = Beside(here, a, x, y); AddTo(here, a); Activity.Add("created", a); LayOpen(); return a;
    }

    // ---------- the pile ----------

    void DrawPile(DrawingContext g, Note n, Rect r, double s)
    {
        // While it is open and under the bar at the top, its last line would only be in the way there.
        if (n.Parent?.Album != null) { FolderTile(g, n, r, s); return; }
        var a = n.Album!; if (a.Shown > 0.9 && r.Bottom < TopRoom) return; double fade = 1 - 0.62 * a.Shown;
        using (g.PushOpacity(fade * Smooth(0, 0.9, n.Appear)))
        {
            var mid = new Point(r.Center.X, r.Y + 100 * s); var top = InAlbum(n).Take(3).ToList();
            if (IsFolder(n)) { DrawFolder(g, n, mid, s, a.Fan); top.Clear(); }
            else if (top.Count == 0)
            {
                var e = new Rect(mid.X - 59 * s, mid.Y - 84 * s, 118 * s, 168 * s); if (e.Width > 6) { Dotted2(g, e, s); }
                if (s > 0.35) Line(g, n.Rule != null ? "Fills itself" : "Drop things here", ButtonFace, 12, Palette.SoftInk, mid.X, mid.Y - 9 * s, s, 100, true);
            }
            if (top.Count > 0 && top.All(FromSpotify)) { MusicPile(g, InAlbum(n), mid, s, a.Fan); top.Clear(); }
            for (int i = top.Count - 1; i >= 0; i--)
            {
                double turn = i == 0 ? 0 : i == 1 ? 8 + 4 * a.Fan : -8 - 4 * a.Fan, dx = i == 0 ? 0 : (i == 1 ? 1 : -1) * (46 + 12 * a.Fan) * s, dy = i == 0 ? 0 : 3 * s;
                using (g.PushTransform(Matrix.CreateRotation(turn * Math.PI / 180) * Matrix.CreateTranslation(mid.X + dx, mid.Y + dy))) DrawCover(g, top[i], s, Palette.Dark ? Palette.Mix(Palette.Panel, Palette.SoftInk, 0.3) : Palette.Mix(Palette.Panel, Palette.Edge, 0.15));
            }
            double show = Smooth(0.28, 0.42, s * Unit);
            if (show < 0.3 && r.Width > 10) { double w = Math.Min(r.Width * 0.7, n.Title.Length * 13 * s), h = Math.Max(1.4, 8 * s); g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.45 * (1 - show / 0.3))), null, new Rect(r.Center.X - w / 2, r.Y + 222 * s, w, h), h / 2, h / 2); }
            else if (show > 0)
                using (g.PushOpacity(show))
                {
                    Line(g, Search.TitleOf(n), ProjectFace, Look.ProjectSize(26), Palette.Dull ? Palette.Fade(Palette.Ink, 0.5) : Palette.Ink, r.Center.X, r.Y + 212 * s, s, AlbumInfo.PileW - 6, true);
                    Line(g, LockedBy(n) is { } off ? off + " add-in is off" : a.Open ? "Click to close" : CountOf(n), ButtonFace, 13, Palette.SoftInk, r.Center.X, r.Y + 248 * s, s, AlbumInfo.PileW, true);
                }
        }
    }
    static string CountOf(Note n)
    {
        int many = n.Children.Count; string s = many == 1 ? "" : "s"; if (n.Rule != null) return many == MostSmart ? "The first " + many : many + " thing" + s; if (IsFolder(n)) return n.Shelf!.Had.Count == 0 && !n.Album!.Read ? "Folder" : many + (many > 0 && n.Children.All(c => c.Album == null) ? " file" : " item") + s; if (many == 0) return "0 items";
        if (n.Shelf?.Of is { } of && of.StartsWith(Sets.Mark + Sets.Spotify + ":", StringComparison.Ordinal)) return many + (of.EndsWith(":" + Sets.Albums, StringComparison.Ordinal) ? " album" : of.EndsWith(":" + Sets.Lists, StringComparison.Ordinal) ? " playlist" : " song") + s;
        if (n.Children.All(c => c.Film != null)) return many + " film" + s; if (n.Children.All(c => c.Book != null)) return many + " book" + s;
        return n.Children[0].Thing is { } t && t.Of != Sets.Spotify && n.Children.All(c => c.Thing?.Of == t.Of) ? many + " " + Sets.Word(t.Of, many) : many + " item" + s;
    }

    static void Dotted2(DrawingContext g, Rect r, double s)
    {
        if (Look.Glass) { Glass.Slab(g, r, Rounds.Value(Rounds.Item) * s, Palette.Fade(Colors.White, Palette.Dark ? 0.06 : 0.4), 1, false, false, false); return; }
        var ink = B(Palette.Fade(Palette.SoftInk, 0.7)); double step = 8 * s, d = Math.Max(0.6, 1.2 * s);
        for (double x = r.X; x <= r.Right + 0.1; x += step) { g.DrawEllipse(ink, null, new Point(x, r.Y), d, d); g.DrawEllipse(ink, null, new Point(x, r.Bottom), d, d); }
        for (double y = r.Y + step; y < r.Bottom - 0.1; y += step) { g.DrawEllipse(ink, null, new Point(r.X, y), d, d); g.DrawEllipse(ink, null, new Point(r.Right, y), d, d); }
    }

    /// One line of words, from x or around it. Returns how wide it is on screen.
    static double Line(DrawingContext g, string text, Typeface face, double size, Color ink, double x, double y, double s, double most, bool middle = false)
    {
        using var t = new TextLayout(text, face, size, B(ink), TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: most, maxLines: 1);
        double w = t.WidthIncludingTrailingWhitespace;
        using (g.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(middle ? x - w * s / 2 : x, y))) t.Draw(g, default);
        return w * s;
    }

    /// What a thing looks like from outside, around the point 0, 0.
    void DrawCover(DrawingContext g, Note n, double s, Color rim)
    {
        using var faded = Fade(g, n); double w = 118, h = 168; bool pic = n.MediaW > 0 && n.Media != null || n.IsCard || n.Thing != null && n.Kind == ElementKind.Link;
        if (!n.IsCard && pic) { double f = n.CoverShape > 0 ? n.CoverShape : n.MediaH / n.MediaW; if (f < 1) { w = 150; h = Math.Max(92, w * f); } else h = Math.Min(168, w * f); }
        var box = new Rect(-w * s / 2, -h * s / 2, w * s, h * s); double corner = Rounds.Value(Rounds.Item) * s;
        g.DrawRectangle(B(rim), null, new RoundedRect(box.Inflate(2.2 * s), corner + 2.2 * s));
        bool missing = true; var image = n.Media == null || IsTile(n) ? null : Pictures.Get(n.Media, Math.Max(box.Width, box.Height) * Scaling, out missing);
        if (n == _lent) return;
        if (image != null) { g.Custom(new PictureOperation(image, FullPicture(n, box), box, corner, n.Kind != ElementKind.Image || Settings.Now.PicturesInColor ? 1 : n.Color01, 1)); return; }
        if (IsTile(n)) { DrawTile(g, n, box, corner); return; }
        if (n.Thing != null && missing) PosterWanted?.Invoke(n);
        if (n.IsCard) { if (missing) PosterWanted?.Invoke(n); FilmCover(g, n, box, corner, s * 0.72); return; }
        bool plain = n.Color == 0 && n.CustomHue == null; g.DrawRectangle(B(plain ? Palette.Panel : Palette.Mix(Palette.Panel, Palette.Card(n), 0.55)), null, new RoundedRect(box, corner));
        if (box.Width < 30) return;
        using var t = new TextLayout(Search.TitleOf(n), TitleFace, 13.5, B(Palette.Ink), TextAlignment.Left, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: w - 20, maxLines: 4, lineHeight: 17);
        string more = n.HasSteps && n.Items != null ? string.Join("\n", n.Items.Take(4).Select(i => (i.Done ? "● " : "○ ") + i.Text)) : n.IsProject ? n.Children.Count + (n.Children.Count == 1 ? " item" : " items") : n.Kind == ElementKind.Link ? Web.Site(n.Url ?? "") : Rich.Plain(n.Body);
        using var b = new TextLayout(more, TextFace, 10.5, B(Palette.SoftInk), TextAlignment.Left, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: w - 20, maxHeight: Math.Max(14, h - 26 - t.Height), lineHeight: 14);
        using (g.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(box.X, box.Y))) { t.Draw(g, new Point(10, 10)); if (more != "") b.Draw(g, new Point(10, 15 + t.Height)); }
    }

    // ---------- the open album ----------

    /// The watchlist only changes when Letterboxd is asked again.
    public event Action? RenewRequested;

    void DrawPanel(DrawingContext g, Note a, in Camera parent, Rect view, double mouse)
    {
        var i = a.Album!; double e = i.Shown; if (e <= 0) return;
        var c = PanelCam(a, parent); double s = c.S; var full = new Rect(c.TX, c.TY, i.Panel.Width * parent.S, i.Panel.Height * parent.S); var pile = CardRect(a, parent);
        // It grows out of the pile.
        double Between(double x, double y) => x + (y - x) * e; var r = new Rect(Between(pile.X, full.X), Between(pile.Y, full.Y), Between(pile.Width, full.Width), Between(pile.Height, full.Height));
        if (!r.Intersects(view)) return;
        // A folder that was opened from this page takes its place.
        double under = _shown.Where(o => o.Parent == a).Select(o => o.Album!.Shown).DefaultIfEmpty().Max(); if (under == 1) { foreach (var o in _shown) if (o.Parent == a) DrawPanel(g, o, c, view, mouse); return; }
        bool target = _lift is { Into: true } l && l.Over == a || Aimed == a; var shape = new RoundedRect(r, Math.Min(Rounds.Value(Rounds.Big) * parent.S, Rounds.Value(Rounds.Big))); var part = r.Intersect(view);
        var ground = Palette.Mix(Palette.Board(a), Palette.Panel, 0.62);
        bool clear = Solid < 1 && _paper == null;
        using (g.PushOpacity(Math.Min(1, e * 3)))
        {
            // While the desktop shows through, a page is as clear in a project with a color as anywhere else: what that color adds to the ground goes away under it.
            if (clear && (Look.Glass ? Glass.Room(Outside(a)).A / 255.0 : 0) is > 0 and var room) using (g.PushClip(shape)) g.Custom(new WipeOperation(part, (1 - 1 / (1 + room * (1 - Solid))) * Math.Min(1, e * 3)));
            if (Look.Glass) { Glass.Draw(g, r, shape.RadiiTopLeft.X, _paper == null, Palette.Dark ? Palette.Mix(ground, Colors.Black, 0.3) : Palette.Mix(ground, Colors.White, 0.35), 0.08); if (target) g.DrawRectangle(null, new ImmutablePen(new ImmutableSolidColorBrush(Palette.Accent), 3), shape); }
            else { if (clear) using (g.PushClip(shape)) g.Custom(new WipeOperation(part, Math.Min(1, e * 3))); g.DrawRectangle(B(Palette.Fade(ground, clear ? Through : 1)), new ImmutablePen(new ImmutableSolidColorBrush(target ? Palette.Accent : Palette.Fade(Palette.Edge, 0.9)), target ? 3 : 1), shape); }
            using (g.PushClip(shape))
            {
                // The color of the album, or of what is in it, from the top of the page down. It goes up with the rows.
                double down = r.Y - i.Roll * s; if (_paper == null && !i.Listed && PageColor(a) is { } tint && down + 400 * s > r.Y) g.DrawRectangle(Pictures.Fading(tint, clear ? 0.45 : 1), null, new Rect(r.X, down, r.Width, 400 * s));
                if (!Look.Glass) g.Custom(Dots.Build(part, c.TX, c.TY, s, [], 0.5, _glow, mouse));
                if (under < 1 && (!i.Listed || _paper != null)) { Glass.Deep++; using (g.PushOpacity(Smooth(0.25, 1, e) * (1 - under))) DrawRows(g, a, c, full, part, pile, e); Glass.Deep--; }
            }
            foreach (var o in _shown) if (o.Parent == a) DrawPanel(g, o, c, view, mouse);
        }
    }

    /// The project that a page lies in.
    static Note Outside(Note a) { while (a.Album != null && a.Parent != null) a = a.Parent; return a; }

    /// The pictures a page is known by.
    static List<Note> Faces(Note a) => InAlbum(a).Where(c => c.Media != null && c.Album == null && !IsIcon(c)).Take(4).ToList();
    static Color? PageColor(Note a)
    {
        if (a.Color != 0 || a.CustomHue != null) return Palette.Led(a);
        return InAlbum(a).FirstOrDefault(c => c.Media != null && !IsIcon(c))?.Media is { } first && Pictures.Get(first, 90, out _) is { } art ? Pictures.Tint(first, art) : IsFolder(a) ? Palette.Led(a) : null;
    }
    static (string Icon, string Word) PageKind(Note a) => IsFolder(a) ? ("folder", "Folder on this PC") : a.Rule != null ? ("smart", "Album that fills itself") : a.Children.Count == 0 ? ("album", "Album") : a.Children.All(c => c.Film != null) ? ("film", "Films") : a.Children.All(c => c.Book != null) ? ("book", "Books")
        : a.Children[0].Thing is { } t && a.Children.All(c => c.Thing?.Of == t.Of) ? (t.Of switch { Sets.Steam => "game", Sets.YouTube => "run", Sets.Trakt => "tv", Sets.Notion => "page", _ => "music" }, "From " + Sets.NameOf(t.Of)) : ("album", "Album");
    static string PageFacts(Note a)
    {
        int folders = a.Children.Count(c => c.Album != null), pictures = a.Children.Count(c => c.Kind == ElementKind.Image || IsTile(c) && SignOf(c.Title) == "image"); string all = CountOf(a);
        return string.Join("  ·  ", new[] { all, folders > 0 ? folders + (folders == 1 ? " folder" : " folders") : null, pictures > 0 && pictures < a.Children.Count ? pictures + (pictures == 1 ? " picture" : " pictures") : null }.OfType<string>());
    }
    /// The person wants to put something into an album, or to find something in it.
    public event Action? AddRequested; public event Action<Note>? FindRequested;

    void DrawPageHead(DrawingContext g, Note a, in Camera at, bool live)
    {
        var i = a.Album!; var c = at; double s = c.S, roll = i.Roll, small = _paper != null ? 0 : Math.Clamp((roll - 110) / 50, 0, 1); string? tip = null; Rect tipAt = default;
        double X(double x) => c.TX + s * x; double Y(double y) => c.TY + s * (y - roll); double low = c.TY + s * SmallHead * small; bool nested = a.Parent!.Album != null;
        bool Over(Rect box) => _pointerHere && _press == Press.None && live && box.Contains(_mouse) && (small == 0 || _mouse.Y > low);
        void Say(Rect box, string text) { if (Over(box)) { tip = text; tipAt = box; } }
        void Press_(Rect box, Action act) { if (live && (small == 0 || box.Center.Y > low)) _hits.Add((box, act)); }
        // A button in a bubble, like those of the player.
        double Round(string icon, double side, double x, double mid, string words, Action act)
        {
            var box = new Rect(X(x), Y(mid - side / 2), side * s, side * s); bool over = Over(box); double rad = Math.Min(side / 2, Rounds.Value(Rounds.All_)) * s; var shape = new RoundedRect(box, rad);
            if (Look.Flat) Glass.Draw(g, box, rad); else if (Look.Glass) g.DrawRectangle(B(Palette.Fade(Glass.Dye, 0.62)), Glass.Rim(1.2), shape); else g.DrawRectangle(B(Palette.Fade(Palette.Panel, 0.95)), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Edge), 1), shape);
            if (over) g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.09)), null, shape); double k = side * (side > 50 ? 0.38 : 0.4) * s; DotIcon.Draw(g, icon, new Rect(box.Center.X - k / 2, box.Center.Y - k / 2, k, k), Palette.Ink, Palette.Ink); Say(box, words); Press_(box, act); return side;
        }
        using (small > 0 ? g.PushClip(new Rect(c.TX, low, AlbumWide * s, 4000)) : default(DrawingContext.PushedState?))
        if (roll < HeadOf(a))
        {
            const double side = 150, top = 26; var face = new Rect(X(AlbumSide), Y(top), side * s, side * s); var faces = Faces(a); bool four = faces.Count >= 4; double one = four ? (side - 4) / 2 : side; int drawn = 0;
            for (int k = 0; k < (four ? 4 : Math.Min(1, faces.Count)); k++)
            {
                var box = new Rect(X(AlbumSide + k % 2 * (one + 4)), Y(top + k / 2 * (one + 4)), one * s, one * s); var image = Pictures.Get(faces[k].Media!, one * s * Scaling, out _); if (image == null) { g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.07)), null, new RoundedRect(box, 7 * s)); drawn++; continue; }
                double f = Math.Max(box.Width / image.Width, box.Height / image.Height), w = image.Width * f, h = image.Height * f; g.Custom(new PictureOperation(image, new Rect(box.Center.X - w / 2, box.Center.Y - h / 2, w, h), box, Math.Min(Rounds.Value(Rounds.Thumb), 8) * s, 1, 1)); drawn++;
            }
            if (drawn == 0 && IsFolder(a)) DrawFolder(g, a, face.Center, s * 0.84, 0);
            else if (drawn == 0) { g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.07)), null, new RoundedRect(face, Math.Min(Rounds.Value(Rounds.Item), 16) * s)); double k = 46 * s; DotIcon.Draw(g, PageKind(a).Icon, new Rect(face.Center.X - k / 2, face.Center.Y - k / 2, k, k), Palette.SoftInk, Palette.SoftInk); }

            double x = AlbumSide + side + 24; var (icon, word) = PageKind(a); DotIcon.Draw(g, icon, new Rect(X(x), Y(top + 62), 16 * s, 16 * s), Palette.Ink, Palette.Ink); Line(g, word, ButtonFace, 13, Palette.Ink, X(x + 24), Y(top + 61.5), s, 500);
            Line(g, Search.TitleOf(a), ProjectFace, Look.ProjectSize(38), Palette.Ink, X(x), Y(top + 82), s, AlbumWide - x - 70); Line(g, PageFacts(a), ButtonFace, 13.5, Palette.SoftInk, X(x), Y(top + 131), s, 600);
            if (_paper == null)
            {
                double mid = 222; x = AlbumSide; void Put(string name, string words, Action act) { x += Round(name, x == AlbumSide ? 58 : 44, x, mid, words, act) + 10; }
                if (IsFolder(a)) { Put("plus", "Add files. They are copied into the real folder", () => FilesRequested?.Invoke(a)); Put("out", "Open in Windows", () => FolderRequested?.Invoke(a)); if (i.Hidden > 0) Put("undo", "Show " + i.Hidden + " hidden", () => ShowHidden(a)); }
                else if (a.Rule != null) Put("settings", "Choose what it shows", () => RuleRequested?.Invoke(a));
                else if (a.Shelf?.Of == Films.Watchlist && AddIns.On(AddIns.Letterboxd)) Put("reset", "Update from Letterboxd", () => RenewRequested?.Invoke());
                else if (AddIns.On(AddIns.Spotify) && IsSongs(a)) Put("music", "As a list of songs", () => SetCards(a, false));
                else if (!a.IsAuto) Put("plus", "Add something to this album", () => AddRequested?.Invoke());
                double m = x; Put("more", "More", () => { Selected = null; MenuRequested?.Invoke(a, new Point(X(m), Y(mid + 26))); });

                // How its rows are made, as a switch, with the search beside it.
                var orders = AlbumOrders(a).OrderBy(o => o.Key != "").ToList(); string by = ByOf(a); double end = AlbumWide - AlbumSide; var names = orders.Select(o => new TextLayout(o.Key == "" ? "All" : o.Name, ButtonFace, 13, B(Palette.Ink))).ToList();
                if (a.Children.Count > 0 && orders.Count > 1)
                {
                    double wide = names.Sum(t => t.WidthIncludingTrailingWhitespace + 28) + 6; var all = new Rect(X(end - wide), Y(mid - 17.5), wide * s, 35 * s); double round = Math.Min(17.5, Rounds.Value(Rounds.Field)) * s; g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.075)), null, new RoundedRect(all, round)); double w0 = end - wide + 3;
                    for (int k = 0; k < orders.Count; k++)
                    {
                        var o = orders[k]; double w = names[k].WidthIncludingTrailingWhitespace + 28; var box = new Rect(X(w0), Y(mid - 14.5), w * s, 29 * s); bool over = Over(box);
                        if (o.Key == by || over) g.DrawRectangle(B(o.Key == by ? Look.Glass ? Palette.Fade(Colors.White, Palette.Dark ? 0.17 : 0.88) : Palette.Panel : Palette.Fade(Palette.Ink, 0.06)), null, new RoundedRect(box, Math.Max(2, round - 3 * s)));
                        using (g.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(box.X + 14 * s, box.Center.Y - names[k].Height * s / 2))) names[k].Draw(g, default); Press_(box, () => OrderAlbum(a, o.Key)); w0 += w;
                    }
                    end -= wide + 10;
                }
                foreach (var t in names) t.Dispose();
                if (a.Children.Count > 1 && end - 180 > x)
                {
                    var box = new Rect(X(end - 180), Y(mid - 17.5), 180 * s, 35 * s); g.DrawRectangle(B(Palette.Fade(Palette.Ink, Over(box) ? 0.12 : 0.075)), null, new RoundedRect(box, Math.Min(17.5, Rounds.Value(Rounds.Field)) * s));
                    DotIcon.Draw(g, "search", new Rect(box.X + 13 * s, box.Center.Y - 7.5 * s, 15 * s, 15 * s), Palette.SoftInk, Palette.SoftInk); Line(g, "Find in here", ButtonFace, 13, Palette.SoftInk, box.X + 38 * s, box.Y + 9 * s, s, 120); Press_(box, () => FindRequested?.Invoke(a));
                }
            }
        }
        if (_paper != null) return;
        if (small > 0) using (g.PushOpacity(small))
        {
            Line(g, Search.TitleOf(a), ProjectFace, Look.ProjectSize(17), Palette.Ink, X(AlbumSide), c.TY + 17 * s, s, 560); g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.10)), null, new Rect(c.TX, c.TY + SmallHead * s - 1, AlbumWide * s, 1));
        }
        // The way out stays where it is.
        var shut = new Rect(c.TX + (AlbumWide - 54) * s, c.TY + 12 * s, 38 * s, 32 * s); bool on = _pointerHere && _press == Press.None && live && shut.Contains(_mouse); if (on) { g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.09)), null, new RoundedRect(shut, Math.Min(16, Rounds.Value(Rounds.Item)) * s)); tip = nested ? "Back to the folder around it (Esc)" : "Close (Esc)"; tipAt = shut; }
        double z = 15 * s; DotIcon.Draw(g, nested ? "back" : "close", new Rect(shut.Center.X - z / 2, shut.Center.Y - z / 2, z, z), Palette.Ink, Palette.Ink); if (live) _hits.Add((shut, () => CloseAlbum(a, true)));
        if (tip != null)
        {
            using var t = new TextLayout(tip, ButtonFace, 12.5, B(Palette.Ink)); double w = t.WidthIncludingTrailingWhitespace + 20, h = t.Height + 12, left = Math.Clamp(tipAt.Center.X - w / 2, c.TX + 8, c.TX + AlbumWide * s - w - 8);
            var box = new Rect(left, tipAt.Bottom + 7, w, h); g.DrawRectangle(B(Palette.Panel), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Edge), 1), new RoundedRect(box, Math.Min(h / 2, Rounds.Value(Rounds.Item)))); t.Draw(g, new Point(box.X + 10, box.Y + 6));
        }
    }

    void DrawRows(DrawingContext g, Note a, Camera c, Rect full, Rect view, Rect pile, double e)
    {
        var i = a.Album!; double s = c.S; bool live = i.Open && e > 0.9 && _opens[^1] == a; var rows = RowsRect(a, c);
        double X(double x) => c.TX + s * x; double Y(double y) => c.TY + s * y;
        // A word among the rows that can be clicked.
        void Word(string text, double right, double y, Action act)
        {
            using var t = new TextLayout(text, ButtonFace, 13, B(Palette.SoftInk)); double w = t.WidthIncludingTrailingWhitespace + 24, h = 29; var box = new Rect(X(right - w), Y(y), w * s, h * s);
            if (_pointerHere && _press == Press.None && live && box.Contains(_mouse) && rows.Contains(_mouse)) g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.075)), null, new RoundedRect(box, Math.Min(h / 2, Rounds.Value(Rounds.Item)) * s));
            using (g.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(box.X + 12 * s, box.Center.Y - t.Height * s / 2))) t.Draw(g, default); if (live && rows.Contains(box.Center)) _hits.Add((box, act));
        }
        try { Rows_(); } finally { DrawPageHead(g, a, c, live); }
        void Rows_() {
        if (a.Children.Count == 0) { Line(g, a.Rule != null ? "Nothing fits yet. It fills itself as soon as something does." : IsFolder(a) ? i.Read ? "This folder is empty." : "Looking in the folder…" : "Nothing here yet. Drag things onto the pile, or right-click them and choose “Put in an album”.", ButtonFace, 14, Palette.SoftInk, X(AlbumSide), Y(HeadOf(a) + 24), s, AlbumRoom); return; }
        // Under the head, and nowhere else. On the way out of the pile the cards fly free.
        using var cut = e > 0.995 && !i.Whole ? g.PushClip(rows) : default(DrawingContext.PushedState?); if (e > 0.995 && !i.Whole) view = view.Intersect(rows);
        foreach (var r in i.Rows)
        {
            if (Y(r.Label) > view.Bottom || Y(r.Top + r.High + 40) < view.Y) continue;
            if (r.Key != "")
            {
                double w = Line(g, r.Name, ProjectFace, Look.ProjectSize(19), Palette.Ink, X(AlbumSide), Y(r.Label + 7), s, 500) / s;
                Line(g, r.Items.Count.ToString(), ButtonFace, 13, Palette.SoftInk, X(AlbumSide + w + 10), Y(r.Label + 12), s, 100);
                if (_paper == null && (r.Most > 0 || i.Wide.Contains(r.Key) && r.Items.Count > 1)) Word(r.Wide ? "One row" : "Show all", AlbumWide - AlbumSide + 12, r.Label + 4, () => { if (!i.Wide.Remove(r.Key)) i.Wide.Add(r.Key); Selected = null; Lay(a); ViewChanged?.Invoke(); Wake(); });
            }
            int order = 0; using (e > 0.995 && !i.Whole && r.Most > 0 ? g.PushClip(new Rect(X(AlbumSide - Pad), view.Y, (AlbumRoom + 2 * Pad) * s, view.Height)) : default(DrawingContext.PushedState?))
            for (int k = 0; k < r.Items.Count; k++)
            {
                var n = r.Items[k]; var box = CardRect(n, c); if (Held(n) || n.Parent != a || !box.Inflate(10).Intersects(view)) continue;
                if (e > 0.995) { DrawNote(g, n, c, view, 1); continue; }
                // On the way each card comes out of the pile, the first ones first.
                double t = Smooth(0, 1, Math.Clamp(e * (1.35 + 0.05 * order) - 0.05 * Math.Min(order, 7), 0, 1)); order++; var from = pile.Center - box.Center;
                using (g.PushTransform(Matrix.CreateTranslation(from.X * (1 - t), from.Y * (1 - t)))) DrawNote(g, n, c, view.Inflate(4000), 1);
            }
            if (r.Key == "") continue;
            // The shelf itself: dots, darker where the row stands now. It can be dragged.
            double y = Y(r.Top + r.High + 7), a0 = r.Most > 0 ? r.Slide / r.Long : 0, a1 = r.Most > 0 ? (r.Slide + AlbumRoom) / r.Long : 1; bool slides = r.Most > 0;
            if (a1 - a0 < 0.05) { a0 = r.Slide / r.Most * 0.95; a1 = a0 + 0.05; }   // always something to take hold of
            if (Look.Glass)
            {
                if (!slides) continue; double high = Math.Max(1.2, 2 * s); g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.10)), null, new RoundedRect(new Rect(X(AlbumSide), y - high / 2, AlbumRoom * s, high), high / 2));
                if (slides) g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.45)), null, new RoundedRect(new Rect(X(AlbumSide + a0 * AlbumRoom), y - high, (a1 - a0) * AlbumRoom * s, 2 * high), high));
            }
            else for (double x = 0; x <= AlbumRoom; x += 8) { bool on = slides && x / AlbumRoom >= a0 && x / AlbumRoom <= a1; double d = Math.Max(0.6, (on ? 1.9 : 1.2) * s); g.DrawEllipse(B(on ? Palette.Ink : Palette.Fade(Palette.SoftInk, 0.55)), null, new Point(X(AlbumSide + x), y), d, d); }
            if (!slides || !live || s < 0.3 || !rows.Contains(new Point(rows.Center.X, y))) continue;
            _ledges.Add((new Rect(X(AlbumSide), y - Math.Max(7, 9 * s), AlbumRoom * s, 2 * Math.Max(7, 9 * s)), a, r));
            void Step(bool right)
            {
                var at = new Point(right ? X(AlbumWide - 26) : X(26), Y(r.Top + Math.Min(r.High / 2, 110))); double rad = 18 * Math.Max(0.75, s); var box = new Rect(at.X - rad, at.Y - rad, rad * 2, rad * 2).Intersect(rows); if (box.Height < 4) return; bool over = _pointerHere && box.Contains(_mouse);
                g.DrawEllipse(B(over ? Palette.Accent : Palette.Panel), new ImmutablePen(new ImmutableSolidColorBrush(over ? Palette.Accent : Palette.Edge), 1), at, rad, rad);
                double u = rad * 0.19; var ink = B(over ? Palette.OnAccent : Palette.Ink); if (Look.Glass) DotIcon.Draw(g, right ? "right" : "left", new Rect(at.X - rad * 0.42, at.Y - rad * 0.42, rad * 0.84, rad * 0.84), over ? Palette.OnAccent : Palette.Ink, Palette.Ink); else for (int q = -2; q <= 2; q++) g.DrawEllipse(ink, null, new Point(at.X + (right ? 1 : -1) * (1 - Math.Abs(q)) * u, at.Y + q * u), u * 0.42, u * 0.42);
                _hits.Insert(0, (box, () => SlideRow(a, r, r.Want + (right ? 1 : -1) * Math.Floor(AlbumRoom / (CardWide + CardGap)) * (CardWide + CardGap))));
            }
            if (r.Want > 1) Step(false); if (r.Want < r.Most - 1) Step(true);
        }
        }
    }

    /// Presses on the open album: its words, arrows and shelves. True when that was it.
    bool PressAlbum(Point p)
    {
        foreach (var (r, act) in _hits.ToList()) if (r.Contains(p)) { act(); return true; }
        foreach (var (r, a, row) in _ledges) if (r.Contains(p)) { _press = Press.Shelf; _sliding = (a, row); SlideShelf(p); return true; }
        return false;
    }
    void SlideShelf(Point p) { if (_sliding is not { } s) return; double x = (p.X - PanelRect(s.Album).X) / (_cam.RelativeTo(s.Album).S) - AlbumSide; SlideRow(s.Album, s.Row, x / AlbumRoom * s.Row.Long - AlbumRoom / 2); }
    bool OnAlbumPart(Point p) => _hits.Any(h => h.R.Contains(p)) || _ledges.Any(h => h.R.Contains(p));

    /// The board that a press at p is about: the open album, or the one around it.
    void StepTo(Point p)
    {
        if (_opens.Count == 0) return; var o = _opens[^1]; bool on = PanelAt(p) == o;
        if (Current == o && !on) { _cam = _cam.ToParent(); Selected = null; ViewChanged?.Invoke(); }
        else if (Current == o.Parent && on) { _cam = _cam.ToChild(o); Selected = null; ViewChanged?.Invoke(); }
    }
    /// What the mouse is over, in the open album or around it.
    Note? UnderMouse(Point p)
    {
        if (_opens.Count == 0) return ChildAt(p); var o = _opens[^1]; bool on = PanelAt(p) == o;
        return on ? ChildAt(p, _cam.RelativeTo(o)) : Current == o ? ChildAt(p, _cam.ToParent()) : ChildAt(p);
    }

    bool SlideUnder(Point p, double by)
    {
        if (PanelAt(p) is not { } a) return false; double y = (p.Y - PanelRect(a).Y) / _cam.RelativeTo(a).S;
        if (a.Album!.Rows.Find(r => y >= r.Label && y <= r.Top + r.High + 30) is not { Most: > 0 } row) return false;
        SlideRow(a, row, row.Want - by); return true;
    }

    // ---------- where to drop, while something from an album is being dragged ----------

    List<(Rect R, Note? Album)> _tray = new();
    void PlaceTray()
    {
        _tray.Clear(); if (_lift is not { } l || Current.Album == null || l.All.Any(k => HasAlbum(k.N))) return;
        var all = Under(Current).Children.Where(c => c.Album != null && c != Current && (!c.IsAuto || IsFolder(c) && CanHold(c, l.All.Select(k => k.N)))).Take(6).Cast<Note?>().Append(null).ToList();
        const double w = 128, h = 92, gap = 10; double x = CX - (all.Count * (w + gap) - gap) / 2, y = VH - BottomRoom - h - 10;
        foreach (var a in all) { _tray.Add((new Rect(x, y, w, h), a)); x += w + gap; }
    }
    void DrawTray(DrawingContext g)
    {
        if (_tray.Count == 0) return; var all = _tray[0].R.Union(_tray[^1].R).Inflate(12);
        g.DrawRectangle(B(Palette.Fade(Palette.Panel, 0.97)), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Edge), 1), new RoundedRect(all, Rounds.Value(Rounds.Panel)));
        foreach (var (r, a) in _tray)
        {
            bool over = r.Contains(_mouse); if (over) g.DrawRectangle(B(Palette.Fade(Palette.Accent, 0.12)), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Accent), 2), new RoundedRect(r, Rounds.Value(Rounds.Item)));
            if (a != null)
            {
                var top = InAlbum(a).Take(3).ToList(); for (int i = top.Count - 1; i >= 0; i--)
                    using (g.PushTransform(Matrix.CreateRotation((i == 0 ? 0 : i == 1 ? 0.14 : -0.14)) * Matrix.CreateTranslation(r.Center.X + (i == 0 ? 0 : i == 1 ? 14 : -14), r.Y + 34))) DrawCover(g, top[i], 0.31, Palette.Panel);
                if (top.Count == 0) Dotted2(g, new Rect(r.Center.X - 18, r.Y + 8, 36, 52), 0.7);
            }
            else for (int q = -2; q <= 2; q++) { g.DrawEllipse(B(Palette.Accent), null, new Point(r.Center.X + q * 6, r.Y + 34), 2.2, 2.2); g.DrawEllipse(B(Palette.Accent), null, new Point(r.Center.X, r.Y + 34 + q * 6), 2.2, 2.2); }
            Line(g, a == null ? "New album" : Search.TitleOf(a), ButtonFace, 13, Palette.Ink, r.Center.X, r.Bottom - 24, 1, r.Width - 14, true);
        }
    }

    /// In your own album without rows, things stand in the order in which you put them.
    void Reorder(Lift l)
    {
        var a = l.From; var list = l.All.Select(k => k.N).ToList(); double x = (_mouse.X - _cam.TX) / _cam.S, y = (_mouse.Y - _cam.TY) / _cam.S;
        int at = a.Children.FindIndex(c => y < c.Y + c.H + 14 && (x < c.X + c.W / 2 || y < c.Y - 14)); if (at < 0) at = a.Children.Count;
        a.Children.InsertRange(at, list);
    }
}
