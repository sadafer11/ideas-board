using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

/// A card that keeps itself up to date: the days until a date, how far a project is, or the song that is playing.
/// The note stays a text note, so that an older version of the app still opens the board and shows its name.
public sealed class LiveInfo
{
    public const string Count = "countdown", Part = "progress", Song = "song";
    public string Of { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateOnly? On { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TimeOnly? At { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Repeat? Again { get; set; }
    /// The project or list it follows.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? To { get; set; }

    (int Version, Note? Found) _found = (-1, null);
    /// What it follows, or null when that is gone.
    public Note? Target(Note card)
    {
        if (To == null) return null; if (_found.Version == Note.CountVersion && _found.Found != null) return _found.Found;
        var top = card; while (top.Parent != null) top = top.Parent; _found = (Note.CountVersion, top == card ? null : top.Find(To)); return _found.Found;
    }
    /// The day it counts to now: one that comes back goes on to the next time by itself, the day after.
    public DateOnly? Day(DateOnly today) { if (On is not { } d) return null; for (int i = 0; Again != null && d < today && i < 20000; i++) d = Dues.Next(d, Again); return d; }

    /// The large words of a countdown, and the small ones beside them.
    public (string Big, string Small) Left(DateTime now)
    {
        var today = DateOnly.FromDateTime(now); if (Day(today) is not { } day) return ("?", "no date yet"); int days = day.DayNumber - today.DayNumber;
        static (string, string) Some(int n, string one, string after = "") => (n.ToString(), (n == 1 ? one : one + "s") + after);
        if (At is { } at)
        {   // The last day is counted in hours and minutes.
            var left = day.ToDateTime(at) - now;
            if (left > TimeSpan.Zero && left < TimeSpan.FromHours(24)) { int all = (int)Math.Ceiling(left.TotalMinutes); return all >= 60 ? (all / 60 + ":" + (all % 60).ToString("00"), "hours to go") : Some(all, "minute", " to go"); }
            if (days == 0) return ("Now", "since " + Dues.Clock(at));
        }
        return days switch { 0 => ("Today", ""), 1 => ("1", "day to go"), > 1 => Some(days, "day", " to go"), _ => Some(-days, "day", " ago") };
    }
}

/// The song that is playing, as the cards on the board show it.
public static class SongNow
{
    public static string Title = "", By = ""; public static string? Cover; public static double At, Long; public static bool Any, Still = true, CanNext;
    public static double Part => Long > 0 ? Math.Clamp(At / Long, 0, 1) : 0;
}

public sealed partial class BoardView
{
    /// A live card was opened; and one of the buttons of a song card was pressed: 0 back, 1 play or pause, 2 next.
    public event Action<Note>? LiveOpened; public event Action<int>? SongPressed;
    public const double ArtSide = 64;

    static string NameOf(Note n, LiveInfo live) => live.Of switch { LiveInfo.Part when live.Target(n) is { } to => Search.TitleOf(to), LiveInfo.Song => SongNow.Any ? SongNow.Title : "Nothing is playing", _ => Search.TitleOf(n) };
    static string Wide(DateOnly d) => d.DayOfWeek + ", " + Dues.Short(d);

    /// The words of a live card. They are laid out again only when they say something else.
    static TextCache MeasureLive(Note n, LiveInfo live, TextCache t)
    {
        string name = NameOf(n, live), big = "", small = "", line = ""; var to = live.Of == LiveInfo.Part ? live.Target(n) : null; var (done, all) = to?.Progress ?? default;
        if (live.Of == LiveInfo.Count) { (big, small) = live.Left(DateTime.Now); line = live.Day(Dues.Today) is { } d ? Wide(d) + (live.At is { } at ? ", " + Dues.Clock(at) : "") + (live.Again is { } r ? "  ·  " + Dues.Say(r) : "") : "Open it to choose a date"; }
        else if (live.Of == LiveInfo.Part) { big = to == null ? "?" : all == 0 ? "0%" : (done == all ? 100 : Math.Min(99, (int)Math.Round(100.0 * done / all))) + "%"; small = to == null ? "" : all > 0 && done == all ? "all done" : "done"; line = to == null ? "It is no longer on this board. Open it to choose another" : all == 0 ? "Nothing to check off in it yet" : done + " of " + all + (all == 1 ? " thing" : " things") + " checked off"; }
        else line = SongNow.Any ? SongNow.By : "Open the music to choose something";
        var key = (name + "\n" + line, big + "\n" + small, n.W, false, n.Color != 0 || n.CustomHue != null, Look.Version, done, all, n.Parent?.Album != null ? 0 : n.Least, n.Tags == null ? null : string.Join(' ', n.Tags));
        if (t.Title != null && t.Key == key) return t;
        Drop(t); t.Key = key; bool song = live.Of == LiveInfo.Song; double wide = Math.Max(40, n.W - Pad * 2), y = Pad; IBrush ink = B(Palette.Ink), soft = B(Palette.SoftInk); t.Left = song ? ArtSide + 12 : 0;
        if (!song)
        {
            double size = Math.Clamp(wide * 0.24, 34, 60); t.Extra = new TextLayout(big, ProjectFace, Look.ProjectSize(size), ink, maxLines: 1); if (t.Extra.WidthIncludingTrailingWhitespace is var w && w > wide) { t.Extra.Dispose(); t.Extra = new TextLayout(big, ProjectFace, Look.ProjectSize(size) * wide / w * 0.98, ink, maxLines: 1); }
            t.ExtraY = y - 4; t.ExtraX = 0; t.Side = new TextLayout(small, ButtonFace, 14, soft, maxLines: 1); if (small != "" && t.Extra.WidthIncludingTrailingWhitespace is var b && b + 9 + t.Side.WidthIncludingTrailingWhitespace > wide && (wide - 9 - t.Side.WidthIncludingTrailingWhitespace) / b is var fit && fit > 0.55) { t.Extra.Dispose(); t.Extra = new TextLayout(big, ProjectFace, Look.ProjectSize(size) * fit * 0.98, ink, maxLines: 1); } y = t.ExtraY + t.Extra.Height + 4;
            if (live.Of == LiveInfo.Part) { t.DueY = y + 2; y += 14; }
        }
        t.Title = new TextLayout(name, TitleFace, 16, ink, TextAlignment.Left, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: wide - t.Left, maxLines: song ? 1 : 2, lineHeight: 21); t.UnderY = song ? y + 1 : y; y = t.UnderY + t.Title.Height;
        t.Body = new TextLayout(line, ButtonFace, 12.5, soft, TextAlignment.Left, song ? TextWrapping.NoWrap : TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: wide - t.Left, maxLines: song ? 1 : 2, lineHeight: 17); t.BodyY = y; y += t.Body.Height;
        if (song) y = Pad + ArtSide;
        if (n.Tags is { Count: > 0 } tags) { t.Tags = Tags.Lay(tags, wide, ButtonFace, 12.5, TextAlignment.Left, out t.TagParts); t.TagsY = y + 6; y += t.Tags.Height + 6; }
        t.Width = n.W; n.H = t.Height = Math.Max(y + Pad, n.Parent?.Album != null ? 0 : n.Least); return t;
    }
    static void Drop(TextCache t) { foreach (var l in new[] { t.Title, t.Body, t.Side, t.Extra, t.Due, t.Tags }) l?.Dispose(); t.Title = t.Body = t.Side = t.Extra = t.Due = t.Tags = null; t.TagParts = null; t.Links = null; t.PicH = 0; }

    void DrawLive(DrawingContext g, Note n, LiveInfo live, TextCache t)
    {
        bool plain = n.Color == 0 && n.CustomHue == null; var strong = plain ? Palette.Accent : Palette.Led(n); double wide = n.W - 2 * Pad;
        t.Title!.Draw(g, new Point(Pad + t.Left, t.UnderY)); t.Body!.Draw(g, new Point(Pad + t.Left, t.BodyY)); t.Tags?.Draw(g, new Point(Pad, t.TagsY));
        if (live.Of == LiveInfo.Song)
        {
            var art = new Rect(Pad, Pad, ArtSide, ArtSide); SkiaSharp.SKImage? image = null;
            if (SongNow.Cover is { } file) image = Pictures.Get(file, ArtSide * Math.Max(1, _cam.S) * Scaling, out _);
            if (image != null) g.Custom(new PictureOperation(image, Filled(image.Width, image.Height, art), art, 8, 1, 1)); else { g.DrawRectangle(B(Palette.Mix(Palette.Panel, Palette.Edge, 0.5)), null, new RoundedRect(art, 8)); DotIcon.Draw(g, "music", art.Deflate(20), Palette.SoftInk, Palette.Accent); }
            bool any = SongNow.Any; for (int i = 0; i < 3; i++) { bool on = i == 1 || any && (i == 0 || SongNow.CanNext); DotIcon.Draw(g, i == 0 ? "before" : i == 2 ? "next" : SongNow.Still ? "play" : "pause", SongButton(i).Deflate(5), Palette.Fade(Palette.Ink, on ? 1 : 0.35), Palette.Ink); }
            double x = SongButton(2).Right + 10; if (any && SongNow.Long > 0 && n.W - Pad - x > 30) Bar(g, x, SongButton(0).Center.Y - 2, n.W - Pad - x, SongNow.Part, strong);
            return;
        }
        t.Extra!.Draw(g, new Point(Pad, t.ExtraY)); double beside = Pad + t.Extra.WidthIncludingTrailingWhitespace + 9; if (beside + t.Side!.WidthIncludingTrailingWhitespace <= n.W - Pad + 1) t.Side.Draw(g, new Point(beside, t.ExtraY + t.Extra.Baseline - t.Side.Baseline));
        if (live.Of == LiveInfo.Part) Bar(g, Pad, t.DueY, wide, t.Key.Item8 > 0 ? (double)t.Key.Item7 / t.Key.Item8 : 0, strong);
    }
    static Rect SongButton(int i) => new(Pad + ArtSide + 8 + i * 30, Pad + ArtSide - 24, 26, 26);
    static Rect Filled(double w, double h, Rect box) { double f = Math.Max(box.Width / w, box.Height / h); return new Rect(box.Center.X - w * f / 2, box.Center.Y - h * f / 2, w * f, h * f); }
    /// How much of something is done: a line, or a row of dots.
    static void Bar(DrawingContext g, double x, double y, double wide, double part, Color strong)
    {
        if (Look.Glass) { g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.14)), null, new RoundedRect(new Rect(x, y, wide, 5), 2.5)); if (part > 0) g.DrawRectangle(B(strong), null, new RoundedRect(new Rect(x, y, Math.Max(5, wide * part), 5), 2.5)); return; }
        int many = Math.Max(4, (int)(wide / 8)), on = part >= 1 ? many : Math.Clamp((int)Math.Round(part * many), part > 0 ? 1 : 0, many - 1);
        for (int i = 0; i < many; i++) g.DrawEllipse(B(i < on ? strong : Palette.Fade(Palette.SoftInk, 0.4)), null, new Point(x + 2.5 + i * (wide - 5) / (many - 1), y + 2.5), i < on ? 2.4 : 1.6, i < on ? 2.4 : 1.6);
    }

    /// The button of a song card at p.
    int? SongAt(Note n, Point p)
    {
        if (n.Live?.Of != LiveInfo.Song || _cam.S < 0.45 || n.Parent != Current) return null; var r = CardRect(n, _cam); var at = new Point((p.X - r.X) / _cam.S, (p.Y - r.Y) / _cam.S);
        for (int i = 0; i < 3; i++) if (SongButton(i).Contains(at)) return i; return null;
    }

    (int Version, string Kinds) _lives = (-1, "");
    /// Whether there is a live card of this kind on the board.
    public bool HasLive(string kind)
    {
        if (_lives.Version != Note.CountVersion) { var all = new HashSet<string>(); foreach (var n in Everything()) if (n.Live != null) all.Add(n.Live.Of); _lives = (Note.CountVersion, string.Join(' ', all)); }
        return _lives.Kinds.Contains(kind, StringComparison.Ordinal);
    }
    public void AddLive(LiveInfo live, string title, Point? at, int color = 0) => AddElements([new Note { Title = title, Live = live, W = live.Of == LiveInfo.Song ? 320 : 230, Color = color }], at ?? FreeSpot(), inside: at != null, middle: true);
    public void SetLive(Note n, string title, Action<LiveInfo> change)
    {
        n = Real(n); if (n.Live == null || _lift != null) return; Push(Snapshot()); n.Title = title; change(n.Live); Note.CountVersion++; Forget(n); Measure(n); n.Parent?.Refit(); Activity.Add("edited", n); Changed(n);
    }
}
