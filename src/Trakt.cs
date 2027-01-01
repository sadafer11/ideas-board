using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// One TV series. Id is Trakt's own number and stays the same. Posters: give TmdbSeriesId to Tmdb.GetSeries.
/// Seen counts different episodes, without specials. Aired is 0 when Trakt did not say.
public sealed record TraktShow(int Id, string Title, int? Year, int? TmdbSeriesId, string? Slug, int Seen, int Aired, DateTimeOffset? LastWatched, DateTimeOffset? Listed)
{
    public string Url => "https://trakt.tv/shows/" + (Slug ?? Id.ToString(CultureInfo.InvariantCulture));
    /// 0 to 1, for a progress ring. Null when it is not known.
    public double? Progress => Aired > 0 ? Math.Min(1, (double)Seen / Aired) : null;
}

/// Reads the series someone watches and their watchlist from a public Trakt profile. No sign-in: only the Client ID of a Trakt app registration.
public sealed partial class Trakt(HttpClient http, string clientId)
{
    const string Api = "https://api.trakt.tv/";
    const int MostPages = 50;
    readonly string clientId = clientId.Trim();

    [GeneratedRegex(@"^(?:(?:https?://)?(?:www\.|app\.)?trakt\.tv/(?:users|profile)/)?@?([A-Za-z0-9._-]{2,60})(?:/.*)?$", RegexOptions.IgnoreCase)] private static partial Regex Profile();
    public static string? NameFrom(string typed) => Profile().Match(typed.Trim()) is { Success: true } m ? m.Groups[1].Value : null;

    /// Watched last comes first.
    public async Task<List<TraktShow>> Watched(string name, CancellationToken stop = default) =>
        (await All(name, "watched/shows?extended=progress&limit=100", stop)).OrderByDescending(s => s.LastWatched).ToList();

    public async Task<List<TraktShow>> Watchlist(string name, CancellationToken stop = default) =>
        (await All(name, "watchlist/shows?limit=100", stop)).OrderByDescending(s => s.Listed).ToList();

    async Task<List<TraktShow>> All(string typed, string path, CancellationToken stop)
    {
        var name = NameFrom(typed) ?? throw new ConnectionException("That does not look like a Trakt name. Paste the address of your profile page.");
        if (clientId.Length < 32 || !clientId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')) throw new ConnectionException("That is not a Trakt Client ID. Copy it again from your app's page on Trakt.");
        var all = new Dictionary<int, TraktShow>();
        for (int page = 1, pages = 1; page <= pages && page <= MostPages; page++)
        {
            var (text, count) = await Load($"users/{Uri.EscapeDataString(name)}/{path}&page={page}", name, stop); pages = count;
            try
            {
                using var doc = JsonDocument.Parse(text);
                foreach (var row in doc.RootElement.EnumerateArray())
                {
                    if (!row.TryGetProperty("show", out var s) || !s.TryGetProperty("ids", out var ids) || Whole(ids, "trakt") is not { } id) continue;
                    int seen = 0;
                    if ((row.TryGetProperty("seasons", out var seasons) || s.TryGetProperty("seasons", out seasons)) && seasons.ValueKind == JsonValueKind.Array)
                        foreach (var x in seasons.EnumerateArray())
                            if (Whole(x, "number") is > 0 && x.TryGetProperty("episodes", out var e) && e.ValueKind == JsonValueKind.Array) seen += e.GetArrayLength();
                    all[id] = new(id, Words(s, "title") ?? "", Whole(s, "year"), Whole(ids, "tmdb"), Words(ids, "slug"), seen, Whole(s, "aired_episodes") ?? 0, Time(row, "last_watched_at"), Time(row, "listed_at"));
                }
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException) { throw new ConnectionException("Trakt sent something unreadable. Try again later.", e); }
        }
        return all.Values.ToList();
    }

    async Task<(string, int)> Load(string path, string name, CancellationToken stop)
    {
        try
        {
            using var ask = new HttpRequestMessage(HttpMethod.Get, Api + path);
            ask.Headers.Add("trakt-api-version", "2"); ask.Headers.Add("trakt-api-key", clientId); ask.Headers.UserAgent.ParseAdd("IdeasBoard/1.0");
            using var a = await http.SendAsync(ask, stop);
            if (a.IsSuccessStatusCode) return (await a.Content.ReadAsStringAsync(stop), a.Headers.TryGetValues("X-Pagination-Page-Count", out var v) && int.TryParse(v.FirstOrDefault(), out var n) ? n : 1);
            throw new ConnectionException((int)a.StatusCode switch
            {
                401 => $"The Trakt profile {name} is private. Set it to public in Trakt's settings.",
                403 => "Trakt did not accept this Client ID. Copy it again from Trakt's developer page. Trakt deletes ones that go unused for 30 days.",
                404 => $"Trakt has no profile called {name}.",
                429 => "Trakt asks us to slow down. Try again in a few minutes.",
                _ => $"Trakt did not answer properly (error {(int)a.StatusCode}). Try again later.",
            });
        }
        catch (HttpRequestException e) { throw new ConnectionException("Trakt could not be reached. Check your internet connection.", e); }
        catch (TaskCanceledException e) when (!stop.IsCancellationRequested) { throw new ConnectionException("Trakt took too long to answer. Try again later.", e); }
    }

    static string? Words(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
    static int? Whole(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;
    static DateTimeOffset? Time(JsonElement e, string n) => DateTimeOffset.TryParse(Words(e, n), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null;
}
