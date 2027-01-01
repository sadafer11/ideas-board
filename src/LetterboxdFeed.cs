using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace IdeasBoard;

/// TmdbSeriesId is set instead of TmdbId for a TV series. FilmUrl is the film's own page on Letterboxd.
public sealed record FeedEntry(string Title, int? Year, int? TmdbId, DateOnly? WatchedOn, double? Rating,
    bool Liked, bool Rewatch, string? PosterUrl, DateTimeOffset Published, int? TmdbSeriesId = null, string? FilmUrl = null);

/// Reads the public diary feed of a Letterboxd member. It holds recent diary entries only, never the watchlist.
/// On 30 December 2026 two real feeds held 10 entries each, so older films can only come from an export.
public sealed partial class LetterboxdFeed(HttpClient http)
{
    static readonly XNamespace L = "https://letterboxd.com", T = "https://themoviedb.org";

    [GeneratedRegex(@"^(?:(?:https?://)?(?:www\.)?letterboxd\.com/)?@?([A-Za-z0-9_-]{2,30})/?$")] private static partial Regex Member();
    [GeneratedRegex("<img[^>]+src=\"(https://[^\"]+)\"")] private static partial Regex Image();

    [GeneratedRegex(@"^https://letterboxd\.com/[A-Za-z0-9_-]+/film/([a-z0-9-]+)(?:/|$)")] private static partial Regex Entry();

    /// Takes a name, an @name or a pasted profile address. Null when it is none of these.
    public static string? NameFrom(string typed) => Member().Match(typed.Trim()) is { Success: true } m ? m.Groups[1].Value : null;

    public async Task<List<FeedEntry>> Get(string member, CancellationToken stop = default)
    {
        var name = NameFrom(member) ?? throw new ConnectionException("That does not look like a Letterboxd name. Type the name from your profile address.");
        try
        {
            using var answer = await http.GetAsync($"https://letterboxd.com/{name}/rss/", stop);
            if (answer.StatusCode == HttpStatusCode.NotFound) throw new ConnectionException($"Letterboxd has no public profile called {name}.");
            if (!answer.IsSuccessStatusCode) throw new ConnectionException($"Letterboxd did not send your diary (error {(int)answer.StatusCode}). Try again later.");
            return Read(await answer.Content.ReadAsStringAsync(stop));
        }
        catch (HttpRequestException e) { throw new ConnectionException("Letterboxd could not be reached. Check your internet connection.", e); }
        catch (TaskCanceledException e) when (!stop.IsCancellationRequested) { throw new ConnectionException("Letterboxd took too long to answer. Try again later.", e); }
    }

    public static List<FeedEntry> Read(string xml)
    {
        XDocument doc;
        try
        {
            using var r = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            doc = XDocument.Load(r);
        }
        catch (XmlException e) { throw new ConnectionException("Letterboxd sent something that is not a diary feed. Try again later.", e); }

        var result = new List<FeedEntry>();
        foreach (var i in doc.Descendants("item"))
        {
            // Lists are in the feed too. They have no film title.
            if ((string?)i.Element(L + "filmTitle") is not { Length: > 0 } title) continue;
            if (!DateTimeOffset.TryParseExact((string?)i.Element("pubDate"), "ddd, d MMM yyyy HH:mm:ss zzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out var published)) continue;
            var picture = Image().Match((string?)i.Element("description") ?? "");
            var link = Entry().Match((string?)i.Element("link") ?? "");
            result.Add(new FeedEntry(title, Number(i.Element(L + "filmYear")), Number(i.Element(T + "movieId")),
                Parse.Day((string?)i.Element(L + "watchedDate")), Parse.Stars((string?)i.Element(L + "memberRating")),
                (string?)i.Element(L + "memberLike") == "Yes", (string?)i.Element(L + "rewatch") == "Yes",
                picture.Success ? WebUtility.HtmlDecode(picture.Groups[1].Value) : null, published,
                Number(i.Element(T + "tvId")), link.Success ? $"https://letterboxd.com/film/{link.Groups[1].Value}/" : null));
        }
        return result;
    }

    static int? Number(XElement? e) => int.TryParse((string?)e, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
}
