using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

/// What a table knows about what is in it: which cells are amounts, what they add up to, and how wide its columns are.
public static class Tables
{
    /// An amount with what stands around it, so that a sum can be written the same way.
    public readonly record struct Amount(double Value, string Before, string After, int Decimals, bool Comma, bool Groups);
    public static TableInfo Empty() => new() { Rows = [["", "", ""], ["", "", ""], ["", "", ""]] };
    public static int Across(TableInfo t) => t.Rows.Count == 0 ? 0 : t.Rows.Max(r => r.Count);
    public static string At(TableInfo t, int row, int column) => row < t.Rows.Count && column < t.Rows[row].Count ? t.Rows[row][column] : "";
    public static bool IsBlank(TableInfo t) => t.Rows.All(r => r.All(string.IsNullOrWhiteSpace));

    /// "1,200.50", "1.200,50 €", "$ 12", "-3", "15%". null when it is not an amount.
    public static Amount? Read(string? text)
    {
        var s = (text ?? "").Trim(); int a = s.IndexOfAny("0123456789".ToCharArray()); if (a < 0) return null; int b = s.LastIndexOfAny("0123456789".ToCharArray()) + 1;
        if (a > 0 && s[a - 1] is '.' or ',' && (a < 2 || !char.IsLetter(s[a - 2]))) a--; string before = s[..a], after = s[b..], core = s[a..b]; bool minus = before.Contains('-') || before.Contains('\u2212'); before = before.Replace("-", "").Replace("\u2212", "");
        static bool Mark(string m) => m.Trim() is var k && (k.Length <= 1 && !k.Any(char.IsLetterOrDigit) && k is not ("." or "," or "/" or ":" or "#") || k.Length == 3 && k.All(char.IsAsciiLetterUpper) || k is "kr" or "zł" or "US$");
        if (!Mark(before) || !Mark(after) || core.Any(c => !char.IsAsciiDigit(c) && c is not ('.' or ',' or ' ' or '\u00A0' or '\''))) return null;
        int dot = core.LastIndexOf('.'), comma = core.LastIndexOf(','), last = Math.Max(dot, comma); bool both = dot >= 0 && comma >= 0; int end = last < 0 ? 0 : core.Length - last - 1;
        // One kind of mark with three digits behind it groups thousands; anything else is where the decimals start.
        bool part = last >= 0 && (both || core.Count(c => c == core[last]) == 1 && (end != 3 || last is 0 || core[..last] == "0")); string whole = part ? core[..last] : core, rest = part ? core[(last + 1)..] : ""; bool groups = whole.Any(c => !char.IsAsciiDigit(c));
        var parts = whole.Split('.', ',', ' ', '\u00A0', '\''); if (groups && (parts[0].Length is 0 or > 3 || parts.Skip(1).Any(p => p.Length != 3)) || rest.Any(c => !char.IsAsciiDigit(c))) return null;
        if (!double.TryParse(string.Concat(parts) + "." + (rest == "" ? "0" : rest), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return null;
        bool withComma = part ? core[last] == ',' : last >= 0 && core[last] == '.'; return new(minus ? -v : v, before, after, rest.Length, withComma, groups);
    }
    public static string Write(Amount a)
    {
        var s = Math.Abs(a.Value).ToString("#,##0" + (a.Decimals > 0 ? "." + new string('0', a.Decimals) : ""), System.Globalization.CultureInfo.InvariantCulture); if (!a.Groups && Math.Abs(a.Value) < 10000) s = s.Replace(",", "");
        if (a.Comma) s = s.Replace(',', '\t').Replace('.', ',').Replace('\t', '.'); return (Math.Round(a.Value, a.Decimals) < 0 ? "-" : "") + a.Before + s + a.After;
    }

    /// A column of amounts: nothing else is in it below its name.
    public static bool IsAmounts(TableInfo t, int column) { bool any = false; for (int r = 1; r < t.Rows.Count; r++) { var s = At(t, r, column); if (string.IsNullOrWhiteSpace(s)) continue; if (Read(s) == null) return false; any = true; } return any; }
    /// What a column adds up to, written like its amounts. Percentages are not added.
    public static string? SumOf(TableInfo t, int column)
    {
        if (!IsAmounts(t, column)) return null; var all = t.Rows.Skip(1).Select((_, r) => Read(At(t, r + 1, column))).OfType<Amount>().ToList(); var like = all.FirstOrDefault(a => (a.Before + a.After).Trim() != ""); if (like == default) like = all[0]; if (like.After.Contains('%')) return null;
        var style = all.FirstOrDefault(a => a.Decimals > 0 || a.Groups); if (style == default) style = like; return Write(new(all.Sum(a => a.Value), like.Before, like.After, Math.Min(4, all.Max(a => a.Decimals)), style.Comma, all.Any(a => a.Groups)));
    }
    /// The last row: the sums, and the word for them in the first column that has none.
    public static List<string>? Total(TableInfo t)
    {
        if (!t.Sum) return null; int n = Across(t); var row = Enumerable.Range(0, n).Select(c => SumOf(t, c) ?? "").ToList(); if (row.All(c => c == "")) return null; if (row[0] == "") row[0] = "Total"; return row;
    }

    /// Words with tabs, as spreadsheets copy them, or null when that is not what they are.
    public static TableInfo? FromText(string text)
    {
        var lines = text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n'); if (lines.Length < 2 || lines.Count(l => l.Contains('\t')) < lines.Length * 0.7) return null; var rows = lines.Select(Cells).ToList(); int n = Math.Min(30, rows.Max(r => r.Count)); if (n < 2) return null;
        return new TableInfo { Rows = rows.Take(300).Select(r => r.Take(n).Concat(Enumerable.Repeat("", Math.Max(0, n - r.Count))).ToList()).ToList() };
    }
    public static List<string> Cells(string line) => line.Split('\t').Select(c => c.Trim() is ['"', .., '"'] q && q.Length > 1 ? q[1..^1].Replace("\"\"", "\"") : c.Trim()).ToList();

    /// As wide as their words want to be, and together exactly as wide as there is room. Narrow columns keep what they need; the wide ones share the rest.
    public static double[] Fit(double[] want, double room)
    {
        int n = want.Length; if (n == 0) return []; double sum = want.Sum(); if (sum <= room) return want.Select(w => w + (room - sum) * (0.5 / n + 0.5 * w / sum)).ToArray();
        var at = new double[n]; var open = Enumerable.Range(0, n).ToList(); double left = room;
        while (open.Count > 0) { double fair = left / open.Count; var small = open.Where(i => want[i] <= fair).ToList(); if (small.Count == 0) { foreach (var i in open) at[i] = fair; break; } foreach (var i in small) { at[i] = want[i]; left -= want[i]; open.Remove(i); } }
        return at;
    }
}

public sealed partial class BoardView
{
    const double CellPad = 9, CellHigh = 6, Widest = 230;
    /// How wide a table wants to be for all of its words.
    public static double TableWidth(TableInfo t) { double w = 0; for (int c = 0; c < Tables.Across(t); c++) w += Want(t, c); return Math.Clamp(w + Pad * 2, 220, 900); }
    static double Want(TableInfo t, int column)
    {
        double w = 34; var total = Tables.Total(t); for (int r = 0; r <= t.Rows.Count; r++) { var s = r < t.Rows.Count ? Tables.At(t, r, column) : total?[column] ?? ""; if (s == "") continue; using var l = new TextLayout(s, r == 0 || r == t.Rows.Count ? TitleFace : TextFace, 13.5, Brushes.Black); w = Math.Max(w, l.WidthIncludingTrailingWhitespace); }
        return Math.Min(w, Widest) + CellPad * 2 + 1;
    }

    static double MeasureTable(TableInfo t, TextCache c, double wide, double y, IBrush ink, IBrush soft, IBrush text)
    {
        int n = Tables.Across(t); if (n == 0) return y; var cols = Tables.Fit(Enumerable.Range(0, n).Select(k => Want(t, k)).ToArray(), wide); var right = Enumerable.Range(0, n).Select(k => Tables.IsAmounts(t, k)).ToArray(); var total = Tables.Total(t);
        c.Across = [0]; foreach (var w in cols) c.Across.Add(c.Across[^1] + w); c.Down = [y]; int rows = t.Rows.Count + (total == null ? 0 : 1);
        for (int r = 0; r < rows; r++)
        {
            bool sum = r == t.Rows.Count; double high = 18;
            for (int k = 0; k < n; k++)
            {
                var s = sum ? total![k] : Tables.At(t, r, k); if (s == "") continue;
                var l = new TextLayout(s, r == 0 || sum ? TitleFace : TextFace, r == 0 ? 13 : 13.5, r == 0 ? soft : sum ? ink : text, right[k] ? TextAlignment.Right : TextAlignment.Left, TextWrapping.Wrap, maxWidth: Math.Max(12, cols[k] - CellPad * 2), lineHeight: 18); c.Cells.Add((l, c.Across[k] + CellPad, y + CellHigh)); high = Math.Max(high, l.Height);
            }
            y += high + CellHigh * 2; c.Down.Add(y);
        }
        c.Summed = total != null; return y;
    }

    static void DrawTable(DrawingContext g, TextCache t, Color led)
    {
        if (t.Down.Count < 2) return; double left = Pad, wide = t.Across[^1], top = t.Down[0], end = t.Down[^1]; var line = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Palette.Ink, 0.1)), 1); double round = Math.Min(8, Rounds.Value(Rounds.Item));
        // The names of the columns lie on a soft strip; everything else is only parted by thin lines.
        g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Fade(led, Palette.Dark ? 0.16 : 0.12)), null, new RoundedRect(new Rect(left, top, wide, t.Down[1] - top), round));
        for (int r = 2; r < t.Down.Count - 1; r++) { bool sum = t.Summed && r == t.Down.Count - 2; g.DrawLine(sum ? new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Palette.Ink, 0.4)), 1.2) : line, new Point(left + 4, t.Down[r]), new Point(left + wide - 4, t.Down[r])); }
        for (int c = 1; c < t.Across.Count - 1; c++) g.DrawLine(line, new Point(left + t.Across[c], top + 5), new Point(left + t.Across[c], end - 3));
        foreach (var (text, x, y) in t.Cells) text.Draw(g, new Point(left + x, y));
    }

    /// Changes what is in a table. wide: it takes the width that its words want.
    public void SetTable(Note n, string title, TableInfo table, bool isNew)
    {
        string As(TableInfo? t) => t == null ? "" : string.Join("\n", t.Rows.Select(r => string.Join("\t", r))) + t.Sum; if (!isNew && n.Title == title && As(n.Table) == As(table)) return;
        if (!isNew) Push(Snapshot()); bool wide = isNew || Tables.Across(n.Table ?? new()) != Tables.Across(table); n.Title = title; n.Table = table; if (wide) n.W = TableWidth(table);
        Forget(n); double was = n.H; Measure(n); if (isNew || wide || n.H > was + 1) n.MakeRoom(); else n.Parent?.Refit(); Activity.Add(isNew ? "created" : "edited", n); Changed(n);
    }
}
