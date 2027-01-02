using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;

namespace IdeasBoard;

/// What a smart album looks for. Everything that is set has to be true.
public sealed class SmartRule
{
    public List<string> Tags { get; set; } = new();      // one of these is enough
    public string Kind { get; set; } = "";
    public string When { get; set; } = "";
    public string Words { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? In { get; set; }   // the project it looks in; without one it looks everywhere

    public static readonly (string Key, string Name)[] Kinds = [("", "Anything"), ("note", "Notes"), ("list", "Lists"), ("table", "Tables"), ("picture", "Pictures"), ("link", "Links"), ("file", "Files"), ("film", "Films"), ("book", "Books"), ("thing", "Games, videos, music"), ("project", "Projects")];
    public static readonly (string Key, string Name)[] Whens = [("", "Any time"), ("soon", "Due this week"), ("late", "Late"), ("dated", "Has a date"), ("week", "Changed this week"), ("month", "Changed this month")];
    [JsonIgnore] public bool Empty => Tags.Count == 0 && Kind == "" && When == "" && Words.Trim() == "";
    [JsonIgnore] public bool ByDate => When is "soon" or "late" or "dated";

    static string KindOf(Note n) => n.IsProject ? "project" : n.Film != null ? "film" : n.Book != null ? "book" : n.Thing != null ? "thing" : n.Kind switch { ElementKind.Image => "picture", ElementKind.Link => "link", ElementKind.File => "file", ElementKind.Checklist or ElementKind.Roadmap => "list", ElementKind.Table => "table", _ => "note" };
    /// The next date that is still open.
    public static DateOnly? Next(Note n)
    {
        DateOnly? d = n.Due != null && !Dues.IsDone(n) ? n.Due : null;
        if (n.Items != null) foreach (var i in n.Items) if (i.Due is { } on && !i.Done && (d == null || on < d)) d = on; return d;
    }
    public bool Takes(Note n, string[] words)
    {
        if (n.Rule != null) return false;
        if (Tags.Count > 0 && n.Tags?.Any(t => Tags.Contains(t, StringComparer.OrdinalIgnoreCase)) != true) return false;
        if (Kind != "" && KindOf(n) != Kind) return false;
        if (When != "")
        {
            var due = ByDate ? Next(n) : null; var today = Dues.Today;
            if (!(When switch { "soon" => due <= today.AddDays(7), "late" => due < today, "dated" => due != null, "week" => n.Modified > DateTimeOffset.Now.AddDays(-7), "month" => n.Modified > DateTimeOffset.Now.AddDays(-30), _ => true })) return false;
        }
        return words.Length == 0 || Search.Has(Search.TitleOf(n) + "\n" + Search.RestOf(n), words);
    }
    /// In words, for the album itself.
    public string Say(Func<string, string?> nameOf)
    {
        var all = new List<string>(); if (Kind != "") all.Add(Kinds.FirstOrDefault(k => k.Key == Kind).Name ?? ""); if (Tags.Count > 0) all.Add(string.Join(" or ", Tags.Select(t => "#" + t)));
        if (When != "") all.Add(Whens.FirstOrDefault(k => k.Key == When).Name?.ToLowerInvariant() ?? ""); if (Words.Trim() != "") all.Add("“" + Words.Trim() + "”"); if (In != null && nameOf(In) is { } where) all.Add("in " + where);
        var s = string.Join(", ", all); return s == "" ? "Nothing chosen yet" : char.ToUpperInvariant(s[0]) + s[1..];
    }
}

/// Small words that hold things together from anywhere on the board.
public static class Tags
{
    public const int Most = 30;
    /// As it is kept: without the sign in front, in one piece.
    public static string? Clean(string typed)
    {
        var s = string.Join("-", typed.Trim().TrimStart('#').Split((char[])[' ', '\t', '\n', '\r', ',', ';', '#'], StringSplitOptions.RemoveEmptyEntries)); return s == "" ? null : s.Length > Most ? s[..Most] : s;
    }
    /// All that are used, the most used first.
    public static List<(string Tag, int Count)> All(Note root)
    {
        var all = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); void Walk(Note n) { foreach (var c in n.Own) { if (c.Tags != null) foreach (var t in c.Tags) all[t] = all.GetValueOrDefault(t) + 1; Walk(c); } } Walk(root);
        return all.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.CurrentCultureIgnoreCase).Select(p => (p.Key, p.Value)).ToList();
    }
    static readonly int[] Colors = [9, 5, 7, 2, 11, 6, 10, 3, 12, 4, 13, 8];
    /// Always the same color for the same word.
    public static Color ColorOf(string tag) { uint h = 2166136261; foreach (char c in tag.ToLowerInvariant()) h = (h ^ c) * 16777619; return BoardView.InkOf(Colors[(h ^ h >> 15) % (uint)Colors.Length]); }

    internal static (string Text, List<(int From, int Length, string Tag)> Parts) Line(List<string> tags)
    {
        var text = ""; var parts = new List<(int, int, string)>(); foreach (var t in tags) { if (text != "") text += "  "; parts.Add((text.Length, t.Length + 1, t)); text += "#" + t.Replace('-', '\u2011'); } return (text, parts);
    }
    internal static TextLayout Lay(List<string> tags, double wide, Typeface face, double size, TextAlignment how, out List<(int From, int Length, string Tag)> parts, int lines = 3)
    {
        var (text, all) = Line(tags); parts = all;
        return new TextLayout(text, face, size, Brushes.Gray, how, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, maxWidth: wide, maxLines: lines, lineHeight: size * 1.4,
            textStyleOverrides: all.Select(p => new ValueSpan<TextRunProperties>(p.From, p.Length, new GenericTextRunProperties(face, size, null, new SolidColorBrush(ColorOf(p.Tag)).ToImmutable()))).ToArray());
    }
}

public sealed partial class BoardView
{
    /// Something was asked of a card in a smart album that only its original can do.
    public event Action<string>? Refused; public event Action<string>? TagRequested; public event Action<Note>? RuleRequested;
    public const int MostSmart = 400;
    int _smartAt = -1; DateOnly _smartOn;

    /// The thing itself, for a card in a smart album.
    public Note Real(Note n) => n.MirrorOf is { } id && Root.Find(id) is { } real ? real : n;
    List<Note> Reals(IReadOnlyList<Note> list) => list.Select(Real).Distinct().ToList();
    bool Refuses(IEnumerable<Note> list) { if (!list.Any(n => n.MirrorOf != null)) return false; Refused?.Invoke("This album fills itself, so its cards stay in it. Press Go to it to change where the thing itself is."); return true; }

    // ---------- tags ----------

    public void SetTag(IReadOnlyList<Note> list, string tag, bool on)
    {
        list = Reals(list); if (Tags.Clean(tag) is not { } t || _lift != null) return; bool Has(Note n) => n.Tags?.Contains(t, StringComparer.OrdinalIgnoreCase) == true; if (list.All(n => Has(n) == on)) return;
        // Written as it was the first time.
        if (on && Tags.All(Root).FirstOrDefault(k => k.Tag.Equals(t, StringComparison.OrdinalIgnoreCase)).Tag is { } known) t = known;
        Push(Snapshot()); foreach (var n in list) { if (on && !Has(n)) (n.Tags ??= new()).Add(t); else if (!on) { n.Tags?.RemoveAll(k => k.Equals(t, StringComparison.OrdinalIgnoreCase)); if (n.Tags?.Count == 0) n.Tags = null; } Forget(n); if (!n.IsProject) Measure(n); Activity.Add("edited", n); Changed(n); }
        Current.Refit();
    }
    /// Another name for a tag everywhere, also in smart albums; null takes it away. One step to undo.
    public void RenameTag(string tag, string? to)
    {
        if (to != null && (to = Tags.Clean(to)) == null || to == tag || _lift != null) return; Push(Snapshot()); bool Is(string k) => k.Equals(tag, StringComparison.OrdinalIgnoreCase);
        List<string>? New(List<string>? was) { if (was == null || !was.Any(Is)) return was; var now = was.Select(k => Is(k) ? to : k).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList(); return now; }
        foreach (var n in Everything()) { if (n.Tags != null) { n.Tags = New(n.Tags); if (n.Tags!.Count == 0) n.Tags = null; Forget(n); if (!n.IsProject) Measure(n); } if (n.Rule != null) n.Rule.Tags = New(n.Rule.Tags)!; }
        _smartAt = -1; Changed(Current);
    }
    string? TagAt(Note n, Point p)
    {
        if (n.IsProject || n.Parent != Current || n.Text is not { Tags: { } line, TagParts: { } parts } t) return null; var r = CardRect(n, _cam); double s = WordScale(n, _cam.S); if (s < 0.45) return null;
        var at = line.HitTestPoint(new Point((p.X - r.X) / s - Pad, (p.Y - r.Y) / s - t.TagsY)); if (!at.IsInside) return null; int k = at.TextPosition; return parts.Find(l => k >= l.From && k < l.From + l.Length).Tag;
    }

    // ---------- albums that fill themselves ----------

    /// Everything the rule finds, in order.
    public List<Note> Matches(SmartRule rule)
    {
        if (rule.Empty) return []; var words = Search.Words(rule.Words); var root = rule.In == null ? Root : Root.Find(rule.In); if (root == null) return [];
        var all = new List<Note>(); void Walk(Note n) { foreach (var c in n.Own) { if (rule.Takes(c, words)) all.Add(c); Walk(c); } } Walk(root);
        // The same film can lie in two albums; once is enough here.
        var seen = new HashSet<string>(); all.RemoveAll(n => (n.Film != null ? "f" + n.Title + n.Film.Year : n.Book != null ? "b" + n.Title : n.Thing != null ? n.Thing.Of + n.Thing.Id : null) is { } key && !seen.Add(key));
        return (rule.ByDate ? all.OrderBy(n => SmartRule.Next(n)) : all.OrderByDescending(n => n.Modified)).Take(MostSmart).ToList();
    }

    static readonly BoardJson Bare = Compact;
    static string LookOf(Note n) => n.IsProject ? n.Title + "\n" + n.Body + "\n" + n.Color + n.CustomHue + n.CustomStrength + n.Own.Count() + n.Album + n.Due + n.DueAt + n.Again?.By + n.DueDone + string.Join(",", n.Tags ?? []) : JsonSerializer.Serialize(n, Bare.Note);
    static Note Mirror(Note n, string look)
    {
        Note c;
        if (n.IsProject) { int many = n.Own.Count(); c = new Note { Title = Search.TitleOf(n), Body = (n.Album != null ? "Album" : "Project") + " with " + many + (many == 1 ? " thing" : " things"), Color = n.Color, CustomHue = n.CustomHue, CustomStrength = n.CustomStrength, Due = n.Due, DueAt = n.DueAt, Again = n.Again, DueDone = n.DueDone, Tags = n.Tags?.ToList(), Modified = n.Modified }; }
        else { c = JsonSerializer.Deserialize(look, Bare.Note)!; c.Shelf = null; c.Arrows = null; c.Links = null; c.Pins = null; c.Marks = null; if (c.W > 420 && c.Kind != ElementKind.Image) c.W = 420; }
        c.Id = Guid.NewGuid().ToString("N"); c.MirrorOf = n.Id; c.Look = look; c.VK = c.K; return c;
    }
    /// Brings every smart album up to date. A card that did not change stays the same card, so that nothing jumps.
    void FillSmart(bool force = false)
    {
        if (!force && _smartAt == Note.CountVersion && _smartOn == Dues.Today) return; var albums = new List<Note>(); foreach (var n in Everything()) if (n.Rule != null && n.Album != null) albums.Add(n);
        _smartOn = Dues.Today; if (albums.Count == 0) { _smartAt = Note.CountVersion; return; } bool any = false;
        foreach (var a in albums)
        {
            var was = a.Children.Where(c => c.MirrorOf != null).DistinctBy(c => c.MirrorOf).ToDictionary(c => c.MirrorOf!); var now = new List<Note>();
            foreach (var n in Matches(a.Rule!))
            {
                var look = LookOf(n); if (!was.TryGetValue(n.Id, out var c) || c.Look != look)
                {
                    var old = c; c = Mirror(n, look); c.Parent = a; Measure(c); if (c.Kind == ElementKind.Image) c.FitPicture(); if (old != null) { (c.X, c.Y) = (old.X, old.Y); if (_selected == old) _selected = c; int k = _others.IndexOf(old); if (k >= 0) _others[k] = c; if (_hover == old) _hover = c; }
                    any = true;
                }
                c.LiesIn = n.Parent == null ? "" : Search.TitleOf(n.Parent); now.Add(c);
            }
            if (now.SequenceEqual(a.Children)) continue; any = true;
            var gone = a.Children.Except(now).ToHashSet(); if (_selected != null && gone.Contains(_selected)) _selected = null; _others.RemoveAll(gone.Contains); if (_hover != null && gone.Contains(_hover)) _hover = null;
            a.Children.Clear(); a.Children.AddRange(now);
        }
        if (any) Note.CountVersion++; _smartAt = Note.CountVersion;
    }

    public Note? MakeSmart(string name, SmartRule rule, Point? at)
    {
        if (Busy) return null; Push(Snapshot()); var here = Under(Current); while (here.Album != null && here.Parent != null) here = here.Parent;
        var a = Added(here, name, at is { } p && here == Current ? new Point((p.X - _cam.TX) / _cam.S - AlbumInfo.PileW / 2, (p.Y - _cam.TY) / _cam.S - AlbumInfo.PileH / 2) : null);
        a.Rule = rule; if (rule.Kind == "") a.Album!.By = "kind"; Selected = null; if (here == Current) Selected = a; Changed(a); if (here == Current && at == null) BringIntoView(); return a;
    }
    public void SetRule(Note a, SmartRule rule, string title) { if (_lift != null) return; Push(Snapshot()); a.Rule = rule; a.Title = title; Forget(a); Changed(a); }
    /// From now on it is an ordinary album with copies of what is in it.
    public void KeepAsIs(Note a)
    {
        if (Busy || a.Rule == null) return; Push(Snapshot()); a.Rule = null; var was = a.Children.ToList(); a.Children.Clear(); foreach (var c in was) { var k = Copy(c); k.Parent = a; a.Children.Add(k); } Selected = null; Forget(a); Changed(a);
    }
}
