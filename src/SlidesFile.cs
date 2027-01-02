using System.Xml.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using static IdeasBoard.OfficePack;

namespace IdeasBoard;

/// The slides of a PowerPoint file, each as shapes, words and pictures in their places. A slide is read when it comes into view.
public sealed class SlidesFile : IDisposable
{
    const double Emu = 1 / 9525.0, Point = 96 / 72.0;
    readonly OfficePack _pack; readonly List<string> _slides = []; readonly XElement? _usual; readonly Dictionary<string, (XElement? Xml, Dictionary<string, Link> Links)> _read = []; readonly Dictionary<string, OfficeColors> _colors = []; readonly Dictionary<string, Bitmap?> _pictures = []; readonly Dictionary<int, Slide> _made = [];
    public double Wide { get; } = 1280; public double High { get; } = 720; public int Count => _slides.Count;

    public SlidesFile(OfficePack pack)
    {
        _pack = pack; var main = pack.Main("ppt/presentation.xml"); var root = pack.Xml(main)!; var links = pack.Links(main); var z = root.Element(P + "sldSz"); if (z != null) (Wide, High) = (Math.Clamp(N(z, "cx") * Emu, 50, 20000), Math.Clamp(N(z, "cy") * Emu, 50, 20000)); _usual = root.Element(P + "defaultTextStyle");
        foreach (var s in root.Element(P + "sldIdLst")?.Elements() ?? []) if ((string?)s.Attribute(R + "id") is { } id && links.TryGetValue(id, out var l) && pack.Has(l.To)) _slides.Add(l.To); if (_slides.Count == 0) throw new Reader.Cannot("There are no slides in this file.");
    }
    public void Dispose() { foreach (var p in _pictures.Values) p?.Dispose(); _pictures.Clear(); _made.Clear(); _pack.Dispose(); }
    static double N(XElement? e, string a, double or = 0) => Num((string?)e?.Attribute(a), or);
    (XElement? Xml, Dictionary<string, Link> Links) Get(string part) { if (!_read.TryGetValue(part, out var r)) _read[part] = r = (_pack.Xml(part), _pack.Links(part)); return r; }
    string? Near(string part, string kind) => Get(part).Links.Values.FirstOrDefault(l => l.Kind == kind)?.To;

    // ---------- what is on a slide ----------

    public sealed class Slide { public IBrush Back = new ImmutableSolidColorBrush(Paper.Sheet); public Bitmap? BackPicture; public readonly List<Shape> Shapes = []; }
    public sealed class Shape
    {
        public Rect Box; public double Turn; public bool FlipX, FlipY; public Func<Rect, Geometry>? Form; public IBrush? Fill; public IPen? Line; public Bitmap? Picture; public Rect Crop = new(0, 0, 1, 1); public List<Words> Words = []; public Thickness Room = new(9.6, 4.8); public int Upright; public bool Wraps = true, Ahead, Behind; public Matrix Group = Matrix.Identity; public bool Standing;
        public string All => string.Join("\n", Words.Select(w => string.Concat(w.Runs.Select(r => r.Text))));
    }
    public sealed class Words { public List<(string Text, GenericTextRunProperties Look)> Runs = []; public TextAlignment Align; public double Left, First, Before, After, Spacing = 1, Size = 24; public string? Sign; public GenericTextRunProperties? SignLook; }

    sealed record Place(string Part, OfficeColors Colors, Dictionary<string, string> Map, XElement? Layout, XElement? Master);

    public Slide Get(int i)
    {
        if (_made.TryGetValue(i, out var had)) return had; if (_made.Count > 40) _made.Clear(); var s = new Slide(); _made[i] = s; var part = _slides[i]; var (xml, _) = Get(part); if (xml == null) return s;
        string? layout = Near(part, "slideLayout"), master = layout != null ? Near(layout, "slideMaster") : null, theme = master != null ? Near(master, "theme") : null; if (!_colors.TryGetValue(theme ?? "", out var colors)) _colors[theme ?? ""] = colors = new OfficeColors(theme != null ? _pack.Xml(theme) : null);
        var (lx, mx) = (layout != null ? Get(layout).Xml : null, master != null ? Get(master).Xml : null); var map = new Dictionary<string, string>(); foreach (var a in mx?.Element(P + "clrMap")?.Attributes() ?? []) map[a.Name.LocalName] = a.Value; foreach (var a in xml.Element(P + "clrMapOvr")?.Element(A + "overrideClrMapping")?.Attributes() ?? lx?.Element(P + "clrMapOvr")?.Element(A + "overrideClrMapping")?.Attributes() ?? []) map[a.Name.LocalName] = a.Value;
        foreach (var (x, p) in new[] { (xml, part), (lx, layout), (mx, master) }) if (x?.Element(P + "cSld")?.Element(P + "bg") is { } bg && p != null) { Ground(bg, s, new(p, colors, map, lx, mx)); break; }
        bool Shows(XElement? x) => Yes((string?)x?.Attribute("showMasterSp"), true); if (Shows(xml)) { if (Shows(lx) && master != null) Tree(mx?.Element(P + "cSld")?.Element(P + "spTree"), s, new(master, colors, map, null, mx), Matrix.Identity, true, 0); if (layout != null) Tree(lx?.Element(P + "cSld")?.Element(P + "spTree"), s, new(layout, colors, map, lx, mx), Matrix.Identity, true, 0); }
        Tree(xml.Element(P + "cSld")?.Element(P + "spTree"), s, new(part, colors, map, lx, mx), Matrix.Identity, false, 0); return s;
    }

    void Ground(XElement bg, Slide s, Place at)
    {
        if (bg.Element(P + "bgPr") is { } p) { if (Picture(p.Element(A + "blipFill"), at) is { } b) s.BackPicture = b; else if (Fill(p, at, null, out _) is { } f) s.Back = f; }
        else if (bg.Element(P + "bgRef") is { } r) { var own = at.Colors.Of(r, at.Map); int i = Int((string?)r.Attribute("idx")); var f = i > 1000 ? at.Colors.Backs.ElementAtOrDefault(i - 1001) : at.Colors.Fills.ElementAtOrDefault(i - 1); if (f != null && f.Name == A + "blipFill") { if (own is { } k) s.Back = new ImmutableSolidColorBrush(k); } else if (f != null && Brush(f, at, own) is { } b) s.Back = b; else if (own is { } c) s.Back = new ImmutableSolidColorBrush(c); }
    }

    /// said: something is said about the fill, also when that is "none".
    IBrush? Fill(XElement? of, Place at, Color? own, out bool said) { var f = of?.Elements().FirstOrDefault(e => e.Name.LocalName is "solidFill" or "gradFill" or "noFill" or "pattFill" or "blipFill" or "grpFill"); said = f != null && f.Name.LocalName != "grpFill"; return f == null ? null : Brush(f, at, own); }
    IBrush? Brush(XElement f, Place at, Color? own)
    {
        switch (f.Name.LocalName)
        {
            case "solidFill": return at.Colors.Of(f, at.Map, own) is { } c ? new ImmutableSolidColorBrush(c) : null; case "pattFill": return at.Colors.Of(f.Element(A + "fgClr"), at.Map, own) is { } k ? new ImmutableSolidColorBrush(Palette.Fade(k, 0.5)) : null;
            case "gradFill":
                var stops = (f.Element(A + "gsLst")?.Elements(A + "gs") ?? []).Select(g => (At: N(g, "pos") / 100000, Color: at.Colors.Of(g, at.Map, own))).Where(g => g.Color != null).OrderBy(g => g.At).Select(g => new ImmutableGradientStop(g.At, g.Color!.Value)).ToList(); if (stops.Count == 0) return null;
                if (f.Element(A + "path") != null) return new ImmutableRadialGradientBrush(stops, 1, null, null, GradientSpreadMethod.Pad, RelativePoint.Center, RelativePoint.Center, new RelativeScalar(0.7, RelativeUnit.Relative), new RelativeScalar(0.7, RelativeUnit.Relative));
                double a = N(f.Element(A + "lin"), "ang", 5400000) / 60000 * Math.PI / 180, x = Math.Cos(a) / 2, y = Math.Sin(a) / 2, far = Math.Max(Math.Abs(x), Math.Abs(y)) * 2; x /= far; y /= far; return new ImmutableLinearGradientBrush(stops, 1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0.5 - x, 0.5 - y, RelativeUnit.Relative), new RelativePoint(0.5 + x, 0.5 + y, RelativeUnit.Relative));
            default: return null;
        }
    }
    Bitmap? Picture(XElement? fill, Place at)
    {
        if ((string?)fill?.Element(A + "blip")?.Attribute(R + "embed") is not { } id || !Get(at.Part).Links.TryGetValue(id, out var l) || l.Outside) return null; if (!_pictures.TryGetValue(l.To, out var b)) _pictures[l.To] = b = FlowView.Made(() => _pack.Bytes(l.To), 1920); return b;
    }

    static XElement? Holder(XElement? tree, string? kind, string? idx, bool byKind)
    {
        foreach (var s in tree?.Element(P + "cSld")?.Element(P + "spTree")?.Elements(P + "sp") ?? []) if (Ph(s) is { } h) { var k = Kind(h); if (byKind ? k == kind || kind is "body" or "obj" && k is "body" or "obj" && kind is "body" or "obj" || k == "title" && kind == "ctrTitle" || k == "body" && kind == "subTitle" : idx != null && (string?)h.Attribute("idx") == idx || idx == null && k == kind) return s; } return null;
    }
    static XElement? Ph(XElement s) => s.Elements().FirstOrDefault(e => e.Name.LocalName.StartsWith("nv"))?.Element(P + "nvPr")?.Element(P + "ph"); static string Kind(XElement ph) => (string?)ph.Attribute("type") ?? "obj";

    void Tree(XElement? tree, Slide s, Place at, Matrix group, bool ground, int deep)
    {
        if (tree == null || deep > 20) return;
        foreach (var given in tree.Elements())
        {
            var e = given.Name == Mc + "AlternateContent" ? (given.Element(Mc + "Choice")?.Elements().FirstOrDefault(c => c.Name.Namespace == P && c.Name.LocalName != "contentPart") ?? given.Element(Mc + "Fallback")?.Elements().FirstOrDefault()) : given; if (e == null) continue; if (e.Elements().FirstOrDefault(x => x.Name.LocalName.StartsWith("nv"))?.Element(P + "cNvPr") is { } cn && Yes((string?)cn.Attribute("hidden"), false)) continue;
            switch (e.Name.LocalName)
            {
                // What a layout only has room for is not on the slide itself.
                case "sp" or "cxnSp": if (ground && Ph(e) != null) break; if (Make(e, at, group) is { } shape) s.Shapes.Add(shape); break;
                case "pic": if (ground && Ph(e) != null) break; if (Make(e, at, group) is { } pic) { var f = e.Element(P + "blipFill"); pic.Picture = Picture(f, at); if (f?.Element(A + "srcRect") is { } r) { double l = N(r, "l") / 1e5, t = N(r, "t") / 1e5; pic.Crop = new Rect(l, t, Math.Max(0.01, 1 - l - N(r, "r") / 1e5), Math.Max(0.01, 1 - t - N(r, "b") / 1e5)); } if (pic.Picture == null) Empty(pic, "Picture"); s.Shapes.Add(pic); } break;
                case "grpSp":
                    var x = e.Element(P + "grpSpPr")?.Element(A + "xfrm"); var m = group; if (x != null)
                    {
                        var (o, z, co, cz) = (x.Element(A + "off"), x.Element(A + "ext"), x.Element(A + "chOff"), x.Element(A + "chExt")); double w = N(z, "cx"), h = N(z, "cy"), cw = N(cz, "cx"), ch = N(cz, "cy"); double kx = cw > 0 ? w / cw : 1, ky = ch > 0 ? h / ch : 1; var mid = new Point((N(o, "x") + w / 2) * Emu, (N(o, "y") + h / 2) * Emu); double turn = N(x, "rot") / 60000 * Math.PI / 180; double fx = Yes((string?)x.Attribute("flipH"), false) ? -1 : 1, fy = Yes((string?)x.Attribute("flipV"), false) ? -1 : 1;
                        m = Matrix.CreateTranslation(-N(co, "x") * Emu, -N(co, "y") * Emu) * Matrix.CreateScale(kx, ky) * Matrix.CreateTranslation(N(o, "x") * Emu - mid.X, N(o, "y") * Emu - mid.Y) * Matrix.CreateScale(fx, fy) * Matrix.CreateRotation(turn) * Matrix.CreateTranslation(mid.X, mid.Y) * group;
                    }
                    Tree(e, s, at, m, ground, deep + 1); break;
                case "graphicFrame": Frame(e, s, at, group); break;
            }
        }
    }
    static void Empty(Shape s, string what) { s.Line ??= new ImmutablePen(new ImmutableSolidColorBrush(Paper.Line), 1.5); s.Form ??= b => new RectangleGeometry(b); s.Upright = 1; s.Words = [new Words { Runs = [(what, new GenericTextRunProperties(new Typeface(Look.Text), 18, null, new ImmutableSolidColorBrush(Paper.Soft)))], Align = TextAlignment.Center, Size = 18 }]; }
    static Rect? BoxOf(XElement? x) => x?.Element(A + "off") is { } o && x.Element(A + "ext") is { } z ? new Rect(N(o, "x") * Emu, N(o, "y") * Emu, Math.Max(0, N(z, "cx") * Emu), Math.Max(0, N(z, "cy") * Emu)) : null;

    Shape? Make(XElement e, Place at, Matrix group)
    {
        var p = e.Element(P + "spPr"); var ph = Ph(e); XElement? inLayout = null, inMaster = null; if (ph != null) { inLayout = Holder(at.Layout, Kind(ph), (string?)ph.Attribute("idx"), false) ?? Holder(at.Layout, Kind(ph), null, true); inMaster = Holder(at.Master, inLayout != null && Ph(inLayout) is { } lp ? Kind(lp) : Kind(ph), null, true); }
        var x = new[] { p, inLayout?.Element(P + "spPr"), inMaster?.Element(P + "spPr") }.Select(q => q?.Element(A + "xfrm")).FirstOrDefault(q => BoxOf(q) != null); if (BoxOf(x) is not { } box) return null;
        var s = new Shape { Box = box, Turn = N(x, "rot") / 60000, FlipX = Yes((string?)x!.Attribute("flipH"), false), FlipY = Yes((string?)x.Attribute("flipV"), false), Group = group }; var style = e.Element(P + "style"); var all = new[] { p, inLayout?.Element(P + "spPr"), inMaster?.Element(P + "spPr") };
        foreach (var q in all) { var f = Fill(q, at, null, out bool said); if (said) { s.Fill = f; if (q!.Element(A + "blipFill") is { } bf) s.Picture = Picture(bf, at); goto filled; } } if (style?.Element(A + "fillRef") is { } fr && Int((string?)fr.Attribute("idx")) is > 0 and var i) { var own = at.Colors.Of(fr, at.Map); s.Fill = at.Colors.Fills.ElementAtOrDefault(Math.Min(i, 999) - 1) is { } tf ? Brush(tf, at, own) : own is { } k ? new ImmutableSolidColorBrush(k) : null; }
    filled:
        var ln = all.Select(q => q?.Element(A + "ln")).FirstOrDefault(q => q != null); var lr = style?.Element(A + "lnRef"); var lown = lr != null ? at.Colors.Of(lr, at.Map) : null; var tl = lr != null && Int((string?)lr.Attribute("idx")) is > 0 and var li ? at.Colors.Lines.ElementAtOrDefault(li - 1) : null; var lb = Fill(ln, at, lown, out bool lsaid); if (!lsaid && tl != null) lb = Fill(tl, at, lown, out _) ?? (lown is { } lk ? new ImmutableSolidColorBrush(lk) : null);
        if (lb != null) { double wide = N(ln, "w", N(tl, "w", 9525)) * Emu; var dash = (string?)ln?.Element(A + "prstDash")?.Attribute("val"); s.Line = new Pen(lb, Math.Max(0.5, wide), dash is null or "solid" ? null : dash.Contains("Dot", StringComparison.Ordinal) || dash.StartsWith("dot") || dash == "sysDot" ? new DashStyle([1, 2], 0) : new DashStyle([4, 3], 0)).ToImmutable(); s.Ahead = (string?)ln?.Element(A + "tailEnd")?.Attribute("type") is not (null or "none"); s.Behind = (string?)ln?.Element(A + "headEnd")?.Attribute("type") is not (null or "none"); }
        s.Form = all.Select(q => q == null ? null : SlideForms.Of(q)).FirstOrDefault(f => f != null) ?? (b => e.Name.LocalName == "cxnSp" ? new LineGeometry(b.TopLeft, b.BottomRight) : new RectangleGeometry(b));
        if (e.Element(P + "txBody") is { } t) { var kind = ph == null ? "other" : Kind(ph) is "title" or "ctrTitle" ? "title" : Kind(ph) is "dt" or "ftr" or "sldNum" ? "other" : "body"; Text(t, s, at, [t.Element(A + "lstStyle"), inLayout?.Element(P + "txBody")?.Element(A + "lstStyle"), inMaster?.Element(P + "txBody")?.Element(A + "lstStyle"), at.Master?.Element(P + "txStyles")?.Element(P + (kind + "Style")), _usual], [t.Element(A + "bodyPr"), inLayout?.Element(P + "txBody")?.Element(A + "bodyPr"), inMaster?.Element(P + "txBody")?.Element(A + "bodyPr")], style?.Element(A + "fontRef") is { } fo ? at.Colors.Of(fo, at.Map) : null, kind == "title"); }
        return s;
    }

    void Text(XElement t, Shape s, Place at, XElement?[] styles, XElement?[] bodies, Color? ink, bool title, bool bold = false)
    {
        string? B(string a) => bodies.Select(b => (string?)b?.Attribute(a)).FirstOrDefault(v => v != null); double I(string a, double or) => B(a) is { } v ? Num(v) * Emu : or; s.Room = new Thickness(I("lIns", 9.6), I("tIns", 4.8), I("rIns", 9.6), I("bIns", 4.8)); s.Upright = B("anchor") switch { "ctr" => 1, "b" => 2, _ => 0 }; s.Wraps = B("wrap") != "none"; s.Standing = B("vert") is "vert" or "vert270" or "eaVert"; if (B("vert") == "vert270") s.Turn += 0;
        var fit = bodies.Select(b => b?.Element(A + "normAutofit")).FirstOrDefault(f => f != null); double small = N(fit, "fontScale", 100000) / 100000, close = 1 - N(fit, "lnSpcReduction") / 100000; var counts = new Dictionary<int, int>();
        foreach (var p in t.Elements(A + "p"))
        {
            var pr = p.Element(A + "pPr"); int level = Math.Clamp(Int((string?)pr?.Attribute("lvl")), 0, 8); var chain = new List<XElement>(); if (pr != null) chain.Add(pr); foreach (var st in styles) { if (st?.Element(A + ("lvl" + (level + 1) + "pPr")) is { } l) chain.Add(l); else if (level == 0 && st?.Element(A + "defPPr") is { } d) chain.Add(d); }
            string? V(string a) => chain.Select(c => (string?)c.Attribute(a)).FirstOrDefault(v => v != null); XElement? E(params string[] names) => chain.Select(c => c.Elements().FirstOrDefault(x => names.Contains(x.Name.LocalName))).FirstOrDefault(x => x != null);
            GenericTextRunProperties LookOf(XElement? r, out double size)
            {
                var from = new List<XElement>(); if (r != null) from.Add(r); foreach (var c in chain) if (c.Element(A + "defRPr") is { } d) from.Add(d); string? G(string a) => from.Select(f => (string?)f.Attribute(a)).FirstOrDefault(v => v != null); size = Num(G("sz"), 1800) / 100 * Point * small;
                // What the run says itself comes first, then the shape's own style, and then the lists of styles.
                Color? c0 = r != null ? at.Colors.Of(r.Element(A + "solidFill") ?? r.Element(A + "gradFill")?.Element(A + "gsLst")?.Elements().FirstOrDefault(), at.Map) : null; c0 ??= pr?.Element(A + "defRPr")?.Element(A + "solidFill") is { } own ? at.Colors.Of(own, at.Map) : null; c0 ??= ink ?? from.Select(f => at.Colors.Of(f.Element(A + "solidFill"), at.Map)).FirstOrDefault(k => k != null); var name = from.Select(f => (string?)f.Element(A + "latin")?.Attribute("typeface")).FirstOrDefault(n => n != null); name = name switch { "+mj-lt" => at.Colors.Heads, "+mn-lt" => at.Colors.Body, null => title ? at.Colors.Heads : at.Colors.Body, _ => name };
                bool b = bold || Yes(G("b"), false), i = Yes(G("i"), false); var lines = new TextDecorationCollection(); if (G("u") is { } u and not "none" || r?.Element(A + "hlinkClick") != null) lines.AddRange(TextDecorations.Underline); if (G("strike") is "sngStrike" or "dblStrike") lines.AddRange(TextDecorations.Strikethrough);
                return new GenericTextRunProperties(new Typeface(name != null ? FlowView.Named(name, Look.Text) : Look.Text, i ? FontStyle.Italic : FontStyle.Normal, b ? FontWeight.Bold : FontWeight.Normal), size, lines.Count > 0 ? lines : null, new ImmutableSolidColorBrush(r?.Element(A + "hlinkClick") != null && r.Element(A + "solidFill") == null ? at.Colors.Named("hlink", at.Map) ?? Paper.Link : c0 ?? at.Colors.Named("tx1", at.Map) ?? Paper.Ink));
            }
            var w = new Words { Align = V("algn") switch { "ctr" => TextAlignment.Center, "r" => TextAlignment.Right, _ => TextAlignment.Left }, Left = Num(V("marL")) * Emu, First = Num(V("indent")) * Emu }; double most = 0;
            foreach (var r in p.Elements()) { if (r.Name == A + "r" || r.Name == A + "fld") { var look = LookOf(r.Element(A + "rPr"), out var size); var text = (string?)r.Element(A + "t") ?? ""; if ((string?)r.Element(A + "rPr")?.Attribute("cap") == "all") text = text.ToUpperInvariant(); if (text != "") { w.Runs.Add((text, look)); most = Math.Max(most, size); } } else if (r.Name == A + "br") w.Runs.Add(("\n", LookOf(r.Element(A + "rPr"), out _))); }
            if (most == 0) { _ = LookOf(p.Element(A + "endParaRPr"), out most); } w.Size = most; double Gap(string name) => E(name) is { } g ? g.Element(A + "spcPts") is { } pt ? N(pt, "val") / 100 * Point * small : N(g.Element(A + "spcPct"), "val") / 100000 * most * 1.2 : 0; w.Before = Gap("spcBef"); w.After = Gap("spcAft"); if (E("lnSpc") is { } sp) w.Spacing = sp.Element(A + "spcPts") is { } pts ? N(pts, "val") / 100 * Point / (most * 1.2) : N(sp.Element(A + "spcPct"), "val", 100000) / 100000; w.Spacing = Math.Clamp(w.Spacing * close, 0.5, 4);
            if (w.Runs.Any(r => r.Text.Trim() != "") && E("buNone", "buChar", "buAutoNum", "buBlip") is { } bu && bu.Name.LocalName != "buNone")
            {
                if (bu.Name.LocalName == "buAutoNum") { foreach (var k in counts.Keys.Where(k => k > level).ToList()) counts.Remove(k); int n = counts[level] = counts.TryGetValue(level, out int was) ? was + 1 : Int((string?)bu.Attribute("startAt"), 1); var kind = (string?)bu.Attribute("type") ?? ""; var no = WordFile.Number(n, kind.StartsWith("alphaLc") ? "lowerLetter" : kind.StartsWith("alphaUc") ? "upperLetter" : kind.StartsWith("romanLc") ? "lowerRoman" : kind.StartsWith("romanUc") ? "upperRoman" : "decimal"); w.Sign = kind.EndsWith("ParenBoth") ? "(" + no + ")" : kind.EndsWith("ParenR") ? no + ")" : kind.EndsWith("Plain") ? no : no + "."; }
                else { counts.Remove(level); var c = (string?)bu.Attribute("char") ?? "•"; w.Sign = c.Length == 1 && (c[0] >= 0xE000 || E("buFont") is { } bf && ((string?)bf.Attribute("typeface") ?? "").StartsWith("Wingdings")) ? c == "ü" ? "✓" : c == "Ø" ? "›" : "•" : c; }
                var like = w.Runs[0].Look; w.SignLook = new GenericTextRunProperties(like.Typeface, like.FontRenderingEmSize, null, at.Colors.Of(E("buClr"), at.Map) is { } bc ? new ImmutableSolidColorBrush(bc) : like.ForegroundBrush);
            }
            else if (w.Runs.Count > 0) counts.Remove(level); s.Words.Add(w);
        }
    }

    void Frame(XElement e, Slide s, Place at, Matrix group)
    {
        if (BoxOf(e.Element(P + "xfrm")) is not { } box) return; var data = e.Element(A + "graphic")?.Element(A + "graphicData");
        if (data?.Element(A + "tbl") is { } t)
        {
            var cols = (t.Element(A + "tblGrid")?.Elements(A + "gridCol") ?? []).Select(c => N(c, "w") * Emu).ToList(); double y = box.Y; var pr = t.Element(A + "tblPr"); bool first = Yes((string?)pr?.Attribute("firstRow"), false), bands = Yes((string?)pr?.Attribute("bandRow"), false); var accent = at.Colors.Named("accent1", at.Map) ?? Colors.SteelBlue; var rows = t.Elements(A + "tr").ToList(); int k = 0; var line = new ImmutablePen(new ImmutableSolidColorBrush(at.Colors.Named("bg1", at.Map) ?? Colors.White), 1.3);
            var highs = rows.Select(r => N(r, "h") * Emu).ToArray();
            foreach (var r in rows)
            {
                double x = box.X; int c = 0;
                foreach (var cell in r.Elements(A + "tc"))
                {
                    double w = cols.ElementAtOrDefault(c); if (Yes((string?)cell.Attribute("hMerge"), false) || Yes((string?)cell.Attribute("vMerge"), false)) { x += w; c++; continue; } int span = Int((string?)cell.Attribute("gridSpan"), 1), down = Int((string?)cell.Attribute("rowSpan"), 1); double wide = cols.Skip(c).Take(Math.Max(1, span)).Sum(), high = highs.Skip(k).Take(Math.Max(1, down)).Sum(); var p = cell.Element(A + "tcPr");
                    var f = Fill(p, at, null, out bool said); bool head = first && k == 0; if (!said) f = new ImmutableSolidColorBrush(head ? accent : Palette.Mix(Colors.White, accent, bands && (k + (first ? 1 : 0)) % 2 == 0 ? 0.28 : 0.13)); var shape = new Shape { Box = new Rect(x, y, wide, high), Group = group, Fill = f, Line = line, Form = b => new RectangleGeometry(b) };
                    if (cell.Element(A + "txBody") is { } body) { Text(body, shape, at, [body.Element(A + "lstStyle"), at.Master?.Element(P + "txStyles")?.Element(P + "otherStyle"), _usual], [body.Element(A + "bodyPr")], head && !said ? Colors.White : said ? null : Paper.Ink, false, head); shape.Upright = (string?)p?.Attribute("anchor") switch { "ctr" => 1, "b" => 2, _ => 0 }; shape.Room = new Thickness(N(p, "marL", 91440) * Emu, N(p, "marT", 45720) * Emu, N(p, "marR", 91440) * Emu, N(p, "marB", 45720) * Emu); double needs = High_(shape); if (down == 1 && needs > highs[k]) highs[k] = needs; }
                    s.Shapes.Add(shape); x += w; c++;
                }
                // A row grows with its words, and everything below it moves on.
                foreach (var done in s.Shapes.Where(q => q.Group == group && Math.Abs(q.Box.Y - y) < 0.01 && q.Form != null && q.Line == line)) if (done.Box.Height < highs[k]) done.Box = done.Box.WithHeight(highs[k]); y += highs[k]; k++;
            }
            return;
        }
        var shown = new Shape { Box = box, Group = group }; if (data?.Elements().Any(x => x.Name == C + "chart" || x.Name.LocalName == "chart") == true) { Empty(shown, "Chart"); s.Shapes.Add(shown); return; }
        // A drawing of the kind that arranges itself keeps a plain copy of its shapes.
        if ((string?)data?.Attribute("uri") == "http://schemas.openxmlformats.org/drawingml/2006/diagram" && Get(at.Part).Links.Values.FirstOrDefault(l => l.Kind == "diagramDrawing") is { } d && _pack.Xml(d.To) is { } art)
        {
            foreach (var x in art.DescendantsAndSelf()) if (x.Name.NamespaceName == "http://schemas.microsoft.com/office/drawing/2008/diagram") x.Name = P + x.Name.LocalName; Tree(art.Element(P + "spTree"), s, at, Matrix.CreateTranslation(box.X, box.Y) * group, false, 1); return;
        }
        if (data?.Descendants(P + "pic").FirstOrDefault() is { } old && Picture(old.Element(P + "blipFill"), at) is { } b2) { shown.Picture = b2; s.Shapes.Add(shown); return; } Empty(shown, "Object"); s.Shapes.Add(shown);
    }

    // ---------- drawing ----------

    static List<(TextLayout Text, double X, double Y, TextLayout? Sign, double SignX)> Lay(Shape s, double wide, out double high)
    {
        var all = new List<(TextLayout, double, double, TextLayout?, double)>(); double y = 0; bool first = true;
        foreach (var w in s.Words)
        {
            if (!first) y += w.Before; first = false; double room = s.Wraps ? Math.Max(10, wide - w.Left) : double.PositiveInfinity; var text = string.Concat(w.Runs.Select(r => r.Text)); var usual = w.Runs.Count > 0 ? w.Runs[0].Look : new GenericTextRunProperties(new Typeface(Look.Text), w.Size, null, Brushes.Black); var spans = new List<Avalonia.Utilities.ValueSpan<TextRunProperties>>(); int at = 0; foreach (var (t, look) in w.Runs) { spans.Add(new(at, t.Length, look)); at += t.Length; }
            double line = w.Size * 1.2 * w.Spacing; var l = new TextLayout(text == "" ? " " : text, usual.Typeface, w.Size, usual.ForegroundBrush, s.Wraps ? w.Align : TextAlignment.Left, s.Wraps ? TextWrapping.Wrap : TextWrapping.NoWrap, maxWidth: room, lineHeight: line, textStyleOverrides: spans); double x = w.Left; if (!s.Wraps) x = w.Align switch { TextAlignment.Center => (wide - l.Width) / 2, TextAlignment.Right => wide - l.Width, _ => w.Left };
            TextLayout? sign = w.Sign != null && w.SignLook is { } sl ? new TextLayout(w.Sign, sl.Typeface, sl.FontRenderingEmSize, sl.ForegroundBrush, lineHeight: line) : null; all.Add((l, x, y, sign, Math.Max(0, w.Left + w.First))); y += l.Height + w.After;
        }
        high = y; return all;
    }
    static double High_(Shape s) { var all = Lay(s, s.Box.Width - s.Room.Left - s.Room.Right, out var h); foreach (var (t, _, _, n, _) in all) { t.Dispose(); n?.Dispose(); } return h + s.Room.Top + s.Room.Bottom; }

    /// Draws one slide from 0,0 in its own size.
    public void Draw(DrawingContext g, int i)
    {
        var s = Get(i); var all = new Rect(0, 0, Wide, High); g.DrawRectangle(s.Back, null, all); if (s.BackPicture is { } back) { double k = Math.Max(Wide / back.Size.Width, High / back.Size.Height); var part = new Rect((back.Size.Width - Wide / k) / 2, (back.Size.Height - High / k) / 2, Wide / k, High / k); g.DrawImage(back, part, all); } using var clip = g.PushClip(all);
        foreach (var h in s.Shapes)
        {
            using var into = g.PushTransform(h.Group); using var turned = g.PushTransform(About(h.Box.Center, Matrix.CreateRotation(h.Turn * Math.PI / 180)));
            using (g.PushTransform(About(h.Box.Center, Matrix.CreateScale(h.FlipX ? -1 : 1, h.FlipY ? -1 : 1))))
            {
                var form = h.Form?.Invoke(h.Box); if (form != null && h.Fill != null) g.DrawGeometry(h.Fill, null, form);
                if (h.Picture is { } p) { var part = new Rect(h.Crop.X * p.Size.Width, h.Crop.Y * p.Size.Height, h.Crop.Width * p.Size.Width, h.Crop.Height * p.Size.Height); using var cut = form != null ? g.PushGeometryClip(form) : default(DrawingContext.PushedState?); g.DrawImage(p, part, h.Box); } if (form != null && h.Line != null) g.DrawGeometry(null, h.Line, form);
                if (h.Line is { Thickness: var thick, Brush: { } b } && (h.Ahead || h.Behind)) { var (from, to) = (h.Box.TopLeft, h.Box.BottomRight); if (h.Ahead) Tip(from, to); if (h.Behind) Tip(to, from); void Tip(Point a, Point e) { var v = new Vector(e.X - a.X, e.Y - a.Y); if (v.Length < 1) return; v /= v.Length; double z = Math.Max(7, thick * 4); var n = new Vector(-v.Y, v.X); var t = new StreamGeometry(); using (var c = t.Open()) { c.BeginFigure(e, true); c.LineTo(e - v * z + n * z * 0.45); c.LineTo(e - v * z - n * z * 0.45); c.EndFigure(true); } g.DrawGeometry(b, null, t); } }
            }
            if (h.Words.Count == 0) continue; var box = h.Box; using var stood = h.Standing ? g.PushTransform(About(box.Center, Matrix.CreateRotation(Math.PI / 2))) : default(DrawingContext.PushedState?); if (h.Standing) box = new Rect(box.Center.X - box.Height / 2, box.Center.Y - box.Width / 2, box.Height, box.Width);
            double wide = box.Width - h.Room.Left - h.Room.Right; var laid = Lay(h, wide, out double high); double space = box.Height - h.Room.Top - h.Room.Bottom, top = box.Y + h.Room.Top + (h.Upright == 1 ? (space - high) / 2 : h.Upright == 2 ? space - high : 0); foreach (var (t, x, y, sign, sx) in laid) { t.Draw(g, new Point(box.X + h.Room.Left + x, top + y)); sign?.Draw(g, new Point(box.X + h.Room.Left + sx, top + y)); }
        }
    }
    static Matrix About(Point p, Matrix m) => Matrix.CreateTranslation(-p.X, -p.Y) * m * Matrix.CreateTranslation(p.X, p.Y);
}

/// The outlines of shapes: the usual ones by their name, and those that were drawn by hand.
static class SlideForms
{
    public static Func<Rect, Geometry>? Of(XElement p)
    {
        if (p.Element(A + "custGeom") is { } own) return Own(own); if (p.Element(A + "prstGeom") is not { } g) return null; var name = (string?)g.Attribute("prst") ?? "rect"; var said = new Dictionary<string, double>(); foreach (var a in g.Element(A + "avLst")?.Elements() ?? []) if ((string?)a.Attribute("name") is { } n && ((string?)a.Attribute("fmla"))?.StartsWith("val ") == true) said[n] = Num(((string)a.Attribute("fmla")!)[4..]) / 100000;
        double V(string n, double or) => said.TryGetValue(n, out var v) ? v : or; Func<Rect, Geometry> Sides(params (double X, double Y)[] at) => b => Shape(at.Select(q => new Point(b.X + q.X * b.Width, b.Y + q.Y * b.Height)));
        Func<Rect, Geometry> Star(int n, double inner) => Sides(Enumerable.Range(0, n * 2).Select(i => { double a = -Math.PI / 2 + i * Math.PI / n, r = i % 2 == 0 ? 0.5 : inner / 2; return (0.5 + Math.Cos(a) * r, 0.5 + Math.Sin(a) * r); }).ToArray());
        Func<Rect, Geometry> Round(int n, double from) => Sides(Enumerable.Range(0, n).Select(i => { double a = from + i * 2 * Math.PI / n; return (0.5 + Math.Cos(a) / 2, 0.5 + Math.Sin(a) / 2); }).ToArray());
        switch (name)
        {
            case "ellipse" or "flowChartConnector": return b => new EllipseGeometry(b); case "line" or "straightConnector1": return b => new LineGeometry(b.TopLeft, b.BottomRight);
            case "bentConnector3" or "bentConnector2" or "bentConnector4" or "bentConnector5" or "curvedConnector3": double mid = name == "bentConnector2" ? 1 : V("adj1", 0.5); return b => Shape([b.TopLeft, new(b.X + b.Width * mid, b.Y), new(b.X + b.Width * mid, b.Bottom), b.BottomRight], false);
            case "roundRect" or "flowChartAlternateProcess" or "flowChartTerminator" or "wedgeRoundRectCallout": double k = name == "flowChartTerminator" ? 0.5 : V("adj", 0.16667); return b => { double r = Math.Min(b.Width, b.Height) * Math.Clamp(k, 0, 0.5); return new RectangleGeometry(b, r, r); };
            case "round2SameRect": double top = V("adj1", 0.16667); return b => { double r = Math.Min(b.Width, b.Height) * Math.Clamp(top, 0, 0.5); var g2 = new StreamGeometry(); using var c = g2.Open(); c.BeginFigure(b.BottomLeft, true); c.LineTo(new(b.X, b.Y + r)); c.ArcTo(new(b.X + r, b.Y), new Size(r, r), 0, false, SweepDirection.Clockwise); c.LineTo(new(b.Right - r, b.Y)); c.ArcTo(new(b.Right, b.Y + r), new Size(r, r), 0, false, SweepDirection.Clockwise); c.LineTo(b.BottomRight); c.EndFigure(true); return g2; };
            case "triangle" or "flowChartExtract": return Sides((V("adj", 0.5), 0), (1, 1), (0, 1)); case "rtTriangle": return Sides((0, 0), (1, 1), (0, 1)); case "diamond" or "flowChartDecision": return Sides((0.5, 0), (1, 0.5), (0.5, 1), (0, 0.5)); case "parallelogram" or "flowChartInputOutput": double q = V("adj", 0.25); return b => { double d = Math.Min(b.Width, q * Math.Min(b.Width, b.Height)); return Shape([new(b.X + d, b.Y), b.TopRight, new(b.Right - d, b.Bottom), b.BottomLeft]); };
            case "trapezoid": double tr = V("adj", 0.25); return b => { double d = Math.Min(b.Width / 2, tr * Math.Min(b.Width, b.Height)); return Shape([new(b.X + d, b.Y), new(b.Right - d, b.Y), b.BottomRight, b.BottomLeft]); }; case "pentagon": return Round(5, -Math.PI / 2); case "hexagon": double hx = V("adj", 0.25); return b => { double d = Math.Min(b.Width / 2, hx * Math.Min(b.Width, b.Height)); return Shape([new(b.X + d, b.Y), new(b.Right - d, b.Y), new(b.Right, b.Center.Y), new(b.Right - d, b.Bottom), new(b.X + d, b.Bottom), new(b.X, b.Center.Y)]); }; case "octagon": return Round(8, Math.PI / 8);
            case "homePlate" or "chevron": double ad = V("adj", 0.5); return b => { double d = Math.Min(b.Width, ad * Math.Min(b.Width, b.Height)); return name == "chevron" ? Shape([b.TopLeft, new(b.Right - d, b.Y), new(b.Right, b.Center.Y), new(b.Right - d, b.Bottom), b.BottomLeft, new(b.X + d, b.Center.Y)]) : Shape([b.TopLeft, new(b.Right - d, b.Y), new(b.Right, b.Center.Y), new(b.Right - d, b.Bottom), b.BottomLeft]); };
            case "rightArrow" or "leftArrow" or "upArrow" or "downArrow":
                double body = V("adj1", 0.5), tip = V("adj2", 0.5); return b => { bool flat = name is "rightArrow" or "leftArrow"; double l = flat ? b.Width : b.Height, h = flat ? b.Height : b.Width, t = Math.Min(l, tip * Math.Min(l, h)), e = h * (1 - Math.Clamp(body, 0, 1)) / 2; Point[] a = [new(0, e), new(l - t, e), new(l - t, 0), new(l, h / 2), new(l - t, h), new(l - t, h - e), new(0, h - e)]; return Shape(a.Select(p2 => name switch { "rightArrow" => new Point(b.X + p2.X, b.Y + p2.Y), "leftArrow" => new Point(b.Right - p2.X, b.Y + p2.Y), "downArrow" => new Point(b.X + p2.Y, b.Y + p2.X), _ => new Point(b.X + p2.Y, b.Bottom - p2.X) })); };
            case "leftRightArrow": return Sides((0, 0.5), (0.25, 0), (0.25, 0.25), (0.75, 0.25), (0.75, 0), (1, 0.5), (0.75, 1), (0.75, 0.75), (0.25, 0.75), (0.25, 1)); case "star4": return Star(4, 0.38); case "star5": return Star(5, 0.4); case "star6": return Star(6, 0.58); case "star8": return Star(8, 0.75); case "plus" or "mathPlus": double pl = V("adj", 0.25); return Sides((pl, 0), (1 - pl, 0), (1 - pl, pl), (1, pl), (1, 1 - pl), (1 - pl, 1 - pl), (1 - pl, 1), (pl, 1), (pl, 1 - pl), (0, 1 - pl), (0, pl), (pl, pl));
            case "donut": double ring = V("adj", 0.25); return b => { double d = Math.Min(b.Width, b.Height) * Math.Clamp(ring, 0, 0.5); return new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(b), new EllipseGeometry(b.Deflate(d))); };
            default: return b => new RectangleGeometry(b);
        }
    }
    static Geometry Shape(IEnumerable<Point> at, bool closed = true) { var g = new StreamGeometry(); using var c = g.Open(); bool first = true; foreach (var p in at) { if (first) c.BeginFigure(p, closed); else c.LineTo(p); first = false; } if (!first) c.EndFigure(closed); return g; }

    /// An outline of its own. Some give their places as sums; those are worked out first.
    static Func<Rect, Geometry>? Own(XElement g)
    {
        var paths = g.Element(A + "pathLst")?.Elements(A + "path").ToList(); if (paths == null || paths.Count == 0) return null;
        return b =>
        {
            var all = new GeometryGroup { FillRule = FillRule.EvenOdd };
            foreach (var p in paths)
            {
                double w = Num((string?)p.Attribute("w")), h = Num((string?)p.Attribute("h")); if (w <= 0) w = b.Width * 9525; if (h <= 0) h = b.Height * 9525; var known = new Dictionary<string, double> { ["w"] = w, ["h"] = h, ["l"] = 0, ["t"] = 0, ["r"] = w, ["b"] = h, ["hc"] = w / 2, ["vc"] = h / 2, ["wd2"] = w / 2, ["hd2"] = h / 2, ["wd4"] = w / 4, ["hd4"] = h / 4, ["ss"] = Math.Min(w, h), ["ls"] = Math.Max(w, h), ["cd4"] = 5400000, ["cd2"] = 10800000, ["3cd4"] = 16200000 };
                foreach (var d in (g.Element(A + "avLst")?.Elements() ?? []).Concat(g.Element(A + "gdLst")?.Elements() ?? [])) if ((string?)d.Attribute("name") is { } n && (string?)d.Attribute("fmla") is { } f) known[n] = Sum(f.Split(' ', StringSplitOptions.RemoveEmptyEntries), known);
                double V(XElement e, string a) => (string?)e.Attribute(a) is { } s ? known.TryGetValue(s, out var v) ? v : Num(s) : 0; Point At(XElement e) => new(b.X + V(e, "x") / w * b.Width, b.Y + V(e, "y") / h * b.Height); var made = new StreamGeometry(); using (var c = made.Open())
                {
                    bool open = false; var now = b.TopLeft; bool filled = (string?)p.Attribute("fill") != "none";
                    foreach (var e in p.Elements())
                    {
                        var at = e.Elements(A + "pt").Select(At).ToList(); if (e.Name.LocalName != "moveTo" && e.Name.LocalName != "close" && !open) { c.BeginFigure(now, filled); open = true; }
                        switch (e.Name.LocalName)
                        {
                            case "moveTo" when at.Count > 0: if (open) c.EndFigure(false); c.BeginFigure(now = at[0], filled); open = true; break; case "lnTo" when at.Count > 0: c.LineTo(now = at[0]); break; case "cubicBezTo" when at.Count > 2: c.CubicBezierTo(at[0], at[1], now = at[2]); break; case "quadBezTo" when at.Count > 1: c.QuadraticBezierTo(at[0], now = at[1]); break; case "close": if (open) c.EndFigure(true); open = false; break;
                            case "arcTo": { double rx = V(e, "wR") / w * b.Width, ry = V(e, "hR") / h * b.Height, from = V(e, "stAng") / 60000 * Math.PI / 180, by = V(e, "swAng") / 60000 * Math.PI / 180; var mid = new Point(now.X - rx * Math.Cos(from), now.Y - ry * Math.Sin(from)); int steps = Math.Clamp((int)Math.Ceiling(Math.Abs(by) / 0.15), 1, 64); for (int i = 1; i <= steps; i++) { double a = from + by * i / steps; c.LineTo(now = new Point(mid.X + rx * Math.Cos(a), mid.Y + ry * Math.Sin(a))); } break; }
                        }
                    }
                    if (open) c.EndFigure(false);
                }
                all.Children.Add(made);
            }
            return all;
        };
    }
    static double Sum(string[] f, Dictionary<string, double> known)
    {
        double V(int i) => i < f.Length ? known.TryGetValue(f[i], out var v) ? v : Num(f[i]) : 0; double a = V(1), b = V(2), c = V(3); static double Ang(double v) => v / 60000 * Math.PI / 180;
        double r = f.FirstOrDefault() switch { "val" => a, "*/" => c == 0 ? 0 : a * b / c, "+-" => a + b - c, "+/" => c == 0 ? 0 : (a + b) / c, "?:" => a > 0 ? b : c, "abs" => Math.Abs(a), "min" => Math.Min(a, b), "max" => Math.Max(a, b), "pin" => b < a ? a : b > c ? c : b, "sqrt" => Math.Sqrt(Math.Max(0, a)), "mod" => Math.Sqrt(a * a + b * b + c * c), "sin" => a * Math.Sin(Ang(b)), "cos" => a * Math.Cos(Ang(b)), "tan" => a * Math.Tan(Ang(b)), "at2" => Math.Atan2(b, a) * 180 / Math.PI * 60000, "cat2" => a * Math.Cos(Math.Atan2(c, b)), "sat2" => a * Math.Sin(Math.Atan2(c, b)), _ => 0 }; return double.IsFinite(r) ? r : 0;
    }
}
