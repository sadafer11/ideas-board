using System.Xml.Linq;
using Avalonia.Media;
using static IdeasBoard.OfficePack;

namespace IdeasBoard;

/// A Word document as parts from top to bottom: its words with their style, lists, tables and pictures. Pages are not broken, and what floats beside the words stands between them.
public sealed class WordFile
{
    const double Point = 96 / 72.0, Twip = Point / 20;
    public List<Part> Parts { get; } = []; public double Wide { get; private set; } = 624; public double Size { get; private set; } = 11 * Point;

    /// What can be said about words. null: nothing was said, so what is above it counts.
    sealed record Run_(bool? Bold = null, bool? Slanted = null, bool? Under = null, bool? Struck = null, bool? Caps = null, bool? Hidden = null, double? Size = null, string? Font = null, Color? Ink = null, bool InkAuto = false, Color? Mark = null, int? Raised = null)
    {
        public Run_ Over(Run_ b) => new(Bold ?? b.Bold, Slanted ?? b.Slanted, Under ?? b.Under, Struck ?? b.Struck, Caps ?? b.Caps, Hidden ?? b.Hidden, Size ?? b.Size, Font ?? b.Font, InkAuto ? null : Ink ?? b.Ink, InkAuto || Ink == null && b.InkAuto, Mark ?? b.Mark, Raised ?? b.Raised);
    }
    sealed record Para(TextAlignment? Align = null, double? Before = null, double? After = null, double? Spacing = null, double? Left = null, double? First = null, int? Head = null, string? List = null, int? Level = null, Color? Back = null, bool? Tight = null)
    {
        public Para Over(Para b) => new(Align ?? b.Align, Before ?? b.Before, After ?? b.After, Spacing ?? b.Spacing, Left ?? b.Left, First ?? b.First, Head ?? b.Head, List ?? b.List, Level ?? b.Level, Back ?? b.Back, Tight ?? b.Tight);
    }
    sealed record Style(string? On, Para P, Run_ R, XElement E);
    sealed record Level(string Kind, string Text, int Start, double? Left, Run_ R);

    readonly OfficePack _pack; readonly OfficeColors _colors; readonly Dictionary<string, Link> _links; readonly Dictionary<string, Style> _styles = []; readonly Dictionary<string, (Para P, Run_ R)> _solved = []; (Para P, Run_ R) _usual = (new(), new()); string? _plain;
    readonly Dictionary<string, (string Of, Level[] Levels)> _lists = []; readonly Dictionary<(string, int), int> _counts = [];

    public WordFile(OfficePack pack)
    {
        _pack = pack; var main = pack.Main("word/document.xml"); _colors = pack.Colors(main); _links = pack.Links(main); ReadStyles(Of("styles")); ReadLists(Of("numbering")); string? Of(string kind) => _links.Values.FirstOrDefault(l => l.Kind == kind)?.To;
        var body = pack.Xml(main)?.Element(W + "body") ?? throw new Reader.Cannot("This document could not be read here, so it opened in its own program."); var page = body.Element(W + "sectPr");
        if (page != null) { double w = Num(V(page.Element(W + "pgSz"), "w"), 12240), m = Num(V(page.Element(W + "pgMar"), "left"), 1440) + Num(V(page.Element(W + "pgMar"), "right"), 1440); if (w - m > 1500) Wide = Math.Min(1400, (w - m) * Twip); }
        Size = (_plain != null ? Solve(_plain).R.Size : _usual.R.Size) ?? 10 * Point; Body(body, Parts, 0);
        if (Of("footnotes") is { } notes && pack.Xml(notes) is { } all) { var list = all.Elements(W + "footnote").Where(n => V(n, "type") is null).ToList(); if (list.Count > 0) { Parts.Add(new Part.Line()); int k = 1; foreach (var n in list) { int from = Parts.Count; Body(n, Parts, 0); if (from < Parts.Count && Parts[from] is Part.Words w) Parts[from] = w with { Pieces = [new Snip(k + "  ", Raised: 1), .. w.Pieces] }; k++; } } }
    }

    static string? V(XElement? e, string name = "val") => (string?)e?.Attribute(W + name);
    static bool? On(XElement? of, string name) => of?.Element(W + name) is { } e ? Yes(V(e), true) : null;

    Run_ RunOf(XElement? r)
    {
        if (r == null) return new(); var ink = r.Element(W + "color"); var c = ink == null ? null : V(ink, "themeColor") is { } n && _colors.Named(n) is { } t ? Shaded(t, V(ink, "themeTint"), V(ink, "themeShade")) : OfficeColors.Hex(V(ink)); var font = r.Element(W + "rFonts"); var u = V(r.Element(W + "u"));
        string? name = V(font, "asciiTheme") is { } th ? th.StartsWith("major") ? _colors.Heads : _colors.Body : V(font, "ascii") ?? V(font, "hAnsi");
        var mark = V(r.Element(W + "highlight")) is { } h and not "none" ? Marker(h) : OfficeColors.Hex(V(r.Element(W + "shd"), "fill"));
        return new(On(r, "b"), On(r, "i"), u == null ? null : u != "none", On(r, "strike") ?? On(r, "dstrike"), On(r, "caps"), On(r, "vanish"), V(r.Element(W + "sz")) is { } z ? Num(z, 22) / 2 * Point : null, name, c is { } k ? Paper.Calm(k) : null, ink != null && c == null, mark, V(r.Element(W + "vertAlign")) switch { "superscript" => 1, "subscript" => -1, "baseline" => 0, _ => null });
    }
    static Color Shaded(Color c, string? tint, string? shade) { static double P(string s) => Convert.ToInt32(s, 16) / 255.0; try { var h = c.ToHsl(); if (tint != null) return new HslColor(1, h.H, h.S, h.L * P(tint) + 1 - P(tint)).ToRgb(); if (shade != null) return new HslColor(1, h.H, h.S, h.L * P(shade)).ToRgb(); } catch (FormatException) { } return c; }
    static Color Marker(string n) => n switch { "yellow" => Color.Parse("#FFF176"), "green" => Color.Parse("#A5E887"), "cyan" => Color.Parse("#9BE7EE"), "magenta" => Color.Parse("#F5A8E4"), "red" => Color.Parse("#F7A19A"), "blue" => Color.Parse("#A9BDF5"), _ => Color.TryParse(n.Replace("lightGray", "lightgray").Replace("darkYellow", "goldenrod"), out var c) ? Palette.Mix(c, Colors.White, 0.45) : Color.Parse("#E5E5E5") };

    Para ParaOf(XElement? p)
    {
        if (p == null) return new(); var s = p.Element(W + "spacing"); var i = p.Element(W + "ind"); var n = p.Element(W + "numPr"); double? T(XElement? e, string a) => V(e, a) is { } v ? Num(v) * Twip : null; double? hang = T(i, "hanging");
        return new(V(p.Element(W + "jc")) switch { "center" => TextAlignment.Center, "right" or "end" => TextAlignment.Right, "both" or "distribute" => TextAlignment.Left, "left" or "start" => TextAlignment.Left, _ => null }, T(s, "before"), T(s, "after"), V(s, "line") is { } l && V(s, "lineRule") is null or "auto" && V(s, "line") is { } l2 ? Num(l2, 240) / 240 : null,
            T(i, "left") ?? T(i, "start"), hang != null ? -hang : T(i, "firstLine"), V(p.Element(W + "outlineLvl")) is { } o && Int(o, 9) < 6 ? Int(o) + 1 : null, V(n?.Element(W + "numId")), V(n?.Element(W + "ilvl")) is { } v2 ? Int(v2) : null, OfficeColors.Hex(V(p.Element(W + "shd"), "fill")), On(p, "contextualSpacing"));
    }

    void ReadStyles(string? part)
    {
        if (part == null || _pack.Xml(part) is not { } root) return; var d = root.Element(W + "docDefaults"); _usual = (ParaOf(d?.Element(W + "pPrDefault")?.Element(W + "pPr")), RunOf(d?.Element(W + "rPrDefault")?.Element(W + "rPr")));
        foreach (var s in root.Elements(W + "style")) if (V(s, "styleId") is { } id) { _styles[id] = new(V(s.Element(W + "basedOn")), ParaOf(s.Element(W + "pPr")), RunOf(s.Element(W + "rPr")), s); if (V(s, "type") == "paragraph" && Yes(V(s, "default"), false)) _plain = id; }
    }
    /// A style with all that it stands on.
    (Para P, Run_ R) Solve(string id, int deep = 0)
    {
        if (_solved.TryGetValue(id, out var had)) return had; if (!_styles.TryGetValue(id, out var s) || deep > 20) return _usual; var (p, r) = s.On != null && s.On != id ? Solve(s.On, deep + 1) : V(s.E, "type") == "character" ? (new Para(), new Run_()) : _usual; return _solved[id] = (s.P.Over(p), s.R.Over(r));
    }
    Run_ Said(string? id) => id != null && _styles.TryGetValue(id, out var s) ? s.On is { } on && on != id && _styles.ContainsKey(on) ? s.R.Over(SaidDeep(on, 0)) : s.R : new();
    Run_ SaidDeep(string id, int deep) => deep < 20 && _styles.TryGetValue(id, out var s) ? s.On is { } on ? s.R.Over(SaidDeep(on, deep + 1)) : s.R : new();

    // ---------- lists ----------

    void ReadLists(string? part)
    {
        if (part == null || _pack.Xml(part) is not { } root) return; var kinds = new Dictionary<string, Level[]>();
        Level LevelOf(XElement l) => new(V(l.Element(W + "numFmt")) ?? "decimal", V(l.Element(W + "lvlText")) ?? "", Int(V(l.Element(W + "start")), 1), ParaOf(l.Element(W + "pPr")).Left, RunOf(l.Element(W + "rPr")));
        foreach (var a in root.Elements(W + "abstractNum")) { var all = new Level[9]; foreach (var l in a.Elements(W + "lvl")) if (Int(V(l, "ilvl"), -1) is >= 0 and < 9 and var i) all[i] = LevelOf(l); kinds[V(a, "abstractNumId") ?? ""] = all; }
        foreach (var n in root.Elements(W + "num")) if (V(n, "numId") is { } id && V(n.Element(W + "abstractNumId")) is { } of && kinds.TryGetValue(of, out var levels))
        {
            var own = (Level[])levels.Clone(); bool anew = false; foreach (var o in n.Elements(W + "lvlOverride")) if (Int(V(o, "ilvl"), -1) is >= 0 and < 9 and var i) { if (o.Element(W + "lvl") is { } l) own[i] = LevelOf(l); if (V(o.Element(W + "startOverride")) is { } s && own[i] != null) { own[i] = own[i] with { Start = Int(s, 1) }; anew = true; } }
            _lists[id] = (anew ? id + "!" : of, own);
        }
    }
    (string Sign, double? Left)? Sign(Para p)
    {
        if (p.List is not { } id || id == "0" || !_lists.TryGetValue(id, out var list)) return null; int at = Math.Clamp(p.Level ?? 0, 0, 8); if (list.Levels[at] is not { } l) return null;
        int now = _counts[(list.Of, at)] = _counts.TryGetValue((list.Of, at), out int was) ? was + 1 : l.Start; for (int i = at + 1; i < 9; i++) _counts.Remove((list.Of, i)); if (l.Kind == "none") return ("", l.Left);
        // Most signs of Word are letters of a font with little pictures in it, so they get a plain one here.
        if (l.Kind == "bullet") return (l.Text switch { "o" or "◦" => "◦", "-" or "–" or "—" => "–", "\uF0A7" or "▪" or "■" => "▪", { Length: 1 } t when t[0] < 0xE000 && t[0] > ' ' => t, _ => "•" }, l.Left);
        var text = l.Text; for (int i = 0; i < 9; i++) if (text.Contains("%" + (i + 1))) text = text.Replace("%" + (i + 1), Number(_counts.TryGetValue((list.Of, i), out int n) ? n : list.Levels[i]?.Start ?? 1, list.Levels[i]?.Kind ?? "decimal")); return (text, l.Left);
    }
    public static string Number(int n, string kind)
    {
        string Letters() { var s = ""; for (int i = n; i > 0 && s.Length < 6; i = (i - 1) / 26) s = (char)('a' + (i - 1) % 26) + s; return s; }
        string Roman() { if (n is < 1 or > 3999) return n.ToString(); var s = ""; int k = n; foreach (var (v, r) in new[] { (1000, "m"), (900, "cm"), (500, "d"), (400, "cd"), (100, "c"), (90, "xc"), (50, "l"), (40, "xl"), (10, "x"), (9, "ix"), (5, "v"), (4, "iv"), (1, "i") }) while (k >= v) { s += r; k -= v; } return s; }
        return kind switch { "lowerLetter" => Letters(), "upperLetter" => Letters().ToUpperInvariant(), "lowerRoman" => Roman(), "upperRoman" => Roman().ToUpperInvariant(), "decimalZero" => n.ToString("00"), _ => n.ToString() };
    }

    // ---------- the document ----------

    void Body(XElement from, List<Part> to, int deep)
    {
        if (deep > 30) return;
        foreach (var e in from.Elements())
        {
            if (e.Name == W + "p") Paragraph(e, to, deep); else if (e.Name == W + "tbl") Table(e, to, deep); else if (e.Name == W + "sdt") { if (e.Element(W + "sdtContent") is { } c) Body(c, to, deep + 1); } else if (e.Name == W + "customXml" || e.Name == W + "ins" || e.Name == W + "moveTo") Body(e, to, deep + 1);
            else if (e.Name == Mc + "AlternateContent" && (e.Element(Mc + "Choice") ?? e.Element(Mc + "Fallback")) is { } a) Body(a, to, deep + 1);
        }
    }

    void Paragraph(XElement p, List<Part> to, int deep)
    {
        var own = p.Element(W + "pPr"); var id = V(own?.Element(W + "pStyle")) ?? _plain; var (sp, sr) = id != null ? Solve(id) : _usual; var para = ParaOf(own).Over(sp); var sign = Sign(para); var pieces = new List<Snip>(); var beside = new List<Part>(); string? link = null; int field = 0; bool code = false;
        void Walk(XElement at, int down)
        {
            if (down > 40) return;
            foreach (var e in at.Elements())
            {
                if (e.Name == W + "r") Run(e); else if (e.Name == W + "hyperlink") { var was = link; link = (string?)e.Attribute(R + "id") is { } r && _links.TryGetValue(r, out var l) && l.Outside ? l.To : was; Walk(e, down + 1); link = was; }
                else if (e.Name == W + "del" || e.Name == W + "moveFrom" || e.Name == W + "pPr") continue; else if (e.Name == M + "oMath" || e.Name == M + "oMathPara") pieces.Add(new Snip(string.Concat(e.Descendants(M + "t").Select(t => t.Value)), Slanted: true, Size: sr.Size ?? Size));
                else if (e.Name == W + "sdt") { if (e.Element(W + "sdtContent") is { } c) Walk(c, down + 1); } else if (e.Name.Namespace == W && e.HasElements) Walk(e, down + 1); else if (e.Name == Mc + "AlternateContent" && (e.Element(Mc + "Choice") ?? e.Element(Mc + "Fallback")) is { } a) Walk(a, down + 1);
            }
        }
        void Run(XElement r)
        {
            var rp = r.Element(W + "rPr"); var look = RunOf(rp).Over(Said(V(rp?.Element(W + "rStyle")))).Over(sr); if (look.Hidden == true) return;
            void Say(string t) { if (t == "" || field > 0 && code) return; pieces.Add(new Snip(look.Caps == true ? t.ToUpperInvariant() : t, look.Bold == true, look.Slanted == true, look.Under == true && link == null, look.Struck == true, false, link, look.Ink, look.Mark, look.Size ?? Size, look.Font, look.Raised ?? 0)); }
            foreach (var e in r.Elements())
                switch (e.Name.LocalName)
                {
                    case "t": Say(e.Value); break; case "tab" or "ptab": Say("\t"); break; case "br" or "cr": if (V(e, "type") is not ("page" or "column")) Say("\n"); break; case "noBreakHyphen": Say("\u2011"); break;
                    case "sym": Say(V(e, "font")?.StartsWith("Wingdings") == true ? V(e, "char")?.ToUpperInvariant() switch { "F0FC" or "F0FE" => "✓", "F0FB" => "✗", "F0E0" => "→", "F0A8" or "F06F" => "☐", _ => "•" } : "•"); break;
                    case "footnoteReference": pieces.Add(new Snip(V(e, "id") is { } n ? n : "*", Raised: 1, Size: look.Size ?? Size)); break;
                    // A field says what it does first, and then what came out. Only that is shown.
                    case "fldChar": switch (V(e, "fldCharType")) { case "begin": field++; code = true; break; case "separate": code = false; break; case "end": field = Math.Max(0, field - 1); code = false; break; } break;
                    case "drawing" or "pict" or "object": Drawing(e); break; case "AlternateContent": if ((e.Element(Mc + "Choice") ?? e.Element(Mc + "Fallback")) is { } a) foreach (var d in a.Elements()) Drawing(d); break;
                }
        }
        void Drawing(XElement d)
        {
            var box = d.Descendants(Wp + "extent").FirstOrDefault(); double w = Num((string?)box?.Attribute("cx")) / 9525, h = Num((string?)box?.Attribute("cy")) / 9525; var about = (string?)d.Descendants(Wp + "docPr").FirstOrDefault()?.Attribute("descr") ?? "";
            foreach (var blip in d.Descendants(A + "blip")) if ((string?)blip.Attribute(R + "embed") is { } r && _links.TryGetValue(r, out var l) && !l.Outside) { var part = l.To; bool one = d.Descendants(A + "blip").Count() == 1; beside.Add(new Part.Picture(() => _pack.Bytes(part), one ? w : 0, one ? h : 0, about, para.Align ?? TextAlignment.Left)); }
            foreach (var old in d.Descendants().Where(x => x.Name.LocalName == "imagedata")) if ((string?)old.Attribute(R + "id") is { } r && _links.TryGetValue(r, out var l) && !l.Outside) { var part = l.To; beside.Add(new Part.Picture(() => _pack.Bytes(part), 0, 0, about)); }
            if (d.Descendants(C + "chart").Any()) beside.Add(new Part.Words([new Snip("[Chart" + (about == "" ? "" : ": " + about) + "]", Slanted: true, Ink: Paper.Soft)]));
            // Words in a box stand below the paragraph the box belongs to.
            if (d.Descendants(W + "txbxContent").FirstOrDefault() is { } inside) Body(inside, beside, deep + 1);
        }
        Walk(p, 0);
        if (pieces.Count > 0 || beside.Count == 0)
        {
            bool tight = para.Tight == true && p.ElementsAfterSelf().FirstOrDefault() is { } next && next.Name == W + "p" && V(next.Element(W + "pPr")?.Element(W + "pStyle")) == V(own?.Element(W + "pStyle"));
            double left = Math.Clamp(para.Left ?? 0, 0, Wide * 0.6), first = para.First ?? 0; if (sign != null) left = Math.Clamp(ParaOf(own).Left ?? sign.Value.Left ?? para.Left ?? 24, 24, Wide * 0.6); else if (first > 0 && pieces.Count > 0) pieces.Insert(0, new Snip(new string('\u00A0', Math.Min(16, (int)(first / 4))), Size: Size));
            to.Add(new Part.Words(Joined(pieces), para.Head ?? 0, sign?.Sign is { Length: > 0 } s ? s : null, left, para.Align ?? TextAlignment.Left, para.Before ?? 0, tight ? 0 : para.After ?? 0, 0, para.Spacing ?? 1, para.Back));
        }
        to.AddRange(beside);
    }
    /// Word cuts a line in many pieces that all look alike.
    static List<Snip> Joined(List<Snip> all) { var to = new List<Snip>(); foreach (var p in all) if (to.Count > 0 && to[^1] with { Text = "" } == p with { Text = "" }) to[^1] = to[^1] with { Text = to[^1].Text + p.Text }; else to.Add(p); return to; }

    void Table(XElement t, List<Part> to, int deep)
    {
        if (deep > 8) return; var wide = t.Element(W + "tblGrid")?.Elements(W + "gridCol").Select(c => Math.Max(1, Num(V(c, "w"), 1000))).ToArray() ?? []; var rows = new List<List<Part.Cell>>(); var open = new Dictionary<int, (int Row, int At)>(); int across = wide.Length;
        foreach (var r in t.Elements().SelectMany(e => e.Name == W + "sdt" ? e.Element(W + "sdtContent")?.Elements() ?? [] : [e]).Where(e => e.Name == W + "tr"))
        {
            var row = new List<Part.Cell>(); int at = Int(V(r.Element(W + "trPr")?.Element(W + "gridBefore")));
            foreach (var c in r.Elements().SelectMany(e => e.Name == W + "sdt" ? e.Element(W + "sdtContent")?.Elements() ?? [] : [e]).Where(e => e.Name == W + "tc"))
            {
                var p = c.Element(W + "tcPr"); int span = Math.Clamp(Int(V(p?.Element(W + "gridSpan")), 1), 1, 200); var down = p?.Element(W + "vMerge");
                if (down != null && V(down) != "restart" && open.TryGetValue(at, out var top)) { var k = rows[top.Row][top.At]; rows[top.Row][top.At] = k with { Down = rows.Count - top.Row + 1 }; }
                else { if (down != null) open[at] = (rows.Count, row.Count); else open.Remove(at); var parts = new List<Part>(); Body(c, parts, deep + 1); if (parts.LastOrDefault() is Part.Words last) parts[^1] = last with { After = 0 }; row.Add(new(parts, span, 1, OfficeColors.Hex(V(p?.Element(W + "shd"), "fill")) is { } f ? Paper.Calm(f) : null, at)); }
                at += span;
            }
            across = Math.Max(across, at); rows.Add(row);
        }
        if (rows.Count == 0 || across == 0) return; if (wide.Length < across) wide = [.. wide, .. Enumerable.Repeat(wide.Length > 0 ? wide.Average() : 1000, across - wide.Length)];
        bool None(XElement? b) => b != null && b.Elements().All(e => V(e) is "none" or "nil"); var pr = t.Element(W + "tblPr"); var style = V(pr?.Element(W + "tblStyle")); var borders = pr?.Element(W + "tblBorders") ?? (style != null && _styles.TryGetValue(style, out var st) ? st.E.Element(W + "tblPr")?.Element(W + "tblBorders") : null); bool lines = borders != null ? !None(borders) : t.Descendants(W + "tcBorders").Any(b => !None(b));
        // A long table comes in pieces, so that only what is in view has to be made. Cells over more than one row stay in one piece.
        for (int from = 0; from < rows.Count;) { int end = Math.Min(rows.Count, from + 24); for (int i = from; i < end; i++) foreach (var c in rows[i]) if (c.Down > 1) end = Math.Min(rows.Count, Math.Max(end, i + c.Down)); to.Add(new Part.Table(rows.GetRange(from, end - from), wide, lines)); from = end; } to.Add(new Part.Words([], After: 2));
    }
}

/// Shows a Word document.
public sealed class WordReader : Reader
{
    readonly FlowView _page = new(); OfficePack? _pack;
    public WordReader(string path) : base(path) { Children.Add(_page); AddEdit("Word"); _page.Follow = l => { if (Uri.TryCreate(l, UriKind.Absolute, out var u) && u.Scheme is "https" or "http" or "mailto") OpenPage?.Invoke(u.AbsoluteUri); }; WheelZooms(this); }
    public override async Task Open()
    {
        var (pack, file) = await Task.Run(() => { var p = new OfficePack(Path); try { return (p, new WordFile(p)); } catch { p.Dispose(); throw; } }); bool again = _pack != null; _page.Show(file.Parts, FlowLook.Paper(file.Wide, file.Size), again); _pack?.Dispose(); _pack = pack; if (!again) _page.Scroll.Focus();
    }
    protected override void Zoomed() => _page.Scale(Zoom);
    public override bool Key(Avalonia.Input.KeyEventArgs e) => ZoomKey(e);
    public override void Gone() { _page.Clean(); _pack?.Dispose(); _pack = null; }
}
