using Avalonia.Media;

namespace IdeasBoard;

public static class Palette
{
    public static bool Dark;
    /// Everything drawn while this is set has no color. For what belongs to an add-in that is turned off.
    public static bool Dull;
    static Color Plain(Color c) { if (!Dull) return c; var y = (byte)(0.213 * c.R + 0.715 * c.G + 0.072 * c.B); return Mix(Root, Color.FromArgb(c.A, y, y, y), 0.6); }
    public static readonly string[] Names = { "Paper", "Butter", "Apricot", "Rose", "Lilac", "Sky", "Lagoon", "Moss", "Clay", "Coral", "Orchid", "Iris", "Mint", "Citron", "Stone" };

    // Card = a note seen from outside. Board = the same note once you are inside it.
    static readonly Color[] LightCard = P("#F3F3EE", "#EED68A", "#EFB990", "#E8ABB1", "#C8B8E4", "#A5C7E6", "#94CFC6", "#B8CE97", "#D6BDA4", "#F0A08C", "#E3ADDB", "#AEB4EC", "#B3DFC2", "#DCDC88", "#C3C8CB");
    static readonly Color[] DarkCard = P("#41464C", "#65562A", "#6F4A31", "#6D404B", "#534A75", "#33536F", "#2A5C59", "#4A5C37", "#5C4A3D", "#7A4034", "#694269", "#424B80", "#336048", "#585A28", "#50585F");
    static Color[] P(params string[] s) => s.Select(Color.Parse).ToArray();

    public const int Grey = 14;
    static int I(int c) => Math.Clamp(c, 0, Names.Length - 1);
    public static Color Swatch(int c) => (Dark ? DarkCard : LightCard)[I(c)];

    /// A custom color keeps its hue and strength. Its lightness follows the mode, so text always stays readable.
    public static Color Custom(double hue, double strength) => Dark
        ? new HslColor(1, hue, strength * 0.42, 0.30).ToRgb() : new HslColor(1, hue, strength * 0.80, 0.77).ToRgb();

    public static Color Card(Note n) => Plain(n.CustomHue is { } h ? Custom(h, Math.Clamp(n.CustomStrength, 0, 1)) : Swatch(n.Color));
    public static Color Board(Note n) => Mix(Root, Card(n), 0.40);
    /// A project seen from outside.
    public static Color Disc(Note n) => Mix(Root, Card(n), 0.26);

    static readonly Dictionary<(Color, bool), Color> LedCache = new();
    /// The small light of a note: its own hue, strong enough to stand out as a dot.
    public static Color Led(Note n)
    {
        if (n.Color == 0 && n.CustomHue == null) return Ink;
        bool dark = Dark, stone = n.CustomHue == null && n.Color == 14; var key = (Card(n), dark);
        if (LedCache.TryGetValue(key, out var hit)) return hit;
        if (LedCache.Count > 500) LedCache.Clear();
        var (_, c, h) = ToOklch(key.Item1);
        return LedCache[key] = FromOklch(dark ? 0.76 : 0.56, stone ? c : Math.Min(c * (dark ? 2.4 : 1.9), 0.19), h);
    }

    static readonly Dictionary<Color, (Color Front, Color Back)> FolderCache = new();
    /// A folder looks the same in dark and in light: the hue that was chosen, neither dull nor glaring. Nothing is written on it, so it need not follow the mode.
    public static (Color Front, Color Back) Folder(Note n) { var (front, back) = Of(n); return (Plain(front), Plain(back)); }
    static (Color Front, Color Back) Of(Note n) => Folder(n.CustomHue is { } own ? new HslColor(1, own, Math.Clamp(n.CustomStrength, 0, 1) * 0.80, 0.77).ToRgb() : LightCard[I(n.Color)]);
    public static Color FolderSwatch(int c) => Folder(LightCard[I(c)]).Front;
    static (Color Front, Color Back) Folder(Color of)
    {
        if (FolderCache.TryGetValue(of, out var hit)) return hit; if (FolderCache.Count > 500) FolderCache.Clear();
        var (l, c, h) = ToOklch(of); double turn = h * 180 / Math.PI; if (turn is > 70 and < 105) h = (70 + (turn - 70) * 0.5) * Math.PI / 180;   // a yellow this deep turns green, so it leans to amber
        double strong = c < 0.02 ? c : Math.Min(c * 1.25, 0.115), light = c < 0.02 ? l > 0.9 ? 0.77 : 0.64 : 0.75;
        return FolderCache[of] = (FromOklch(light, strong, h), FromOklch(light - 0.11, strong, h));
    }

    static (double L, double C, double H) ToOklch(Color k)
    {
        static double Lin(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        double r = Lin(k.R), g = Lin(k.G), b = Lin(k.B);
        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b), m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b), s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        double A = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s, B = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
        return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, Math.Sqrt(A * A + B * B), Math.Atan2(B, A));
    }

    static Color FromOklch(double L, double c, double h)
    {
        double A = c * Math.Cos(h), B = c * Math.Sin(h);
        double l = Math.Pow(L + 0.3963377774 * A + 0.2158037573 * B, 3), m = Math.Pow(L - 0.1055613458 * A - 0.0638541728 * B, 3), s = Math.Pow(L - 0.0894841775 * A - 1.2914855480 * B, 3);
        static byte Out(double x) { x = Math.Clamp(x, 0, 1); return (byte)Math.Round(255 * (x <= 0.0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055)); }
        return Avalonia.Media.Color.FromRgb(Out(4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s), Out(-1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s), Out(-0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s));
    }

    public sealed record Theme(string Name, Color Light, Color Dark);
    public static readonly Theme[] Accents =
    {
        new("Red", Color.Parse("#C9252C"), Color.Parse("#E2484C")),
        new("Orange", Color.Parse("#B14A10"), Color.Parse("#E58B4C")),
        new("Green", Color.Parse("#2C7440"), Color.Parse("#6FBC7F")),
        new("Teal", Color.Parse("#0E6E69"), Color.Parse("#50B7AE")),
        new("Blue", Color.Parse("#2460B4"), Color.Parse("#71A5E9")),
        new("Violet", Color.Parse("#6D45B2"), Color.Parse("#AB8DE7")),
        new("Pink", Color.Parse("#AE2B70"), Color.Parse("#E277AE")),
        new("Graphite", Color.Parse("#3C3C3F"), Color.Parse("#CFCFCB")),
        new("White", Color.Parse("#1B1B1C"), Color.Parse("#F6F6F3")),
    };
    /// The same colors, livelier, for the glass look.
    static readonly Theme[] Bright =
    {
        new("Red", Color.Parse("#D3303A"), Color.Parse("#FF7B7F")),
        new("Orange", Color.Parse("#B8480A"), Color.Parse("#FFA366")),
        new("Green", Color.Parse("#1B7F42"), Color.Parse("#6FDB92")),
        new("Teal", Color.Parse("#0A7773"), Color.Parse("#56D3C8")),
        new("Blue", Color.Parse("#1F62D0"), Color.Parse("#7DB2FF")),
        new("Violet", Color.Parse("#6A48E0"), Color.Parse("#A392FF")),
        new("Pink", Color.Parse("#C02A7C"), Color.Parse("#FF8AC2")),
        new("Graphite", Color.Parse("#3C3C44"), Color.Parse("#D8D8DE")),
        new("White", Color.Parse("#17171C"), Color.Parse("#F7F7FA")),
    };
    public const int White = 8;
    public static Theme[] AccentsNow => Look.Glass ? Bright : Accents;
    static Color Of(Theme t) => Dark ? t.Dark : t.Light;

    /// Reads the settings. Everything neutral follows from the ground color, so every theme has the same contrast.
    public static void Apply(bool dark)
    {
        Dark = dark; Look.Version++;
        bool glass = Look.Glass;
        Root = Wall.Of(Settings.Now.WallNow, dark).Mean; Accent = Of((glass ? Bright : Accents)[Settings.Now.AccentNow]);
        Ink = Color.Parse(dark ? "#E4E4E1" : "#29292A"); OnAccent = Color.Parse(dark ? "#131314" : "#F4F4F2");
        SoftInk = Mix(Root, Ink, dark ? 0.74 : 0.76); Edge = Mix(Root, Ink, dark ? 0.19 : 0.14);
        Panel = Mix(Root, Colors.White, dark ? 0.06 : 0.43);
        if (glass) { Ink = Color.Parse(dark ? "#F4F4F7" : "#1A1A20"); OnAccent = Color.Parse(dark ? "#101014" : "#FFFFFF"); SoftInk = Mix(Root, Ink, dark ? 0.72 : Look.Liquid ? 0.84 : 0.72); Panel = Mix(Root, Colors.White, dark ? 0.08 : 0.72); }
    }

    public static Color Root { get; private set; }
    public static Color Ink { get; private set; }
    public static Color SoftInk { get; private set; }
    public static Color Edge { get; private set; }
    public static Color OnAccent { get; private set; }
    static Color _accent; public static Color Accent { get => Plain(_accent); private set => _accent = value; }
    public static Color Panel { get; private set; }
    static Palette() => Apply(false);
    public static Color Mix(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    public static Color Fade(Color c, double a) => Color.FromArgb((byte)(c.A * Math.Clamp(a, 0, 1)), c.R, c.G, c.B);
}
