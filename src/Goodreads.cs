using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace IdeasBoard;

public enum BookShelf { None, ToRead, Reading, Read }

/// One book, from a Goodreads export or from book search.
public sealed class Book
{
    public string Title { get; set; } = "";
    public string? Author { get; set; }
    public int? Year { get; set; }
    public string? GoodreadsId { get; set; }
    public string? Isbn { get; set; }
    public int? Pages { get; set; }
    public BookShelf Shelf { get; set; }
    /// Shelves the person made. When Shelf is None, one of them is where the book sits.
    public List<string> OwnShelves { get; set; } = new();
    /// Your rating, 1 to 5 stars.
    public int? MyRating { get; set; }
    /// Goodreads average, 0 to 5, as it was when the export was made.
    public double? AverageRating { get; set; }
    public DateOnly? Added { get; set; }
    public DateOnly? Finished { get; set; }
    public string? CoverUrl { get; set; }
    /// When a cover was last looked for, so that books without one are not asked for again and again.
    public DateTimeOffset? CoverCheckedAt { get; set; }

    [JsonIgnore] public string? Url => GoodreadsId == null ? null : "https://www.goodreads.com/book/show/" + GoodreadsId;
}

/// Every book the board knows about. Save it with BookJson, apart from board.json.
public sealed class BookLibrary
{
    public int Version { get; set; } = 1;
    public DateTimeOffset? ExportReadAt { get; set; }
    public List<Book> Books { get; set; } = new();

    public IEnumerable<Book> On(BookShelf shelf) => Books.Where(b => b.Shelf == shelf);

    /// An export is always complete, so it replaces the list. Covers already found are kept.
    /// Returns how many books are new.
    public int Merge(List<Book> export)
    {
        var old = Books.Where(b => b.GoodreadsId != null).GroupBy(b => b.GoodreadsId!).ToDictionary(g => g.Key, g => g.First());
        int added = 0;
        foreach (var b in export)
            if (b.GoodreadsId != null && old.TryGetValue(b.GoodreadsId, out var o)) { b.CoverUrl ??= o.CoverUrl; b.CoverCheckedAt ??= o.CoverCheckedAt; }
            else added++;
        Books = export;
        ExportReadAt = DateTimeOffset.Now;
        return added;
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, UseStringEnumConverter = true)]
[JsonSerializable(typeof(BookLibrary))]
public partial class BookJson : JsonSerializerContext { }

/// Reads the file from Goodreads, My Books, Import and export, Export Library.
public static class GoodreadsExport
{
    public static List<Book> Read(string path)
    {
        try
        {
            if (new FileInfo(path).Length > 64L << 20) throw new ConnectionException("This file is too large to be a Goodreads export.");
            using var r = new StreamReader(path, Encoding.UTF8);
            return Read(r);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new ConnectionException("That file could not be opened.", e); }
    }

    public static List<Book> Read(TextReader text)
    {
        using var rows = Csv.Read(text).GetEnumerator();
        var head = rows.MoveNext() ? rows.Current.Select(h => h.Trim()).ToList() : new();
        if (!head.Contains("Title") || !head.Contains("Exclusive Shelf")) throw new ConnectionException("This does not look like a Goodreads export. Pick the file exactly as Goodreads gave it to you.");
        var books = new List<Book>();
        while (rows.MoveNext())
        {
            var row = rows.Current;
            string? At(string name) => head.IndexOf(name) is >= 0 and var i && i < row.Count && row[i].Trim() is { Length: > 0 } s ? s : null;
            if (At("Title") is not { } title) continue;
            var shelf = At("Exclusive Shelf");
            var b = new Book
            {
                Title = title, Author = Spaces(At("Author")), GoodreadsId = At("Book Id"),
                Year = Whole(At("Original Publication Year")) ?? Whole(At("Year Published")),
                Isbn = Digits(At("ISBN13")) ?? Digits(At("ISBN")), Pages = Whole(At("Number of Pages")),
                Shelf = shelf switch { "to-read" => BookShelf.ToRead, "currently-reading" => BookShelf.Reading, "read" => BookShelf.Read, _ => BookShelf.None },
                MyRating = Whole(At("My Rating")) is >= 1 and <= 5 and var mine ? mine : null, // 0 means not rated
                AverageRating = double.TryParse(At("Average Rating"), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var a) && a is > 0 and <= 5 ? a : null,
                Added = Day(At("Date Added")), Finished = Day(At("Date Read")),
            };
            b.OwnShelves = (At("Bookshelves") ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Append(shelf ?? "").Where(s => s is not ("" or "to-read" or "currently-reading" or "read")).Distinct().ToList();
            books.Add(b);
        }
        return books;
    }

    static int? Whole(string? s) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : null;
    static string? Spaces(string? s) => s == null ? null : string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    // Goodreads writes these as ="9780385533225" so that spreadsheets leave them alone.
    static string? Digits(string? s) => s == null ? null : new string(s.Where(c => char.IsAsciiDigit(c) || c is 'X' or 'x').ToArray()) is { Length: 10 or 13 } d ? d.ToUpperInvariant() : null;
    static DateOnly? Day(string? s) => DateOnly.TryParseExact(s, ["yyyy/MM/dd", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
}

/// Book search and covers from Open Library. No key. Ask one thing at a time: it allows about one request a second.
/// It asks for a link back, so show "Covers from Open Library" on the Connections page.
public sealed partial class OpenLibrary(HttpClient http)
{
    const string Pictures = "https://covers.openlibrary.org/b/";
    [GeneratedRegex(@"\s*[\(:].*$")] private static partial Regex Extra();

    public async Task<List<Book>> Search(string words, CancellationToken stop = default) =>
        string.IsNullOrWhiteSpace(words) ? new() : await Ask("q=" + Uri.EscapeDataString(words.Trim()), 20, stop);

    /// Looks for a cover: this edition first, then any edition of the same book. False when there is none.
    public async Task<bool> FillCover(Book b, CancellationToken stop = default)
    {
        string? found = null;
        if (b.Isbn != null)
        {
            var url = Pictures + "isbn/" + b.Isbn + "-L.jpg?default=false";
            using var answer = await Send(url, stop);
            if (answer.IsSuccessStatusCode) found = url;
            else if (answer.StatusCode != System.Net.HttpStatusCode.NotFound) throw Trouble(answer);
        }
        if (found == null)
        {
            // Goodreads puts the series in the title, as in "Dune (Dune, #1)".
            var title = Extra().Replace(b.Title, ""); if (title == "") title = b.Title;
            var q = "title=" + Uri.EscapeDataString(title) + (b.Author == null ? "" : "&author=" + Uri.EscapeDataString(b.Author));
            found = (await Ask(q, 5, stop)).Find(x => x.CoverUrl != null)?.CoverUrl;
        }
        b.CoverCheckedAt = DateTimeOffset.Now;
        if (found != null) b.CoverUrl = found;
        return found != null;
    }

    async Task<List<Book>> Ask(string query, int most, CancellationToken stop)
    {
        using var answer = await Send($"https://openlibrary.org/search.json?{query}&limit={most}&fields=key,title,author_name,first_publish_year,cover_i", stop);
        if (!answer.IsSuccessStatusCode) throw Trouble(answer);
        try
        {
            using var doc = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(stop));
            var books = new List<Book>();
            if (doc.RootElement.TryGetProperty("docs", out var docs))
                foreach (var d in docs.EnumerateArray())
                {
                    int? Number(string n) => d.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;
                    if (!d.TryGetProperty("title", out var t) || t.GetString() is not { Length: > 0 } title) continue;
                    books.Add(new Book
                    {
                        Title = title, Year = Number("first_publish_year"),
                        Author = d.TryGetProperty("author_name", out var a) && a.ValueKind == JsonValueKind.Array && a.GetArrayLength() > 0 ? a[0].GetString() : null,
                        CoverUrl = Number("cover_i") is > 0 and var c ? $"{Pictures}id/{c}-L.jpg?default=false" : null,
                    });
                }
            return books;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { throw new ConnectionException("Open Library sent something unreadable. Try again later.", e); }
    }

    async Task<HttpResponseMessage> Send(string url, CancellationToken stop)
    {
        try
        {
            using var ask = new HttpRequestMessage(HttpMethod.Get, url);
            ask.Headers.UserAgent.ParseAdd("IdeasBoard/1.0");
            return await http.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, stop);
        }
        catch (HttpRequestException e) { throw new ConnectionException("Open Library could not be reached. Check your internet connection.", e); }
        catch (TaskCanceledException e) when (!stop.IsCancellationRequested) { throw new ConnectionException("Open Library took too long to answer. Try again later.", e); }
    }

    static ConnectionException Trouble(HttpResponseMessage a) => new((int)a.StatusCode is 403 or 429
        ? "Open Library asks us to slow down. The remaining covers will come later." : $"Open Library did not answer properly (error {(int)a.StatusCode}). Try again later.");
}
