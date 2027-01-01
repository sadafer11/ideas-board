using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace IdeasBoard;

public sealed record ExportRow(string Title, int? Year, string? Url, DateOnly? Date, double? Rating, DateOnly? WatchedOn);

/// Reads the zip you get from Letterboxd under Settings, Data, Export your data.
public sealed class LetterboxdExport
{
    const long MaxFile = 64L << 20;

    /// Null when the zip has no watchlist file, which is not the same as an empty watchlist.
    public List<ExportRow>? Watchlist { get; private set; }
    public List<ExportRow> Watched { get; private set; } = new();
    public List<ExportRow> Ratings { get; private set; } = new();
    public List<ExportRow> Diary { get; private set; } = new();
    public List<ExportRow> Liked { get; private set; } = new();

    public static LetterboxdExport Read(string path)
    {
        try { using var s = File.OpenRead(path); return Read(s); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new ConnectionException("That file could not be opened.", e); }
    }

    public static LetterboxdExport Read(Stream zip)
    {
        try
        {
            using var z = new ZipArchive(zip, ZipArchiveMode.Read);
            var all = z.Entries.Select(e => (Entry: e, Path: e.FullName.Replace('\\', '/').ToLowerInvariant())).ToList();
            // Files can sit in one folder inside the zip. The export also has "deleted" and "orphaned"
            // folders with files of the same names; those must not be read.
            string? root = new[] { "watched.csv", "watchlist.csv", "ratings.csv", "diary.csv" }
                .SelectMany(n => all.Where(e => e.Path == n || e.Path.EndsWith("/" + n)).Select(e => e.Path[..^n.Length]))
                .Where(p => !p.Split('/').Any(x => x is "deleted" or "orphaned"))
                .OrderBy(p => p.Length).FirstOrDefault();
            if (root == null) throw new ConnectionException("This zip does not look like a Letterboxd export. It has no watched, watchlist, ratings or diary file in it.");

            List<ExportRow>? Get(string name)
            {
                var e = all.Find(x => x.Path == root + name).Entry;
                return e == null ? null : Rows(e, name);
            }
            return new LetterboxdExport
            {
                Watchlist = Get("watchlist.csv"),
                Watched = Get("watched.csv") ?? new(),
                Ratings = Get("ratings.csv") ?? new(),
                Diary = Get("diary.csv") ?? new(),
                Liked = Get("likes/films.csv") ?? new(),
            };
        }
        catch (InvalidDataException e) { throw new ConnectionException("This is not a zip file, or it is damaged. Pick the zip exactly as Letterboxd gave it to you.", e); }
    }

    static List<ExportRow> Rows(ZipArchiveEntry entry, string name)
    {
        if (entry.Length > MaxFile) throw new ConnectionException($"{name} in this export is too large to read.");
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        using var rows = Csv.Read(reader).GetEnumerator();
        var result = new List<ExportRow>();
        if (!rows.MoveNext()) return result;
        var head = rows.Current.Select(h => h.Trim().ToLowerInvariant()).ToList();
        int title = head.IndexOf("name"), year = head.IndexOf("year"), url = head.IndexOf("letterboxd uri"),
            date = head.IndexOf("date"), rating = head.IndexOf("rating"), watched = head.IndexOf("watched date");
        if (title < 0) throw new ConnectionException($"{name} in this export has no Name column, so its films could not be read.");
        while (rows.MoveNext())
        {
            var r = rows.Current;
            string? At(int i) => i >= 0 && i < r.Count && r[i].Trim() is { Length: > 0 } s ? s : null;
            if (At(title) is not { } t) continue;
            result.Add(new ExportRow(t, int.TryParse(At(year), NumberStyles.None, CultureInfo.InvariantCulture, out var y) ? y : null,
                At(url), Parse.Day(At(date)), Parse.Stars(At(rating)), Parse.Day(At(watched))));
        }
        return result;
    }
}

static class Parse
{
    public static DateOnly? Day(string? s) =>
        DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    public static double? Stars(string? s) =>
        double.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) && v is >= 0.5 and <= 5 ? v : null;
}

/// Comma separated text with quotes, doubled quotes and line breaks inside quotes.
static class Csv
{
    public static IEnumerable<List<string>> Read(TextReader r)
    {
        var row = new List<string>(); var cell = new StringBuilder(); bool quoted = false, any = false;
        for (int c; (c = r.Read()) >= 0;)
        {
            any = true;
            if (quoted)
            {
                if (c != '"') cell.Append((char)c);
                else if (r.Peek() == '"') { r.Read(); cell.Append('"'); }
                else quoted = false;
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n') { row.Add(cell.ToString()); cell.Clear(); yield return row; row = new(); any = false; }
            else if (c != '\r') cell.Append((char)c);
        }
        if (any) { row.Add(cell.ToString()); yield return row; }
    }
}
