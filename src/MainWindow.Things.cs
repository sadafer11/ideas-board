using Avalonia.Controls;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Steam, YouTube and Spotify: reading them, filling their albums and fetching their pictures.
public sealed partial class MainWindow
{
    readonly Stack<string> _pictureWanted = new(); readonly HashSet<string> _pictureAsked = new(); int _pictureWork; DateTime _picturePause;
    void WantPicture(Note n)
    {
        if (!Settings.Now.LinkPreviews || DateTime.UtcNow < _picturePause || !_pictureAsked.Add(n.Id)) return;
        _pictureWanted.Push(n.Id); if (_pictureWork < 5) { _pictureWork++; Dispatcher.UIThread.Post(FetchPictures); }
    }
    async void FetchPictures()
    {
        try
        {
            while (_pictureWanted.TryPop(out var id))
            {
                if (_board.Root.Find(id) is not { } n) continue; if (n.Thing == null) { FetchPreview(n); continue; }
                if (Sets.Of(n) is not { } thing) continue;
                if (thing.Pictures.Count == 0 && thing.Tmdb is { } number && Films.Tmdb is { } t)
                {
                    var (series, wrong) = await Connection.Try(async () => (await t.GetSeries(number))?.PosterUrl ?? ""); if (wrong != null) { _picturePause = DateTime.UtcNow.AddMinutes(5); _pictureWanted.Clear(); _pictureAsked.Clear(); return; }
                    if (!string.IsNullOrEmpty(series)) { thing.Pictures.Add(series); Sets.Touch(); }
                }
                foreach (var url in thing.Pictures)
                    try { if (await Films.Poster(url) is { } p) { _board.SetCover(id, p); _late.Start(); _pictureAsked.Remove(id); break; } }
                    catch (Exception e) when (e is System.Net.Http.HttpRequestException or OperationCanceledException or System.IO.IOException or UnauthorizedAccessException)
                    { _picturePause = DateTime.UtcNow.AddMinutes(2); _pictureWanted.Clear(); _pictureAsked.Clear(); return; }
            }
        }
        finally { _pictureWork--; }
    }

    /// Reads each one again about once an hour, as long as its album is on the board.
    DateTime _setsPause;
    async Task RefreshSets()
    {
        if (_connecting || DateTime.UtcNow < _setsPause) return;
        foreach (var s in Sets.All.Where(s => AddIns.Reads(s.Of) && s.ReadAt < DateTimeOffset.Now.AddMinutes(s.Of == Sets.Folder ? -5 : -60) && _board.ShelfOf(s.Shelf) != null).ToList())
        {
            var (now, problem) = await ReadSet(s); if (s.Of == Sets.Folder && (now == null || now.Things.Count == s.Things.Count && now.Things.Zip(s.Things).All(p => p.First.Info.Same(p.Second.Info)))) { s.ReadAt = DateTimeOffset.Now; continue; }
            if (problem != null || now == null) { _setsPause = DateTime.UtcNow.AddMinutes(30); return; }
            if (Sets.All.Contains(s)) await TakeSet(now, false);
        }
    }
    static Task<(ThingSet? Set, string? Problem)> ReadSet(ThingSet s) => s.Of == Sets.Steam ? Sets.ReadSteam(s.Url, null) : s.Of switch { Sets.Spotify => Sets.ReadMusic(s.Id), Sets.Trakt => Sets.ReadSeries(s.Id, s.Url, null), Sets.Notion => Sets.ReadPages(null), Sets.Folder => Sets.ReadFolder(s.Id), _ => Sets.ReadVideos(s.Url) };

    /// Reads a set because the person asked. Returns what went wrong.
    async Task<string?> Bring(Func<Task<(ThingSet? Set, string? Problem)>> read)
    {
        if (_connecting) return "Something else is still being read."; _connecting = true; ThingSet? set; string? problem;
        try { (set, problem) = await read(); } finally { _connecting = false; }
        if (set == null) return problem ?? "That did not work."; await TakeSet(set, true); return null;
    }
    async void BringVideos(string address) { Tell("Getting the videos…"); if (await Bring(() => Sets.ReadVideos(address)) is { } problem) Tell(problem); }

    async void BringSongs(string list) { Tell("Getting the songs…"); if (await Bring(() => Sets.ReadMusic(list)) is { } problem) Tell(problem); }

    CancellationTokenSource? _signing;
    /// Signs in through the browser, then brings the saved albums, the playlists and the liked songs.
    async Task ConnectSpotify(string client, Action<string?> say)
    {
        if (_signing != null) return; _signing = new(); say("Waiting for you to agree on Spotify's page in your browser…");
        try { if (await Sets.SignIn(client, Start, _signing.Token) is { } problem) { say(problem); return; } } catch (OperationCanceledException) { say(null); return; } finally { _signing = null; }
        Activate(); say("Reading your library…"); await ReadLibrary(say);
    }
    async Task ReadLibrary(Action<string?> say)
    {
        if (_connecting) return; _connecting = true; string? wrong = null; int added = 0; var got = new List<ThingSet>();
        try { foreach (var id in new[] { Sets.Albums, Sets.Lists, Sets.Liked }) { var (set, problem) = await Sets.ReadMusic(id); if (set != null) got.Add(set); else wrong = problem; } } finally { _connecting = false; }
        if (got.Count == 0) { say(wrong); return; }
        while (_board.Busy || _editing != null) await Task.Delay(300);
        _board.BeforeFill(); foreach (var s in got) { Sets.Keep(s); added += _board.FillSet(Sets.ByShelf(s.Shelf)!, true); }
        if (!_board.Root.Children.Any(n => n.Shelf?.Of == Sets.Mark + Sets.Spotify && BoardView.Within(_board.Current, n))) _board.SettleHome(Sets.Spotify);
        SaveSoon(); RefillConnections(); if (_settings.IsVisible) ToggleSettings(); Tell(added == 0 ? "Your music is up to date." : "Your Spotify albums, playlists and liked songs are in Music.", true);
        if (_board.ShelfOf(Sets.Mark + Sets.Spotify) is { } home && !BoardView.Within(_board.Current, home)) _board.FlyTo(home);
    }

    /// Games or videos from the Add menu: what is there already, or the place to connect it.
    void ShowThings(string of)
    {
        if (of != Sets.YouTube && Sets.From(of).Any() && _board.ShelfOf(Sets.Mark + of) is { } home) { _board.FlyTo(home); return; }
        ShowConnections(Sets.NameOf(of));
    }

    /// Puts what was read on the board. asked: the person did it, so it says what came of it and goes there.
    async Task TakeSet(ThingSet s, bool asked)
    {
        while (_board.Busy || _editing != null) await Task.Delay(300);
        bool isNew = _board.ShelfOf(s.Shelf) == null; if (isNew && !asked) { Sets.Keep(s); return; }
        if (asked) _board.BeforeFill(); Sets.Keep(s); _pictureAsked.Clear(); int added = _board.FillSet(Sets.ByShelf(s.Shelf)!, asked); SaveSoon(); if (!asked) return;
        RefillConnections(); if (_settings.IsVisible) ToggleSettings();
        Tell(added == 0 ? s.Title + " is up to date." : added + " " + Sets.Word(s.Of, added) + " added to " + s.Title + (s.Of == Sets.Folder ? "." : ". Pictures come in as you look at them."), true);
        if (_board.ShelfOf(s.Shelf) is { } shelf && shelf.Parent is { } home && (isNew || _board.Current != home)) { if (isNew) _board.SettleHome(s.Of); _board.FlyTo(home); }
    }
}
