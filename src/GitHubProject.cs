using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IdeasBoard;

public sealed record GitHubMilestone(string Title, int Open, int Closed, DateOnly? Due, string Url)
{
    /// 0 to 1, for a progress ring.
    public double Done => Open + Closed == 0 ? 0 : (double)Closed / (Open + Closed);
}

/// OpenItems counts open issues and pull requests together, as GitHub does.
public sealed record GitHubProject(string Name, string? About, string? Language, int Stars, int OpenItems, DateTimeOffset? LastChange,
    string Url, string PictureUrl, List<GitHubMilestone> Milestones);

/// Reads a project on GitHub. Public ones need no token, within 60 requests an hour; each Get uses two.
public sealed partial class GitHub(HttpClient http, string? token = null)
{
    [GeneratedRegex(@"^(?:https?://)?(?:www\.)?github\.com/([A-Za-z0-9-]+)/([A-Za-z0-9._-]+?)(?:\.git)?(?:[/?#].*)?$", RegexOptions.IgnoreCase)] private static partial Regex Address();
    static readonly string[] NotOwners = ["settings", "marketplace", "topics", "orgs", "sponsors", "features", "collections", "search", "login", "apps", "users", "about"];

    /// "owner/name" from a pasted address. Null when it is not a project.
    public static string? NameFrom(string url) => Address().Match(url.Trim()) is { Success: true } m && !NotOwners.Contains(m.Groups[1].Value.ToLowerInvariant())
        && m.Groups[2].Value is not ("." or "..") ? m.Groups[1].Value + "/" + m.Groups[2].Value : null;

    public async Task<GitHubProject> Get(string url, CancellationToken stop = default)
    {
        var name = NameFrom(url) ?? throw new ConnectionException("That is not the address of a GitHub project.");
        using var doc = await Ask("repos/" + name, stop);
        using var plan = await Ask($"repos/{name}/milestones?state=open&sort=due_on&per_page=20", stop);
        try
        {
            var r = doc.RootElement; var full = Words(r, "full_name") ?? name;
            return new(full, Words(r, "description"), Words(r, "language"), Number(r, "stargazers_count"), Number(r, "open_issues_count"), Time(r, "pushed_at"),
                "https://github.com/" + full, "https://opengraph.githubassets.com/1/" + full,
                plan.RootElement.ValueKind != JsonValueKind.Array ? new() : plan.RootElement.EnumerateArray().Select(m => new GitHubMilestone(Words(m, "title") ?? "", Number(m, "open_issues"), Number(m, "closed_issues"),
                    Time(m, "due_on") is { } d ? DateOnly.FromDateTime(d.UtcDateTime) : null, Words(m, "html_url") ?? "https://github.com/" + full)).ToList());
        }
        catch (InvalidOperationException e) { throw new ConnectionException("GitHub sent something unreadable. Try again later.", e); }
    }

    async Task<JsonDocument> Ask(string path, CancellationToken stop)
    {
        try
        {
            using var ask = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/" + path);
            ask.Headers.UserAgent.ParseAdd("IdeasBoard/1.0"); // GitHub refuses requests without one
            ask.Headers.Accept.ParseAdd("application/vnd.github+json");
            if (!string.IsNullOrWhiteSpace(token)) ask.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
            using var answer = await http.SendAsync(ask, stop);
            if (answer.IsSuccessStatusCode) return JsonDocument.Parse(await answer.Content.ReadAsStringAsync(stop));
            bool usedUp = answer.Headers.TryGetValues("x-ratelimit-remaining", out var left) && left.FirstOrDefault() == "0";
            throw new ConnectionException(answer.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "GitHub did not accept this token. It may have expired.",
                HttpStatusCode.NotFound => "GitHub has no such project, or it is private. A private project needs a token.",
                HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests when usedUp || answer.StatusCode == HttpStatusCode.TooManyRequests => "GitHub allows only a few requests an hour. Try again later.",
                _ => $"GitHub did not answer properly (error {(int)answer.StatusCode}). Try again later.",
            });
        }
        catch (HttpRequestException e) { throw new ConnectionException("GitHub could not be reached. Check your internet connection.", e); }
        catch (JsonException e) { throw new ConnectionException("GitHub sent something unreadable. Try again later.", e); }
        catch (TaskCanceledException e) when (!stop.IsCancellationRequested) { throw new ConnectionException("GitHub took too long to answer. Try again later.", e); }
    }

    static string? Words(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
    static int Number(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : 0;
    static DateTimeOffset? Time(JsonElement e, string n) => DateTimeOffset.TryParse(Words(e, n), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null;
}
