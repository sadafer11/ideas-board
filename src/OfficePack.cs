using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using Avalonia.Media;

namespace IdeasBoard;

/// The parts inside an Office file, which is a zip file of XML. Only read, never changed.
public sealed class OfficePack : IDisposable
{
    public static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main", A = "http://schemas.openxmlformats.org/drawingml/2006/main", P = "http://schemas.openxmlformats.org/presentationml/2006/main", S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main",
        R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", Mc = "http://schemas.openxmlformats.org/markup-compatibility/2006", Wp = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing", Pic = "http://schemas.openxmlformats.org/drawingml/2006/picture", M = "http://schemas.openxmlformats.org/officeDocument/2006/math", C = "http://schemas.openxmlformats.org/drawingml/2006/chart";
    const long MostPart = 300_000_000;
    readonly ZipArchive _zip; readonly Dictionary<string, ZipArchiveEntry> _parts = new(StringComparer.OrdinalIgnoreCase); readonly Lock _one = new();

    public OfficePack(string path)
    {
        var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        try { var head = new byte[4]; s.ReadAtLeast(head, 4, false); s.Position = 0; if (head is [0xD0, 0xCF, 0x11, 0xE0]) throw new Reader.Cannot("This file is locked with a password or in the old Office format, so it opened in its own program."); _zip = new ZipArchive(s, ZipArchiveMode.Read); } catch { s.Dispose(); throw; }
        foreach (var e in _zip.Entries) _parts.TryAdd(e.FullName.Replace('\\', '/').TrimStart('/'), e);
    }
    public void Dispose() => _zip.Dispose();
    public bool Has(string part) => _parts.ContainsKey(part);

    /// A part as it can be read from elsewhere later: a stream over a zip file allows only one reader at a time.
    public byte[]? Bytes(string part, long most = 120_000_000)
    {
        if (!_parts.TryGetValue(part, out var e) || e.Length > most) return null;
        lock (_one) { using var s = e.Open(); using var to = new MemoryStream(); var room = new byte[81920]; int n; while ((n = s.Read(room)) > 0) { if (to.Length + n > most) return null; to.Write(room, 0, n); } return to.ToArray(); }
    }
    static readonly XmlReaderSettings How = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CheckCharacters = false, MaxCharactersInDocument = MostPart };
    public XElement? Xml(string part) { if (Bytes(part, MostPart) is not { } b) return null; using var r = XmlReader.Create(new MemoryStream(b), How); return Strict(XDocument.Load(r).Root!); }
    public XmlReader? Read(string part) => Bytes(part, MostPart) is { } b ? XmlReader.Create(new MemoryStream(b), How) : null;
    /// Files saved as "Strict" use other names for the same things.
    static XElement Strict(XElement root)
    {
        if (!root.Name.NamespaceName.StartsWith("http://purl.oclc.org/")) return root; var map = new Dictionary<string, XNamespace> { ["http://purl.oclc.org/ooxml/wordprocessingml/main"] = W, ["http://purl.oclc.org/ooxml/drawingml/main"] = A, ["http://purl.oclc.org/ooxml/presentationml/main"] = P, ["http://purl.oclc.org/ooxml/spreadsheetml/main"] = S, ["http://purl.oclc.org/ooxml/officeDocument/relationships"] = R, ["http://purl.oclc.org/ooxml/drawingml/wordprocessingDrawing"] = Wp, ["http://purl.oclc.org/ooxml/drawingml/picture"] = Pic, ["http://purl.oclc.org/ooxml/drawingml/chart"] = C };
        foreach (var e in root.DescendantsAndSelf()) { if (map.TryGetValue(e.Name.NamespaceName, out var to)) e.Name = to + e.Name.LocalName; var all = e.Attributes().Where(a => !a.IsNamespaceDeclaration).ToList(); if (all.Any(a => map.ContainsKey(a.Name.NamespaceName))) e.ReplaceAttributes(all.Select(a => map.TryGetValue(a.Name.NamespaceName, out var t) ? new XAttribute(t + a.Name.LocalName, a.Value) : new XAttribute(a))); } return root;
    }

    public sealed record Link(string To, bool Outside, string Kind);
    /// What the ids in a part point to.
    public Dictionary<string, Link> Links(string part)
    {
        int cut = part.LastIndexOf('/'); var folder = cut < 0 ? "" : part[..cut]; var all = new Dictionary<string, Link>(); if (Xml((folder == "" ? "" : folder + "/") + "_rels/" + part[(cut + 1)..] + ".rels") is not { } root) return all;
        foreach (var e in root.Elements()) if ((string?)e.Attribute("Id") is { } id && (string?)e.Attribute("Target") is { } to) { bool outside = (string?)e.Attribute("TargetMode") == "External"; all[id] = new(outside ? to : Full(folder, to), outside, ((string?)e.Attribute("Type") ?? "").Split('/')[^1]); }
        return all;
    }
    static string Full(string folder, string to)
    {
        if (to.StartsWith('/')) return to[1..]; var at = folder.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList(); foreach (var p in to.Split('/')) if (p == "..") { if (at.Count > 0) at.RemoveAt(at.Count - 1); } else if (p is not ("." or "")) at.Add(p); return string.Join('/', at);
    }
    /// The first part of a file: where the document itself is.
    public string Main(string or) => Links("").Values.FirstOrDefault(l => l.Kind == "officeDocument")?.To is { } m && Has(m) ? m : Has(or) ? or : throw new Reader.Cannot("This file could not be read here, so it opened in its own program.");
    public OfficeColors Colors(string main) => new(Links(main).Values.FirstOrDefault(l => l.Kind == "theme")?.To is { } t ? Xml(t) : null);

    public static double Num(string? s, double or = 0) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : or;
    public static int Int(string? s, int or = 0) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : or;
    public static bool Yes(string? s, bool or) => s switch { null => or, "1" or "true" or "on" => true, _ => false };
}

/// The colors of a theme, and the ways in which Office makes other colors out of them.
public sealed class OfficeColors
{
    readonly Dictionary<string, Color> _named = []; public string? Heads { get; } public string? Body { get; } public IReadOnlyList<XElement> Fills { get; } = []; public IReadOnlyList<XElement> Backs { get; } = []; public IReadOnlyList<XElement> Lines { get; } = [];
    static readonly string[] Order = ["lt1", "dk1", "lt2", "dk2", "accent1", "accent2", "accent3", "accent4", "accent5", "accent6", "hlink", "folHlink"];
    static readonly string[] Usual = ["#FFFFFF", "#000000", "#E7E6E6", "#44546A", "#4472C4", "#ED7D31", "#A5A5A5", "#FFC000", "#5B9BD5", "#70AD47", "#0563C1", "#954F72"];
    public OfficeColors(XElement? theme)
    {
        for (int i = 0; i < Order.Length; i++) _named[Order[i]] = Color.Parse(Usual[i]); if (theme?.Element(OfficePack.A + "themeElements") is not { } t) return;
        foreach (var e in t.Element(OfficePack.A + "clrScheme")?.Elements() ?? []) if (e.Elements().FirstOrDefault() is { } c && Base(c) is { } k) _named[e.Name.LocalName] = k;
        string? Font(string n) => (string?)t.Element(OfficePack.A + "fontScheme")?.Element(OfficePack.A + n)?.Element(OfficePack.A + "latin")?.Attribute("typeface"); (Heads, Body) = (Font("majorFont"), Font("minorFont")); var f = t.Element(OfficePack.A + "fmtScheme");
        Fills = f?.Element(OfficePack.A + "fillStyleLst")?.Elements().ToList() ?? []; Backs = f?.Element(OfficePack.A + "bgFillStyleLst")?.Elements().ToList() ?? []; Lines = f?.Element(OfficePack.A + "lnStyleLst")?.Elements().ToList() ?? [];
    }
    public static Color? Hex(string? s) => s is { Length: 6 or 8 } && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v) : null;
    /// By its number, as spreadsheets name them.
    public Color Numbered(int i) => _named[Order[Math.Clamp(i, 0, Order.Length - 1)]];
    public Color? Named(string name, IReadOnlyDictionary<string, string>? map = null)
    {
        if (map != null && map.TryGetValue(name, out var to)) name = to; name = name switch { "bg1" or "background1" or "light1" => "lt1", "tx1" or "text1" or "dark1" => "dk1", "bg2" or "background2" or "light2" => "lt2", "tx2" or "text2" or "dark2" => "dk2", "hyperlink" => "hlink", "followedHyperlink" => "folHlink", _ => name }; return _named.TryGetValue(name, out var c) ? c : null;
    }
    Color? Base(XElement c, IReadOnlyDictionary<string, string>? map = null, Color? own = null) => c.Name.LocalName switch
    {
        "srgbClr" => Hex((string?)c.Attribute("val")), "sysClr" => Hex((string?)c.Attribute("lastClr")) ?? ((string?)c.Attribute("val") == "window" ? Avalonia.Media.Colors.White : Avalonia.Media.Colors.Black), "schemeClr" => (string?)c.Attribute("val") is { } n ? n == "phClr" ? own : Named(n, map) : null,
        "prstClr" => Color.TryParse(((string?)c.Attribute("val") ?? "").Replace("dk", "dark").Replace("lt", "light").Replace("med", "medium"), out var k) ? k : Avalonia.Media.Colors.Gray,
        "scrgbClr" => Color.FromRgb(Byte(c, "r"), Byte(c, "g"), Byte(c, "b")), "hslClr" => new HslColor(1, OfficePack.Num((string?)c.Attribute("hue")) / 60000, OfficePack.Num((string?)c.Attribute("sat")) / 100000, OfficePack.Num((string?)c.Attribute("lum")) / 100000).ToRgb(), _ => null,
    };
    static byte Byte(XElement c, string n) => (byte)Math.Clamp(OfficePack.Num((string?)c.Attribute(n)) / 100000 * 255, 0, 255);
    /// A color with what is to be done to it. own: the color that the shape hands to its theme.
    public Color? Of(XElement? holder, IReadOnlyDictionary<string, string>? map = null, Color? own = null)
    {
        if (holder?.Elements().FirstOrDefault(e => e.Name.LocalName.EndsWith("Clr")) is not { } c || Base(c, map, own) is not { } k) return null; double alpha = k.A / 255.0;
        foreach (var e in c.Elements())
        {
            double v = OfficePack.Num((string?)e.Attribute("val")) / 100000; var h = k.ToHsl();
            switch (e.Name.LocalName)
            {
                case "lumMod": k = new HslColor(1, h.H, h.S, Math.Clamp(h.L * v, 0, 1)).ToRgb(); break; case "lumOff": k = new HslColor(1, h.H, h.S, Math.Clamp(h.L + v, 0, 1)).ToRgb(); break;
                case "satMod": k = new HslColor(1, h.H, Math.Clamp(h.S * v, 0, 1), h.L).ToRgb(); break; case "tint": k = Palette.Mix(Avalonia.Media.Colors.White, k, v); break; case "shade": k = Palette.Mix(Avalonia.Media.Colors.Black, k, v); break; case "alpha": alpha = Math.Clamp(v, 0, 1); break;
            }
        }
        return Color.FromArgb((byte)Math.Round(alpha * 255), k.R, k.G, k.B);
    }
    /// Lighter above 0 and darker below it, as spreadsheets do it.
    public static Color Tint(Color c, double t) { if (t == 0) return c; var h = c.ToHsl(); return new HslColor(1, h.H, h.S, Math.Clamp(t < 0 ? h.L * (1 + t) : h.L * (1 - t) + t, 0, 1)).ToRgb(); }
}
