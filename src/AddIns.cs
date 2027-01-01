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
    /// Whether what came from this app is still read.
    public static bool Reads(string of) => !Off(Sets.NameOf(of));
}
