using System.Net;
using System.Text.RegularExpressions;
using Avalonia.Media;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace IdeasBoard;

/// Markdown as a document. Nothing is fetched: a picture from the web is a link, and one on this PC is shown.
public static partial class MarkdownFile
{
    static readonly MarkdownPipeline How = new MarkdownPipelineBuilder().UsePipeTables().UseTaskLists().UseEmphasisExtras().UseAutoLinks().UseYamlFrontMatter().UseFootnotes().Build();
    [GeneratedRegex("<br ?/?>", RegexOptions.IgnoreCase)] private static partial Regex Breaks();
    [GeneratedRegex(@"<(script|style)\b.*?</\1\s*>|<!--.*?-->|<[^>]*>", RegexOptions.Singleline | RegexOptions.IgnoreCase)] private static partial Regex Tags();

    public static List<Part> Read(string text, string folder)
    {
        var all = new List<Part>(); foreach (var b in Markdown.Parse(text, How)) Add(b, all, 0, 0, null, folder); return all;
    }

    static void Add(Block b, List<Part> all, double left, int quoted, (string? Sign, bool? Tick)? sign, string folder)
    {
        switch (b)
        {
            case Markdig.Extensions.Yaml.YamlFrontMatterBlock: break;
            case HeadingBlock h: all.Add(new Part.Words(Pieces(h.Inline, folder, out _), h.Level, Left: left, Quoted: quoted)); break;
            case ParagraphBlock p:
                var pictures = new List<Part.Picture>(); var pieces = Pieces(p.Inline, folder, out var tick, pictures); foreach (var q in pictures) if (sign == null || pieces.Count > 0) all.Add(q with { Left = left }); if (pieces.Count == 0 && pictures.Count > 0) break;
                all.Add(new Part.Words(pieces, 0, tick != null ? null : sign?.Sign, left, After: sign != null ? 4 : 10, Quoted: quoted, Ticked: tick)); break;
            case CodeBlock c: all.Add(new Part.Code(c.Lines.ToString(), (c as FencedCodeBlock)?.Info)); break;
            case ThematicBreakBlock: all.Add(new Part.Line()); break;
            case QuoteBlock q: foreach (var i in q) Add(i, all, left, quoted + 1, null, folder); break;
            case ListBlock l:
                int n = int.TryParse(l.OrderedStart, out int s) ? s : 1;
                foreach (var i in l.OfType<ListItemBlock>()) { bool first = true; foreach (var k in i) { Add(k, all, k is ListBlock ? left + 24 : first ? left + 26 : left + 26, quoted, first && k is not ListBlock ? (l.IsOrdered ? n + "." : "•", null) : null, folder); first = false; } n++; }
                break;
            case Table t: all.Add(Grid(t, folder)); all.Add(new Part.Words([], After: 2)); break;
            case HtmlBlock h: var plain = Plain(h.Lines.ToString()); if (plain != "") all.Add(new Part.Words([new Snip(plain)], Left: left, Quoted: quoted)); break;
            case ContainerBlock c: foreach (var i in c) Add(i, all, left, quoted, null, folder); break;
            case LeafBlock { Inline: { } x }: all.Add(new Part.Words(Pieces(x, folder, out _), Left: left, Quoted: quoted)); break;
        }
    }
    static string Plain(string html) => WebUtility.HtmlDecode(Tags().Replace(Breaks().Replace(html, "\n"), "")).Trim();

    static Part.Table Grid(Table t, string folder)
    {
        var rows = new List<List<Part.Cell>>(); int across = Math.Max(1, t.OfType<TableRow>().Select(r => r.Count).DefaultIfEmpty(1).Max()); var wide = new double[across]; Array.Fill(wide, 4);
        foreach (var r in t.OfType<TableRow>())
        {
            var row = new List<Part.Cell>(); int at = 0;
            foreach (var c in r.OfType<TableCell>())
            {
                var parts = new List<Part>(); foreach (var b in c) Add(b, parts, 0, 0, null, folder); var align = at < t.ColumnDefinitions.Count ? t.ColumnDefinitions[at].Alignment switch { TableColumnAlign.Center => TextAlignment.Center, TableColumnAlign.Right => TextAlignment.Right, _ => TextAlignment.Left } : TextAlignment.Left;
                var done = parts.Select(p => p is Part.Words w ? w with { Align = align, After = 0, Pieces = r.IsHeader ? w.Pieces.Select(i => i with { Bold = true }).ToList() : w.Pieces } : p).ToList(); row.Add(new(done, At: at)); if (at < across) wide[at] = Math.Max(wide[at], Math.Min(44, done.OfType<Part.Words>().Sum(w => w.Pieces.Sum(i => i.Text.Length)))); at++;
            }
            rows.Add(row);
        }
        return new(rows, wide, Head: true);
    }

    static List<Snip> Pieces(ContainerInline? inside, string folder, out bool? tick, List<Part.Picture>? pictures = null)
    {
        var all = new List<Snip>(); bool? found = null; if (inside != null) Walk(inside, new Snip("")); tick = found; if (found != null && all.Count > 0) all[0] = all[0] with { Text = all[0].Text.TrimStart() }; return all;
        void Walk(ContainerInline c, Snip style)
        {
            foreach (var i in c)
                switch (i)
                {
                    case TaskList t: found = t.Checked; break;
                    case LiteralInline l: all.Add(style with { Text = l.Content.ToString() }); break;
                    case CodeInline k: all.Add(style with { Text = k.Content, Mono = true }); break;
                    case LineBreakInline b: all.Add(style with { Text = b.IsHard ? "\n" : " " }); break;
                    case HtmlEntityInline e: all.Add(style with { Text = e.Transcoded.ToString() }); break;
                    case HtmlInline h: if (h.Tag.StartsWith("<br", StringComparison.OrdinalIgnoreCase)) all.Add(style with { Text = "\n" }); break;
                    case AutolinkInline a: all.Add(style with { Text = a.Url, Link = a.IsEmail ? "mailto:" + a.Url : a.Url }); break;
                    case EmphasisInline e: Walk(e, e.DelimiterChar switch { '~' => e.DelimiterCount == 2 ? style with { Struck = true } : style with { Raised = -1 }, '^' => style with { Raised = 1 }, '=' => style with { Mark = Palette.Fade(Palette.Accent, 0.28) }, '+' => style with { Under = true }, _ => e.DelimiterCount >= 2 ? style with { Bold = true } : style with { Slanted = true } }); break;
                    case LinkInline { IsImage: true } m:
                        var about = string.Concat(m.Descendants<LiteralInline>().Select(l => l.Content.ToString())); if (pictures != null && Near(m.Url, folder) is { } file) { var at = file; pictures.Add(new(() => Load(at), 0, 0, about)); } else if (m.Url is { } web) all.Add(style with { Text = about == "" ? "Picture" : about, Link = web }); break;
                    case LinkInline l: Walk(l, style with { Link = l.Url }); break;
                    case Markdig.Extensions.Footnotes.FootnoteLink f: if (!f.IsBackLink) all.Add(style with { Text = f.Index.ToString(), Raised = 1 }); break;
                    case ContainerInline d: Walk(d, style); break;
                }
        }
    }
    static byte[]? Load(string file) => new FileInfo(file).Length > 80_000_000 ? null : Foreign.Is(file) ? Foreign.Plain(file, 2400).Bytes : File.ReadAllBytes(file);

    /// A file beside this one. Never one on another computer: only looking for that would already tell it who asks.
    public static string? Near(string? link, string folder)
    {
        if (string.IsNullOrWhiteSpace(link) || link.StartsWith('#') || link.StartsWith("//") || link.Contains("://") || link.StartsWith("\\\\") || link.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) || link.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            var full = Path.GetFullPath(Path.Combine(folder, Uri.UnescapeDataString(link.Split('#', '?')[0]))); bool there = full.StartsWith("\\\\"), here = folder.StartsWith("\\\\"); if (there && (!here || Path.GetPathRoot(full) != Path.GetPathRoot(folder))) return null; return File.Exists(full) ? full : null;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException or UriFormatException) { return null; }
    }
}
