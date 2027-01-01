using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SkiaSharp;

namespace IdeasBoard;

/// A project that is filled from outside. Had: what was put in it before, so that a card you delete stays deleted.
public sealed class ShelfInfo
{
    public string Of { get; set; } = "";
    public List<string> Had { get; set; } = new();
}

/// The films the board knows about, kept in films.json, and the two places they come from: Letterboxd and TMDB.
/// Everything here is called from the window's own thread; only reading files and the network happen elsewhere.
public static class Films
{
    public const string Group = "films", Watchlist = "watchlist", Watched = "watched";
    internal static readonly HttpClient Http = Make();
    static HttpClient Make()
    {
        HttpMessageHandler line = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All };
#if FAKE
        line = new Fake { InnerHandler = line };   // tests only: every site is a program on this machine
#endif
        var h = new HttpClient(line) { Timeout = TimeSpan.FromSeconds(15) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; IdeasBoard/0.6)");
        return h;
    }

#if FAKE
    internal sealed class Fake : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage m, CancellationToken stop) { m.RequestUri = new Uri("http://127.0.0.1:8098/" + m.RequestUri!.Host + m.RequestUri.PathAndQuery); return base.SendAsync(m, stop); }
    }
#endif

    static string FilePath => Path.Combine(Store.Folder, "films.json");
    public static FilmLibrary Library { get; private set; } = new();
    static Tmdb? _tmdb;
    public static bool HasKey => _tmdb != null;
    /// Nothing while it is turned off.
    public static Tmdb? Tmdb { get => AddIns.On(AddIns.Tmdb) ? _tmdb : null; private set => _tmdb = value; }
    static bool _changed;

    public static void Load()
    {
        Library = new(); _changed = false;
        Tmdb = Secrets.Read("tmdb") is { } key ? new Tmdb(Http, key) : null;
        if (!File.Exists(FilePath)) return;
        try { Library = JsonSerializer.Deserialize(File.ReadAllText(FilePath), FilmJson.Default.FilmLibrary) ?? new(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            try { File.Copy(FilePath, FilePath + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unreadable", true); } catch (IOException) { }
        }
    }

    public static void Touch() => _changed = true;
    public static void Save()
    {
        if (!_changed) return;
        Directory.CreateDirectory(Store.Folder);
        var tmp = FilePath + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(Library, FilmJson.Default.FilmLibrary)); File.Move(tmp, FilePath, true);
        _changed = false;
    }

    // ---------- connecting ----------

    /// Tries the key first, and keeps it only when TMDB accepts it. Gives a sentence when something is wrong.
    public static async Task<string?> UseKey(string typed)
    {
        typed = typed.Trim(); if (typed == "") return "Paste your TMDB key first.";
        if (typed.Any(c => c is < '!' or > '~')) return "A TMDB key is one piece without spaces. Check what was pasted.";
        var t = new Tmdb(Http, typed);
        var (_, problem) = await Connection.Try(() => t.Search("a"));
        if (problem != null) return problem;
        if (!Secrets.Write("tmdb", typed)) return "The key works, but it could not be saved on this PC.";
        Tmdb = t; return null;
    }
    public static void ForgetKey() { Tmdb = null; Secrets.Write("tmdb", null); }

    /// Reads the export zip. Films already known keep what they have.
    public static async Task<string?> Import(string path)
    {
        var (export, problem) = await Connection.Try(() => Task.Run(() => LetterboxdExport.Read(path)));
        if (export == null) return problem ?? "That file could not be read.";
        Library.Merge(export); _changed = true; return null;
    }

    /// Reads the public diary. The name is kept once it has worked.
    public static async Task<string?> UpdateDiary(string typed)
    {
        if (LetterboxdFeed.NameFrom(typed) is not { } name) return "That does not look like a Letterboxd name. Type the name from your profile address.";
        var library = Library;
        var (feed, problem) = await Connection.Try(() => new LetterboxdFeed(Http).Get(name));
        if (feed == null) return problem ?? "Your diary could not be read.";
        if (library != Library) return null;   // disconnected in the meantime
        Library.LetterboxdName = name; Library.Merge(feed); _changed = true; return null;
    }

    /// The newest export. It moves here from Downloads, over the one before it.
    public static string Export => Path.Combine(Store.Folder, "exports", "letterboxd.zip");
    /// Only for a download the app asked for itself. If moving fails, the file stays where it was.
    public static bool KeepExport(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Export)!); var part = Export + ".part";
            System.IO.File.Copy(path, part, true); System.IO.File.Move(part, Export, true); System.IO.File.Delete(path); return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    public static void Forget() { Library = new(); _changed = true; try { System.IO.File.Delete(Export); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

    // ---------- films ----------

    /// A name for a film that stays the same when more becomes known about it.
    public static List<(string Key, Film Film)> Keyed()
    {
        var seen = new Dictionary<string, int>(); var all = new List<(string, Film)>(Library.Films.Count);
        foreach (var f in Library.Films)
        {
            var key = IdeasBoard.Search.Fold(f.Title.Trim()) + "|" + f.Year; int n = seen[key] = seen.GetValueOrDefault(key) + 1;
            all.Add((n == 1 ? key : key + "|" + n, f));
        }
        return all;
    }

    public static Film? Of(Note n) => n.Film is not { } i ? null
        : (i.TmdbId is { } id ? Library.Find(id) : i.TmdbSeriesId is { } tv ? Library.FindSeries(tv) : null) ?? (n.Url == null ? null : Library.Films.Find(f => f.LetterboxdUrl == n.Url)) ?? (i.TmdbId == null ? Library.Find(n.Title, i.Year) : null);

    public static Film? Known(FoundFilm f) => Library.Find(f.TmdbId) ?? Library.Films.Find(x => x.TmdbId == null && x.TmdbSeriesId == null && x.Year == f.Year && string.Equals(x.Title, f.Title, StringComparison.OrdinalIgnoreCase));

    const double CardWidth = 180;
    public static Note Card(string title, string? url, FilmInfo info, string? poster)
    {
        var n = new Note { Kind = ElementKind.Link, Title = title, W = CardWidth, CoverShape = 1.5, Film = info };
        n.Url = url ?? (info.TmdbId is { } id ? $"https://letterboxd.com/tmdb/{id}/" : "https://letterboxd.com/search/films/" + Uri.EscapeDataString(title) + "/");
        if (poster != null && Kept(poster) is { } k) { n.Media = k.File; n.MediaW = k.W; n.MediaH = k.H; }
        return n;
    }
    public static Note Card(Film f) => Card(f.Title, f.LetterboxdUrl, FilmInfo.From(f), f.PosterUrl);
    public static Note Card(FoundFilm f) { var known = Known(f); return Card(f.Title, known?.LetterboxdUrl, FilmInfo.From(f, known), f.PosterUrl); }

    // ---------- posters ----------

    /// The same poster is kept once, however many cards show it.
    static string NameOf(string url) => (IsSpotify(url) ? SpotifyMark : "poster-") + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..20].ToLowerInvariant() + ".jpg";
    /// Spotify lends its covers: a copy is only kept for a few days, and all of them go when Spotify is disconnected.
    const string SpotifyMark = "spotify-";
    public static bool IsLent(string file) => file.StartsWith(SpotifyMark, StringComparison.Ordinal);
    public static bool IsSpotify(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Host.EndsWith(".scdn.co", StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith(".spotifycdn.com", StringComparison.OrdinalIgnoreCase));
    public static void DropSpotifyCovers(int olderThanDays)
    {
        try { if (Directory.Exists(Store.Media)) foreach (var f in Directory.EnumerateFiles(Store.Media, SpotifyMark + "*")) if (File.GetLastWriteTimeUtc(f) <= DateTime.UtcNow.AddDays(-olderThanDays)) { File.Delete(f); Pictures.Again(Path.GetFileName(f)); } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    internal static (string File, double W, double H)? Kept(string url)
    {
        var file = NameOf(url); var full = Path.Combine(Store.Media, file);
        if (!File.Exists(full)) return null;
        using var c = SKCodec.Create(full); return c is { Info: { Width: > 0, Height: > 0 } i } ? (file, i.Width, i.Height) : null;
    }

    static readonly SemaphoreSlim Lines = new(6);
    public static async Task<(string File, double W, double H)?> Poster(string url, CancellationToken stop = default)
    {
        if (Kept(url) is { } there) return there;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != "https") return null;
        await Lines.WaitAsync(stop);
        try
        {
            using var a = await Http.GetAsync(u, stop);
            if (!a.IsSuccessStatusCode || a.Content.Headers.ContentLength > 8_000_000) return null;
            var data = await a.Content.ReadAsByteArrayAsync(stop);
            using (var c = SKCodec.Create(new SKMemoryStream(data))) if (c is not { Info: { Width: >= 40, Height: >= 40 } }) return null;
            Directory.CreateDirectory(Store.Media);
            var full = Path.Combine(Store.Media, NameOf(url)); var tmp = full + "." + Guid.NewGuid().ToString("N")[..6];
            await File.WriteAllBytesAsync(tmp, data, stop); File.Move(tmp, full, true);
            return Kept(url);
        }
        finally { Lines.Release(); }
    }
}
