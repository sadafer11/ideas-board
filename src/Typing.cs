namespace IdeasBoard;

/// What someone is writing right now. It goes into the saved file with the rest, but only becomes part of the board, and a step to undo, when they are done.
public static class Typing
{
    public static (string Title, string Body, List<CheckItem>? Items, string? Url) Of(Note n, string? title, string? body, string? address)
    {
        string name = (title ?? "").Trim(), text = (body ?? "").TrimEnd(); var url = n.Kind == ElementKind.Link && (address ?? "").Trim() is var typed ? Web.Address(typed) ?? (typed == "" ? null : n.Url) : n.Url;
        if (!n.HasSteps) return (name, n.Holds ? text : n.Body, null, url);
        // Lines that were already there keep their check mark, also when they move.
        var old = n.Items!.ToList(); var items = new List<CheckItem>();
        foreach (var line in text.Split('\n').Select(l => l.Trim()).Where(l => l != ""))
        {
            int at = old.FindIndex(o => o.Text == line);
            items.Add(new CheckItem { Text = line, Done = at >= 0 && old[at].Done, Due = at >= 0 ? old[at].Due : null }); if (at >= 0) old.RemoveAt(at);
        }
        return (name, n.Body, items, url);
    }

    /// Saves as if the writing was finished, and leaves the note itself as it was.
    public static void With(Note n, (string Title, string Body, List<CheckItem>? Items, string? Url) t, Action save)
    {
        var was = (n.Title, n.Body, n.Items, n.Url, n.Media, n.Film, n.Book, n.Repo, n.Thing, n.CoverShape);
        try
        {
            n.Title = t.Title; n.Body = t.Body; if (t.Items != null) n.Items = t.Items;
            if (n.Url != t.Url) { n.Url = t.Url; n.Media = null; n.Film = null; n.Book = null; n.Repo = null; n.Thing = null; n.CoverShape = 0; }
            save();
        }
        finally { (n.Title, n.Body, n.Items, n.Url, n.Media, n.Film, n.Book, n.Repo, n.Thing, n.CoverShape) = was; }
    }
    public static void With(Mark m, string? text, Action save)
    {
        var was = m.Text; try { m.Text = string.IsNullOrWhiteSpace(text) ? null : text.TrimEnd(); save(); } finally { m.Text = was; }
    }
}
