using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// Reads the name and the picture of a web page, for link elements.
public static class Web
{
    const int MostPage = 2_000_000, MostPicture = 10_000_000;
    static readonly HttpClient Http = Make();
    static HttpClient Make()
    {
        HttpMessageHandler line = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All, MaxAutomaticRedirections = 6 };
#if FAKE
        line = new Films.Fake { InnerHandler = line };
#endif
        var h = new HttpClient(line) { Timeout = TimeSpan.FromSeconds(12) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; IdeasBoard/0.6)");
        h.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,image/*;q=0.9,*/*;q=0.8");
        return h;
    }

    /// Accepts what people type or paste ("example.com/x" too). Only web addresses, never other kinds of link.
    public static string? Address(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || text.Length > 4000 || text.Any(char.IsWhiteSpace)) return null;
        if (!text.Contains("://")) { if (!Regex.IsMatch(text, @"^[\w-]+(\.[\w-]+)+([/?#:].*)?$")) return null; text = "https://" + text; }
        return Uri.TryCreate(text, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && u!.Host.Contains('.') ? u.AbsoluteUri : null;
    }

    public static string Site(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) ? (u.Host.StartsWith("www.") ? u.Host[4..] : u.Host) : url;

    public sealed record Page(string? Title, string? File, double W, double H, string? By = null, double Shape = 0);

    public static async Task<Page?> Look(string url)
    {
        try
        {
            string? title = null, picture = null; var at = new Uri(url);
            if (Covers.Short(url)) { var (_, _, end) = await Get(url, MostPage); if (end.Host != at.Host || end.AbsolutePath != at.AbsolutePath) { url = end.AbsoluteUri; at = end; } }
            if (Covers.Knows(url) && await new Covers(Http).Get(url) is { } c)
            {   // These sites give a video's or a song's own cover.
                foreach (var address in c.Pictures)
                {
                    if (Films.IsSpotify(address)) { if (await Films.Poster(address) is { } own) return new(c.Title, own.File, own.W, own.H, c.By, 1); continue; }
                    var (data, type, _) = await Get(address, MostPicture);
                    if (data != null && Keep(data, type, c.Site) is { } k) return new(c.Title, k.File, k.W, k.H, c.By, (double)c.Height / Math.Max(1, c.Width));
                }
                title = c.Title;
                // Reddit does not let other apps read its pages.
                if (c.Site == "Reddit") return new(title, null, 0, 0, c.By);
            }
            if (title == null)
            {
                var (data, type, end) = await Get(url, MostPage);
                if (data == null) return null;
                if (type.StartsWith("image/")) { var own = Keep(data, type, Path.GetFileNameWithoutExtension(at.AbsolutePath)); return own is { } o ? new(Uri.UnescapeDataString(Path.GetFileName(at.AbsolutePath)), o.File, o.W, o.H) : null; }
                if (!type.Contains("html")) return new(null, null, 0, 0);
                at = end; (title, picture) = Read(Decode(data, type));
            }
            if (picture != null && Uri.TryCreate(at, picture, out var p) && p.Scheme is "http" or "https")
            {
                var (data, type, _) = await Get(p!.AbsoluteUri, MostPicture);
                if (data != null && Keep(data, type, Site(url)) is { } k) return new(title, k.File, k.W, k.H);
            }
            return new(title, null, 0, 0);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UriFormatException or UnauthorizedAccessException) { return null; }
    }

    static (string File, double W, double H)? Keep(byte[] data, string type, string name)
    {
        string end = type switch { "image/png" => ".png", "image/webp" => ".webp", "image/gif" => ".gif", "image/bmp" => ".bmp", _ => ".jpg" };
        return Pictures.Import(new MemoryStream(data), name, end) is { W: >= 40, H: >= 40 } r ? r : null;
    }

    static async Task<(byte[]? Data, string Type, Uri End)> Get(string url, int most)
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        using var a = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stop.Token);
        var end = a.RequestMessage?.RequestUri ?? new Uri(url);
        string type = a.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? "", charset = a.Content.Headers.ContentType?.CharSet ?? "";
        if (!a.IsSuccessStatusCode) return (null, type, end);
        bool page = type.Contains("html");
        using var from = await a.Content.ReadAsStreamAsync(stop.Token); using var to = new MemoryStream(); var part = new byte[32768]; int n;
        while ((n = await from.ReadAsync(part, stop.Token)) > 0)
        {
            to.Write(part, 0, n);
            if (to.Length > most) { if (page) break; return (null, type, end); }
        }
        return (to.ToArray(), page && charset != "" ? type + ";" + charset.Trim('"').ToLowerInvariant() : type, end);
    }

    static string Decode(byte[] d, string type)
    {
        var head = Encoding.Latin1.GetString(d, 0, Math.Min(d.Length, 3000));
        bool latin = type.Contains("8859-1") || type.Contains("1252") || (!type.Contains(';') && Regex.IsMatch(head, @"charset=[""']?(iso-8859-1|windows-1252)", RegexOptions.IgnoreCase));
        return (latin ? Encoding.Latin1 : Encoding.UTF8).GetString(d);
    }

    public static (string? Title, string? Picture) Read(string html)
    {
        var wait = TimeSpan.FromSeconds(1); var found = new Dictionary<string, string>();
        try
        {
            foreach (Match m in Regex.Matches(html, @"<meta\s[^>]{1,3000}>", RegexOptions.IgnoreCase, wait))
            {
                string? Part(string name) { var v = Regex.Match(m.Value, name + @"\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase, wait); return v.Success ? v.Groups[1].Value + v.Groups[2].Value : null; }
                if ((Part(@"\bproperty") ?? Part(@"\bname")) is { } key && Part(@"\bcontent") is { Length: > 0 } value) found.TryAdd(key.ToLowerInvariant(), WebUtility.HtmlDecode(value).Trim());
            }
            string? title = found.GetValueOrDefault("og:title") ?? found.GetValueOrDefault("twitter:title");
            if (title == null && Regex.Match(html, @"<title[^>]*>([^<]{1,600})", RegexOptions.IgnoreCase, wait) is { Success: true } t) title = WebUtility.HtmlDecode(t.Groups[1].Value);
            title = title == null ? null : Regex.Replace(title, @"\s+", " ", RegexOptions.None, wait).Trim();
            if (title?.Length > 160) title = title[..157] + "…";
            return (title == "" ? null : title, found.GetValueOrDefault("og:image") ?? found.GetValueOrDefault("og:image:url") ?? found.GetValueOrDefault("twitter:image"));
        }
        catch (RegexMatchTimeoutException) { return (null, null); }
    }
}
