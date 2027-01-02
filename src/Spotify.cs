using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// What has to be kept between runs, encrypted: with it, anyone can read the person's library. Save it with SpotifyJson.
public sealed record SpotifySignIn(string ClientId, string Access, string Refresh, DateTimeOffset AccessEnds, DateTimeOffset SignedInAt, string Scope = "")
{
    /// Spotify ends every sign-in 180 days after it was made, however often it is used.
    /// Sign-ins from before version 0.26 could only read the library.
    [JsonIgnore] public bool Plays => Scope.Split(' ').Contains("streaming");
    [JsonIgnore] public DateTimeOffset Ends => SignedInAt.AddDays(180);
}

[JsonSerializable(typeof(SpotifySignIn))]
public partial class SpotifyJson : JsonSerializerContext { }

public enum SpotifyKind { Song, Album, Episode }

/// Id stays the same for ever, except for a file of the person's own, which has none. Pictures are best first and square.
public sealed record SpotifyItem(string? Id, SpotifyKind Kind, string Title, string By, string? Album, DateTimeOffset? Added, TimeSpan? Length, string? Url, List<string> Pictures);

/// Somewhere Spotify can play: a phone, a loudspeaker, another PC. Locked: it takes no orders from other apps.
public sealed record SpotifyDevice(string Id, string Name, string Type, bool Locked, bool HasVolume, int Volume);
/// Odd: it mixes or repeats by itself. From: the playlist or album it comes from. A device without an id can only be shown, and is Locked.
public sealed record SpotifyPlaying(SpotifyDevice Where, bool On, double At, double Long, SpotifyPlayer.Song? Song, bool Odd, string? From = null);

/// Mine is false for a playlist made by someone else. Spotify may keep the songs of such a one to itself.
public sealed record SpotifyPlaylist(string Id, string Title, string? By, int Count, bool Mine, string Url, List<string> Pictures);

/// Complete is false when the list was longer than what was asked for.
public sealed record SpotifyList(List<SpotifyItem> Items, bool Complete);

/// What a search found. More: there are more songs, from the place Next on.
public sealed record SpotifyFound(List<SpotifyItem> Songs, List<SpotifyItem> Albums, List<SpotifyPlaylist> Lists, bool More, int Next);

/// Reads the person's own playlists and saved music, searches, and starts songs in the app's own player. It changes nothing in the library. Needs Spotify Premium and a free app registration of their own.
/// Not safe to use from several threads at once.
public sealed partial class Spotify(HttpClient http, SpotifySignIn signIn, Action<SpotifySignIn> keep)
{
    /// This exact address has to be entered on Spotify's page. While signing in, only the number may differ.
    public const string Redirect = "http://127.0.0.1:43117/callback";
    public const string RegisterPage = "https://developer.spotify.com/dashboard";
    const string Accounts = "https://accounts.spotify.com/", Api = "https://api.spotify.com/v1/";
    const string Scopes = "playlist-read-private playlist-read-collaborative user-library-read streaming user-read-email user-read-private user-modify-playback-state user-read-playback-state";
    SpotifySignIn now = signIn; string? me;

    [GeneratedRegex(@"^(?:https?://open\.spotify\.com/(?:intl-[a-z-]+/)?|spotify:)(playlist|album)[/:]([A-Za-z0-9]{22})(?:[/?#].*)?$")] private static partial Regex Link();

    // ---------- signing in ----------

    /// Opens Spotify's own page in the browser and waits for the answer on this PC. The app never sees the password.
    public static async Task<SpotifySignIn> SignIn(HttpClient http, string clientId, Action<string> openInBrowser, CancellationToken stop = default)
    {
        clientId = clientId.Trim();
        if (clientId.Length != 32 || !clientId.All(char.IsAsciiHexDigit)) throw new ConnectionException("That is not a Spotify Client ID. It is one piece of 32 letters and digits.");
        var ear = new TcpListener(IPAddress.Loopback, new Uri(Redirect).Port);
        try { ear.Start(); }
        catch (SocketException) { ear = new TcpListener(IPAddress.Loopback, 0); ear.Start(); } // taken: Spotify accepts any other number with this kind of sign-in
        try
        {
            var back = $"http://127.0.0.1:{((IPEndPoint)ear.LocalEndpoint).Port}/callback";
            string secret = Random(64), state = Random(24), proof = Base64(SHA256.HashData(Encoding.ASCII.GetBytes(secret)));
            openInBrowser($"{Accounts}authorize?response_type=code&client_id={clientId}&scope={Uri.EscapeDataString(Scopes)}&redirect_uri={Uri.EscapeDataString(back)}&state={state}&code_challenge_method=S256&code_challenge={proof}");
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop); patience.CancelAfter(TimeSpan.FromMinutes(5));
            string code;
            try { code = await Listen(ear, state, patience.Token); }
            catch (OperationCanceledException) when (!stop.IsCancellationRequested) { throw new ConnectionException("Nobody signed in to Spotify, so nothing was connected."); }
            return await Token(http, clientId, new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = back, ["client_id"] = clientId, ["code_verifier"] = secret }, null, stop);
        }
        finally { ear.Stop(); }
    }

    static async Task<string> Listen(TcpListener ear, string state, CancellationToken stop)
    {
        while (true)
        {
            using var caller = await ear.AcceptTcpClientAsync(stop);
            using var slow = CancellationTokenSource.CreateLinkedTokenSource(stop); slow.CancelAfter(TimeSpan.FromSeconds(5)); // browsers open spare lines and say nothing
            try
            {
                var line = caller.GetStream(); var heard = new StringBuilder(); var bit = new byte[2048];
                while (heard.Length < 16384 && !heard.ToString().Contains("\r\n\r\n")) { int n = await line.ReadAsync(bit, slow.Token); if (n == 0) break; heard.Append(Encoding.ASCII.GetString(bit, 0, n)); }
                var first = heard.ToString().Split("\r\n")[0].Split(' ');
                Dictionary<string, string>? said = null;
                if (first.Length == 3 && first[0] == "GET" && first[1].StartsWith("/callback?", StringComparison.Ordinal))
                    said = first[1][10..].Split('&').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => Uri.UnescapeDataString(g.First()[1]));
                // Any page in the browser could call this address; only Spotify's answer knows the state.
                bool ours = said != null && said.GetValueOrDefault("state") == state;
                string? code = ours ? said!.GetValueOrDefault("code") : null;
                var words = !ours ? "Nothing to see here." : code != null ? "Spotify is connected. You can close this page and go back to your board." : "Spotify was not connected. You can close this page.";
                var page = Encoding.UTF8.GetBytes($"<!doctype html><meta charset=utf-8><title>Ideas board</title><body style=\"font:18px system-ui;display:grid;place-items:center;height:90vh;background:#e9e8e6;color:#2b2b2b\"><p>{words}</p>");
                await line.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(ours ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {page.Length}\r\nConnection: close\r\n\r\n"), slow.Token);
                await line.WriteAsync(page, slow.Token);
                if (code != null) return code;
                if (ours) throw new ConnectionException("Spotify was not connected, because the sign-in was declined.");
            }
            catch (OperationCanceledException) when (!stop.IsCancellationRequested) { }
            catch (IOException) { }
        }
    }

    static async Task<SpotifySignIn> Token(HttpClient http, string clientId, Dictionary<string, string> form, SpotifySignIn? old, CancellationToken stop)
    {
        var (code, text, _) = await Send(http, () => new HttpRequestMessage(HttpMethod.Post, Accounts + "api/token") { Content = new FormUrlEncodedContent(form) }, stop);
        if (code != HttpStatusCode.OK)
            throw new ConnectionException(text.Contains("invalid_grant") ? "Your Spotify sign-in has ended. Sign in again." : text.Contains("invalid_client") ? "Spotify does not know this Client ID. Check that all of it was pasted."
                : $"Spotify did not answer properly (error {(int)code}). Try again later.");
        using var doc = Parse(text); var r = doc.RootElement;
        var access = Words(r, "access_token") ?? throw new ConnectionException("Spotify sent something unreadable. Try again later.");
        return new(clientId, access, Words(r, "refresh_token") ?? old?.Refresh ?? "", DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, Whole(r, "expires_in")) - 30), old?.SignedInAt ?? DateTimeOffset.UtcNow, Words(r, "scope") ?? old?.Scope ?? "");
    }

    // ---------- reading ----------

    public async Task<List<SpotifyPlaylist>> Playlists(CancellationToken stop = default)
    {
        me ??= await Me(stop);
        var all = new List<SpotifyPlaylist>();
        await Pages("me/playlists?limit=50", 1000, p =>
        {
            if (Words(p, "id") is not { } id) return false;
            var songs = Part(p, "items") ?? Part(p, "tracks");
            all.Add(new(id, Words(p, "name") ?? "", Words(Part(p, "owner"), "display_name"), songs is { } s ? (int)Whole(s, "total") : 0,
                Words(Part(p, "owner"), "id") == me || p.TryGetProperty("collaborative", out var c) && c.ValueKind == JsonValueKind.True, "https://open.spotify.com/playlist/" + id, Shots(p)));
            return true;
        }, stop);
        return all;
    }

    public Task<SpotifyList> PlaylistItems(string playlistId, int most = 500, Action<int>? told = null, CancellationToken stop = default) => Items($"playlists/{Uri.EscapeDataString(playlistId)}/items?limit=50", most, stop, told);
    /// The songs of one album, in its order. They come without a cover and the name of the album, which are the same for all.
    public Task<SpotifyList> AlbumSongs(string albumId, Action<int>? told = null, CancellationToken stop = default) => Items($"albums/{Uri.EscapeDataString(albumId)}/tracks?limit=50", 500, stop, told);
    /// Liked songs, newest first.
    public Task<SpotifyList> SavedSongs(int most = 500, Action<int>? told = null, CancellationToken stop = default) => Items("me/tracks?limit=50", most, stop, told);
    /// Saved albums, newest first: the most visual part of a library.
    public Task<SpotifyList> SavedAlbums(int most = 500, CancellationToken stop = default) => Items("me/albums?limit=50", most, stop);

    /// The id of a pasted playlist address, or null.
    public static string? PlaylistFrom(string url) => Link().Match(url.Trim()) is { Success: true } m && m.Groups[1].Value == "playlist" ? m.Groups[2].Value : null;

    async Task<SpotifyList> Items(string path, int most, CancellationToken stop, Action<int>? told = null)
    {
        var all = new List<SpotifyItem>();
        bool complete = await Pages(path, most, row => { if (ItemOf(row) is not { } i) return false; all.Add(i); if (all.Count % 50 == 0) told?.Invoke(all.Count); return true; }, stop);
        return new(all, complete);
    }

    /// A song, an album or an episode, as Spotify tells it in any of its lists. Null when it is gone.
    static SpotifyItem? ItemOf(JsonElement row)
    {
        if ((Part(row, "item") ?? Part(row, "track") ?? (Words(row, "type") is "track" or "album" ? row : (JsonElement?)null) ?? Part(row, "album")) is not { } i || Words(i, "name") is not { Length: > 0 } title) return null; // no longer on Spotify
        var kind = Words(i, "type") switch { "album" => SpotifyKind.Album, "episode" => SpotifyKind.Episode, _ => SpotifyKind.Song };
        var album = Part(i, "album"); var show = Part(i, "show");
        var by = kind == SpotifyKind.Episode ? Words(show, "name") ?? "" : i.TryGetProperty("artists", out var a) && a.ValueKind == JsonValueKind.Array ? string.Join(", ", a.EnumerateArray().Select(x => Words(x, "name")).OfType<string>()) : "";
        var id = Words(i, "id"); var sort = kind switch { SpotifyKind.Album => "album", SpotifyKind.Episode => "episode", _ => "track" };
        var shots = Shots(i); if (shots.Count == 0) shots = Shots(album); if (shots.Count == 0) shots = Shots(show);
        return new(id, kind, title, by, Words(album, "name"), DateTimeOffset.TryParse(Words(row, "added_at"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null,
            Whole(i, "duration_ms") is > 0 and var ms ? TimeSpan.FromMilliseconds(ms) : null, id == null ? null : $"https://open.spotify.com/{sort}/{id}", shots);
    }

    /// Anything on Spotify with these words. It gives ten of each kind at a time; from: how many songs were there already, which then come alone.
    public async Task<SpotifyFound> Search(string words, int from = 0, CancellationToken stop = default)
    {
        words = words.Trim(); if (words.Length > 200) words = words[..200];
        using var said = await Ask("search?q=" + Uri.EscapeDataString(words) + "&type=" + (from > 0 ? "track" : "track,album,playlist") + "&limit=10&offset=" + from.ToString(CultureInfo.InvariantCulture), stop); var r = said.RootElement;
        List<JsonElement> Rows(string kind) => Part(r, kind) is { } p && p.TryGetProperty("items", out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList() : [];
        var lists = Rows("playlists").Where(p => Words(p, "id") != null && Words(p, "name") != null).Select(p => new SpotifyPlaylist(Words(p, "id")!, Words(p, "name")!, Words(Part(p, "owner"), "display_name"), (int)Whole(Part(p, "items") ?? Part(p, "tracks") ?? default, "total"), false, "https://open.spotify.com/playlist/" + Words(p, "id"), Shots(p))).ToList();
        int songs = Part(r, "tracks") is { } all && all.TryGetProperty("items", out var some) && some.ValueKind == JsonValueKind.Array ? some.GetArrayLength() : 0;
        return new(Rows("tracks").Select(ItemOf).OfType<SpotifyItem>().Where(i => i.Url != null).ToList(), Rows("albums").Select(ItemOf).OfType<SpotifyItem>().Where(i => i.Url != null).ToList(), lists, songs > 0 && from + songs < Math.Min(1000, Whole(Part(r, "tracks")!.Value, "total")), from + songs);
    }

    async Task<string> Me(CancellationToken stop) { using var doc = await Ask("me", stop); return Words(doc.RootElement, "id") ?? ""; }

    /// True when the end was reached.
    async Task<bool> Pages(string path, int most, Func<JsonElement, bool> take, CancellationToken stop)
    {
        int taken = 0; long at = 0;
        while (true)
        {
            using var page = await Ask(path + "&offset=" + at.ToString(CultureInfo.InvariantCulture), stop);
            if (!page.RootElement.TryGetProperty("items", out var rows) || rows.ValueKind != JsonValueKind.Array) throw new ConnectionException("Spotify sent something unreadable. Try again later.");
            int here = 0;
            foreach (var row in rows.EnumerateArray()) { here++; if (taken >= most) return false; if (row.ValueKind == JsonValueKind.Object && take(row)) taken++; }
            at += here;
            if (here == 0 || at >= Whole(page.RootElement, "total")) return true;
            if (taken >= most) return false;
        }
    }

    async Task<JsonDocument> Ask(string path, CancellationToken stop)
    {
        for (int attempt = 0; ; attempt++)
        {
            if (DateTimeOffset.UtcNow >= now.AccessEnds) await Renew(stop);
            var (code, text, wait) = await Send(http, () => { var m = new HttpRequestMessage(HttpMethod.Get, Api + path); m.Headers.Authorization = new AuthenticationHeaderValue("Bearer", now.Access); return m; }, stop);
            if (code == HttpStatusCode.OK) return Parse(text);
            if (code == HttpStatusCode.Unauthorized && attempt == 0) { await Renew(stop); continue; }
            if (code == HttpStatusCode.TooManyRequests && attempt < 2 && wait <= TimeSpan.FromSeconds(15)) { await Task.Delay(wait, stop); continue; }
            throw new ConnectionException(code switch
            {
                HttpStatusCode.Unauthorized => "Your Spotify sign-in has ended. Sign in again.",
                HttpStatusCode.Forbidden when path.StartsWith("playlists/", StringComparison.Ordinal) => "Spotify does not share the songs of this playlist with other apps. Play still plays all of it.",
                HttpStatusCode.Forbidden => "Spotify refused. The app registration needs an account with Premium, and your account has to be on its list of users.",
                HttpStatusCode.NotFound => "Spotify has no such playlist, or does not share it with other apps.",
                HttpStatusCode.TooManyRequests => "Spotify asks us to slow down. Try again later.",
                _ => $"Spotify did not answer properly (error {(int)code}). Try again later.",
            });
        }
    }

    /// A new pass for the player, good for about an hour.
    public async Task<string> Fresh(CancellationToken stop = default) { await Renew(stop); return now.Access; }

    /// Starts playing on a player. Null when it went well, otherwise a word for what went wrong.
    public static async Task<string?> Begin(HttpClient http, string access, string device, string order, CancellationToken stop = default)
    {
        for (int attempt = 0; ; attempt++)
        {
            var (code, text, wait) = await Send(http, () => { var m = new HttpRequestMessage(HttpMethod.Put, Api + "me/player/play?device_id=" + Uri.EscapeDataString(device)) { Content = new StringContent(order, Encoding.UTF8, "application/json") }; m.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access); return m; }, stop);
            if ((int)code is >= 200 and < 300) return null;
            // A player that has only just started is not known everywhere at once.
            if (code is HttpStatusCode.NotFound or HttpStatusCode.BadGateway or HttpStatusCode.TooManyRequests && attempt < 4 && wait <= TimeSpan.FromSeconds(10)) { await Task.Delay(code == HttpStatusCode.TooManyRequests ? wait : TimeSpan.FromMilliseconds(700), stop); continue; }
            return code switch { HttpStatusCode.Unauthorized => "authentication", HttpStatusCode.Forbidden when text.Contains("PREMIUM", StringComparison.OrdinalIgnoreCase) => "account", HttpStatusCode.Forbidden when text.Contains("scope", StringComparison.OrdinalIgnoreCase) => "authentication", HttpStatusCode.NotFound => "gone", _ => "playback" };
        }
    }

    /// The app itself mixes and repeats, so Spotify must not do it too.
    public static async Task Plain(HttpClient http, string access, string device)
    {
        foreach (var what in new[] { "shuffle?state=false", "repeat?state=off" }) await Send(http, () => { var m = new HttpRequestMessage(HttpMethod.Put, Api + "me/player/" + what + "&device_id=" + Uri.EscapeDataString(device)); m.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access); return m; }, default);
    }

    /// Tells Spotify what its players should do. Null when it went well, otherwise a word for what went wrong.
    public static async Task<string?> Tell(HttpClient http, string access, HttpMethod how, string path, string? body, CancellationToken stop = default)
    {
        for (int attempt = 0; ; attempt++)
        {
            var (code, text, wait) = await Send(http, () => { var m = new HttpRequestMessage(how, Api + "me/player" + path) { Content = new StringContent(body ?? "", Encoding.UTF8, "application/json") }; m.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access); return m; }, stop);
            if ((int)code is >= 200 and < 300) return null; if (code == HttpStatusCode.TooManyRequests && attempt < 2 && wait <= TimeSpan.FromSeconds(5)) { await Task.Delay(wait, stop); continue; } return Wrong(code, text);
        }
    }
    /// Reads what its players do. Text is empty when nothing plays anywhere.
    public static async Task<(string? Text, string? Wrong)> Look(HttpClient http, string access, string path, CancellationToken stop = default)
    {
        var (code, text, _) = await Send(http, () => { var m = new HttpRequestMessage(HttpMethod.Get, Api + "me/player" + path); m.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access); return m; }, stop);
        return code == HttpStatusCode.NoContent ? ("", null) : code == HttpStatusCode.OK ? (text, null) : (null, code == HttpStatusCode.TooManyRequests ? "busy" : Wrong(code, text));
    }
    static string Wrong(HttpStatusCode code, string text) => code switch { HttpStatusCode.Unauthorized => "authentication", HttpStatusCode.Forbidden when text.Contains("PREMIUM", StringComparison.OrdinalIgnoreCase) => "account", HttpStatusCode.Forbidden when text.Contains("scope", StringComparison.OrdinalIgnoreCase) => "authentication", HttpStatusCode.NotFound => "gone", _ => "playback" };

    /// What Spotify says about the person's devices. One without an id cannot be used from here.
    public static List<SpotifyDevice> Devices(string text)
    {
        try { using var d = JsonDocument.Parse(text); return d.RootElement.TryGetProperty("devices", out var all) && all.ValueKind == JsonValueKind.Array ? all.EnumerateArray().Select(e => Device(e)).OfType<SpotifyDevice>().ToList() : []; } catch (Exception e) when (e is JsonException or InvalidOperationException) { return []; }
    }
    static SpotifyDevice? Device(JsonElement e, bool any = false)
    {
        bool Is(string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.True; var id = Words(e, "id"); if (id == null || !IdOk().IsMatch(id)) { if (!any) return null; id = ""; } var name = Words(e, "name") ?? "A device"; if (name.Length > 80) name = name[..80];
        return new(id, name, (Words(e, "type") ?? "").ToLowerInvariant(), id == "" || Is("is_restricted"), !(e.TryGetProperty("supports_volume", out var s) && s.ValueKind == JsonValueKind.False) && e.TryGetProperty("volume_percent", out var v) && v.ValueKind == JsonValueKind.Number, (int)Math.Clamp(Whole(e, "volume_percent"), 0, 100));
    }
    [GeneratedRegex("^[A-Za-z0-9_-]{8,120}$")] private static partial Regex IdOk();
    /// What plays and where. Null when nothing does.
    public static SpotifyPlaying? Playing(string text)
    {
        if (text.Length == 0) return null;
        try
        {
            using var d = JsonDocument.Parse(text); var r = d.RootElement; if (Part(r, "device") is not { } where || Device(where, true) is not { } device) return null; SpotifyPlayer.Song? song = null; double length = 0;
            if (Part(r, "item") is { } i)
            {
                length = Whole(i, "duration_ms") / 1000.0; var by = i.TryGetProperty("artists", out var a) && a.ValueKind == JsonValueKind.Array ? string.Join(", ", a.EnumerateArray().Select(x => Words(x, "name")).OfType<string>()) : Words(Part(i, "show"), "name") ?? "";
                var art = (Shots(Part(i, "album")) is { Count: > 0 } s ? s : Shots(i)).FirstOrDefault() ?? ""; bool on = !(Part(r, "actions") is { } f && Part(f, "disallows") is { } no && no.TryGetProperty("skipping_next", out var skip) && skip.ValueKind == JsonValueKind.True);
                if (Words(i, "uri") is { } uri && Regex.IsMatch(uri, "^spotify:(track|episode):[A-Za-z0-9]{22}$")) song = new(Words(i, "name") ?? "", by, Films.IsSpotify(art) ? art : "", on, uri, []);
            }
            return new(device, r.TryGetProperty("is_playing", out var p) && p.ValueKind == JsonValueKind.True, Whole(r, "progress_ms") / 1000.0, length, song, r.TryGetProperty("shuffle_state", out var mix) && mix.ValueKind == JsonValueKind.True || Words(r, "repeat_state") is not (null or "off"), Words(Part(r, "context"), "uri") is { } from && Regex.IsMatch(from, "^spotify:(album|playlist|artist|show):[A-Za-z0-9]{22}$") ? from : null);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return null; }
    }

    async Task Renew(CancellationToken stop)
    {
        // Saved at once: Spotify may replace the old refresh token, which then no longer works.
        now = await Token(http, now.ClientId, new() { ["grant_type"] = "refresh_token", ["refresh_token"] = now.Refresh, ["client_id"] = now.ClientId }, now, stop);
        keep(now);
    }

    static async Task<(HttpStatusCode, string, TimeSpan)> Send(HttpClient http, Func<HttpRequestMessage> make, CancellationToken stop)
    {
        try { using var m = make(); using var a = await http.SendAsync(m, stop); return (a.StatusCode, await a.Content.ReadAsStringAsync(stop), a.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2)); }
        catch (HttpRequestException) { throw new ConnectionException("Spotify could not be reached. Check your internet connection."); }
        catch (TaskCanceledException) when (!stop.IsCancellationRequested) { throw new ConnectionException("Spotify took too long to answer. Try again later."); }
    }

    static JsonDocument Parse(string text) { try { return JsonDocument.Parse(text); } catch (JsonException) { throw new ConnectionException("Spotify sent something unreadable. Try again later."); } }
    static JsonElement? Part(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Object ? v : null;
    static string? Words(JsonElement? e, string n) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
    static long Whole(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var i) ? i : 0;
    static List<string> Shots(JsonElement? e) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty("images", out var v) && v.ValueKind == JsonValueKind.Array
        ? v.EnumerateArray().OrderByDescending(i => Whole(i, "width")).Select(i => Words(i, "url")).OfType<string>().Where(u => u.StartsWith("https://", StringComparison.Ordinal)).ToList() : new();
    static string Random(int bytes) => Base64(RandomNumberGenerator.GetBytes(bytes));
    static string Base64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
