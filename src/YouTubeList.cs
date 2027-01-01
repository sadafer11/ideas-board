using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace IdeasBoard;

/// Id stays the same for ever, so a refresh can tell what is new. Length is only known with a key.
/// Pictures are best first; cut them to 16:9 from the middle, because the second one has black bars.
public sealed record YouTubeVideo(string Id, string Title, string? By, DateTimeOffset? Published, TimeSpan? Length, List<string> Pictures)
{
    public string Url => "https://www.youtube.com/watch?v=" + Id;
}

/// Complete is false when there may be more videos than the ones here.
public sealed record YouTubeList(string Id, string Title, string? By, string Url, bool IsChannel, List<YouTubeVideo> Videos, bool Complete);

/// Turns a playlist or channel address into its videos. Without a key it reads YouTube's public feed: the first 15 of a playlist,
/// or a channel's 15 newest. With a free YouTube Data API key it reads up to 500, with lengths.
/// Private lists, Watch later among them, are open to no app without a Google sign-in.
public sealed partial class YouTube(HttpClient http, string? key = null)
{
    const int FeedSize = 15, Most = 500;
    static readonly XNamespace A = "http://www.w3.org/2005/Atom", Y = "http://www.youtube.com/xml/schemas/2015", M = "http://search.yahoo.com/mrss/";
    readonly string? key = string.IsNullOrWhiteSpace(key) ? null : key.Trim();

    [GeneratedRegex(@"^(?:https?://)?(?:www\.|m\.|music\.)?youtube\.com/playlist\?(?:.*&)?list=([A-Za-z0-9_-]{2,64})", RegexOptions.IgnoreCase)] private static partial Regex Playlist();
    [GeneratedRegex(@"^(?:https?://)?(?:www\.|m\.)?youtube\.com/channel/(UC[A-Za-z0-9_-]{22})", RegexOptions.IgnoreCase)] private static partial Regex Channel();
    [GeneratedRegex(@"^(?:https?://)?(?:www\.|m\.)?youtube\.com/(@[^/?#\s]{2,60})", RegexOptions.IgnoreCase)] private static partial Regex Handle();
    [GeneratedRegex("feeds/videos\\.xml\\?channel_id=(UC[A-Za-z0-9_-]{22})")] private static partial Regex Advertised();

    /// True for a playlist or channel. A single video, also one opened from a playlist, is for Covers.
    public static bool Knows(string url) { url = url.Trim(); return Playlist().IsMatch(url) || Channel().IsMatch(url) || Handle().IsMatch(url); }

    public async Task<YouTubeList> Get(string url, CancellationToken stop = default)
    {
        url = url.Trim();
        if (Playlist().Match(url) is { Success: true } p)
        {
            var id = p.Groups[1].Value;
            if (id is "WL" or "LL") throw new ConnectionException("Watch later and Liked videos are private, and YouTube does not share them this way. Put the videos in a playlist set to Unlisted and paste its address.");
            return key == null ? await Feed("playlist_id=" + id, id, false, stop) : await Full(id, null, stop);
        }
        string? channel = Channel().Match(url) is { Success: true } c ? c.Groups[1].Value : null;
        var handle = Handle().Match(url) is { Success: true } h ? Uri.UnescapeDataString(h.Groups[1].Value) : null;
        if (channel == null && handle == null) throw new ConnectionException("That is not the address of a YouTube playlist or channel.");
        if (key != null) return await Full(null, channel ?? handle, stop);
        return await Feed("channel_id=" + (channel ??= await Find(handle!, stop)), channel, true, stop);
    }

    // ---------- without a key ----------

    /// The channel's page names its feed. In Europe YouTube may show a cookie question instead, which is the person's to answer, not ours.
    async Task<string> Find(string handle, CancellationToken stop)
    {
        var (code, page) = await Load("https://www.youtube.com/" + Uri.EscapeDataString(handle).Replace("%40", "@"), stop);
        if (code == HttpStatusCode.NotFound) throw new ConnectionException($"YouTube has no channel called {handle}.");
        return Advertised().Match(page) is { Success: true } m ? m.Groups[1].Value
            : throw new ConnectionException("YouTube did not say which channel this is. On the channel's page choose more, Share channel, Copy channel ID, and paste youtube.com/channel/ followed by that ID.");
    }

    async Task<YouTubeList> Feed(string what, string id, bool channel, CancellationToken stop)
    {
        var (code, xml) = await Load("https://www.youtube.com/feeds/videos.xml?" + what, stop);
        if (code is HttpStatusCode.NotFound or HttpStatusCode.BadRequest) throw new ConnectionException(channel ? "YouTube has no such channel." : "YouTube does not share this playlist. If it is yours, set it to Unlisted or Public.");
        if (code != HttpStatusCode.OK) throw new ConnectionException($"YouTube did not answer properly (error {(int)code}). Try again later.");
        return Read(xml, id, channel);
    }

    public static YouTubeList Read(string xml, string id, bool channel)
    {
        XElement feed;
        try
        {
            using var r = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            feed = XDocument.Load(r).Root!;
        }
        catch (XmlException e) { throw new ConnectionException("YouTube sent something unreadable. Try again later.", e); }
        var videos = new List<YouTubeVideo>();
        foreach (var e in feed.Elements(A + "entry"))
            if ((string?)e.Element(Y + "videoId") is { Length: > 0 } v)
                videos.Add(new(v, (string?)e.Element(A + "title") ?? "", (string?)e.Element(A + "author")?.Element(A + "name"),
                    DateTimeOffset.TryParse((string?)e.Element(A + "published"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null, null,
                    Shots(v, (string?)e.Element(M + "group")?.Element(M + "thumbnail")?.Attribute("url"))));
        return new(id, (string?)feed.Element(A + "title") ?? "", (string?)feed.Element(A + "author")?.Element(A + "name"),
            channel ? "https://www.youtube.com/channel/" + id : "https://www.youtube.com/playlist?list=" + id, channel, videos, videos.Count < FeedSize);
    }

    static List<string> Shots(string id, string? other) => [$"https://i.ytimg.com/vi/{id}/maxresdefault.jpg", other is { } o && o.StartsWith("https://", StringComparison.Ordinal) ? o : $"https://i.ytimg.com/vi/{id}/hqdefault.jpg"];

    // ---------- with a key ----------

    async Task<YouTubeList> Full(string? playlist, string? channel, CancellationToken stop)
    {
        string title, id; string? by;
        if (channel != null)
        {
            using var doc = await Ask("channels?part=snippet,contentDetails&" + (channel[0] == '@' ? "forHandle=" : "id=") + Uri.EscapeDataString(channel), stop);
            var c = First(doc) ?? throw new ConnectionException("YouTube has no such channel.");
            id = Words(c, "id")!; title = by = Words(c, "snippet", "title") ?? ""; playlist = Words(c, "contentDetails", "relatedPlaylists", "uploads") ?? "UU" + id[2..];
        }
        else
        {
            using var doc = await Ask("playlists?part=snippet&id=" + playlist, stop);
            var p = First(doc) ?? throw new ConnectionException("YouTube does not share this playlist. If it is yours, set it to Unlisted or Public.");
            id = playlist!; title = Words(p, "snippet", "title") ?? ""; by = Words(p, "snippet", "channelTitle");
        }
        var videos = new List<YouTubeVideo>(); string? next = null;
        do
        {
            using var page = await Ask($"playlistItems?part=snippet,contentDetails&maxResults=50&playlistId={playlist}" + (next == null ? "" : "&pageToken=" + Uri.EscapeDataString(next)), stop);
            foreach (var i in Items(page))
                if (Words(i, "contentDetails", "videoId") is { } v && Words(i, "contentDetails", "videoPublishedAt") is { } day) // gone or private videos have no day
                    videos.Add(new(v, Words(i, "snippet", "title") ?? "", Words(i, "snippet", "videoOwnerChannelTitle"), DateTimeOffset.TryParse(day, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null, null, Shots(v, null)));
            next = Words(page.RootElement, "nextPageToken");
        }
        while (next != null && videos.Count < Most);

        var lengths = new Dictionary<string, TimeSpan>();
        foreach (var part in videos.Select(v => v.Id).Distinct().Chunk(50))
        {
            using var doc = await Ask("videos?part=contentDetails&id=" + string.Join(',', part), stop);
            foreach (var i in Items(doc))
                if (Words(i, "id") is { } v && Words(i, "contentDetails", "duration") is { } d) try { lengths[v] = XmlConvert.ToTimeSpan(d); } catch (FormatException) { }
        }
        // A live video that is still running has length zero.
        return new(id, title, by, channel != null ? "https://www.youtube.com/channel/" + id : "https://www.youtube.com/playlist?list=" + id, channel != null,
            videos.Select(v => lengths.TryGetValue(v.Id, out var l) && l > TimeSpan.Zero ? v with { Length = l } : v).ToList(), next == null);
    }

    async Task<JsonDocument> Ask(string path, CancellationToken stop)
    {
        var (code, text) = await Load("https://www.googleapis.com/youtube/v3/" + path + "&key=" + Uri.EscapeDataString(key!), stop);
        if (code == HttpStatusCode.OK) try { return JsonDocument.Parse(text); } catch (JsonException) { throw new ConnectionException("YouTube sent something unreadable. Try again later."); }
        if (text.Contains("quotaExceeded")) throw new ConnectionException("Your YouTube key has used up its requests for today. It works again tomorrow.");
        if (text.Contains("API_KEY_INVALID") || text.Contains("keyInvalid")) throw new ConnectionException("YouTube did not accept this key. Check that all of it was pasted.");
        if (code == HttpStatusCode.Forbidden && text.Contains("SERVICE_DISABLED")) throw new ConnectionException("This key works, but YouTube Data API v3 is not turned on for it in Google Cloud.");
        if (code == HttpStatusCode.NotFound) throw new ConnectionException("YouTube does not share this playlist. If it is yours, set it to Unlisted or Public.");
        throw new ConnectionException($"YouTube did not answer properly (error {(int)code}). Try again later.");
    }

    async Task<(HttpStatusCode, string)> Load(string url, CancellationToken stop)
    {
        try { using var a = await http.GetAsync(url, stop); return (a.StatusCode, await a.Content.ReadAsStringAsync(stop)); }
        catch (HttpRequestException) { throw new ConnectionException("YouTube could not be reached. Check your internet connection."); }
        catch (TaskCanceledException) when (!stop.IsCancellationRequested) { throw new ConnectionException("YouTube took too long to answer. Try again later."); }
    }

    static IEnumerable<JsonElement> Items(JsonDocument d) => d.RootElement.TryGetProperty("items", out var i) && i.ValueKind == JsonValueKind.Array ? i.EnumerateArray() : [];
    static JsonElement? First(JsonDocument d) { foreach (var i in Items(d)) return i; return null; }
    static string? Words(JsonElement e, params string[] path)
    {
        foreach (var n in path) if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(n, out e)) return null;
        return e.ValueKind == JsonValueKind.String && e.GetString() is { Length: > 0 } s ? s : null;
    }
}
