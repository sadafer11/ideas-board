using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace IdeasBoard;

public sealed record FoundFilm(int TmdbId, string Title, string? OriginalTitle, int? Year, double? GeneralRating, int Votes, string? PosterUrl, string? Overview);

/// Film search and general ratings from TMDB. The app must show TMDB's logo and this notice in its About page.
public sealed class Tmdb(HttpClient http, string key)
{
    public const string Notice = "This product uses the TMDB API but is not endorsed or certified by TMDB.";
    const string Api = "https://api.themoviedb.org/3/", Pictures = "https://image.tmdb.org/t/p/w342";
    readonly string key = key.Trim();

    public async Task<List<FoundFilm>> Search(string words, int? year = null, CancellationToken stop = default)
    {
        if (string.IsNullOrWhiteSpace(words)) return new();
        var q = "search/movie?include_adult=false&query=" + Uri.EscapeDataString(words.Trim());
        if (year != null) q += "&year=" + year.Value.ToString(CultureInfo.InvariantCulture);
        using var doc = await Ask(q, stop);
        return doc!.RootElement.TryGetProperty("results", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(Film).ToList() : new();
    }

    /// Null when TMDB no longer has this film.
    public async Task<FoundFilm?> Get(int id, CancellationToken stop = default)
    {
        using var doc = await Ask("movie/" + id.ToString(CultureInfo.InvariantCulture), stop, missingIsNull: true);
        return doc == null ? null : Film(doc.RootElement);
    }

    /// The same for a TV series. Its number is a series number, not a film number.
    public async Task<FoundFilm?> GetSeries(int id, CancellationToken stop = default)
    {
        using var doc = await Ask("tv/" + id.ToString(CultureInfo.InvariantCulture), stop, missingIsNull: true);
        return doc == null ? null : Film(doc.RootElement);
    }

    /// Fills in the general rating, poster and description. False when no film clearly matches: it never guesses.
    public async Task<bool> Fill(Film film, CancellationToken stop = default)
    {
        FoundFilm? found;
        if (film.TmdbSeriesId is { } tv) found = await GetSeries(tv, stop);
        else if (film.TmdbId is { } id) found = await Get(id, stop);
        else
        {
            var all = await Search(film.Title, film.Year, stop);
            var named = all.Where(f => Same(f.Title, film.Title) || Same(f.OriginalTitle, film.Title)).ToList();
            var exact = named.Where(f => f.Year == film.Year).ToList();
            // Release years can differ by one between the two sites.
            var near = exact.Count > 0 ? exact : named.Where(f => film.Year == null || Math.Abs((f.Year ?? 0) - film.Year.Value) <= 1).ToList();
            found = near.Count == 1 ? near[0] : null;
        }
        if (found == null) return false;
        if (film.TmdbSeriesId == null) film.TmdbId = found.TmdbId;
        film.GeneralRating = found.GeneralRating;
        film.Votes = found.Votes;
        film.PosterUrl = found.PosterUrl ?? film.PosterUrl;
        film.Overview = found.Overview ?? film.Overview;
        film.GeneralCheckedAt = DateTimeOffset.Now;
        return true;
    }

    async Task<JsonDocument?> Ask(string path, CancellationToken stop, bool missingIsNull = false)
    {
        try
        {
            for (int attempt = 0; ; attempt++)
            {
                // TMDB hands out a short key and a long token. Either one works here.
                bool token = key.Length > 40;
                using var ask = new HttpRequestMessage(HttpMethod.Get, Api + path + (token ? "" : (path.Contains('?') ? "&" : "?") + "api_key=" + Uri.EscapeDataString(key)));
                if (token) ask.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                using var answer = await http.SendAsync(ask, stop);
                if (answer.StatusCode == HttpStatusCode.TooManyRequests && attempt < 2)
                {
                    var wait = answer.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(1 + attempt);
                    await Task.Delay(wait > TimeSpan.FromSeconds(10) ? TimeSpan.FromSeconds(10) : wait, stop);
                    continue;
                }
                if (answer.StatusCode == HttpStatusCode.Unauthorized) throw new ConnectionException("TMDB did not accept this key. Check that all of it was pasted.");
                if (answer.StatusCode == HttpStatusCode.NotFound && missingIsNull) return null;
                if (!answer.IsSuccessStatusCode) throw new ConnectionException($"TMDB did not answer properly (error {(int)answer.StatusCode}). Try again later.");
                return JsonDocument.Parse(await answer.Content.ReadAsStringAsync(stop));
            }
        }
        catch (HttpRequestException e) { throw new ConnectionException("TMDB could not be reached. Check your internet connection.", e); }
        catch (JsonException e) { throw new ConnectionException("TMDB sent something unreadable. Try again later.", e); }
        catch (TaskCanceledException e) when (!stop.IsCancellationRequested) { throw new ConnectionException("TMDB took too long to answer. Try again later.", e); }
    }

    static FoundFilm Film(JsonElement f)
    {
        string? Words(string n) => f.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
        int votes = f.TryGetProperty("vote_count", out var c) && c.TryGetInt32(out var n) ? n : 0;
        double? score = votes > 0 && f.TryGetProperty("vote_average", out var a) ? a.GetDouble() : null;
        // Series use other words for the same things.
        var date = Words("release_date") ?? Words("first_air_date");
        return new FoundFilm(f.GetProperty("id").GetInt32(), Words("title") ?? Words("name") ?? "", Words("original_title") ?? Words("original_name"),
            date?.Length >= 4 && int.TryParse(date.AsSpan(0, 4), out var y) ? y : null, score, votes,
            Words("poster_path") is { } p ? Pictures + p : null, Words("overview"));
    }

    static bool Same(string? a, string b) => a != null && Plain(a) == Plain(b);
    static string Plain(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
