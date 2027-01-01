using System.Text.Json.Serialization;

namespace IdeasBoard;

/// One film, put together from Letterboxd (what you did with it) and TMDB (what everyone thinks of it).
public sealed class Film
{
    public string Title { get; set; } = "";
    public int? Year { get; set; }
    public int? TmdbId { get; set; }
    /// Set instead of TmdbId for a TV series. TMDB numbers films and series separately.
    public int? TmdbSeriesId { get; set; }
    /// From an export: a short boxd.it address. From the feed: the film's page, until an export is read.
    public string? LetterboxdUrl { get; set; }

    public bool OnWatchlist { get; set; }
    public DateOnly? AddedToWatchlist { get; set; }
    /// A change made on the board that Letterboxd does not know yet: true for put on the watchlist, false for taken off.
    public bool? WatchlistHere { get; set; }
    public bool Watched { get; set; }
    public DateOnly? LastWatched { get; set; }
    public bool Liked { get; set; }
    /// Your rating, 0.5 to 5 stars.
    public double? MyRating { get; set; }
    public DateOnly? RatedOn { get; set; }

    /// TMDB score, 0 to 10. Null when nobody has voted yet.
    public double? GeneralRating { get; set; }
    public int Votes { get; set; }
    public string? PosterUrl { get; set; }
    public string? Overview { get; set; }
    public DateTimeOffset? GeneralCheckedAt { get; set; }
}

/// Anything the person should be told in plain words. Message is safe to show as it is.
public sealed class ConnectionException(string message, Exception? inner = null) : Exception(message, inner);

/// Every film the board knows about. Save it with FilmJson, apart from board.json.
public sealed class FilmLibrary
{
    public int Version { get; set; } = 1;
    public string? LetterboxdName { get; set; }
    public DateTimeOffset? ExportReadAt { get; set; }
    public DateTimeOffset? FeedReadAt { get; set; }
    /// When the newest diary entry seen so far was published.
    public DateTimeOffset? NewestEntry { get; set; }
    /// True when the feed was too short to show everything: only a new export can fill the gap.
    public bool MissingHistory { get; set; }
    public List<Film> Films { get; set; } = new();

    /// How many diary entries a full feed holds.
    public const int FullFeed = 10;

    [JsonIgnore] public IEnumerable<Film> Watchlist => Films.Where(f => f.OnWatchlist);
    /// Films whose watchlist change still has to be made on Letterboxd, by hand: it takes no changes from other apps.
    [JsonIgnore] public IEnumerable<Film> NotOnLetterboxdYet => Films.Where(f => f.WatchlistHere != null);
    [JsonIgnore] public IEnumerable<Film> Watched => Films.Where(f => f.Watched);

    public Film? Find(int tmdbId) => Films.Find(f => f.TmdbId == tmdbId);
    public Film? FindSeries(int tmdbSeriesId) => Films.Find(f => f.TmdbSeriesId == tmdbSeriesId);
    public Film? Find(string title, int? year) => Films.Find(f => f.Year == year && Same(f.Title, title));

    /// Adds what an export says. The export's watchlist replaces the old one, because it is
    /// always complete; nothing else is ever taken away.
    public void Merge(LetterboxdExport export)
    {
        if (export.Watchlist is { } list)
        {
            var here = Films.Where(f => f.WatchlistHere != null).Select(f => (Film: f, On: f.WatchlistHere == true, Day: f.AddedToWatchlist)).ToList();
            foreach (var f in Films) { f.OnWatchlist = false; f.AddedToWatchlist = null; }
            foreach (var r in list) { var f = GetFilm(r); f.OnWatchlist = true; f.AddedToWatchlist = r.Date; }
            // Changes made on the board stay until Letterboxd says the same.
            foreach (var (f, on, day) in here)
                if (f.OnWatchlist == on) f.WatchlistHere = null;
                else { f.OnWatchlist = on; f.AddedToWatchlist = on ? day : null; }
        }
        foreach (var r in export.Watched) GetFilm(r).Watched = true;
        foreach (var r in export.Liked) GetFilm(r).Liked = true;
        foreach (var r in export.Ratings)
        {
            var f = GetFilm(r);
            f.Watched = true;
            Rate(f, r.Rating, r.Date);
        }
        foreach (var r in export.Diary)
        {
            // A diary row links to the diary entry, not to the film.
            var f = GetFilm(r with { Url = null });
            Watch(f, r.WatchedOn ?? r.Date);
            Rate(f, r.Rating, r.Date);
        }
        ExportReadAt = DateTimeOffset.Now;
        if (export.Watched.Count > 0 || export.Diary.Count > 0) MissingHistory = false;
    }

    /// Adds what the public diary feed says. Returns the films that are new or changed.
    public List<Film> Merge(IEnumerable<FeedEntry> entries)
    {
        var feed = entries.ToList();
        // A full feed whose oldest entry is newer than all we knew may have pushed others out.
        var known = NewestEntry > ExportReadAt || ExportReadAt == null ? NewestEntry : ExportReadAt;
        if (feed.Count >= FullFeed && (ExportReadAt == null && NewestEntry == null || feed.Min(e => e.Published) > known)) MissingHistory = true;
        if (feed.Count > 0 && !(NewestEntry > feed.Max(e => e.Published))) NewestEntry = feed.Max(e => e.Published);
        var changed = new List<Film>();
        foreach (var e in feed.OrderBy(e => e.Published))
        {
            var day = DateOnly.FromDateTime(e.Published.Date);
            var f = (e.TmdbId is { } id ? Find(id) : e.TmdbSeriesId is { } tv ? FindSeries(tv) : null)
                ?? Films.Find(x => x.TmdbId == null && x.TmdbSeriesId == null && x.Year == e.Year && Same(x.Title, e.Title));
            bool isNew = f == null;
            if (f == null) Films.Add(f = new Film { Title = e.Title, Year = e.Year });
            var before = (f.TmdbId, f.TmdbSeriesId, f.LetterboxdUrl, f.OnWatchlist, f.Watched, f.LastWatched, f.Liked, f.MyRating);
            f.TmdbId ??= e.TmdbId;
            f.TmdbSeriesId ??= e.TmdbSeriesId;
            f.LetterboxdUrl ??= e.FilmUrl;
            f.PosterUrl ??= e.PosterUrl;
            Watch(f, e.WatchedOn ?? day);
            Rate(f, e.Rating, day);
            f.Liked |= e.Liked;
            // Logging a film takes it off the watchlist, unless it was put there again afterwards.
            if (f.OnWatchlist && !(f.AddedToWatchlist > day)) { f.OnWatchlist = false; f.AddedToWatchlist = null; f.WatchlistHere = null; }
            if ((isNew || before != (f.TmdbId, f.TmdbSeriesId, f.LetterboxdUrl, f.OnWatchlist, f.Watched, f.LastWatched, f.Liked, f.MyRating)) && !changed.Contains(f))
                changed.Add(f);
        }
        FeedReadAt = DateTimeOffset.Now;
        return changed;
    }

    /// Puts a film on the watchlist or takes it off, on the board only.
    public void SetWatchlist(Film f, bool on)
    {
        if (!Films.Contains(f)) Films.Add(f);
        if (f.OnWatchlist == on) return;
        f.OnWatchlist = on; f.AddedToWatchlist = on ? DateOnly.FromDateTime(DateTime.Today) : null;
        f.WatchlistHere = f.WatchlistHere == null ? on : null; // changing it back leaves nothing to do
    }

    static void Watch(Film f, DateOnly? on)
    {
        f.Watched = true;
        if (on != null && (f.LastWatched == null || on > f.LastWatched)) f.LastWatched = on;
    }

    /// The newest rating wins. An entry without a rating never removes one.
    static void Rate(Film f, double? rating, DateOnly? on)
    {
        if (rating == null || (f.MyRating != null && f.RatedOn > (on ?? DateOnly.MinValue))) return;
        f.MyRating = rating; f.RatedOn = on;
    }

    Film GetFilm(ExportRow r)
    {
        var f = r.Url == null ? null : Films.Find(x => x.LetterboxdUrl == r.Url);
        // Two films can share a name and a year, so a known, different address means a different film.
        f ??= Films.Find(x => x.Year == r.Year && Same(x.Title, r.Title) && (r.Url == null || x.LetterboxdUrl == null || IsPage(x.LetterboxdUrl)));
        if (f == null) Films.Add(f = new Film { Title = r.Title, Year = r.Year });
        // The export's address is what tells films apart in the next export, so it replaces one from the feed.
        if (r.Url != null && (f.LetterboxdUrl == null || IsPage(f.LetterboxdUrl))) f.LetterboxdUrl = r.Url;
        return f;
    }

    static bool IsPage(string url) => url.StartsWith("https://letterboxd.com/film/", StringComparison.Ordinal);

    static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}

[JsonSourceGenerationOptions(WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(FilmLibrary))]
public partial class FilmJson : JsonSerializerContext { }
