using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Avalonia.Media;
using static IdeasBoard.OfficePack;

namespace IdeasBoard;

/// How a cell looks. Size in points of the screen.
public sealed record CellLook(string Format = "General", bool Bold = false, bool Slanted = false, bool Under = false, bool Struck = false, double Size = 14.67, Color? Ink = null, Color? Back = null, TextAlignment? Align = null, int Upright = 2, bool Wrap = false, bool Lined = false, int Indent = 0);
public readonly record struct SheetCell(string Text, int Look, bool Amount);

/// One sheet with what is in its cells, as they were when it was saved the last time.
public sealed class SheetPage(string name)
{
    public string Name { get; } = name; public Dictionary<int, SortedList<int, SheetCell>> Rows { get; } = []; public int Down { get; set; } public int Across { get; set; } public bool Cut { get; set; }
    /// Widths and heights that are not the usual ones. 0: hidden.
    public Dictionary<int, double> Wide { get; } = []; public Dictionary<int, double> High { get; } = []; public double UsualWide { get; set; } = 64; public double UsualHigh { get; set; } = 20; public bool Grid { get; set; } = true; public int StillDown { get; set; } public int StillAcross { get; set; }
    public List<(int Row, int Column, int Down, int Across)> Merged { get; } = [];
    public SheetCell? At(int row, int column) => Rows.TryGetValue(row, out var r) && r.TryGetValue(column, out var c) ? c : null;
    public void Put(int row, int column, SheetCell c) { if (!Rows.TryGetValue(row, out var r)) Rows[row] = r = []; r[column] = c; Down = Math.Max(Down, row + 1); if (c.Text != "") Across = Math.Max(Across, column + 1); else if (column < 60) Across = Math.Max(Across, column + 1); }
    public static string Letter(int column) { var s = ""; for (int i = column + 1; i > 0; i = (i - 1) / 26) s = (char)('A' + (i - 1) % 26) + s; return s; }
}

/// An Excel workbook, or a plain file with values between commas.
public sealed class SheetFile
{
    const int MostCells = 1_500_000; public List<SheetPage> Pages { get; } = []; public List<CellLook> Looks { get; private set; } = [new()]; public int First { get; private set; }
    readonly Dictionary<string, ExcelNumberFormat.NumberFormat> _formats = []; bool _from1904; List<string> _words = [];

    public static SheetFile Read(string path)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is ".csv" or ".tsv") return Plain(WrittenFile.Read(path)?.Text ?? throw new Reader.Cannot("This is not a text file, so it opened in its own program."), Path.GetFileNameWithoutExtension(path), path.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase));
        using var pack = new OfficePack(path); return new SheetFile(pack);
    }
    SheetFile() { }

    // ---------- Excel ----------

    SheetFile(OfficePack pack)
    {
        var main = pack.Main("xl/workbook.xml"); var book = pack.Xml(main)!; var links = pack.Links(main); string? Of(string kind) => links.Values.FirstOrDefault(l => l.Kind == kind)?.To; _from1904 = Yes((string?)book.Element(S + "workbookPr")?.Attribute("date1904"), false);
        if (Of("styles") is { } styles) ReadLooks(pack.Xml(styles), pack.Colors(main)); if (Of("sharedStrings") is { } words) ReadWords(pack, words); int cells = 0, open = Int((string?)book.Element(S + "bookViews")?.Element(S + "workbookView")?.Attribute("activeTab")), at = 0;
        foreach (var s in book.Element(S + "sheets")?.Elements(S + "sheet") ?? []) { if (at == open) First = Pages.Count; at++; if ((string?)s.Attribute("state") is "hidden" or "veryHidden" || (string?)s.Attribute(R + "id") is not { } id || !links.TryGetValue(id, out var l) || l.Kind != "worksheet") continue; var page = new SheetPage((string?)s.Attribute("name") ?? "Sheet"); ReadPage(pack, l.To, page, ref cells); Pages.Add(page); }
        if (Pages.Count == 0) throw new Reader.Cannot("There is no table in this file that could be shown here, so it opened in its own program."); First = Math.Min(First, Pages.Count - 1); _words = [];
    }

    void ReadWords(OfficePack pack, string part)
    {
        using var x = pack.Read(part); if (x == null) return; var all = new List<string>(); var one = new StringBuilder(); int skip = 0;
        while (x.Read())
            if (x.NodeType == XmlNodeType.Element) { if (x.LocalName == "si") { one.Clear(); if (x.IsEmptyElement) all.Add(""); } else if (x.LocalName == "rPh" && !x.IsEmptyElement) skip++; }
            else if (x.NodeType == XmlNodeType.EndElement) { if (x.LocalName == "si") all.Add(one.ToString()); else if (x.LocalName == "rPh") skip--; } else if (x.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA && skip == 0 && x.Depth > 2) one.Append(x.Value);
        _words = all;
    }

    static readonly Dictionary<int, string> Usual = new()
    {
        [1] = "0", [2] = "0.00", [3] = "#,##0", [4] = "#,##0.00", [5] = "$#,##0_);($#,##0)", [6] = "$#,##0_);[Red]($#,##0)", [7] = "$#,##0.00_);($#,##0.00)", [8] = "$#,##0.00_);[Red]($#,##0.00)", [9] = "0%", [10] = "0.00%", [11] = "0.00E+00", [12] = "# ?/?", [13] = "# ??/??",
        // Excel writes this date in the way of each country. Like this it can't be read the wrong way around.
        [14] = "yyyy-mm-dd", [15] = "d-mmm-yy", [16] = "d-mmm", [17] = "mmm-yy", [18] = "h:mm AM/PM", [19] = "h:mm:ss AM/PM", [20] = "h:mm", [21] = "h:mm:ss", [22] = "yyyy-mm-dd h:mm", [37] = "#,##0_);(#,##0)", [38] = "#,##0_);[Red](#,##0)", [39] = "#,##0.00_);(#,##0.00)", [40] = "#,##0.00_);[Red](#,##0.00)", [45] = "mm:ss", [46] = "[h]:mm:ss", [47] = "mm:ss.0", [48] = "##0.0E+0", [49] = "@",
    };
    static readonly string[] Numbered = "000000 FFFFFF FF0000 00FF00 0000FF FFFF00 FF00FF 00FFFF 000000 FFFFFF FF0000 00FF00 0000FF FFFF00 FF00FF 00FFFF 800000 008000 000080 808000 800080 008080 C0C0C0 808080 9999FF 993366 FFFFCC CCFFFF 660066 FF8080 0066CC CCCCFF 000080 FF00FF FFFF00 00FFFF 800080 800000 008080 0000FF 00CCFF CCFFFF CCFFCC FFFF99 99CCFF FF99CC CC99FF FFCC99 3366FF 33CCCC 99CC00 FFCC00 FF9900 FF6600 666699 969696 003366 339966 003300 333300 993300 993366 333399 333333".Split(' ');

    void ReadLooks(XElement? root, OfficeColors colors)
    {
        if (root == null) return;
        Color? ColorOf(XElement? c) { if (c == null) return null; Color? k = (string?)c.Attribute("theme") is { } t ? colors.Numbered(Int(t)) : (string?)c.Attribute("rgb") is { } h ? OfficeColors.Hex(h) : (string?)c.Attribute("indexed") is { } i && Int(i, 64) < 64 ? OfficeColors.Hex(Numbered[Math.Max(0, Int(i))]) : null; return k is { } b ? Paper.Calm(OfficeColors.Tint(b, Num((string?)c.Attribute("tint")))) : null; }
        var formats = new Dictionary<int, string>(Usual); foreach (var f in root.Element(S + "numFmts")?.Elements() ?? []) formats[Int((string?)f.Attribute("numFmtId"))] = (string?)f.Attribute("formatCode") ?? "General";
        static bool Is(XElement e, string n) => e.Element(S + n) is { } x && (string?)x.Attribute("val") is not ("0" or "false" or "none"); var fonts = (root.Element(S + "fonts")?.Elements() ?? []).Select(f => new CellLook(Bold: Is(f, "b"), Slanted: Is(f, "i"), Under: Is(f, "u"), Struck: Is(f, "strike"), Size: Num((string?)f.Element(S + "sz")?.Attribute("val"), 11) * 96 / 72, Ink: ColorOf(f.Element(S + "color")))).ToList();
        var fills = (root.Element(S + "fills")?.Elements() ?? []).Select(f => { var p = f.Element(S + "patternFill"); var kind = (string?)p?.Attribute("patternType"); return p == null ? ColorOf(f.Descendants(S + "color").FirstOrDefault()) : kind is null or "none" ? null : kind == "solid" ? ColorOf(p.Element(S + "fgColor")) : ColorOf(p.Element(S + "bgColor")) ?? Paper.Strip; }).ToList();
        var edges = (root.Element(S + "borders")?.Elements() ?? []).Select(b => b.Elements().Count(e => e.Name.LocalName is "left" or "right" or "top" or "bottom" && (string?)e.Attribute("style") is not (null or "none")) >= 3).ToList(); var all = new List<CellLook>();
        foreach (var x in root.Element(S + "cellXfs")?.Elements() ?? [])
        {
            int I(string n) => Int((string?)x.Attribute(n)); var a = x.Element(S + "alignment"); var f = fonts.ElementAtOrDefault(I("fontId")) ?? new(); var h = (string?)a?.Attribute("horizontal");
            all.Add(f with { Format = formats.GetValueOrDefault(I("numFmtId"), "General"), Back = fills.ElementAtOrDefault(I("fillId")), Lined = edges.ElementAtOrDefault(I("borderId")), Align = h switch { "left" => TextAlignment.Left, "right" => TextAlignment.Right, "center" or "centerContinuous" or "distributed" => TextAlignment.Center, _ => null }, Upright = (string?)a?.Attribute("vertical") switch { "top" => 0, "center" => 1, _ => 2 }, Wrap = Yes((string?)a?.Attribute("wrapText"), false), Indent = Int((string?)a?.Attribute("indent")) });
        }
        if (all.Count > 0) Looks = all;
    }

    /// "BC12" as row 11 and column 54.
    public static (int Row, int Column)? Place(string? s)
    {
        if (s == null) return null; int c = 0, i = 0; while (i < s.Length && char.IsAsciiLetter(s[i]) && i < 4) c = c * 26 + (char.ToUpperInvariant(s[i++]) - 'A' + 1); return i > 0 && int.TryParse(s.AsSpan(i), NumberStyles.None, CultureInfo.InvariantCulture, out int r) && r is > 0 and <= 1_048_576 && c <= 16_384 ? (r - 1, c - 1) : null;
    }

    void ReadPage(OfficePack pack, string part, SheetPage page, ref int cells)
    {
        using var x = pack.Read(part); if (x == null) return; const double Letter = 7; int row = -1, column = -1, look = 0; string kind = ""; var value = new StringBuilder(); string inside = ""; bool takes = false;
        double D(string n, double or = 0) => Num(x.GetAttribute(n), or); static double Pixels(double letters) => letters <= 0 ? 0 : Math.Round(letters * Letter);
        while (x.Read())
        {
            if (x.NodeType == XmlNodeType.Element)
                switch (x.LocalName)
                {
                    case "sheetView": page.Grid = Yes(x.GetAttribute("showGridLines"), true); break;
                    case "pane": if (x.GetAttribute("state") is "frozen" or "frozenSplit") (page.StillDown, page.StillAcross) = (Math.Clamp((int)D("ySplit"), 0, 30), Math.Clamp((int)D("xSplit"), 0, 12)); break;
                    case "sheetFormatPr": if (D("defaultColWidth") is > 0 and var w) page.UsualWide = Pixels(w); if (D("defaultRowHeight") is > 0 and var h) page.UsualHigh = h * 96 / 72; break;
                    case "col": int from = (int)D("min") - 1, to = (int)D("max") - 1; double wide = Yes(x.GetAttribute("hidden"), false) ? 0 : x.GetAttribute("width") != null ? Pixels(D("width")) : page.UsualWide; if (from < 0) break; if (to - from > 2000) { if (to >= 16_000 && from == 0) page.UsualWide = wide; to = Math.Min(to, from + 2000); } for (int i = from; i <= to; i++) page.Wide[i] = Math.Min(wide, 1200); break;
                    case "row": row = x.GetAttribute("r") is { } n ? Int(n, row + 2) - 1 : row + 1; column = -1; if (Yes(x.GetAttribute("hidden"), false)) page.High[row] = 0; else if (x.GetAttribute("ht") != null) page.High[row] = Math.Min(800, D("ht") * 96 / 72); break;
                    case "c":
                        if (cells >= MostCells) { page.Cut = true; return; } if (Place(x.GetAttribute("r")) is { } at) (row, column) = at; else column++; look = Int(x.GetAttribute("s")); kind = x.GetAttribute("t") ?? "n"; value.Clear();
                        if (x.IsEmptyElement) { if (Looks.ElementAtOrDefault(look) is { } k && (k.Back != null || k.Lined)) { page.Put(row, column, new("", look, false)); cells++; } } break;
                    case "v" or "t": inside = x.LocalName; takes = !x.IsEmptyElement; break; case "f" or "rPh": takes = false; if (!x.IsEmptyElement) { using var skip = x.ReadSubtree(); while (skip.Read()) { } } break;
                    case "mergeCell": if (x.GetAttribute("ref")?.Split(':') is [var a, var b] && Place(a) is { } p && Place(b) is { } q && page.Merged.Count < 20_000) page.Merged.Add((p.Row, p.Column, q.Row - p.Row + 1, q.Column - p.Column + 1)); break;
                }
            else if (x.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA) { if (takes) value.Append(x.Value); }
            else if (x.NodeType == XmlNodeType.EndElement) { if (x.LocalName == inside) takes = false; else if (x.LocalName == "c") { var c = Cell(value.ToString(), kind, look); if (c.Text != "" || Looks.ElementAtOrDefault(look) is { } k && (k.Back != null || k.Lined)) { page.Put(row, column, c); cells++; } } }
        }
    }

    SheetCell Cell(string v, string kind, int look)
    {
        switch (kind)
        {
            case "s": return new(Int(v, -1) is >= 0 and var i && i < _words.Count ? _words[i] : "", look, false); case "b": return new(v == "1" ? "TRUE" : v == "" ? "" : "FALSE", look, false); case "str" or "inlineStr" or "e" or "d": return new(v, look, false);
            default: if (v == "") return new("", look, false); if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return new(v, look, false); return new(Written(n, Looks.ElementAtOrDefault(look)?.Format ?? "General"), look, true);
        }
    }
    string Written(double v, string format)
    {
        if (format is "General" or "") return General(v); if (!_formats.TryGetValue(format, out var f)) _formats[format] = f = new(format); if (!f.IsValid) return General(v);
        try { object what = v; return f.Format(what, CultureInfo.InvariantCulture, _from1904).Trim(); } catch (Exception e) when (e is ArgumentException or FormatException or OverflowException or InvalidOperationException or IndexOutOfRangeException) { return General(v); }
    }
    static string General(double v) => Math.Abs(v) is >= 1e11 or < 1e-9 and > 0 ? v.ToString("0.#####E+00", CultureInfo.InvariantCulture) : Math.Round(v, 9).ToString("0.#########", CultureInfo.InvariantCulture);

    // ---------- values between commas ----------

    public static SheetFile Plain(string text, string name, bool tabs = false)
    {
        var f = new SheetFile { Looks = [new(Size: 13.5), new(Size: 13.5, Bold: true)] }; var page = new SheetPage(name) { UsualHigh = 22 }; int cells = 0;
        // Some countries write semicolons, because the comma is a part of their numbers. The mark that is in the first lines most evenly is the one.
        char mark = '\t'; if (!tabs) { var head = text.Split('\n').Take(12).Where(l => l.Trim() != "").ToList(); mark = new[] { ',', ';', '\t', '|' }.OrderByDescending(m => head.Count == 0 ? 0 : head.Min(l => Outside(l, m)) * 100 + Outside(head[0], m)).First(); }
        int row = 0, column = 0, i = 0; var one = new StringBuilder(); void End() { var s = one.ToString(); one.Clear(); if (s != "") { page.Put(row, column, new(s, row == 0 ? 1 : 0, row > 0 && Tables.Read(s) != null)); cells++; } column++; }
        while (i < text.Length && cells < MostCells && row < 1_000_000)
        {
            char c = text[i]; if (c == '"' && one.Length == 0) { i++; while (i < text.Length) { if (text[i] == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { one.Append('"'); i += 2; continue; } i++; break; } one.Append(text[i++]); } continue; }
            if (c == mark) { End(); i++; } else if (c is '\n' or '\r') { End(); row++; column = 0; i += c == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1; } else { one.Append(c); i++; }
        }
        if (one.Length > 0) End(); page.Cut = i < text.Length; page.StillDown = page.Down > 1 ? 1 : 0;
        for (int c = 0; c < page.Across; c++) { int most = 4; for (int r = 0; r < Math.Min(page.Down, 200); r++) most = Math.Max(most, page.At(r, c)?.Text.Split('\n')[0].Length ?? 0); page.Wide[c] = Math.Clamp(most * 7.6 + 18, 54, 340); }
        f.Pages.Add(page); return f;
    }
    static int Outside(string line, char mark) { int n = 0; bool quoted = false; foreach (char c in line) if (c == '"') quoted = !quoted; else if (c == mark && !quoted) n++; return n; }
}
