using Avalonia.Media;

namespace IdeasBoard;

/// Everything about the look that is not a color. The parts a person can change come from Settings.
public static class Look
{
    public const double DotSpacing = 34;     // in board units; halves or doubles with the zoom
    public static double Bend => Settings.Now.Bend;
    public static double ZoomSeconds => Settings.Now.ZoomSeconds;
    public static double DotMinSpacing => Settings.Now.DotGap;

    public static bool Glass => Settings.Now.Style != Skin.Dots;
    public static bool Liquid => Settings.Now.Style == Skin.Liquid;

    /// Minimal: no glass at all. Flat, solid faces, and nothing that shines, blurs or throws a shadow.
    public static bool Flat => Settings.Now.Style == Skin.Glass;
    public static readonly bool Words = Environment.GetEnvironmentVariable("IDEASBOARD_MINI") == "words";   // trying out

    /// Goes up with every change of theme or lettering, so words get laid out again.
    public static int Version;

    const string Here = "avares://IdeasBoard/Fonts#", Else = ", fonts:Inter#Inter";
    static FontFamily F(string name) => FontFamily.Parse(Here + name + Else);
    public static readonly FontFamily Text = F("Geist"), Title = F("GeistSemi");

    /// Size: how large this lettering has to be to look as large as the first one.
    public sealed record Mix(string Name, FontFamily Project, double Size, FontFamily Buttons);
    public static readonly Mix[] Mixes =
    {
        new("Dots", F("Doto"), 1, F("GeistMono")),
        new("Blocks", F("Handjet"), 1.14, F("GeistMono")),
        new("Pixels", F("Silkscreen"), 0.74, F("GeistMono")),
        new("Terminal", F("TechMono"), 0.96, F("TechMono")),
        new("Wide", F("Michroma"), 0.68, F("GeistMono")),
        new("Cut", F("ChakraPetch"), 0.9, F("ChakraPetch")),
        new("Clean", F("GeistSemi"), 0.92, F("Geist")),
    };
    static Mix M => Mixes[Settings.Now.LetteringNow];
    public static FontFamily Project => M.Project;
    public static FontFamily Buttons => M.Buttons;
    public static double ProjectSize(double size) => size * M.Size;
}
