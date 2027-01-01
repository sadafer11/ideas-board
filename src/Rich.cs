using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;

namespace IdeasBoard;

/// The few signs that dress the words of a note: **bold**, _slanted_, "# " for a heading, "- " for a list, [words](address) and plain addresses.
/// Notes are kept as they are typed, so nothing is lost in an older version or another app.
public static partial class Rich
{
    public sealed record Run(int From, int Length, bool Bold, bool Slanted, bool Heading, string? Link);
    [GeneratedRegex(@"\G\[([^\[\]\r\n]+)\]\((https?://[^\s()]+)\)")] private static partial Regex Named();
    [GeneratedRegex(@"\Ghttps?://[^\s<>""]+")] private static partial Regex Bare();

    /// The words as they are shown, and how. Signs without a partner stay ordinary characters.
    public static (string Text, List<Run> Runs) Read(string body)
    {
        var text = new StringBuilder(); var runs = new List<Run>(); int number = 0;
        foreach (var full in body.Split('\n'))
        {
            var line = full.TrimEnd('\r'); if (number++ > 0) text.Append('\n');
            int at = line.Length - line.TrimStart(' ').Length; bool heading = false;
            if (at == 0 && Heading(line) is > 0 and var h) { heading = true; at = h; }
            else if (line.Length > at + 2 && line[at] is '-' or '*' && line[at + 1] == ' ') { text.Append(' ', at).Append("•  "); at += 2; }
            else at = 0;
            bool bold = false, slanted = false; int from = text.Length;
            void Close(string? link = null) { if (text.Length > from && (bold || slanted || heading || link != null)) runs.Add(new(from, text.Length - from, bold, slanted, heading, link)); from = text.Length; }
            while (at < line.Length)
            {
                if (line[at] == '[' && Named().Match(line, at) is { Success: true } n) { Close(); text.Append(n.Groups[1].Value); Close(n.Groups[2].Value); at += n.Length; continue; }
                if (line[at] == 'h' && (at == 0 || !char.IsLetterOrDigit(line[at - 1])) && Bare().Match(line, at) is { Success: true } b) { var url = b.Value.TrimEnd('.', ',', ')', ';', ':', '!', '?', '*'); Close(); text.Append(url); Close(url); at += url.Length; continue; }
                if (line[at] == '*' && at + 1 < line.Length && line[at + 1] == '*' && (bold ? line[at - 1] != ' ' : at + 2 < line.Length && line[at + 2] is not (' ' or '*') && line.IndexOf("**", at + 2, StringComparison.Ordinal) > 0)) { Close(); bold = !bold; at += 2; continue; }
                if (line[at] == '_' && (slanted ? line[at - 1] != ' ' && Free(line, at + 1) : Free(line, at - 1) && at + 1 < line.Length && line[at + 1] is not (' ' or '_') && Ends(line, at + 1))) { Close(); slanted = !slanted; at++; continue; }
                text.Append(line[at++]);
            }
            Close();
        }
        return (text.ToString(), runs);
    }
    static int Heading(string line) { int k = 0; while (k < line.Length && k < 3 && line[k] == '#') k++; return k > 0 && k < line.Length - 1 && line[k] == ' ' ? k + 1 : 0; }
    // An underscore in the middle of a word, as in file_name, is only an underscore.
    static bool Free(string line, int at) => at < 0 || at >= line.Length || !char.IsLetterOrDigit(line[at]) && line[at] != '_';
    static bool Ends(string line, int at) { for (int i = at + 1; i < line.Length; i++) if (line[i] == '_' && line[i - 1] != ' ' && Free(line, i + 1)) return true; return false; }

    public static string Plain(string body) => body.AsSpan().IndexOfAny("*_#[-") < 0 ? body : Read(body).Text;

    public static ValueSpan<TextRunProperties>[]? Dress(List<Run> runs, FontFamily font, double size, IBrush ink, IBrush strong, IBrush link) =>
        runs.Count == 0 ? null : runs.Select(r => new ValueSpan<TextRunProperties>(r.From, r.Length, new GenericTextRunProperties(
            new Typeface(r.Heading ? Look.Title : font, r.Slanted ? FontStyle.Italic : FontStyle.Normal, r.Bold ? FontWeight.Bold : FontWeight.Normal), r.Heading ? size * 1.14 : size,
            r.Link != null ? TextDecorations.Underline : null, r.Link != null ? link : r.Bold || r.Heading ? strong : ink))).ToArray();

    // ---------- the buttons above the words ----------

    /// Puts signs around what is selected, or takes them away again.
    public static (string Text, int From, int To) Around(string text, int from, int to, string sign)
    {
        if (from > to) (from, to) = (to, from);
        while (from < to && char.IsWhiteSpace(text[from])) from++; while (to > from && char.IsWhiteSpace(text[to - 1])) to--;
        int n = sign.Length;
        if (from >= n && to + n <= text.Length && text.AsSpan(from - n, n).SequenceEqual(sign) && text.AsSpan(to, n).SequenceEqual(sign)) return (text.Remove(to, n).Remove(from - n, n), from - n, to - n);
        if (to - from >= 2 * n && text.AsSpan(from, n).SequenceEqual(sign) && text.AsSpan(to - n, n).SequenceEqual(sign)) return (text.Remove(to - n, n).Remove(from, n), from, to - 2 * n);
        return (text.Insert(to, sign).Insert(from, sign), from + n, to + n);
    }

    /// Puts a sign in front of every selected line, or takes it away when all of them have it.
    public static (string Text, int From, int To) Lines(string text, int from, int to, string sign)
    {
        if (from > to) (from, to) = (to, from);
        int a = from == 0 ? 0 : text.LastIndexOf('\n', from - 1) + 1, b = to >= text.Length ? -1 : text.IndexOf('\n', to); if (b < 0) b = text.Length;
        var lines = text[a..b].Split('\n'); bool off = lines.All(l => l.StartsWith(sign, StringComparison.Ordinal));
        for (int i = 0; i < lines.Length; i++) lines[i] = off ? lines[i][sign.Length..] : lines[i].StartsWith("- ", StringComparison.Ordinal) || lines[i].StartsWith("# ", StringComparison.Ordinal) ? sign + lines[i][2..] : sign + lines[i];
        var now = string.Join("\n", lines); return (text[..a] + now + text[b..], a + (lines.Length == 1 ? now.Length : 0), a + now.Length);
    }
}
