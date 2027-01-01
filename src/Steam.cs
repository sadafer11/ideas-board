using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// One owned game. Pictures are addresses, best first: an upright 600 x 900 cover, then a wide one.
public sealed record SteamGame(int AppId, string Name, TimeSpan Played, TimeSpan PlayedLastTwoWeeks, DateTimeOffset? LastPlayed, List<string> Pictures)
{
    public string Url => "https://store.steampowered.com/app/" + AppId;
    /// Opens the game itself, when Steam is on this PC.
    public string RunUrl => "steam://run/" + AppId;
}

/// Reads the games in a Steam library. It needs the person's own key: Steam shows game lists only to signed-in people or keys.
public sealed partial class Steam(HttpClient http, string key)
{
    const string Api = "https://api.steampowered.com/", Pictures = "https://shared.fastly.steamstatic.com/store_item_assets/";
    readonly string key = key.Trim();

    [GeneratedRegex(@"^(?:(?:https?://)?(?:www\.)?steamcommunity\.com/(id|profiles)/)?([A-Za-z0-9_-]{2,64})/?(?:[?#].*)?$", RegexOptions.IgnoreCase)] private static partial Regex Profile();
    [GeneratedRegex(@"^7656119\d{10}$")] private static partial Regex Number();

    /// The profile name or number from a pasted address. Null when it is neither.
    public static string? ProfileFrom(string typed) => Profile().Match(typed.Trim()) is { Success: true } m ? m.Groups[2].Value : null;

    /// The whole library, last played first. Takes a profile address, a profile name or a 17-digit Steam number.
    public async Task<List<SteamGame>> Library(string profile, CancellationToken stop = default)
    {
        if (key.Length != 32 || !key.All(char.IsAsciiHexDigit)) throw new ConnectionException("That is not a Steam key. It is one piece of 32 letters and digits.");
        var who = ProfileFrom(profile) ?? throw new ConnectionException("That does not look like a Steam profile. Paste the address of your profile page.");
        if (!Number().IsMatch(who))
        {
            using var found = await Ask($"ISteamUser/ResolveVanityURL/v1/?key={key}&vanityurl={Uri.EscapeDataString(who)}", stop);
            who = Inside(found, "steamid") is { ValueKind: JsonValueKind.String } s ? s.GetString()! : throw new ConnectionException($"Steam has no profile called {who}. Paste the address of your profile page.");
        }
        using var doc = await Ask($"IPlayerService/GetOwnedGames/v1/?key={key}&steamid={who}&include_appinfo=true&include_played_free_games=true&skip_unvetted_apps=false", stop);
        if (Inside(doc, "game_count") == null) throw new ConnectionException("Steam keeps this game list private. Use the key of the same account, or set Game details to Public in Steam's privacy settings.");
        var games = new List<SteamGame>();
        if (Inside(doc, "games") is { ValueKind: JsonValueKind.Array } list)
            foreach (var g in list.EnumerateArray())
                if (Whole(g, "appid") is > 0 and <= int.MaxValue and var id)
                    games.Add(new((int)id, Words(g, "name") ?? "Game " + id, TimeSpan.FromMinutes(Whole(g, "playtime_forever")), TimeSpan.FromMinutes(Whole(g, "playtime_2weeks")),
                        Whole(g, "rtime_last_played") is > 86400 and var t ? DateTimeOffset.FromUnixTimeSeconds(t) : null, new()));
        var covers = await Covers(games.Select(g => g.AppId).ToList(), stop);
        return games.Select(g => g with { Pictures = covers.GetValueOrDefault(g.AppId) ?? Usual(g.AppId) })
            .OrderByDescending(g => g.LastPlayed ?? DateTimeOffset.MinValue).ThenByDescending(g => g.Played).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// Newer games keep their covers under a name that cannot be guessed, so the store is asked, 50 at a time.
    /// A failure here is not worth losing the library for: those games get the usual addresses.
    async Task<Dictionary<int, List<string>>> Covers(List<int> ids, CancellationToken stop)
    {
        var all = new Dictionary<int, List<string>>();
        foreach (var part in ids.Chunk(50))
            try
            {
                var ask = "{\"ids\":[" + string.Join(',', part.Select(i => "{\"appid\":" + i.ToString(CultureInfo.InvariantCulture) + "}")) + "],\"context\":{\"language\":\"english\",\"country_code\":\"US\"},\"data_request\":{\"include_assets\":true}}";
                using var doc = await Ask("IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(ask), stop);
                if (Inside(doc, "store_items") is not { ValueKind: JsonValueKind.Array } items) continue;
                foreach (var i in items.EnumerateArray())
                {
                    if (!i.TryGetProperty("assets", out var a) || a.ValueKind != JsonValueKind.Object || Words(a, "asset_url_format") is not { } format) continue;
                    var found = new[] { "library_capsule_2x", "library_capsule", "header" }.Select(n => Words(a, n)).OfType<string>().Select(f => Pictures + format.Replace("${FILENAME}", f)).ToList();
                    if (found.Count > 0) all[(int)Whole(i, "appid")] = found;
                }
            }
            catch (ConnectionException) { break; }
        return all;
    }

    static List<string> Usual(int id) => [$"{Pictures}steam/apps/{id}/library_600x900.jpg", $"{Pictures}steam/apps/{id}/header.jpg"];

    async Task<JsonDocument> Ask(string path, CancellationToken stop)
    {
        try
        {
            using var answer = await http.GetAsync(Api + path, stop);
            if (answer.IsSuccessStatusCode) return JsonDocument.Parse(await answer.Content.ReadAsStringAsync(stop));
            throw new ConnectionException(answer.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Steam did not accept this key. Check that all of it was pasted.",
                HttpStatusCode.TooManyRequests => "Steam asks us to slow down. Try again in a few minutes.",
                _ => $"Steam did not answer properly (error {(int)answer.StatusCode}). Try again later.",
            });
        }
        // The address has the key in it, so it is kept out of every message.
        catch (HttpRequestException) { throw new ConnectionException("Steam could not be reached. Check your internet connection."); }
        catch (JsonException) { throw new ConnectionException("Steam sent something unreadable. Try again later."); }
        catch (TaskCanceledException) when (!stop.IsCancellationRequested) { throw new ConnectionException("Steam took too long to answer. Try again later."); }
    }

    static JsonElement? Inside(JsonDocument d, string n) => d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty("response", out var r) && r.ValueKind == JsonValueKind.Object && r.TryGetProperty(n, out var v) ? v : null;
    static string? Words(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
    static long Whole(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var i) ? i : 0;
}
