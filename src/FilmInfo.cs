namespace IdeasBoard;

/// What a film card stores on its note, beside Url, Title and the poster in Media.
public sealed class FilmInfo
{
    public int? Year { get; set; }
    public int? TmdbId { get; set; }
    /// Set instead of TmdbId for a TV series.
    public int? TmdbSeriesId { get; set; }
    /// TMDB score, 0 to 10. Null when nobody has voted yet.
    public double? Rating { get; set; }
    public int RatingCount { get; set; }
    /// Your Letterboxd rating, 0.5 to 5 stars.
    public double? MyRating { get; set; }
    public bool Watched { get; set; }
    public DateOnly? WatchedOn { get; set; }
    public bool OnWatchlist { get; set; }

    public static FilmInfo From(Film f) => new()
    {
        Year = f.Year, TmdbId = f.TmdbId, TmdbSeriesId = f.TmdbSeriesId, Rating = f.GeneralRating, RatingCount = f.Votes,
        MyRating = f.MyRating, Watched = f.Watched, WatchedOn = f.LastWatched, OnWatchlist = f.OnWatchlist,
    };

    /// For a search result. Pass what the library already knows, so the card shows if you have seen it.
    public static FilmInfo From(FoundFilm f, Film? known) => new()
    {
        Year = f.Year, TmdbId = f.TmdbId, Rating = f.GeneralRating, RatingCount = f.Votes,
        MyRating = known?.MyRating, Watched = known?.Watched ?? false, WatchedOn = known?.LastWatched, OnWatchlist = known?.OnWatchlist ?? false,
    };
}

public static class Connection
{
    /// Runs a call without throwing. Problem is a plain sentence to show to the person.
    /// Cancelling gives neither a value nor a problem.
    public static async Task<(T? Value, string? Problem)> Try<T>(Func<Task<T>> call)
    {
        try { return (await call(), null); }
        catch (ConnectionException e) { return (default, e.Message); }
        catch (OperationCanceledException) { return (default, null); }
    }
}
