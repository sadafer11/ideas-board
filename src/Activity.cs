using System.Text.Json;
using System.Text.Json.Serialization;

namespace IdeasBoard;

public sealed class Deed
{
    public DateTimeOffset At { get; set; }
    public string What { get; set; } = "";      // created, edited, moved, checked, deleted
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Where { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Item { get; set; }
    [JsonIgnore] public DateTimeOffset Until;
}

[JsonSerializable(typeof(Deed))]
public partial class DeedJson : JsonSerializerContext { }

/// Everything done on the board, by date: one line per action in activity.jsonl, only ever added to.
public static class Activity
{
    static string FilePath => Path.Combine(Boards.Folder, "activity.jsonl");
    static readonly List<Deed> All = new(), Unsaved = new();
    static readonly TimeSpan Burst = TimeSpan.FromMinutes(15);

    public static void Load()
    {
        All.Clear(); Unsaved.Clear();
        if (!File.Exists(FilePath)) return;
        try
        {
            foreach (var line in File.ReadLines(FilePath))
                try { if (JsonSerializer.Deserialize(line, DeedJson.Default.Deed) is { } d) All.Add(d); } catch (JsonException) { }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void Add(string what, Note n, string? item = null, DateTimeOffset? at = null)
    {
        var d = new Deed { At = at ?? DateTimeOffset.Now, What = what, Id = n.Id, Title = Search.TitleOf(n), Where = Search.PathOf(n.Parent), Item = item };
        All.Add(d); Unsaved.Add(d);
    }

    /// What was done on a board that is not open goes straight into its own record.
    public static void AddTo(BoardEntry b, string what, Note n, string? item)
    {
        var d = new Deed { At = DateTimeOffset.Now, What = what, Id = n.Id, Title = Search.TitleOf(n), Where = Search.PathOf(n.Parent), Item = what == "checked" ? item : null };
        File.AppendAllText(Path.Combine(Boards.FolderFor(b), "activity.jsonl"), JsonSerializer.Serialize(d, DeedJson.Default.Deed) + "\n");
    }

    public static void Save()
    {
        if (Unsaved.Count == 0) return;
        Directory.CreateDirectory(Boards.Folder);
        File.AppendAllText(FilePath, string.Concat(Unsaved.Select(d => JsonSerializer.Serialize(d, DeedJson.Default.Deed) + "\n")));
        Unsaved.Clear();
    }

    /// What was done from one day up to and including another, newest first. A burst of the same thing is one entry.
    /// Notes from before there was a record count with the dates they carry themselves.
    public static List<Deed> Between(DateTime from, DateTime to, Note root)
    {
        var start = new DateTimeOffset(from.Date); var end = new DateTimeOffset(to.Date.AddDays(1));
        var known = All.Select(d => d.Id).ToHashSet();
        var list = All.Where(d => d.At >= start && d.At < end).ToList();
        void Walk(Note n)
        {
            foreach (var c in n.Own)
            {
                // Notes that came along in a copy or a template were made in one go with what they are in.
                bool along = n.Parent != null && (c.Created - n.Created).Duration() < TimeSpan.FromSeconds(1) && c.Modified - c.Created < TimeSpan.FromMinutes(1);
                if (!known.Contains(c.Id) && !along && !((c.IsCard || c.Thing != null) && n.Shelf != null))   // a shelf was filled in one go
                {
                    void Old(string what, DateTimeOffset at) { if (at >= start && at < end) list.Add(new Deed { At = at, What = what, Id = c.Id, Title = Search.TitleOf(c), Where = Search.PathOf(c.Parent) }); }
                    Old("created", c.Created);
                    if (c.Modified - c.Created > TimeSpan.FromMinutes(1)) Old("edited", c.Modified);
                }
                Walk(c);
            }
        }
        Walk(root);
        var merged = new List<Deed>(); var last = new Dictionary<(string, string), Deed>();
        foreach (var d in list.OrderBy(d => d.At))
        {
            // Writing in a note just made is part of making it.
            if (d.What == "edited" && last.TryGetValue((d.Id, "created"), out var made) && d.At - made.Until < Burst) { made.Until = d.At; made.Title = d.Title; continue; }
            if (d.What is "edited" or "moved" && last.TryGetValue((d.Id, d.What), out var same) && d.At - same.Until < Burst) { same.Until = d.At; same.Title = d.Title; same.Where = d.Where; continue; }
            var copy = new Deed { At = d.At, Until = d.At, What = d.What, Id = d.Id, Title = d.Title, Where = d.Where, Item = d.Item };
            merged.Add(copy); last[(d.Id, d.What)] = copy;
        }
        merged.Reverse();
        return merged;
    }

    /// How much was done on each day.
    public static Dictionary<DateTime, int> PerDay(DateTime from, DateTime to, Note root) =>
        Between(from, to, root).GroupBy(d => d.At.LocalDateTime.Date).ToDictionary(g => g.Key, g => g.Count());

    /// The days of a month on which something was done.
    public static HashSet<int> Days(int year, int month, Note root) =>
        Between(new DateTime(year, month, 1), new DateTime(year, month, DateTime.DaysInMonth(year, month)), root).Select(d => d.At.LocalDateTime.Day).ToHashSet();
}

public sealed record Hit(Note Note, string Title, string? Snippet, int Score);

/// Finds notes by their words. Everything is in memory, so results can follow each key.
public sealed class Search
{
    readonly record struct Entry(Note N, string Title, string Rest);
    readonly List<Entry> _all = new();

    public Search(params IEnumerable<Note> roots)
    {
        void Walk(Note n) { foreach (var c in n.Own) { _all.Add(new(c, Fold(TitleOf(c)), Fold(RestOf(c)))); Walk(c); } }
        foreach (var root in roots) Walk(root);
    }

    public static string TitleOf(Note n) => n.Title.Length > 0 ? n.Title : n.Kind switch
    {
        ElementKind.Checklist => "Checklist", ElementKind.Roadmap => "Roadmap", ElementKind.Table => "Table", ElementKind.Image => n.FileName ?? "Picture",
        ElementKind.Link => n.Url is { } u ? Web.Site(u) : "Link", ElementKind.File => n.FileName ?? "File",
        _ when n.Live is { } live => live.Of switch { LiveInfo.Count => "Countdown", LiveInfo.Part => live.Target(n) is { } to ? TitleOf(to) : "Progress", _ => "Song playing now" },
        _ => n.Parent == null ? "Main board" : "Untitled",
    };

    internal static string RestOf(Note n)
    {
        if (n.Items == null && n.FileName == null && n.Url == null && n.Pins == null && n.Marks == null && n.Tags == null && n.Table == null) return Rich.Plain(n.Body);
        var parts = new List<string>();
        if (n.Body != "") parts.Add(Rich.Plain(n.Body));
        if (n.Items != null) parts.AddRange(n.Items.Select(i => i.Text));
        if (n.Table != null) parts.AddRange(n.Table.Rows.Select(r => string.Join("  ", r.Where(c => c != ""))));
        // What is written on sticky notes belongs to what they stick to.
        foreach (var m in (n.Pins ?? []).Concat(n.Marks ?? [])) if (m.Text != null) parts.Add(m.Text);
        if (n.Tags != null) parts.Add(string.Join("  ", n.Tags.Select(t => "#" + t)));
        if (n.FileName != null) parts.Add(n.FileName);
        if (n.Url != null) parts.Add(n.Url);
        return string.Join("\n", parts);
    }

    public static string PathOf(Note? n)
    {
        var names = new List<string>();
        for (; n != null; n = n.Parent) names.Insert(0, TitleOf(n));
        return string.Join(" › ", names);
    }

    public static string[] Words(string query) => Fold(query).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    public static bool Has(string text, string[] words) { var f = Fold(text); return words.All(w => f.Contains(w, StringComparison.Ordinal)); }

    /// Every word has to be somewhere in the note. Notes with the words in their title come first, then the newest.
    public List<Hit> Find(string query)
    {
        var words = Words(query);
        if (words.Length == 0) return _all.OrderByDescending(e => e.N.Modified).Take(12).Select(e => new Hit(e.N, TitleOf(e.N), null, 0)).ToList();
        var hits = new List<Hit>();
        foreach (var e in _all)
        {
            int score = 0; string? miss = null; bool all = true;
            foreach (var w in words)
            {
                int at = e.Title.IndexOf(w, StringComparison.Ordinal);
                if (at >= 0) score += at == 0 ? 4 : char.IsLetterOrDigit(e.Title[at - 1]) ? 2 : 3;
                else if (e.Rest.Contains(w, StringComparison.Ordinal)) { score += 1; miss ??= w; }
                else { all = false; break; }
            }
            if (all) hits.Add(new Hit(e.N, TitleOf(e.N), miss == null ? null : Around(RestOf(e.N), e.Rest, miss), score));
        }
        hits.Sort((a, b) => a.Score != b.Score ? b.Score - a.Score : b.Note.Modified.CompareTo(a.Note.Modified));
        return hits;
    }

    /// The line a word was found in, shortened around the word.
    static string Around(string text, string folded, string word) => Around(text, folded.IndexOf(word, StringComparison.Ordinal), word.Length);
    internal static string Around(string text, int at, int length)
    {
        int a = text.LastIndexOf('\n', at) + 1, b = text.IndexOf('\n', at); if (b < 0) b = text.Length;
        int from = Math.Max(a, at - 34), to = Math.Min(b, at + length + 60);
        return (from > a ? "…" : "") + text[from..to].Trim() + (to < b ? "…" : "");
    }

    const string Accented = "àáâãäåāăąçćĉċčďđèéêëēĕėęěĝğġģĥħìíîïĩīĭįıĵķĺļľŀłñńņňòóôõöøōŏőŕŗřśŝşšţťŧùúûüũūŭůűųŵýÿŷźżžæœß";
    const string Plain = "aaaaaaaaacccccddeeeeeeeeegggghhiiiiiiiiijklllllnnnnooooooooorrrsssstttuuuuuuuuuuwyyyzzzaos";
    static readonly char[] Table = MakeTable();
    static char[] MakeTable()
    {
        var t = new char[0x250];
        for (int i = 0; i < t.Length; i++) { char c = char.ToLowerInvariant((char)i); int k = Accented.IndexOf(c); t[i] = k >= 0 ? Plain[k] : c; }
        return t;
    }

    /// Lower case without accents. Always as long as the original, so places in one are places in the other.
    public static string Fold(string s) => string.Create(s.Length, s, static (to, from) =>
    {
        for (int i = 0; i < from.Length; i++) { char c = from[i]; to[i] = c < Table.Length ? Table[c] : char.ToLowerInvariant(c); }
    });
}
