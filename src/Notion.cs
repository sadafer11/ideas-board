using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace IdeasBoard;

/// Cover and Icon are picture addresses. PicturesExpire: they were uploaded to Notion, so the addresses stop working after about an hour.
/// Emoji is set when the icon is one.
public sealed record NotionPage(string Id, string Title, string Url, string? Cover, string? Icon, string? Emoji, bool PicturesExpire, DateTimeOffset? Changed);

/// Finds pages in the person's Notion and reads their title, cover and icon, never what is written in them. Only reads.
public sealed class Notion(HttpClient http, string token)
{
    const string Api = "https://api.notion.com/v1/";
    readonly string token = token.Trim();

    /// Pages whose title has these words, or with no words the ones changed last.
    public async Task<List<NotionPage>> Search(string words = "", int most = 100, CancellationToken stop = default)
    {
        var found = new List<NotionPage>(); string? next = null; words = words.Trim();
        for (int round = 0; round < 20 && found.Count < most; round++)
        {
            using var body = new MemoryStream();
            using (var w = new Utf8JsonWriter(body))
            {
                w.WriteStartObject();
                if (words != "") w.WriteString("query", words);
                w.WriteStartObject("filter"); w.WriteString("property", "object"); w.WriteString("value", "page"); w.WriteEndObject();
                if (words == "") { w.WriteStartObject("sort"); w.WriteString("timestamp", "last_edited_time"); w.WriteString("direction", "descending"); w.WriteEndObject(); }
                w.WriteNumber("page_size", 100);
                if (next != null) w.WriteString("start_cursor", next);
                w.WriteEndObject();
            }
            var text = await Send(HttpMethod.Post, "search", Encoding.UTF8.GetString(body.ToArray()), stop);
            next = Read(text, r =>
            {
                foreach (var p in r.GetProperty("results").EnumerateArray()) if (Page(p) is { } page) found.Add(page);
                return r.TryGetProperty("has_more", out var more) && more.ValueKind == JsonValueKind.True ? Words(r, "next_cursor") : null;
            });
            if (next == null) break;
        }
        return found.Take(most).ToList();
    }

    /// Reads one page again, for a changed title or fresh picture addresses. Null when it was moved to the trash.
    public async Task<NotionPage?> Get(string id, CancellationToken stop = default) => Read(await Send(HttpMethod.Get, "pages/" + Uri.EscapeDataString(id), null, stop), Page);

    static NotionPage? Page(JsonElement p)
    {
        if (Words(p, "object") != "page" || Words(p, "id") is not { } id || Words(p, "url") is not { } url || Yes(p, "in_trash")) return null;
        string title = "";
        if (p.TryGetProperty("properties", out var all) && all.ValueKind == JsonValueKind.Object)
            foreach (var x in all.EnumerateObject())
                if (Words(x.Value, "type") == "title" && x.Value.TryGetProperty("title", out var parts) && parts.ValueKind == JsonValueKind.Array)
                    title = string.Concat(parts.EnumerateArray().Select(t => Words(t, "plain_text")));
        var (cover, a) = Picture(p, "cover"); var (icon, b) = Picture(p, "icon");
        string? emoji = p.TryGetProperty("icon", out var i) ? Words(i, "emoji") : null;
        return new(id, title.Trim() is { Length: > 0 } t2 ? t2 : "Untitled", url, cover, icon, emoji, a || b, DateTimeOffset.TryParse(Words(p, "last_edited_time"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d : null);
    }

    static (string?, bool) Picture(JsonElement p, string name)
    {
        if (!p.TryGetProperty(name, out var c) || c.ValueKind != JsonValueKind.Object) return default;
        foreach (var kind in new[] { "external", "file", "custom_emoji" })
            if (c.TryGetProperty(kind, out var f) && Words(f, "url") is { } url && url.StartsWith("https://", StringComparison.Ordinal)) return (url, kind == "file");
        return default;
    }

    static T Read<T>(string text, Func<JsonElement, T> make)
    {
        try { using var doc = JsonDocument.Parse(text); return make(doc.RootElement); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException) { throw new ConnectionException("Notion sent something unreadable. Try again later.", e); }
    }

    async Task<string> Send(HttpMethod how, string path, string? body, CancellationToken stop)
    {
        if (token == "" || token.Any(c => c is < '!' or > '~')) throw new ConnectionException("That is not a Notion token. It is one piece without spaces.");
        try
        {
            using var ask = new HttpRequestMessage(how, Api + path); ask.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); ask.Headers.Add("Notion-Version", "2026-03-11");
            if (body != null) ask.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var a = await http.SendAsync(ask, stop);
            if (a.IsSuccessStatusCode) return await a.Content.ReadAsStringAsync(stop);
            throw new ConnectionException(a.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Notion did not accept this token. It may have ended. Make a new one on Notion's page.",
                HttpStatusCode.Forbidden => "This Notion token is not allowed to read pages.",
                HttpStatusCode.NotFound => "Notion does not show this page to the app. It was deleted, or it is not shared.",
                HttpStatusCode.TooManyRequests => "Notion asks us to slow down. Try again in a minute.",
                _ => $"Notion did not answer properly (error {(int)a.StatusCode}). Try again later.",
            });
        }
        catch (HttpRequestException e) { throw new ConnectionException("Notion could not be reached. Check your internet connection.", e); }
        catch (TaskCanceledException e) when (!stop.IsCancellationRequested) { throw new ConnectionException("Notion took too long to answer. Try again later.", e); }
    }

    static bool Yes(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.True;
    static string? Words(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
}
