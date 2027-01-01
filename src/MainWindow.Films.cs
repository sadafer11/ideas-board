using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Films: finding them, their posters, the Letterboxd shelves, and the page in settings that connects all this.
public sealed partial class MainWindow
{
    const string TmdbLogo = "M6.62 12a2.291 2.291 0 0 1 2.292-2.295h-.013A2.291 2.291 0 0 1 11.189 12a2.291 2.291 0 0 1-2.29 2.291h.013A2.291 2.291 0 0 1 6.62 12zm10.72-4.062h4.266a2.291 2.291 0 0 0 2.29-2.291 2.291 2.291 0 0 0-2.29-2.296H17.34a2.291 2.291 0 0 0-2.291 2.296 2.291 2.291 0 0 0 2.29 2.29zM2.688 20.645h8.285a2.291 2.291 0 0 0 2.291-2.292 2.291 2.291 0 0 0-2.29-2.295H2.687a2.291 2.291 0 0 0-2.291 2.295 2.291 2.291 0 0 0 2.29 2.292zm10.881-6.354h.81l1.894-4.586H15.19l-1.154 3.008h-.013l-1.135-3.008h-1.154zm4.208 0h1.011V9.705h-1.011zm2.878 0h3.235v-.93h-2.223v-.933h1.99v-.934h-1.99v-.855h2.107v-.934h-3.112zM1.31 7.941h1.01V4.247h1.31v-.895H0v.895h1.31zm3.747 0h1.011V5.959h1.958v1.984h1.011v-4.59h-1.01v1.711H6.061V3.351H5.057zm5.348 0h3.242v-.933H11.41v-.934h1.99v-.933h-1.99v-.856h2.107v-.934h-3.112zM.162 14.296h1.005v-3.52h.013l1.167 3.52h.765l1.206-3.52h.013v3.52h1.011v-4.59H3.82L2.755 12.7h-.013L1.686 9.705H.156zm14.534 6.353h1.641a3.188 3.188 0 0 0 .98-.149 2.531 2.531 0 0 0 .824-.437 2.123 2.123 0 0 0 .567-.713 2.193 2.193 0 0 0 .223-.983 2.399 2.399 0 0 0-.218-1.07 1.958 1.958 0 0 0-.586-.716 2.405 2.405 0 0 0-.873-.392 4.349 4.349 0 0 0-1.046-.13h-1.519zm1.013-3.656h.596a2.26 2.26 0 0 1 .606.08 1.514 1.514 0 0 1 .503.244 1.167 1.167 0 0 1 .34.412 1.28 1.28 0 0 1 .13.587 1.546 1.546 0 0 1-.13.658 1.127 1.127 0 0 1-.347.433 1.41 1.41 0 0 1-.518.238 2.797 2.797 0 0 1-.649.07h-.538zm4.686 3.656h1.88a2.997 2.997 0 0 0 .613-.064 1.735 1.735 0 0 0 .554-.214 1.221 1.221 0 0 0 .402-.39 1.105 1.105 0 0 0 .155-.606 1.188 1.188 0 0 0-.071-.415 1.01 1.01 0 0 0-.204-.34 1.087 1.087 0 0 0-.317-.24 1.297 1.297 0 0 0-.413-.13v-.012a1.203 1.203 0 0 0 .575-.366.962.962 0 0 0 .216-.648 1.081 1.081 0 0 0-.149-.603 1.022 1.022 0 0 0-.389-.354 1.673 1.673 0 0 0-.54-.169 4.463 4.463 0 0 0-.6-.041h-1.712zm1.011-3.734h.687a1.4 1.4 0 0 1 .24.022.748.748 0 0 1 .22.075.432.432 0 0 1 .16.147.418.418 0 0 1 .061.236.47.47 0 0 1-.055.233.433.433 0 0 1-.146.156.62.62 0 0 1-.204.084 1.058 1.058 0 0 1-.23.026h-.745zm0 1.835h.765a1.96 1.96 0 0 1 .266.02 1.015 1.015 0 0 1 .26.07.519.519 0 0 1 .204.152.406.406 0 0 1 .08.26.481.481 0 0 1-.06.253.519.519 0 0 1-.16.168.62.62 0 0 1-.217.09 1.155 1.155 0 0 1-.237.027H21.4z";

    // ---------- posters for cards in view ----------

    readonly Stack<string> _posterWanted = new(); readonly HashSet<string> _posterAsked = new(); int _posterWork; DateTime _posterPause;

    /// Posters can come in for minutes after an import. They are saved now and then, not one by one.
    readonly DispatcherTimer _late = new() { Interval = TimeSpan.FromSeconds(12) };

    void WantPoster(Note n)
    {
        if (!Settings.Now.LinkPreviews || DateTime.UtcNow < _posterPause || !_posterAsked.Add(n.Id)) return;
        // The newest wish first: that is what is on screen now.
        _posterWanted.Push(n.Id);
        if (_posterWork < 5) { _posterWork++; Dispatcher.UIThread.Post(FetchPosters); }
    }

    async void FetchPosters()
    {
        try
        {
            while (_posterWanted.TryPop(out var id))
            {
                if (_board.Root.Find(id) is not { Film: { } info } n) continue;
                var film = Films.Of(n) ?? new Film { Title = n.Title, Year = info.Year, TmdbId = info.TmdbId, TmdbSeriesId = info.TmdbSeriesId };
                if (Films.Tmdb is { } t && film.GeneralCheckedAt == null)
                {
                    var (_, problem) = await Connection.Try(() => t.Fill(film));
                    if (problem != null) { PausePosters(problem.Contains("key") ? problem : null); return; }
                    Films.Touch();
                }
                (string, double, double)? poster = null;
                if (film.PosterUrl is { } url)
                    try { poster = await Films.Poster(url); }
                    catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException) { PausePosters(null); return; }
                var now = FilmInfo.From(film);
                if (Films.Of(n) == null) { now.MyRating = info.MyRating; now.Watched = info.Watched; now.WatchedOn = info.WatchedOn; now.OnWatchlist = info.OnWatchlist; }
                _board.SetPoster(id, now, poster); _late.Start();
                if (poster != null) _posterAsked.Remove(id);   // undo can take the poster off the card again
            }
        }
        finally { _posterWork--; }
    }

    /// Without a connection, asking again waits a while.
    void PausePosters(string? tell) { _posterPause = DateTime.UtcNow.AddMinutes(2); _posterWanted.Clear(); _posterAsked.Clear(); if (tell != null) Tell(tell); }
    void AskPostersAgain() { _posterPause = default; _posterAsked.Clear(); _board.InvalidateVisual(); }

    // ---------- finding a film ----------

    static readonly Dictionary<string, Bitmap?> SmallPosters = new();
    string _filmsFor = ""; List<FoundFilm>? _filmsFound; string? _filmsProblem; CancellationTokenSource? _filmsStop;

    void ShowFilms() => ShowFilms(null);
    void ShowFilms(Point? at)
    {
        _filmsFor = ""; _filmsFound = null; _filmsProblem = null;
        ShowList("Find a film to put on the board", query => ListFilms(query.Trim(), at)); Where(1);
    }

    void ListFilms(string query, Point? at)
    {
        var words = Search.Words(query); var mine = AddIns.On(AddIns.Letterboxd) ? Films.Library.Films : [];
        void Put(Note card) { CloseSearch(); _board.AddElements([card], at ?? _board.FreeSpot(), true, at == null, at != null); }
        void Mine(Film f) => AddFilmRow(f.Title, words, f.Year, f.GeneralRating, f, f.PosterUrl, () => Put(Films.Card(f)));

        if (query.Length < 2)
        {
            _filmsStop?.Cancel(); _filmsFor = "";
            var next = mine.Where(f => f.OnWatchlist).OrderByDescending(f => f.AddedToWatchlist).Take(12).ToList();
            if (next.Count > 0) { Heading("On your watchlist"); foreach (var f in next) Mine(f); }
            var seen = mine.Where(f => f.Watched).OrderByDescending(f => f.LastWatched).Take(12).ToList();
            if (seen.Count > 0) { Heading("Last watched"); foreach (var f in seen) Mine(f); }
            if (Films.Tmdb == null) NeedsKey(); else if (mine.Count == 0) Heading("Type the name of a film");
            return;
        }

        var known = mine.Where(f => Search.Has(f.Title + " " + f.Year, words)).OrderByDescending(f => Search.Fold(f.Title).StartsWith(words.FirstOrDefault() ?? "", StringComparison.Ordinal)).ThenByDescending(f => f.LastWatched).Take(8).ToList();
        if (known.Count > 0) { Heading("In your Letterboxd"); foreach (var f in known) Mine(f); }
        if (Films.Tmdb == null) { if (known.Count == 0 && mine.Count > 0) Heading("Not in your Letterboxd"); NeedsKey(); return; }
        if (_filmsFor != query) { LookUp(query); }
        if (_filmsProblem != null) { Heading(_filmsProblem); return; }
        if (_filmsFound == null) { Heading("Looking on TMDB…"); return; }
        var others = _filmsFound.Where(f => Films.Known(f) is not { } k || !known.Contains(k)).Take(20).ToList();
        if (others.Count > 0) { Heading(known.Count > 0 ? "Other films" : "Films"); foreach (var f in others) AddFilmRow(f.Title, words, f.Year, f.GeneralRating, Films.Known(f), f.PosterUrl, () => Put(Films.Card(f))); }
        else if (known.Count == 0) Heading("No film by that name");
    }

    void NeedsKey() { Heading("To search every film, connect TMDB. It is free."); AddRow("settings", Marked("Open Connections", [], 15), null, null, "", () => { CloseSearch(); ShowConnections("TMDB"); }); }

    /// Waits until the typing stops, so that not every letter is a question to TMDB.
    async void LookUp(string query)
    {
        _filmsStop?.Cancel(); var stop = _filmsStop = new CancellationTokenSource(); _filmsFor = query; _filmsProblem = null; _filmsFound = null;
        try { await Task.Delay(280, stop.Token); } catch (OperationCanceledException) { return; }
        if (Films.Tmdb is not { } t) return;
        var (found, problem) = await Connection.Try(() => t.Search(query, null, stop.Token));
        if (stop.IsCancellationRequested || _list == null || !_search.IsVisible) return;
        _filmsFound = found ?? (problem == null ? null : []); _filmsProblem = problem; Refresh();
    }

    void AddFilmRow(string title, string[] words, int? year, double? score, Film? mine, string? poster, Action act)
    {
        var facts = new List<string>(); if (year != null) facts.Add(year.ToString()!); if (score is { } s) facts.Add("TMDB " + FormattableString.Invariant($"{s:0.0}"));
        if (mine?.MyRating is { } r) facts.Add("your rating " + r.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
        var picture = new Image { Stretch = Stretch.UniformToFill, Width = 36, Height = 54 };
        var frame = new Border { Width = 36, Height = 54, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb), ClipToBounds = true, Child = new Panel { Children = { new Icon("film", 15), picture } } }.Use(Border.BackgroundProperty, "IbGround");
        if (poster != null) ShowSmall(picture, poster);
        AddRow(frame, Marked(title, words, 15), null, string.Join(" · ", facts), mine == null ? "" : mine.Watched ? "Watched" : mine.OnWatchlist ? "On your watchlist" : "", act);
    }

    static async void ShowSmall(Image into, string url)
    {
        try { if (Settings.Now.LinkPreviews && await Films.Poster(url) is { } p) ShowSmallFile(into, p.File); }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException) { }
    }

    /// A small copy of a picture from the media folder, for lists.
    static async void ShowSmallFile(Image into, string file)
    {
        if (!SmallPosters.TryGetValue(file, out var b))
        {
            try { b = await Task.Run(() => { using var s = System.IO.File.OpenRead(System.IO.Path.Combine(Store.Media, file)); return Bitmap.DecodeToWidth(s, 108); }); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException) { return; }
            if (SmallPosters.Count > 300) SmallPosters.Clear();
            SmallPosters[file] = b;
        }
        into.Source = b;
    }

    // ---------- Letterboxd ----------

    bool _connecting; string _connectNote = "";

    /// True when the export was read.
    async Task<bool> ImportLetterboxd(string path)
    {
        if (_connecting) return false;
        _waiting?.Cancel();
        _connecting = true; _connectNote = "Reading your export…"; RefillConnections();
        var problem = await Films.Import(path);
        _connecting = false; _connectNote = "";
        if (problem != null) { Tell(problem); RefillConnections(); return false; } AddIns.Turn(AddIns.Letterboxd, true);
        _board.BeforeFill();
        int added = Shelve(true); _board.RefreshFilms(); SaveSoon(); RefillConnections();
        Tell(added == 0 ? "Your films and your watchlist are up to date." : Count(added, "film") + " added to your Films." + (Films.Tmdb == null ? " Connect TMDB in Settings, Connections to give them their posters." : ""), Films.Tmdb != null);
        if (_settings.IsVisible) ToggleSettings();
        if (_board.ShelfOf(Films.Group) is { } films) { if (!BoardView.Within(_board.Current, films)) _board.FlyTo(films); } else _board.FlyTo(_board.Root);
        return true;
    }

    /// New films go onto their shelf. Returns how many cards were added.
    int Shelve(bool make)
    {
        var all = Films.Keyed();
        if (all.Count > 0 && _board.ShelfOf(Films.Group) == null && (make || _board.Root.Children.Any(n => n.Shelf != null))) { if (!make) _board.BeforeFill(); _board.FilmsProject(); }
        _board.AlbumsOfFilms(); _board.SyncWatchlist();
        return _board.FillShelf(Films.Watched, "Watched", 7, all.Where(f => f.Film.Watched).OrderByDescending(f => f.Film.LastWatched), make)
             + _board.FillShelf(Films.Watchlist, "Watchlist", 4, all.Where(f => f.Film.OnWatchlist).OrderByDescending(f => f.Film.AddedToWatchlist), make);
    }

    async Task UpdateLetterboxd(string name, bool asked)
    {
        if (_connecting) return;
        _connecting = true; if (asked) { _connectNote = "Reading your diary…"; RefillConnections(); }
        var problem = await Films.UpdateDiary(name);
        _connecting = false; _connectNote = "";
        if (problem == null)
        {
            // Dragging or writing is not disturbed by new cards.
            while (_board.Busy || _editing != null) await Task.Delay(500);
            int added = Shelve(asked); _board.RefreshFilms(); SaveSoon();
            string news = added == 0 ? "Your diary is up to date." : Count(added, "film") + " added from your diary.";
            // Without this it looks as if the rest went missing.
            if (asked && Films.Library.MissingHistory) { Tell(news + $" Letterboxd only shares the {FilmLibrary.FullFeed} newest. Your export brings the older ones and your watchlist."); if (!_connections || !_settings.IsVisible) ShowConnections("Letterboxd"); }
            else if (asked) Tell(news, true);
        }
        else if (asked) Tell(problem);
        RefillConnections();
    }

    /// Once when the app starts, and again when it is still open a few hours later.
    readonly DispatcherTimer _diary = new() { Interval = TimeSpan.FromMinutes(20) };
    void StartFilms()
    {
        // Shelves from before version 0.9 lay loose on the main board.
        if (Films.Library.Films.Count > 0) Shelve(false);
        _board.PosterWanted += n => { if (BoardView.IsTile(n)) WantTile(n); else if (n.Thing != null || n.Film == null && n.Book == null) WantPicture(n); else if (n.Book != null) WantCover(n); else WantPoster(n); }; _board.RenewRequested += () => { if (Films.Library.ExportReadAt != null) RenewExport(); else ShowConnections("Letterboxd"); }; _late.Tick += (_, _) => { _late.Stop(); SaveSoon(); };
        void Look() { if (Settings.Now.LinkPreviews && AddIns.On(AddIns.Letterboxd) && Films.Library.LetterboxdName is { } name && !(Films.Library.FeedReadAt > DateTimeOffset.Now.AddHours(-6))) _ = UpdateLetterboxd(name, false); }
        _diary.Tick += (_, _) => Look(); _diary.Start(); Look();
    }

    async void PickExport()
    {
        var got = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose your Letterboxd export", FileTypeFilter = [new FilePickerFileType("Letterboxd export") { Patterns = ["*.zip"] }] });
        if (got.FirstOrDefault()?.TryGetLocalPath() is { } path) await ImportLetterboxd(path);
    }

    CancellationTokenSource? _waiting;
    /// Opens the export in the browser, and reads it when it lands in Downloads.
    async void RenewExport()
    {
        if (_waiting != null || _connecting) return;
        var folder = ExportWatcher.Downloads(); var before = ExportWatcher.Before(folder); var stop = _waiting = new CancellationTokenSource();
        Start(ExportWatcher.ExportPage); RefillConnections(); if (!_connections || !_settings.IsVisible) Tell("Your browser is getting your watchlist from Letterboxd. You need to be signed in there. It is read here as soon as it arrives."); string? path = null; bool stopped = false;
        try { path = await ExportWatcher.Wait(folder, before, TimeSpan.FromMinutes(4), stop.Token); } catch (OperationCanceledException) { stopped = true; }
        _waiting = null; RefillConnections();
        if (path != null) { while (_board.Busy || _editing != null) await Task.Delay(300); if (await ImportLetterboxd(path)) await Task.Run(() => Films.KeepExport(path)); }
        else if (!stopped) { Tell("No export arrived in your Downloads folder. Sign in to Letterboxd in your browser, then press Update watchlist again. If your browser saves files elsewhere, press “Open a zip” and pick it there."); if (!_connections || !_settings.IsVisible) ShowConnections(); }
    }

    /// Letterboxd takes no changes from other apps, so these are made there by hand.
    void ShowMatches() => ShowList("Change these on Letterboxd too", query =>
    {
        var words = Search.Words(query); Heading("Click one to open its page. The next watchlist update clears this list");
        foreach (var f in Films.Library.NotOnLetterboxdYet.Where(f => Search.Has(f.Title, words)).ToList()) AddFilmRow(f.Title, words, f.Year, f.GeneralRating, f, f.PosterUrl, () => Start(Films.Card(f).Url!));
    });

    void SetWatchlist(Note card, bool on)
    {
        var i = card.Film!; var f = Films.Of(card) ?? new Film { Title = card.Title, Year = i.Year, TmdbId = i.TmdbId, TmdbSeriesId = i.TmdbSeriesId, GeneralRating = i.Rating, LetterboxdUrl = card.Url };
        _board.BeforeFill(); Films.Library.SetWatchlist(f, on); Films.Touch(); if (on) _board.ForgetHad(f);
        Shelve(true); _board.RefreshFilms(); SaveSoon();
        Tell("“" + f.Title + "” is " + (on ? "on" : "off") + " your watchlist here. " + (f.WatchlistHere == null ? "" : "Letterboxd takes no changes from other apps, so make it there too. The list is under Connections."), true);
    }

    void ShowSort(Note project, Point p)
    {
        var menu = new StackPanel { MinWidth = 180 }; var head = Words("Sort films by", 12.5, "IbSoft"); head.Margin = new Thickness(13, 6, 0, 4); menu.Children.Add(head);
        for (int i = 0; i < BoardView.Orders.Length; i++) { int by = i; menu.Children.Add(Row(BoardView.Orders[i], null, () => { ClosePop(); _board.Sort(project, by); })); }
        Pop(menu, p);
    }

    /// What can be done with a project that has films in it.
    void FilmActions(Note n, Point p, Action<string, string?, Action> add)
    {
        if (n.Film != null) { bool on = (Films.Of(n)?.OnWatchlist ?? n.Film.OnWatchlist); add(on ? "Take off watchlist" : "Add to watchlist", null, () => SetWatchlist(n, !on)); }
        if (n.Children.Count(c => c.Film != null) < 2) return;
        if (n.Album == null)         add("Sort films", null, () => ShowSort(n, p));
        if (n.Shelf?.Of == Films.Watchlist && n.Children.Where(c => c.Film is { Watched: true }).ToList() is { Count: > 0 } seen) add("Take out " + Count(seen.Count, "watched film"), null, () => _board.Delete(seen));
    }
}
