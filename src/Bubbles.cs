using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace IdeasBoard;

/// One control of the player in a bubble of its own, in the style of the whole app.
public sealed class Bubble : Decorator
{
    /// Flat: a panel with more than one control, with the corners of a panel. Filled: what is in it takes all of it.
    public bool Flat, Firm, Quiet, Main; public bool Filled { init => (Child!.VerticalAlignment, Child.HorizontalAlignment) = (Avalonia.Layout.VerticalAlignment.Stretch, Avalonia.Layout.HorizontalAlignment.Stretch); }
    /// Quiet: it has no face, because what is in it stands in bubbles of its own.
    /// Main: play. In Crystal it is a raised drop of the same glass; in the other looks the button itself is filled.
    /// Firm: words of the board may lie behind it, so less of them comes through.
    /// 0: as high as it is told to be.
    public double High { get; }
    public Bubble(Control inside, double high) { Child = inside; High = high; inside.VerticalAlignment = high > 0 ? Avalonia.Layout.VerticalAlignment.Center : Avalonia.Layout.VerticalAlignment.Stretch; inside.HorizontalAlignment = high > 0 ? Avalonia.Layout.HorizontalAlignment.Center : Avalonia.Layout.HorizontalAlignment.Stretch; }
    protected override Size MeasureOverride(Size z) { if (High == 0) { Child!.Measure(z); return z; } Child!.Measure(new Size(z.Width, High)); return new(Math.Max(High, Child.DesiredSize.Width + 4), High); }
    protected override Size ArrangeOverride(Size z) { Child!.Arrange(new Rect(z)); return z; }
    public double Around(Size z) => Flat ? Math.Min(Math.Min(z.Width, z.Height) / 2, Rounds.Value(Rounds.Panel)) : Corner(Math.Min(z.Width, z.Height));
    public static double Corner(double high) => Math.Min(high / 2, Rounds.Value(Rounds.All_));
    public override void Render(DrawingContext g)
    {
        if (Quiet || Main && !Look.Liquid) return; var box = new Rect(Bounds.Size); double r = Around(box.Size); g.DrawRectangle(Brushes.Transparent, null, new RoundedRect(box, r));
        if (Main)
        {   // A little more light than the panel it lies on, and the same bright edge.
            var light = new ImmutableLinearGradientBrush([new ImmutableGradientStop(0, Palette.Fade(Colors.White, Palette.Dark ? 0.20 : 0.72)), new ImmutableGradientStop(1, Palette.Fade(Colors.White, Palette.Dark ? 0.07 : 0.38))], 1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative));
            g.DrawRectangle(light, Glass.Rim(1.4), new RoundedRect(box.Deflate(0.7), r)); return;
        }
        if (!Look.Glass)
        {   // Dots: a plain face with a clear line.
            g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Fade(Palette.Panel, 0.95)), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Edge), 1), new RoundedRect(box.Deflate(0.5), r)); return;
        }
        if (Look.Flat) { Glass.Draw(g, box, r, true); return; }
        // Crystal: clear, with light on its upper edge.
        // Over a film or a picture it is the same glass as the app's bars, as clear as the person chose.
        if (Look.Liquid && LiquidOperation.Works && Parent is Floating over) { if (over.Ground == null) Glass.Draw(g, box, r); else if (over.Ground(this) is { } behind) Glass.Apart(g, box, r, behind.Image, behind.Area, behind.Clear); return; }
        bool crystal = Look.Liquid; var dye = Glass.Dye; double a = Firm ? 0.95 : crystal ? Flat ? 0.74 : Palette.Dark ? 0.62 : 0.60 : 0.86;
        var face = new ImmutableLinearGradientBrush([new ImmutableGradientStop(0, Palette.Fade(crystal && !Palette.Dark ? Colors.White : dye, a)), new ImmutableGradientStop(1, Palette.Fade(dye, crystal && !Firm ? a * 0.85 : a))], 1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative));
        g.DrawRectangle(face, Glass.Rim(crystal ? 1.4 : 1), new RoundedRect(box.Deflate(0.7), r));
    }
}

/// A row of bubbles in the middle, just above the lower edge.
public sealed class Bubbles : Floating
{
    const double Gap = 8, Low = 12, Row = 42;
    public Bubbles(params Bubble[] all) => Children.AddRange(all);
    public override double HighAt(Size window) => 8 + Row + Low;
    protected override Size MeasureOverride(Size z) { foreach (var b in All) b.Measure(Size.Infinity); return new(0, 8 + Row + Low); }
    protected override Size ArrangeOverride(Size z)
    {
        double mid = z.Height - Low - Row / 2, x = Math.Max(0, (z.Width - All.Sum(b => b.DesiredSize.Width + Gap) + Gap) / 2); foreach (var b in All) { b.Arrange(new Rect(x, mid - b.High / 2, b.DesiredSize.Width, b.High)); x += b.DesiredSize.Width + Gap; } return z;
    }
}
