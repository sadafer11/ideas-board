using System.Text.Json;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// The picture for a pasted link. Pictures are addresses, best first: use the first one that loads.
/// Width and Height give the shape to draw before the picture is there.
public sealed record Cover(string Site, string? Title, string? By, List<string> Pictures, int Width, int Height);

/// Titles and covers for sites that offer them without an account or key.
/// For any other site this answers null: read the page itself instead, as link cards already do.
public sealed partial class Covers(HttpClient http)
{
    sealed record Source(string Site, string Ask, int W, int H, params string[] Hosts);

    // Asking addresses are from https://github.com/iamcal/oembed. Shapes are what each site normally uses.
    static readonly Source[] Sources =
    [
        new("YouTube", "https://www.youtube.com/oembed", 1280, 720, "youtube.com", "youtu.be"),
        new("Spotify", "https://open.spotify.com/oembed", 300, 300, "open.spotify.com", "spotify.link"),
        new("Vimeo", "https://vimeo.com/api/oembed.json", 1280, 720, "vimeo.com"),
        new("SoundCloud", "https://soundcloud.com/oembed", 500, 500, "soundcloud.com"),
        new("Pinterest", "https://www.pinterest.com/oembed.json", 600, 900, "pinterest.com", "pinterest.es", "pinterest.co.uk", "pinterest.fr", "pinterest.de", "pinterest.it", "pinterest.pt", "pinterest.ca", "pinterest.com.mx", "pinterest.com.au", "pinterest.ch", "pinterest.at", "pinterest.ie", "pinterest.se", "pinterest.dk", "pinterest.nz", "pinterest.jp", "pinterest.cl"),
        // Reddit gives the title of a post, and no picture.
        new("Reddit", "https://www.reddit.com/oembed", 1200, 630, "reddit.com"),
    ];

    [GeneratedRegex(@"(?:youtu\.be/|[?&]v=|/(?:shorts|embed|live|v)/)([A-Za-z0-9_-]{11})(?![A-Za-z0-9_-])")] private static partial Regex Video();

    static Source? For(string url) => Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && u.Scheme is "https" or "http"
        ? Sources.FirstOrDefault(s => s.Hosts.Any(h => u!.Host.Equals(h, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase)))
        : null;

    [GeneratedRegex(@"/r/([A-Za-z0-9_]{2,30})(?:/comments/[a-z0-9]+(?:/([^/?#]+))?)?", RegexOptions.IgnoreCase)] private static partial Regex Post();
    [GeneratedRegex(@"/pin/(?:[^/?#]*--)?(\d+)")] private static partial Regex Pin();
    /// What the address of a post tells: where it is, and roughly its title.
    public static (string? Title, string By)? Reddit(string url)
    {
        if (For(url)?.Site != "Reddit" || Post().Match(url) is not { Success: true } m) return null;
        var words = m.Groups[2].Success ? Uri.UnescapeDataString(m.Groups[2].Value).Replace('_', ' ').Trim() : ""; return (words == "" ? null : char.ToUpper(words[0]) + words[1..], "r/" + m.Groups[1].Value);
    }
    /// Short addresses have to be followed to know what they are about.
    public static bool Short(string url) => Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && (u.Host is "pin.it" or "www.pin.it" or "redd.it" or "www.redd.it" || For(url)?.Site == "Reddit" && Regex.IsMatch(u.AbsolutePath, "^/(r|u|user)/[^/]+/s/"));

    public static bool Knows(string url) => For(url) != null;

    public async Task<Cover?> Get(string url, CancellationToken stop = default)
    {
        url = url.Trim();
        if (For(url) is not { } s) return null;
        if (s.Site == "Pinterest") { if (Pin().Match(url) is not { Success: true } pin) return null; url = "https://www.pinterest.com/pin/" + pin.Groups[1].Value + "/"; }
        var pictures = new List<string>(); bool upright = false;
        if (s.Site == "YouTube" && Video().Match(url) is { Success: true } v)
        {
            // The large picture does not exist for every video.
            pictures.Add($"https://i.ytimg.com/vi/{v.Groups[1].Value}/maxresdefault.jpg");
            upright = url.Contains("/shorts/");
        }
        string? title = null, by = null; int w = s.W, h = s.H;
        try
        {
            using var answer = await http.GetAsync(s.Ask + "?format=json&url=" + Uri.EscapeDataString(url), stop);
            if (answer.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(stop));
                var r = doc.RootElement;
                string? Words(string n) => r.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.String && x.GetString() is { Length: > 0 } t ? t : null;
                int Size(string n) => r.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out var i) ? i : 0;
                title = Words("title"); by = Words("author_name");
                if (Words("thumbnail_url") is { } p && p.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    // Pinterest answers with a small one; the same picture is there larger.
                    if (s.Site == "Pinterest" && Regex.Replace(p, @"(?<=pinimg\.com/)\d+x\d*(?=/)", "736x") is var large && large != p) pictures.Add(large);
                    pictures.Add(p);
                    // YouTube gives the size of a picture with black bars, so its own shape is kept.
                    if (s.Site != "YouTube" && Size("thumbnail_width") is > 0 and var tw && Size("thumbnail_height") is > 0 and var th) (w, h) = (tw, th);
                }
            }
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException || e is TaskCanceledException && !stop.IsCancellationRequested) { }
        if (s.Site == "Reddit" && Reddit(url) is { } post) { title ??= post.Title; by = post.By; }
        if (upright) (w, h) = (h, w);
        return title == null && pictures.Count == 0 ? null : new Cover(s.Site, title, by, pictures, w, h);
    }
}
