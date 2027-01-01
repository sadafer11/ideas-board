using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// Picture is a small preview of the file. Its address does not last, so keep the picture. Kind: figma, figjam, slides, buzz, sites or make.
public sealed record FigmaFile(string Id, string Name, string? Folder, string? Picture, string Kind, DateTimeOffset? Changed, string Url);

/// Reads the name and preview of a Figma file from its link. Needs the person's own token. Works for private files they can open.
public sealed partial class Figma(HttpClient http, string token)
{
    readonly string token = token.Trim();

    [GeneratedRegex(@"^(?:https?://)?(?:www\.)?figma\.com/(?:file|design|board|slides|buzz|site|make|proto|deck)/([A-Za-z0-9]{10,64})(?:/branch/([A-Za-z0-9]{10,64}))?(?:[/?#]|$)", RegexOptions.IgnoreCase)] private static partial Regex Link();
    public static string? KeyFrom(string url) => Link().Match(url.Trim()) is { Success: true } m ? (m.Groups[2].Success ? m.Groups[2] : m.Groups[1]).Value : null;

    public async Task<FigmaFile> Get(string url, CancellationToken stop = default)
    {
        var key = KeyFrom(url) ?? throw new ConnectionException("That does not look like a link to a Figma file.");
        if (token == "" || token.Any(c => c is < '!' or > '~')) throw new ConnectionException("That is not a Figma token. It is one piece without spaces.");
        string text;
        try
        {
            using var ask = new HttpRequestMessage(HttpMethod.Get, $"https://api.figma.com/v1/files/{key}/meta"); ask.Headers.Add("X-Figma-Token", token);
            using var a = await http.SendAsync(ask, stop);
            if (!a.IsSuccessStatusCode) throw new ConnectionException(a.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Figma did not accept this token for this file. The token may have ended, miss the file_metadata:read permission, or belong to someone who can't open the file.",
                HttpStatusCode.NotFound => "Figma can't find this file, or your account can't open it.",
                HttpStatusCode.TooManyRequests => "Figma asks us to slow down. Try again in a minute.",
                _ => $"Figma did not answer properly (error {(int)a.StatusCode}). Try again later.",
            });
            text = await a.Content.ReadAsStringAsync(stop);
        }
        catch (HttpRequestException e) { throw new ConnectionException("Figma could not be reached. Check your internet connection.", e); }
        catch (TaskCanceledException e) when (!stop.IsCancellationRequested) { throw new ConnectionException("Figma took too long to answer. Try again later.", e); }
        try
        {
            using var doc = JsonDocument.Parse(text); var f = doc.RootElement.GetProperty("file");
            return new(key, Words(f, "name") ?? "Untitled", Words(f, "folder_name"), Words(f, "thumbnail_url"), Words(f, "editorType") ?? "figma",
                DateTimeOffset.TryParse(Words(f, "last_touched_at"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d : null,
                Words(f, "url") is { } u && u.StartsWith("https://", StringComparison.Ordinal) ? u : "https://www.figma.com/file/" + key);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException) { throw new ConnectionException("Figma sent something unreadable. Try again later.", e); }
    }

    static string? Words(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
}
