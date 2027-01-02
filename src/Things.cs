using System.Text.Json;
using System.Text.Json.Serialization;

namespace IdeasBoard;

/// What a card from a connection stores on its note, beside Url, Title and the picture in Media: a game, a video, a song or an album of music.
public sealed class ThingInfo
{
    /// Which service it is from: steam, youtube or spotify.
    public string Of { get; set; } = "";
    public string Id { get; set; } = "";
    /// By whom: the channel, the artist.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? By { get; set; }
    /// Something short beside it, such as its length.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Fact { get; set; }
    /// The album a song is on.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Album { get; set; }
    /// When it came out, or when the game was last played.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateOnly? On { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Hours { get; set; }
    /// How much of a series was seen, 0 to 1.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Part { get; set; }
    /// The emoji of a Notion page.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Mark { get; set; }
    public bool Same(ThingInfo o) => (Of, Id, By, Fact, Album, On, Hours, Part, Mark) == (o.Of, o.Id, o.By, o.Fact, o.Album, o.On, o.Hours, o.Part, o.Mark);
}

public sealed class Piece
{
    public ThingInfo Info { get; set; } = new();
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    /// The number of a series at TMDB, which has its poster.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Tmdb { get; set; }
    /// For a file: its contents are on this PC, so Windows can show what is in it without a download.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Local { get; set; }
    /// Addresses of its picture, the best one first.
    public List<string> Pictures { get; set; } = new();
}

/// One library, playlist or channel that keeps its own album filled.
public sealed class ThingSet
{
    public string Of { get; set; } = "";
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? By { get; set; }
    public string Url { get; set; } = "";
    public DateTimeOffset ReadAt { get; set; }
    /// False when the service gives only the newest ones: then what is missing is not taken off the board.
    public bool Whole { get; set; } = true;
    /// Playlists that are played from the start keep their order; everything else has the newest first.
    public List<Piece> Things { get; set; } = new();
    [JsonIgnore] public string Shelf => Sets.Mark + Of + ":" + Id;
    [JsonIgnore] Dictionary<string, int>? _places;
    public int PlaceOf(string id) { if (_places?.Count != Things.Count) { _places = new(); for (int i = 0; i < Things.Count; i++) _places.TryAdd(Things[i].Info.Id, i); } return _places.GetValueOrDefault(id, int.MaxValue); }
}

/// Everything that came from Steam, YouTube and Spotify, kept in sets.json.
public static class Sets
{
    public const string Mark = "set:", Steam = "steam", YouTube = "youtube", Spotify = "spotify", Trakt = "trakt", Notion = "notion", Folder = "folder";
    static string FilePath => Path.Combine(Store.Folder, "sets.json");
    public static List<ThingSet> All { get; private set; } = new();
    static bool _changed;

    public static bool HasSteamKey => Secrets.Read("steam") != null;
    public static bool HasVideoKey => Secrets.Read("youtube") != null;

    /// The whole Steam library. key: a new one, kept only when it works. Null: the one that is there.
    public static async Task<(ThingSet? Set, string? Problem)> ReadSteam(string profile, string? key)
    {
        if ((string.IsNullOrWhiteSpace(key) ? Secrets.Read("steam") : key.Trim()) is not { } use) return (null, "Paste your Steam key too.");
        var (games, problem) = await Connection.Try(() => new Steam(Films.Http, use).Library(profile)); if (games == null) return (null, problem ?? "Steam did not answer.");
        if (games.Count == 0) return (null, "There are no games in this Steam library.");
        if (!string.IsNullOrWhiteSpace(key) && !Secrets.Write("steam", use)) return (null, "The key could not be stored on this PC.");
        return (new() { Of = Steam, Id = "library", Title = "Steam library", Url = profile.Trim(), Things = games.Select(g => new Piece { Title = g.Name, Url = g.Url, Pictures = g.Pictures,
            Info = new() { Of = Steam, Id = g.AppId.ToString(), Hours = Math.Round(g.Played.TotalHours, 1), On = g.LastPlayed is { } t ? DateOnly.FromDateTime(t.LocalDateTime) : null } }).ToList() }, null);
    }

    /// The videos of a playlist or channel.
    public static async Task<(ThingSet? Set, string? Problem)> ReadVideos(string address, string? key = null)
    {
        var (list, problem) = await Connection.Try(() => new YouTube(Films.Http, key ?? Secrets.Read("youtube")).Get(address)); if (list == null) return (null, problem ?? "YouTube did not answer.");
        if (list.Videos.Count == 0) return (null, "There are no videos in there that YouTube shares.");
        return (new() { Of = YouTube, Id = list.Id, Title = list.Title == "" ? "Videos" : list.Title, By = list.By, Url = list.Url, Whole = list.Complete, Things = list.Videos.Select(v => new Piece { Title = v.Title, Url = v.Url, Pictures = v.Pictures,
            Info = new() { Of = YouTube, Id = v.Id, By = v.By, Fact = v.Length is { } l ? Long(l) : null, On = v.Published is { } t ? DateOnly.FromDateTime(t.LocalDateTime) : null } }).ToList() }, null);
    }
    // ---------- Trakt, Notion and folders ----------

    public static async Task<(ThingSet? Set, string? Problem)> ReadSeries(string id, string name, string? client)
    {
        if ((string.IsNullOrWhiteSpace(client) ? Secrets.Read("trakt") : client.Trim()) is not { } use) return (null, "Paste your Trakt Client ID too.");
        var trakt = new IdeasBoard.Trakt(Films.Http, use); var (shows, problem) = await Connection.Try(() => id == "watched" ? trakt.Watched(name) : trakt.Watchlist(name)); if (shows == null) return (null, problem ?? "Trakt did not answer.");
        if (!string.IsNullOrWhiteSpace(client) && !Secrets.Write("trakt", use)) return (null, "The Client ID could not be stored on this PC.");
        return (new() { Of = Trakt, Id = id, Url = name.Trim(), Title = id == "watched" ? "Watching" : "Watchlist", Things = shows.Select(s => new Piece { Title = s.Title, Url = s.Url, Tmdb = s.TmdbSeriesId,
            Info = new() { Of = Trakt, Id = s.Id.ToString(), By = s.Year?.ToString(), Part = id == "watched" ? s.Progress : null, Fact = id != "watched" ? null : s.Aired > 0 ? $"{Math.Min(s.Seen, s.Aired)} of {s.Aired}" : s.Seen + " seen", On = (id == "watched" ? s.LastWatched : s.Listed) is { } t ? DateOnly.FromDateTime(t.LocalDateTime) : null } }).ToList() }, null);
    }

    public static async Task<(ThingSet? Set, string? Problem)> ReadPages(string? token)
    {
        if ((string.IsNullOrWhiteSpace(token) ? Secrets.Read("notion") : token.Trim()) is not { } use) return (null, "Paste your Notion token first.");
        var (pages, problem) = await Connection.Try(() => new IdeasBoard.Notion(Films.Http, use).Search("", 100)); if (pages == null) return (null, problem ?? "Notion did not answer.");
        if (pages.Count == 0) return (null, "Notion shows no pages for this token."); if (!string.IsNullOrWhiteSpace(token) && !Secrets.Write("notion", use)) return (null, "The token could not be stored on this PC.");
        return (new() { Of = Notion, Id = "pages", Title = "Notion pages", Whole = pages.Count < 100, Things = pages.Select(p => new Piece { Title = p.Title, Url = p.Url, Pictures = new[] { p.Cover, p.Icon }.OfType<string>().ToList(),
            Info = new() { Of = Notion, Id = p.Id, Mark = p.Emoji, On = p.Changed is { } t ? DateOnly.FromDateTime(t.LocalDateTime) : null } }).ToList() }, null);
    }

    public static async Task<(ThingSet? Set, string? Problem)> ReadFolder(string path)
    {
        var (items, problem) = await Connection.Try(() => Task.Run(() => SyncedFolders.List(path))); if (items == null) return (null, problem ?? "This folder could not be read.");
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return (new() { Of = Folder, Id = path, Url = path, Title = name == "" ? path : name, Whole = items.Count < 500, Things = items.Select(i => new Piece { Title = i.Name, Local = i.OnlineOnly == false && !i.IsFolder,
            Info = new() { Of = Folder, Id = i.Path, Fact = i.IsFolder ? "Folder" : KindOf(i.Name, i.Size), On = DateOnly.FromDateTime(i.Changed.LocalDateTime) } }).ToList() }, null);
    }
    public static string KindOf(string name, long size)
    {
        var type = Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
        return (type == "" ? "File" : type) + " · " + (size >= 1_000_000_000 ? FormattableString.Invariant($"{size / 1e9:0.0} GB") : size >= 1_000_000 ? FormattableString.Invariant($"{size / 1e6:0.0} MB") : $"{Math.Max(1, size / 1000)} KB");
    }

    // ---------- Spotify ----------

    public const string SpotifyLogo = "M12 0C5.4 0 0 5.4 0 12s5.4 12 12 12 12-5.4 12-12S18.66 0 12 0zm5.521 17.34c-.24.359-.66.48-1.021.24-2.82-1.74-6.36-2.101-10.561-1.141-.418.122-.779-.179-.899-.539-.12-.421.18-.78.54-.9 4.56-1.021 8.52-.6 11.64 1.32.42.18.479.659.301 1.02zm1.44-3.3c-.301.42-.841.6-1.262.3-3.239-1.98-8.159-2.58-11.939-1.38-.479.12-1.02-.12-1.14-.6-.12-.48.12-1.021.6-1.141C9.6 9.9 15 10.561 18.72 12.84c.361.181.54.78.241 1.2zm.12-3.36C15.24 8.4 8.82 8.16 5.16 9.301c-.6.179-1.2-.181-1.38-.721-.18-.601.18-1.2.72-1.381 4.26-1.26 11.28-1.02 15.721 1.621.539.3.719 1.02.419 1.56-.299.421-1.02.599-1.559.3z";
    static SpotifySignIn? _signIn; static Spotify? _music; static readonly SemaphoreSlim OneAsk = new(1);
    public static bool HasSpotify => _signIn != null;
    public static DateTimeOffset SpotifyEnds => _signIn?.Ends ?? default;
    static bool KeepSignIn(SpotifySignIn s) { _signIn = s; return Secrets.Write("spotify", JsonSerializer.Serialize(s, SpotifyJson.Default.SpotifySignIn)); }
    static void LoadSignIn()
    {
        _signIn = null; _music = null; if (Secrets.Read("spotify") is not { } kept) return;
        try { _signIn = JsonSerializer.Deserialize(kept, SpotifyJson.Default.SpotifySignIn); } catch (JsonException) { }
    }
    public static async Task<string?> SignIn(string client, Action<string> open, CancellationToken stop)
    {
        var (got, problem) = await Connection.Try(() => IdeasBoard.Spotify.SignIn(Films.Http, client, open, stop)); if (got == null) return problem ?? "Spotify was not connected.";
        _music = null; return KeepSignIn(got) ? null : "The sign-in could not be stored on this PC, so it only works until you close the app.";
    }
    /// The same sign-in once more, with what the player needs.
    public static Task<string?> SignInAgain(Action<string> open, CancellationToken stop) => _signIn is { } s ? SignIn(s.ClientId, open, stop) : Task.FromResult<string?>("Connect Spotify first, in Add-ins.");
    /// Whether the sign-in also allows playing. SpotifyFree: Spotify said that this account has no Premium.
    public static bool SpotifyPlays => _signIn?.Plays == true && SpotifyEnds > DateTimeOffset.Now; public static bool SpotifyFree;
    /// What the player shows Spotify to be let in. It is never written down anywhere but in the encrypted sign-in.
    public static async Task<string?> SpotifyPass(bool anew = false)
    {
        if (_signIn == null) return null; if (!anew && _signIn.AccessEnds > DateTimeOffset.UtcNow.AddMinutes(2)) return _signIn.Access; await OneAsk.WaitAsync();
        try { if (_signIn == null) return null; _music ??= new Spotify(Films.Http, _signIn, s => KeepSignIn(s)); var music = _music; return (await Connection.Try(() => music.Fresh())).Item1; } finally { OneAsk.Release(); }
    }
    public static async Task<string?> SpotifyBegin(string device, string order)
    {
        if (await SpotifyPass() is not { } pass) return "authentication"; var (wrong, problem) = await Connection.Try(async () => await IdeasBoard.Spotify.Begin(Films.Http, pass, device, order) ?? "");
        if (wrong == "authentication" && await SpotifyPass(true) is { } newer) (wrong, problem) = await Connection.Try(async () => await IdeasBoard.Spotify.Begin(Films.Http, newer, device, order) ?? ""); return problem != null ? "load" : wrong == "" ? null : wrong;
    }
    /// Runs something with the pass, and once more with a new one when the old one was no longer good.
    static async Task<(T? Value, string? Wrong)> WithPass<T>(Func<string, Task<(T?, string?)>> ask)
    {
        for (bool anew = false; ; anew = true)
        {
            if (await SpotifyPass(anew) is not { } pass) return (default, "authentication"); var (got, problem) = await Connection.Try(async () => new Said<T>(await ask(pass))); if (problem != null || got == null) return (default, "load"); if (got.What.Item2 == "authentication" && !anew) continue; return got.What;
        }
    }
    sealed record Said<T>((T?, string?) What);
    public static async Task<string?> SpotifyTell(HttpMethod how, string path, string? body = null) => (await WithPass<string>(async pass => (null, await IdeasBoard.Spotify.Tell(Films.Http, pass, how, path, body)))).Wrong;
    public static async Task<(List<SpotifyDevice>? All, string? Wrong)> SpotifyDevices() { var (text, wrong) = await WithPass(pass => IdeasBoard.Spotify.Look(Films.Http, pass, "/devices")); return (wrong == null ? IdeasBoard.Spotify.Devices(text ?? "") : null, wrong); }
    public static async Task<(SpotifyPlaying? Now, string? Wrong)> SpotifyNow() { var (text, wrong) = await WithPass(pass => IdeasBoard.Spotify.Look(Films.Http, pass, "?additional_types=track,episode")); return (wrong == null ? IdeasBoard.Spotify.Playing(text ?? "") : null, wrong); }
    public static async Task SpotifyPlain(string device) { if (await SpotifyPass() is { } pass) await Connection.Try(async () => { await IdeasBoard.Spotify.Plain(Films.Http, pass, device); return ""; }); }
    public static void SignOut() { SpotifyFree = false; _songs.Clear(); _signIn = null; _music = null; Secrets.Write("spotify", null); Forget(Spotify); Films.DropSpotifyCovers(-1); }

    public const string Albums = "albums", Lists = "playlists", Liked = "liked", AllLiked = "spotify:liked:all";
    /// Saved albums, all playlists, liked songs, or the songs of one playlist by its id.
    public static async Task<(ThingSet? Set, string? Problem)> ReadMusic(string id)
    {
        if (_signIn == null) return (null, "Connect Spotify first, in Add-ins."); await OneAsk.WaitAsync();
        try
        {
            _music ??= new Spotify(Films.Http, _signIn, s => KeepSignIn(s)); var music = _music; var set = new ThingSet { Of = Spotify, Id = id, Url = id };
            var (done, problem) = await Connection.Try(async () =>
            {
                if (id == Lists)
                {
                    set.Title = "Playlists";
                    set.Things = (await music.Playlists()).Select(p => new Piece { Title = p.Title, Url = p.Url, Pictures = p.Pictures, Info = new() { Of = Spotify, Id = p.Id, By = p.By, Fact = p.Count + (p.Count == 1 ? " song" : " songs") } }).ToList(); return set;
                }
                var got = id switch { Albums => await music.SavedAlbums(), Liked => await music.SavedSongs(), _ => await music.PlaylistItems(id) }; set.Whole = got.Complete;
                set.Title = id switch { Albums => "Saved albums", Liked => "Liked songs", _ => All.Find(s => s.Of == Spotify && s.Id == Lists)?.Things.Find(t => t.Info.Id == id)?.Title ?? (await music.Playlists()).Find(p => p.Id == id)?.Title ?? "Playlist" };
                set.Things = got.Items.Where(i => i.Url != null).Select(OfMusic).ToList(); return set;
            });
            return done == null ? (null, problem ?? "Spotify did not answer.") : done.Things.Count == 0 ? (null, "There is nothing in " + set.Title + ".") : (done, null);
        }
        finally { OneAsk.Release(); }
    }

    static Piece OfList(SpotifyPlaylist p) => new() { Title = p.Title, Url = p.Url, Pictures = p.Pictures, Info = new() { Of = Spotify, Id = p.Id, By = p.By, Fact = p.Count == 0 ? null : p.Count + (p.Count == 1 ? " song" : " songs") } };
    /// Looks for anything on Spotify. from: for more songs than were found before.
    public static async Task<(Found? Got, string? Problem)> FindMusic(string words, int from, CancellationToken stop)
    {
        if (_signIn == null) return (null, "Connect Spotify first, in Add-ins."); await OneAsk.WaitAsync(stop);
        try
        {
            if (_signIn == null) return (null, null); _music ??= new Spotify(Films.Http, _signIn, s => KeepSignIn(s)); var music = _music;
            var (got, problem) = await Connection.Try(() => music.Search(words, from, stop)); return got == null ? (null, problem ?? "Spotify did not answer.") : (new(got.Songs.Select(OfMusic).ToList(), got.Albums.Select(OfMusic).ToList(), got.Lists.Select(OfList).ToList(), got.More, got.Next), null);
        }
        finally { OneAsk.Release(); }
    }
    public sealed record Found(List<Piece> Songs, List<Piece> Albums, List<Piece> Lists, bool More, int Next);

    static Piece OfMusic(SpotifyItem i) => new() { Title = i.Title, Url = i.Url!, Pictures = i.Pictures, Info = new() { Of = Spotify, Id = i.Id!, By = i.By, Album = i.Kind == SpotifyKind.Song ? i.Album : null, Fact = i.Length is { } l ? Long(l) : null, On = i.Added is { } t ? DateOnly.FromDateTime(t.LocalDateTime) : null } };

    static readonly Dictionary<string, (DateTime At, List<Piece> Songs, bool Whole)> _songs = new();
    /// The songs of a playlist or an album that is only a card on the board, for looking at them. They are not kept on the board.
    public static async Task<(List<Piece>? Songs, bool Whole, string? Problem)> ReadSongs(string uri, Action<int> told)
    {
        if (_songs.TryGetValue(uri, out var had) && had.At > DateTime.UtcNow.AddMinutes(-10)) return (had.Songs, had.Whole, null);
        if (_signIn == null) return (null, false, "Connect Spotify first, in Add-ins."); await OneAsk.WaitAsync();
        try
        {
            if (_signIn == null) return (null, false, null); _music ??= new Spotify(Films.Http, _signIn, s => KeepSignIn(s)); var music = _music; var at = uri.Split(':');
            var (got, problem) = await Connection.Try(() => at[1] == "liked" ? music.SavedSongs(5000, told) : at[1] == "album" ? music.AlbumSongs(at[2], told) : music.PlaylistItems(at[2], 2000, told)); if (got == null) return (null, false, problem ?? "Spotify did not answer.");
            var songs = got.Items.Where(i => i.Url != null).Select(OfMusic).ToList(); _songs[uri] = (DateTime.UtcNow, songs, got.Complete); return (songs, got.Complete, null);
        }
        finally { OneAsk.Release(); }
    }

    public static async Task<string?> UseVideoKey(string key)
    {
        key = key.Trim(); if (key.Length < 20) return "That is not a whole key.";
        // A channel that is always there, only to see if the key works.
        var (_, problem) = await Connection.Try(() => new YouTube(Films.Http, key).Get("https://www.youtube.com/@YouTube")); if (problem != null) return problem;
        return Secrets.Write("youtube", key) ? null : "The key could not be stored on this PC.";
    }
    public static string Long(TimeSpan l) => l.TotalHours >= 1 ? $"{(int)l.TotalHours}:{l.Minutes:00}:{l.Seconds:00}" : $"{l.Minutes}:{l.Seconds:00}";

    public static void Load()
    {
        LoadSignIn(); Films.DropSpotifyCovers(7); All = new(); _changed = false; if (!File.Exists(FilePath)) return;
        try { All = JsonSerializer.Deserialize(File.ReadAllText(FilePath), SetJson.Default.ListThingSet) ?? new(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        { try { File.Copy(FilePath, FilePath + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unreadable", true); } catch (IOException) { } }
    }
    public static void Save()
    {
        if (!_changed) return; Directory.CreateDirectory(Store.Folder); var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(All, SetJson.Default.ListThingSet)); File.Move(tmp, FilePath, true); _changed = false;
    }

    public static IEnumerable<ThingSet> From(string of) => All.Where(s => s.Of == of);
    public static ThingSet? ByShelf(string? shelf) => shelf == null || !shelf.StartsWith(Mark, StringComparison.Ordinal) ? null : All.Find(s => s.Shelf == shelf);
    /// Takes in a set that was just read, in place of what was known of it.
    public static void Keep(ThingSet s)
    {
        s.ReadAt = DateTimeOffset.Now; int at = All.FindIndex(o => o.Shelf == s.Shelf);
        // Posters that were found for a series before.
        if (at >= 0 && s.Of == Trakt) { var had = All[at].Things.Where(t => t.Pictures.Count > 0).ToDictionary(t => t.Info.Id, t => t.Pictures); foreach (var t in s.Things) if (had.TryGetValue(t.Info.Id, out var p)) t.Pictures = p; }
        if (at < 0) All.Add(s); else { if (!s.Whole) { var there = s.Things.Select(t => t.Info.Id).ToHashSet(); s.Things.AddRange(All[at].Things.Where(t => !there.Contains(t.Info.Id))); } All[at] = s; }
        _changed = true;
    }
    public static void Touch() => _changed = true;
    public static void Drop(ThingSet s) { All.Remove(s); _changed = true; }
    public static void Forget(string of) { All.RemoveAll(s => s.Of == of); _changed = true; }
    public static Piece? Of(Note n) { if (n.Thing is not { } i) return null; foreach (var s in All) if (s.Of == i.Of && s.PlaceOf(i.Id) is var p && p < s.Things.Count) return s.Things[p]; return null; }

    /// Height per width of its pictures, and how wide its cards are.
    public static (double Shape, double Wide) SizeOf(string of) => of switch { Steam or Trakt => (1.5, 180), YouTube => (0.5625, 250), Notion => (0.45, 250), _ => (1, 180) };
    public static string NameOf(string of) => of switch { Steam => "Steam", YouTube => "YouTube", Trakt => "Trakt", Notion => "Notion", Folder => "Folders", _ => "Spotify" };
    public static (string Many, int Color) HomeOf(string of) => of switch { Steam => ("Games", 5), YouTube => ("Videos", 2), Trakt => ("Series", 4), Notion => ("Pages", 1), Folder => ("Files", 9), _ => ("Music", 6) };
    public static string Word(string of, int count) => (of switch { Steam => "game", YouTube => "video", Trakt => "series", Notion => "page", Folder => "file", _ => "card" }) + (count == 1 || of == Trakt ? "" : "s");

    /// The folder that fills this album, if one does.
    public static string? FolderOf(Note n) => n.Shelf?.Of is { } of && of.StartsWith(Mark + Folder + ":", StringComparison.Ordinal) ? of[(Mark.Length + Folder.Length + 1)..] : null;
    public static Note FolderNote(string path, string? name = null)
    {
        name ??= Path.GetFileName(Path.TrimEndingDirectorySeparator(path)); var n = new Note { Title = name == "" ? path : name, Color = 1, Shelf = new ShelfInfo { Of = Mark + Folder + ":" + path } };
        BoardView.MakeAlbum(n, ""); n.X = n.Y = 0; return n;
    }
    /// The folders that are not only there because they lie in another one.
    public static List<ThingSet> TopFolders() { var all = From(Folder).ToList(); return all.Where(f => !all.Any(o => o != f && o.Things.Any(t => t.Info.Id == f.Id))).ToList(); }

    public static Note Card(Piece t)
    {
        if (t.Info.Of == Folder && t.Info.Fact == "Folder") { var f = FolderNote(t.Info.Id, t.Title); f.Thing = t.Info; return f; }
        if (t.Info.Of == Folder) return new Note { W = 180, CoverShape = 0.72, Kind = ElementKind.File, Title = t.Title, FileName = t.Title, FilePath = t.Info.Id, Body = t.Info.Fact ?? "", Thing = t.Info };
        var (shape, wide) = SizeOf(t.Info.Of);
        var n = new Note { Kind = ElementKind.Link, Title = t.Title, Body = t.Info.By ?? "", Url = t.Url, W = wide, CoverShape = shape, Thing = t.Info };
        foreach (var p in t.Pictures) if (Films.Kept(p) is { } k) { n.Media = k.File; n.MediaW = k.W; n.MediaH = k.H; break; }
        return n;
    }
}

[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(List<ThingSet>))]
sealed partial class SetJson : JsonSerializerContext;
