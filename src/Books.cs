using System.Text.Json;
using System.Text.Json.Serialization;

namespace IdeasBoard;

/// What a book card stores on its note, beside Url, Title and the cover in Media. The author is the note's text.
public sealed class BookInfo
{
    public string? GoodreadsId { get; set; }
    public string? Author { get; set; }
    public int? Year { get; set; }
    /// Your rating, 1 to 5 stars.
    public int? MyRating { get; set; }
    /// The average on Goodreads, 0 to 5.
    public double? Average { get; set; }
    public BookShelf Shelf { get; set; }
    public DateOnly? Finished { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Isbn { get; set; }
    public static BookInfo From(Book b) => new() { GoodreadsId = b.GoodreadsId, Author = b.Author, Year = b.Year, MyRating = b.MyRating, Average = b.AverageRating, Shelf = b.Shelf, Finished = b.Finished, Isbn = b.Isbn };
    public bool Same(BookInfo o) => (GoodreadsId, Author, Year, MyRating, Average, Shelf, Finished, Isbn) == (o.GoodreadsId, o.Author, o.Year, o.MyRating, o.Average, o.Shelf, o.Finished, o.Isbn);
}

/// The books the board knows about, kept in books.json. They come from a Goodreads export, the covers from Open Library.
public static class Books
{
    public const string Group = "books", Read = "books-read", Now = "books-now", Want = "books-want", Own = "books-own";
    public static readonly (string Of, string Title, int Color, string By, BookShelf Shelf)[] Shelves =
        [(Read, "Read", 7, "year", BookShelf.Read), (Now, "Reading now", 2, "", BookShelf.Reading), (Want, "To read", 4, "", BookShelf.ToRead), (Own, "Other shelves", 9, "", BookShelf.None)];

    static string FilePath => Path.Combine(Store.Folder, "books.json");
    public static BookLibrary Library { get; private set; } = new();
    public static readonly OpenLibrary Covers = new(Films.Http);
    static bool _changed;

    public static void Load()
    {
        Library = new(); _changed = false; if (!File.Exists(FilePath)) return;
        try { Library = JsonSerializer.Deserialize(File.ReadAllText(FilePath), BookJson.Default.BookLibrary) ?? new(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        { try { File.Copy(FilePath, FilePath + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unreadable", true); } catch (IOException) { } }
    }
    public static void Touch() => _changed = true;
    public static void Save()
    {
        if (!_changed) return; Directory.CreateDirectory(Store.Folder); var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(Library, BookJson.Default.BookLibrary)); File.Move(tmp, FilePath, true); _changed = false;
    }

    public static bool IsExport(string path) => Path.GetFileName(path) is { } n && n.StartsWith("goodreads", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
    public static async Task<string?> Import(string path)
    {
        var (list, problem) = await Connection.Try(() => Task.Run(() => GoodreadsExport.Read(path)));
        if (list == null) return problem ?? "That file could not be read.";
        Library.Merge(list); _changed = true; return null;
    }
    public static void Forget() { Library = new(); _changed = true; }

    public static string KeyOf(Book b) => b.GoodreadsId ?? IdeasBoard.Search.Fold(b.Title + "|" + b.Author);
    public static Book? Of(Note n) => n.Book is not { } i ? null : i.GoodreadsId != null ? Library.Books.Find(b => b.GoodreadsId == i.GoodreadsId) : Library.Books.Find(b => b.Title == n.Title && b.Author == i.Author);

    public static Note Card(Book b)
    {
        var n = new Note { Kind = ElementKind.Link, Title = b.Title, Body = b.Author ?? "", W = 180, CoverShape = 1.5, Book = BookInfo.From(b), Url = b.Url ?? "https://www.goodreads.com/search?q=" + Uri.EscapeDataString(b.Title + " " + b.Author) };
        if (b.CoverUrl != null && Films.Kept(b.CoverUrl) is { } k) { n.Media = k.File; n.MediaW = k.W; n.MediaH = k.H; }
        return n;
    }
}
