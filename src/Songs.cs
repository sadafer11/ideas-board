using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;

namespace IdeasBoard;

/// A playlist, an album or any pile of songs, as it is shown on a page of its own.
public sealed class SongList
{
    /// What it is, in a small line over its name. Uri: what Spotify calls it, when it is there as a whole.
    public string Word = "", Title = ""; public string? By, Uri, Cover, Problem; public Note? Shelf, Card; public List<Piece> Songs = []; public bool Whole = true, Reading;

    public static readonly (string Key, string Name)[] Orders = [("", "Its own order"), ("title", "Title"), ("by", "Artist"), ("album", "Album"), ("length", "Length"), ("added", "Newest first")];

    public static TimeSpan LengthOf(Piece p)
    {
        int s = 0; foreach (var part in (p.Info.Fact ?? "").Split(':')) { if (!int.TryParse(part, out int n)) return default; s = s * 60 + n; } return TimeSpan.FromSeconds(s);
    }
    /// Such as “42 songs · 2 h 31 min”.
    public static string Sum(IReadOnlyCollection<Piece> all, bool whole)
    {
        double m = Math.Round(all.Sum(p => LengthOf(p).TotalSeconds) / 60); string many = (whole ? "" : "The first ") + all.Count + (all.Count == 1 ? " song" : " songs");
        return m < 1 ? many : many + "  ·  " + (m >= 60 ? (int)m / 60 + " h " + (int)m % 60 + " min" : m + " min");
    }
    public static List<Piece> Shown(IReadOnlyList<Piece> all, string by, string find)
    {
        var words = Search.Fold(find).Split(' ', StringSplitOptions.RemoveEmptyEntries); IEnumerable<Piece> some = words.Length == 0 ? all : all.Where(p => Search.Fold(p.Title + " " + p.Info.By + " " + p.Info.Album) is var t && words.All(t.Contains)); var c = StringComparer.CurrentCultureIgnoreCase;
        return (by switch { "title" => some.OrderBy(p => p.Title, c), "by" => some.OrderBy(p => p.Info.By ?? "", c).ThenBy(p => p.Info.Album ?? "", c), "album" => some.OrderBy(p => p.Info.Album ?? "", c), "length" => some.OrderBy(LengthOf), "added" => some.OrderByDescending(p => p.Info.On ?? DateOnly.MinValue), _ => some }).ToList();
    }
}

/// The small covers of songs, fetched once they are on the screen.
static class SongArt
{
    static readonly Dictionary<string, string?> Covers = new(); static readonly Stack<string> Wanted = new(); static int _work; static DateTime _pause; public static event Action? Came;
    /// The file with a small cover, or null while it is on its way. pictures: its addresses, the largest first.
    public static string? Of(List<string> pictures, double scale)
    {
        if (pictures.Count == 0) return null; var url = pictures[pictures.Count < 3 ? ^1 : scale > 1.5 ? ^2 : ^1];
        if (Covers.TryGetValue(url, out var file) && (file == null || File.Exists(Path.Combine(Store.Media, file)))) return file; if (Films.Kept(url) is { } kept) return Covers[url] = kept.File; if (Films.Kept(pictures[0]) is { } large) return Covers[url] = large.File;
        if (!Settings.Now.LinkPreviews || DateTime.UtcNow < _pause) return null; Covers[url] = null; Wanted.Push(url); if (_work < 4) { _work++; Dispatcher.UIThread.Post(Fetch); } return null;
    }
    static async void Fetch()
    {
        try
        {
            while (Wanted.TryPop(out var url))
                try { if (await Films.Poster(url) is { } got) { Covers[url] = got.File; Came?.Invoke(); } }
                catch (Exception e) when (e is System.Net.Http.HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException) { Covers.Remove(url); _pause = DateTime.UtcNow.AddMinutes(1); Wanted.Clear(); foreach (var k in Covers.Where(c => c.Value == null).Select(c => c.Key).ToList()) Covers.Remove(k); return; }
        }
        finally { _work--; }
    }
}

/// What sounds now moves, as a few little bars.
sealed class Bars : Control
{
    readonly DispatcherTimer _beat = new() { Interval = TimeSpan.FromMilliseconds(70) }; bool _still; public bool Still { set { _still = value; Go(); } }
    public Bars() { IsHitTestVisible = false; IsVisible = false; _beat.Tick += (_, _) => { if (IsEffectivelyVisible) InvalidateVisual(); else _beat.Stop(); }; }
    void Go() { if (!_still && IsVisible) _beat.Start(); else _beat.Stop(); InvalidateVisual(); }
    public override void Render(DrawingContext g)
    {
        double t = Environment.TickCount64 / 1000.0, w = Bounds.Width / 7, high = Bounds.Height; var ink = new ImmutableSolidColorBrush(Palette.Accent);
        for (int i = 0; i < 4; i++) { double h = high * (_still ? 0.25 : 0.3 + 0.7 * Math.Abs(Math.Sin(t * (2.3 + i * 0.7) + i * 1.9))); g.DrawRectangle(ink, null, new RoundedRect(new Rect(i * 2 * w, high - h, w, h), w / 2)); }
    }
}

/// The songs, one under the other. Only those that can be seen are drawn, so that a list may be long.
public sealed class SongRows : Decorator
{
    public const double Row = 56, Head = 34; const double Side = 18;
    IReadOnlyList<Piece> _all = []; int _over = -1, _chosen = -1; bool _onNumber, _onMore; string _by = "";
    public IReadOnlyList<Piece> All { get => _all; set { _all = value; _chosen = _over = -1; Height = Head + Row * value.Count + 14; InvalidateVisual(); PutBars(); } }
    public string By { get => _by; set { _by = value; InvalidateVisual(); } }
    /// The part that can be seen, from the top of this.
    double _from, _high = 900; public void See(double from, double high) { (_from, _high) = (from, high); InvalidateVisual(); }
    public event Action<int>? Plays; public event Action<int, Point>? More; public event Action<string>? Ordered;
    string? _playing; bool _still; readonly Bars _bars = new();
    /// The song that sounds now, in Spotify's words.
    public void Now(string? uri, bool still) { (_playing, _still) = (uri, still); InvalidateVisual(); PutBars(); }

    public SongRows() { Focusable = true; Height = Head; Child = _bars; AutomationProperties.SetName(this, "Songs"); }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Pictures.Loaded += InvalidateVisual; SongArt.Came += InvalidateVisual; }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Pictures.Loaded -= InvalidateVisual; SongArt.Came -= InvalidateVisual; }
    protected override Size MeasureOverride(Size z) { _bars.Measure(new Size(16, 16)); return new(0, Height); }
    protected override Size ArrangeOverride(Size z) { int i = NowAt; _bars.Arrange(new Rect(Side + 7, Head + 4 + Math.Max(0, i) * Row + Row / 2 - 8, 16, 16)); return z; }
    int NowAt { get { if (_playing != null) for (int i = 0; i < _all.Count; i++) if (SpotifyPlayer.Uri_(_all[i].Url) == _playing) return i; return -1; } }
    /// Only the little bars move, so that the page is not drawn anew all the time.
    void PutBars() { int i = NowAt; _bars.IsVisible = i >= 0 && i != _over; _bars.Still = _still; InvalidateArrange(); }

    // ---------- drawing ----------

    static ImmutableSolidColorBrush B(Color c) => new(c);
    /// All of them are on the same album, so there is no need to say which.
    public bool OneAlbum;
    bool Albums => !OneAlbum && Bounds.Width > 720;
    /// Where the columns begin: the number, the cover, the title, the album and the end of the length.
    (double Cover, double Title, double TitleWide, double Album, double AlbumWide, double Length) Columns()
    {
        double w = Bounds.Width, cover = Side + 46, title = cover + 54, end = w - Side - 52; if (!Albums) return (cover, title, end - 74 - title, 0, 0, end); double album = title + (end - 84 - title) * 0.58; return (cover, title, album - 24 - title, album, end - 84 - album, end);
    }
    static TextLayout Say(string s, double size, Color c, double most, bool strong = false) => new(s, new Typeface(Look.Buttons, FontStyle.Normal, strong ? FontWeight.SemiBold : FontWeight.Normal), size, B(c), TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, most), maxLines: 1);

    public override void Render(DrawingContext g)
    {
        double w = Bounds.Width; g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); var at = Columns();
        void Title(string key, string name, double x, bool right = false)
        {
            using var t = Say(name + (_by == key && key != "" ? "  ↓" : ""), 12, _by == key && key != "" ? Palette.Ink : Palette.SoftInk, 200); double tw = t.WidthIncludingTrailingWhitespace; t.Draw(g, new Point(right ? x - tw : x, (Head - t.Height) / 2));
        }
        Title("", "#", Side + 10); Title("title", "Title", at.Title); if (Albums) Title("album", "Album", at.Album); Title("length", "Length", at.Length, true);
        g.DrawLine(new ImmutablePen(B(Palette.Fade(Palette.Ink, 0.12)), 1), new(Side, Head - 0.5), new(w - Side, Head - 0.5));
        int a = Math.Max(0, (int)((_from - Head) / Row)), b = Math.Min(_all.Count - 1, (int)((_from + _high - Head) / Row)); double round = Rounds.Value(Rounds.Field) is var f && f > 14 ? 14 : f;
        for (int i = a; i <= b; i++)
        {
            var p = _all[i]; double y = Head + 4 + i * Row, mid = y + Row / 2; bool now = _playing != null && SpotifyPlayer.Uri_(p.Url) == _playing, over = i == _over; var line = new Rect(8, y + 1, w - 16, Row - 2);
            if (now || over || i == _chosen) g.DrawRectangle(B(now ? Palette.Fade(Palette.Accent, over ? 0.2 : 0.14) : Palette.Fade(Palette.Ink, i == _chosen ? 0.11 : 0.06)), null, new RoundedRect(line, round));
            var spot = new Rect(Side + 4, mid - 11, 22, 22);
            if (over) DotIcon.Draw(g, now && !_still ? "pause" : "play", spot.Deflate(3), _onNumber ? Palette.Accent : Palette.Ink, _onNumber ? Palette.Accent : Palette.Ink);
            else if (!now) { using var n = Say((i + 1).ToString(), 13, Palette.SoftInk, 60); n.Draw(g, new Point(spot.Center.X - n.WidthIncludingTrailingWhitespace / 2, mid - n.Height / 2)); }
            var box = new Rect(at.Cover, mid - 20, 40, 40); var file = SongArt.Of(p.Pictures, Ui.Sharp(this)); var image = file == null ? null : Pictures.Get(file, 90, out _);
            if (image != null) g.Custom(new PictureOperation(image, box, box, 5, 1, 1)); else { g.DrawRectangle(B(Palette.Mix(Palette.Panel, Palette.Edge, 0.4)), null, new RoundedRect(box, 5)); DotIcon.Draw(g, "music", box.Deflate(13), Palette.SoftInk, Palette.SoftInk); }
            using (var t = Say(p.Title, 14, now ? Palette.Accent : Palette.Ink, at.TitleWide)) using (var who = Say(p.Info.By ?? "", 12.5, Palette.SoftInk, at.TitleWide)) { bool two = !string.IsNullOrEmpty(p.Info.By); double high = t.Height + (two ? who.Height + 1 : 0); t.Draw(g, new Point(at.Title, mid - high / 2)); if (two) who.Draw(g, new Point(at.Title, mid - high / 2 + t.Height + 1)); }
            if (Albums && p.Info.Album is { } album) { using var t = Say(album, 13, Palette.SoftInk, at.AlbumWide); t.Draw(g, new Point(at.Album, mid - t.Height / 2)); }
            if (p.Info.Fact is { } length) { using var t = Say(length, 13, Palette.SoftInk, 70); t.Draw(g, new Point(at.Length - t.WidthIncludingTrailingWhitespace, mid - t.Height / 2)); }
            if (over || i == _chosen) { var m = new Rect(w - Side - 38, mid - 15, 30, 30); if (over && _onMore) g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.1)), null, new RoundedRect(m, Math.Min(15, Rounds.Value(Rounds.Item)))); DotIcon.Draw(g, "more", m.Deflate(7), Palette.Ink, Palette.Ink); }
        }
    }
    // ---------- the pointer and keys ----------

    int At(Point p) { double y = p.Y - Head - 4; int i = (int)(y / Row); return y >= 0 && i < _all.Count ? i : -1; }
    static bool Number(Point p) => p.X < Side + 46 + 44; bool Dots(Point p) => p.X > Bounds.Width - Side - 46;
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e); var p = e.GetPosition(this); var (o, n, m) = (At(p), Number(p), Dots(p)); bool head = p.Y < Head; Cursor = new Cursor(head || o >= 0 && (n || m) ? StandardCursorType.Hand : StandardCursorType.Arrow); if ((o, n, m) == (_over, _onNumber, _onMore)) return; (_over, _onNumber, _onMore) = (o, n, m); InvalidateVisual(); PutBars();
    }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); _over = -1; InvalidateVisual(); PutBars(); }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e); var k = e.GetCurrentPoint(this).Properties; var p = e.GetPosition(this); if (!k.IsLeftButtonPressed && !k.IsRightButtonPressed) return; Focus(); e.Handled = true;
        if (p.Y < Head) { var at = Columns(); if (k.IsLeftButtonPressed) Ordered?.Invoke(p.X < at.Title - 30 ? "" : p.X > at.Length - 60 ? "length" : Albums && p.X >= at.Album ? "album" : "title"); return; }
        int i = At(p); if (i < 0) return; _chosen = i; InvalidateVisual();
        if (k.IsRightButtonPressed || Dots(p)) More?.Invoke(i, p); else if (Number(p) ? e.ClickCount == 1 : e.ClickCount == 2) Plays?.Invoke(i);
    }
    /// Marks the first song like this, and gives its place.
    public Rect? Choose(Func<Piece, bool> which)
    {
        for (int i = 0; i < _all.Count; i++) if (which(_all[i])) { _chosen = i; InvalidateVisual(); return new Rect(0, Head + 4 + i * Row, Bounds.Width, Row); } return null;
    }
    /// Arrow keys choose a song and Enter plays it. Gives the place that has to be seen.
    public Rect? Key(Key key)
    {
        if (_all.Count == 0) return null; if (key == Avalonia.Input.Key.Enter) { if (_chosen >= 0) Plays?.Invoke(_chosen); return null; }
        int to = key switch { Avalonia.Input.Key.Down => _chosen + 1, Avalonia.Input.Key.Up => _chosen < 0 ? 0 : _chosen - 1, Avalonia.Input.Key.PageDown => _chosen + 8, Avalonia.Input.Key.PageUp => _chosen - 8, Avalonia.Input.Key.Home => 0, Avalonia.Input.Key.End => _all.Count - 1, _ => -99 }; if (to == -99) return null;
        _chosen = Math.Clamp(to, 0, _all.Count - 1); InvalidateVisual(); return new Rect(0, Head + 4 + _chosen * Row, Bounds.Width, Row);
    }
}

/// A large cover with round corners, or four small ones beside each other when a list has none of its own.
public sealed class CoverFace : Control
{
    List<string> _files = []; public IReadOnlyList<string> Files { get => _files; set { _files = value.ToList(); InvalidateVisual(); } }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Pictures.Loaded += InvalidateVisual; }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Pictures.Loaded -= InvalidateVisual; }
    public override void Render(DrawingContext g)
    {
        var all = new Rect(Bounds.Size); double scale = Ui.Sharp(this); bool four = _files.Count >= 4; double gap = four ? 4 : 0, side = four ? (all.Width - gap) / 2 : all.Width, round = four || side < 80 ? 5 : 8;
        for (int i = 0; i < (four ? 4 : 1); i++)
        {
            var box = new Rect(i % 2 * (side + gap), i / 2 * (side + gap), side, side); var image = i < _files.Count ? Pictures.Get(_files[i], side * scale, out _) : null;
            if (image != null) g.Custom(new PictureOperation(image, box, box, round, 1, 1)); else { g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Mix(Palette.Panel, Palette.Edge, 0.4)), null, new RoundedRect(box, round)); DotIcon.Draw(g, "music", box.Deflate(side * 0.34), Palette.SoftInk, Palette.SoftInk); }
        }
    }
}
