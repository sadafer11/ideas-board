namespace IdeasBoard;

/// Which apps are on. One that needs an account is on once it is connected; the others are on from the start.
/// Turned off, an app keeps its connection and its cards, but has no buttons and is not read.
public static class AddIns
{
    public const string Letterboxd = "Letterboxd", Tmdb = "TMDB", Trakt = "Trakt", Goodreads = "Goodreads", Books = "Books", Steam = "Steam", YouTube = "YouTube", Spotify = "Spotify", Folders = "Folders", Calendar = "Google Calendar", Todoist = "Todoist", Notion = "Notion", GitHub = "GitHub", Figma = "Figma";

    public static bool NeedsNoAccount(string app) => app is Books or YouTube or Folders or GitHub;
    public static bool Connected(string app) => app switch
    {
        Letterboxd => Films.Library.Films.Count > 0, Tmdb => Films.HasKey, Goodreads => IdeasBoard.Books.Library.Books.Count > 0, Calendar => Calendars.Count > 0,
        Trakt => Sets.From(Sets.Trakt).Any(), Steam => Sets.From(Sets.Steam).Any(), Spotify => Sets.HasSpotify, Notion => Sets.From(Sets.Notion).Any(),
        Todoist => Secrets.Has("todoist"), Figma => Secrets.Has("figma"), _ => true,
    };
    static bool Off(string app) => Settings.Now.TurnedOff.Contains(app);
    public static bool On(string app) => !Off(app) && Connected(app);
    public static void Turn(string app, bool on) { Settings.Now.TurnedOff.Remove(app); if (!on) Settings.Now.TurnedOff.Add(app); }
    /// The add-in that a thing on the board needs and that is turned off, or null when the thing works as always. One that was never connected locks nothing.
    public static string? Locked(Note n)
    {
        if (Settings.Now.TurnedOff.Count == 0) return null;
        // Any of these will do: a film found with TMDB and one from Letterboxd are the same kind of card.
        static string? Either(string a, string b) => On(a) || On(b) ? null : Off(a) ? a : Off(b) ? b : null;
        static string? One(string app) => Off(app) ? app : null;
        if (n.Shelf?.Of is { } of)
        {
            if (of.StartsWith(BoardView.TodoList, StringComparison.Ordinal)) return One(Todoist);
            if (of == Calendars.Card) return n.IsProject ? null : One(Calendar);
            // A project that holds the albums of an app can hold the person's own things too, so it stays open.
            if (n.Album != null) return of.StartsWith(Sets.Mark, StringComparison.Ordinal) ? One(Sets.NameOf(of[Sets.Mark.Length..].Split(':')[0])) : of is Films.Watched or Films.Watchlist ? One(Letterboxd) : of is IdeasBoard.Books.Read or IdeasBoard.Books.Now or IdeasBoard.Books.Want or IdeasBoard.Books.Own ? One(Goodreads) : null;
        }
        if (n.Album != null || n.IsProject) return null;
        if (n.Film != null) return Either(Letterboxd, Tmdb);
        if (n.Book != null) return Either(Books, Goodreads);
        if (n.Thing is { } thing) return One(Sets.NameOf(thing.Of));
        if (n.Kind != ElementKind.Link || n.Url is not { } url) return null;
        if (n.Repo != null) return One(GitHub);
        return Site(url) is { } app && (app != Figma || n.Media != null) ? One(app) : null;
    }
    /// The add-in that plays or shows an address.
    public static string? Site(string? url) => Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var u) ? u.Host.ToLowerInvariant() switch
    {
        "open.spotify.com" => Spotify, "youtu.be" or "youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com" or "www.youtube-nocookie.com" => YouTube, "figma.com" or "www.figma.com" => Figma, _ => null,
    } : null;

    /// Whether what came from this app is still read.
    public static bool Reads(string of) => !Off(Sets.NameOf(of));
}
