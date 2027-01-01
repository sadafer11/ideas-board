using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace IdeasBoard;

public sealed record TodoistProject(string Id, string Name);

/// Day is the due day. At is set too when the task has a time. Priority runs from 1 (most urgent, red in Todoist) to 4 (none).
/// ParentId is set for a task under another task.
public sealed record TodoistTask(string Id, string Text, string? About, string ProjectId, string? ParentId, DateOnly? Day, DateTimeOffset? At, bool Repeats, int Priority, bool Done)
{
    public string Url => "https://app.todoist.com/app/task/" + Id;
}

/// Reads open tasks, and ticks them off or opens them again. Needs the person's own token, which opens their whole account.
public sealed class Todoist(HttpClient http, string token)
{
    const string Api = "https://api.todoist.com/api/v1/";
    const int MostPages = 25; // of 200
    readonly string token = token.Trim();

    public Task<List<TodoistProject>> Projects(CancellationToken stop = default) => All("projects?limit=200", p => Words(p, "id") is { } id ? new TodoistProject(id, Words(p, "name") ?? "") : null, stop);

    /// Open tasks, of one project or of all. Finished ones are not in it, so a task that is missing was finished or deleted.
    public Task<List<TodoistTask>> Tasks(string? projectId = null, CancellationToken stop = default) =>
        All("tasks?limit=200" + (projectId == null ? "" : "&project_id=" + Uri.EscapeDataString(projectId)), Task, stop);

    /// Ticks a task off. A repeating task moves to its next day instead, so read the tasks again afterwards.
    public Task Complete(string taskId, CancellationToken stop = default) => Do(taskId, "close", stop);
    public Task Reopen(string taskId, CancellationToken stop = default) => Do(taskId, "reopen", stop);

    async Task Do(string id, string what, CancellationToken stop) => await Send(HttpMethod.Post, $"tasks/{Uri.EscapeDataString(id)}/{what}", stop);

    static TodoistTask? Task(JsonElement t)
    {
        if (Words(t, "id") is not { } id) return null;
        JsonElement? due = t.TryGetProperty("due", out var d) && d.ValueKind == JsonValueKind.Object ? d : null;
        var (day, at) = Due(Words(due, "date"));
        int p = t.TryGetProperty("priority", out var v) && v.TryGetInt32(out var i) ? Math.Clamp(i, 1, 4) : 1;
        return new(id, Words(t, "content") ?? "", Words(t, "description"), Words(t, "project_id") ?? "", Words(t, "parent_id"), day, at, Yes(due, "is_recurring"), 5 - p, Yes(t, "checked"));
    }

    /// "2026-12-31", "2026-12-31T09:00:00" (the clock on this PC) or "2026-12-31T08:00:00Z".
    static (DateOnly?, DateTimeOffset?) Due(string? s)
    {
        if (s == null) return default;
        if (DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return (day, null);
        if (!DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var at)) return default;
        at = at.ToLocalTime(); return (DateOnly.FromDateTime(at.DateTime), at);
    }

    async Task<List<T>> All<T>(string path, Func<JsonElement, T?> make, CancellationToken stop) where T : class
    {
        var all = new List<T>(); string? next = null;
        for (int page = 0; page < MostPages; page++)
        {
            var text = await Send(HttpMethod.Get, path + (next == null ? "" : "&cursor=" + Uri.EscapeDataString(next)), stop);
            try
            {
                using var doc = JsonDocument.Parse(text);
                foreach (var i in doc.RootElement.GetProperty("results").EnumerateArray()) if (make(i) is { } x) all.Add(x);
                next = Words(doc.RootElement, "next_cursor");
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException) { throw new ConnectionException("Todoist sent something unreadable. Try again later.", e); }
            if (next == null) break;
        }
        return all;
    }

    async Task<string> Send(HttpMethod how, string path, CancellationToken stop)
    {
        if (token == "" || token.Any(c => c is < '!' or > '~')) throw new ConnectionException("That is not a Todoist token. It is one piece without spaces.");
        try
        {
            using var ask = new HttpRequestMessage(how, Api + path); ask.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var a = await http.SendAsync(ask, stop);
            if (a.IsSuccessStatusCode) return await a.Content.ReadAsStringAsync(stop);
            throw new ConnectionException(a.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Todoist did not accept this token. Copy it again from Settings, Integrations, Developer.",
                HttpStatusCode.NotFound => "Todoist no longer has this task or project.",
                HttpStatusCode.TooManyRequests => "Todoist asks us to slow down. Try again in a few minutes.",
                _ => $"Todoist did not answer properly (error {(int)a.StatusCode}). Try again later.",
            });
        }
        catch (HttpRequestException e) { throw new ConnectionException("Todoist could not be reached. Check your internet connection.", e); }
        catch (TaskCanceledException e) when (!stop.IsCancellationRequested) { throw new ConnectionException("Todoist took too long to answer. Try again later.", e); }
    }

    static bool Yes(JsonElement? e, string n) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.True;
    static string? Words(JsonElement? e, string n) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
}
