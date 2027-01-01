using System.Text.Json.Serialization;

namespace IdeasBoard;

/// What a link to a GitHub project knows about it.
public sealed class RepoInfo
{
    public string Name { get; set; } = "";
    public string? About { get; set; }
    public string? Language { get; set; }
    public int Stars { get; set; }
    public int Open { get; set; }
    public DateTimeOffset? Changed { get; set; }
    public DateTimeOffset ReadAt { get; set; }
    public List<RepoGoal> Goals { get; set; } = new();
}
public sealed class RepoGoal
{
    public string Title { get; set; } = "";
    public int Open { get; set; }
    public int Closed { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateOnly? Due { get; set; }
}

public static class Repos
{
    static GitHub _api = new(Films.Http); public static bool HasToken { get; private set; }
    public static void Load() { var t = Secrets.Read("github"); HasToken = t != null; _api = new GitHub(Films.Http, t); }

    public static async Task<string?> UseToken(string typed)
    {
        typed = typed.Trim(); if (typed == "" || typed.Any(c => c is < '!' or > '~')) return "Paste the token as GitHub gave it to you, in one piece.";
        try
        {   // Any answer but a refusal means that the token works.
            using var ask = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/rate_limit"); ask.Headers.Authorization = new("Bearer", typed); ask.Headers.UserAgent.ParseAdd("IdeasBoard/1.0");
            using var answer = await Films.Http.SendAsync(ask); if (answer.StatusCode == System.Net.HttpStatusCode.Unauthorized) return "GitHub did not accept this token. It may have expired.";
            if (!answer.IsSuccessStatusCode) return "GitHub did not answer properly. Try again later.";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return "GitHub could not be reached. Check your internet connection."; }
        if (!Secrets.Write("github", typed)) return "The token works, but it could not be saved on this PC.";
        Load(); return null;
    }
    public static void ForgetToken() { Secrets.Write("github", null); Load(); }

    public static async Task<(RepoInfo? Info, string? Problem)> Get(string url)
    {
        var (p, problem) = await Connection.Try(() => _api.Get(url)); if (p == null) return (null, problem);
        return (new RepoInfo { Name = p.Name, About = p.About, Language = p.Language, Stars = p.Stars, Open = p.OpenItems, Changed = p.LastChange, ReadAt = DateTimeOffset.Now,
            Goals = p.Milestones.Take(12).Select(m => new RepoGoal { Title = m.Title, Open = m.Open, Closed = m.Closed, Due = m.Due }).ToList() }, null);
    }
}
