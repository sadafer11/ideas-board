using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

/// Links between any two things on a board, however far apart they lie. They are seen from both ends: a small mark on the corner says how many there are.
public sealed partial class BoardView
{
    public event Action<Note, Point>? LinksRequested;
    /// For every thing with links: what it links to, and what links to it.
    Dictionary<string, (List<Note> To, List<Note> From)> _links = []; (Note?, int) _linksAt;
    Dictionary<string, (List<Note> To, List<Note> From)> Links()
    {
        if (_linksAt == (Root, Note.CountVersion)) return _links; _linksAt = (Root, Note.CountVersion); _links = []; var with = Everything().Where(n => n.Links != null).ToList(); if (with.Count == 0) return _links;
        var wanted = with.SelectMany(n => n.Links!).ToHashSet(); var all = new Dictionary<string, Note>(); foreach (var n in Everything()) if (wanted.Contains(n.Id)) all[n.Id] = n;
        (List<Note> To, List<Note> From) Of(Note n) => _links.TryGetValue(n.Id, out var l) ? l : _links[n.Id] = ([], []);
        foreach (var n in with) foreach (var id in n.Links!) if (all.TryGetValue(id, out var to) && to != n) { Of(n).To.Add(to); Of(to).From.Add(n); } return _links;
    }
    public (IReadOnlyList<Note> To, IReadOnlyList<Note> From) LinksOf(Note n) => Links().TryGetValue(Real(n).Id, out var l) ? l : ([], []);

    public void Link(Note a, Note b) { a = Real(a); b = Real(b); if (a == b || a.Links?.Contains(b.Id) == true) return; Push(Snapshot()); (a.Links ??= []).Add(b.Id); Activity.Add("edited", a); Changed(a); }
    /// Takes the link away, whichever of the two it was made from.
    public void Unlink(Note a, Note b) { a = Real(a); b = Real(b); Push(Snapshot()); void Off(Note n, string id) { n.Links?.Remove(id); if (n.Links?.Count == 0) n.Links = null; } Off(a, b.Id); Off(b, a.Id); Changed(a); }

    // ---------- the mark ----------

    Rect? LinkMark(Note n, Rect r, double s)
    {
        if (n.Parent?.Album != null || s * Unit < 0.3 || !Links().TryGetValue(n.Id, out var l)) return null; int many = l.To.Count + l.From.Count; double k = Math.Clamp(s, 0.75, 1.15), w = (many > 9 ? 45 : 38) * k, h = 20 * k;
        var at = n.Outline is { } form ? Shapes.Edge(form, r, new Point(r.Right, r.Y)) : new Point(r.Right - w * 0.35, r.Y - 2 * k); return new Rect(at.X - w / 2, at.Y - h / 2, w, h);
    }
    void DrawLinkMark(DrawingContext g, Note n, Rect r, double s)
    {
        if (LinkMark(n, r, s) is not { } at) return; var l = _links[n.Id]; double k = at.Height / 20; bool on = at.Contains(_mouse) && _lift == null; var ink = on ? Palette.OnAccent : Palette.Ink;
        g.DrawRectangle(B(on ? Palette.Accent : Palette.Mix(Palette.Panel, Palette.Ink, 0.06)), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Palette.Ink, 0.16)), 1), new RoundedRect(at, at.Height / 2)); DotIcon.Draw(g, "link", new Rect(at.X + 7 * k, at.Center.Y - 5.5 * k, 11 * k, 11 * k), ink, ink);
        using var t = new TextLayout((l.To.Count + l.From.Count).ToString(), ButtonFace, 11.5 * k, B(ink)); t.Draw(g, new Point(at.Right - 8 * k - t.WidthIncludingTrailingWhitespace, at.Center.Y - t.Height / 2));
    }
    Note? LinkMarkAt(Point p) { if (Current.Album != null || _lift != null || Links().Count == 0) return null; foreach (var n in Current.Children) if (LinkMark(n, CardRect(n, _cam), _cam.S)?.Contains(p) == true) return n; return null; }
}
