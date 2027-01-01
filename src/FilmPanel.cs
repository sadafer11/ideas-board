using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace IdeasBoard;

/// Bubbles that lie over a film or a picture, along one edge of it. What is between them stays free.
public abstract class Floating : Panel
{
    /// The film and the bubbles over it follow the pointer when one pulls at an empty part of them.
    public Action? Pulled, Twice;
    protected Floating() => PointerPressed += (_, e) => { if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.Source is Floating) return; if (e.ClickCount == 2) Twice?.Invoke(); else Pulled?.Invoke(); };
    public IEnumerable<Bubble> All => Children.OfType<Bubble>();
    /// How much of the window it needs, from its edge on.
    public abstract double HighAt(Size window);
}

/// The buttons of the window itself, in one bubble at the right of its upper edge.
/// Above: it stands over the window, a little apart from it, and is no wider than it looks.
public sealed class WindowPill : Floating
{
    public const double Off = 10, Row = 34, Gap = 13; readonly bool _above; public WindowPill(Control buttons, bool above = false) { _above = above; Children.Add(new Bubble(buttons, Row) { Firm = above }); }
    public double Wide { get { Children[0].Measure(Size.Infinity); return Children[0].DesiredSize.Width; } }
    public override double HighAt(Size window) => _above ? Row + Gap : Off + Row + 4;
    protected override Size MeasureOverride(Size z) { Children[0].Measure(Size.Infinity); return new(0, HighAt(z)); }
    protected override Size ArrangeOverride(Size z) { var d = Children[0].DesiredSize; double off = _above ? 0 : z.Width < 420 ? 6 : Off; Children[0].Arrange(new Rect(z.Width - off - d.Width, off, d.Width, Row)); return z; }
}

/// What plays a film, laid out like the music panel: its name, the time and the buttons in one glass panel, the sound upright at the right.
/// A smaller window gets less of it: first without the name, then only play, the time and the sound in one line.
public sealed class FilmPanel : Floating
{
    public enum Much { All, Buttons, Line, Row } public Much Shown { get; private set; } = Much.All;
    /// Below: it stands under the film, a little apart from it. Full: the film fills the screen, and all of it is in one row, with room for the buttons of the window.
    readonly bool _below; public bool Full; public double Spare; readonly int _half; public const double Gap = WindowPill.Gap, Line = 44, Foot = 8;
    readonly Control _name, _under, _time, _play; readonly Control[] _buttons; readonly Body _body; readonly Bubble _card, _sound; readonly DotSlider _volume; readonly Control _loud;

    public FilmPanel(Control name, Control under, Control time, Control[] before, Button play, Control[] after, DotSlider volume, Control loud, bool below = false)
    {
        (_name, _under, _time, _volume, _loud) = (name, under, time, volume, loud); _play = new Bubble(play, 58); _buttons = [.. before, _play, .. after]; _half = before.Length; _below = below; _volume.Upright = true;
        _body = new Body(this); _body.Children.AddRange([name, under, time, .. _buttons]); _card = new Bubble(_body, 0) { Flat = true, Firm = below }; var sound = new Panel { Children = { volume, loud } }; _sound = new Bubble(sound, 0) { Filled = true, Firm = below };
        loud.VerticalAlignment = VerticalAlignment.Bottom; loud.HorizontalAlignment = HorizontalAlignment.Center; volume.HorizontalAlignment = HorizontalAlignment.Center; volume.VerticalAlignment = VerticalAlignment.Stretch; volume.Height = double.NaN; volume.Width = 30; Children.AddRange([_card, _sound]); Fit();
    }
    double Low => _below ? Full ? Foot : 4 : Shown switch { Much.All => 18, Much.Buttons => 12, _ => 8 }; double Above => _below ? Full ? Foot : Gap : 6; double Side => _below ? Full ? Foot : 0 : Shown switch { Much.All => 16, Much.Buttons => 12, _ => 8 };
    double CardHigh => Shown switch { Much.All => 166, Much.Buttons => 98, _ => Line }; double SoundHigh => Shown == Much.Buttons && !_below ? 142 : CardHigh; double SoundWide => Shown switch { Much.Row => 150, Much.All => 46, Much.Buttons => 42, _ => 44 }; double PlaySide => Shown switch { Much.All => 58, Much.Buttons => 46, _ => 38 };
    public static Much For(Size window) => window.Width >= 640 && window.Height >= 330 ? Much.All : window.Width >= 400 && window.Height >= 210 ? Much.Buttons : Much.Line;
    public static Much Below(Size window, bool full) => full ? Much.Row : window.Width >= 560 ? Much.All : Much.Buttons;
    public override double HighAt(Size window) { var now = _below ? Below(window, Full) : For(window); if (now != Shown) { Shown = now; Fit(); } return SoundHigh + Low + Above; }
    void Fit()
    {
        _name.IsVisible = _under.IsVisible = Shown == Much.All; foreach (var b in _buttons) if (b != _play) b.IsVisible = Shown != Much.Line; _volume.IsVisible = Shown != Much.Line;
        bool row = Shown == Much.Row; _volume.Upright = !row; _volume.Width = row ? double.NaN : 30; _volume.Height = row ? 30 : double.NaN; _volume.Margin = row ? new Thickness(38, 0, 8, 0) : new Thickness(0, 10, 0, 42); _loud.Margin = row ? new Thickness(6, 0, 0, 0) : new Thickness(0, 0, 0, 6);
        (_volume.HorizontalAlignment, _volume.VerticalAlignment) = row ? (HorizontalAlignment.Stretch, VerticalAlignment.Center) : (HorizontalAlignment.Center, VerticalAlignment.Stretch); (_loud.HorizontalAlignment, _loud.VerticalAlignment) = row ? (HorizontalAlignment.Left, VerticalAlignment.Center) : (HorizontalAlignment.Center, VerticalAlignment.Bottom);
        var play = (Button)((Bubble)_play).Child!; play.Width = play.Height = PlaySide - 4; _card.InvalidateMeasure(); _sound.InvalidateMeasure(); _body.InvalidateMeasure(); InvalidateMeasure(); InvalidateArrange(); _card.InvalidateVisual();
    }
    double CardWide(double wide) => Shown switch { Much.All => Math.Min(470, wide - 2 * (Side + SoundWide + 10)), Much.Row => Math.Max(100, wide - 2 * Side - SoundWide - 8 - (Spare > 0 ? Spare + 8 : 0)), Much.Buttons => Math.Min(420, wide - 2 * (Side + SoundWide + 10)), _ => Math.Max(100, wide - 2 * Side - SoundWide - 8) };
    protected override Size MeasureOverride(Size z)
    {
        double wide = double.IsInfinity(z.Width) ? 640 : z.Width; _card.Measure(new Size(CardWide(wide), CardHigh)); _sound.Measure(new Size(SoundWide, SoundHigh)); return new(0, SoundHigh + Low + Above);
    }
    protected override Size ArrangeOverride(Size z)
    {
        double w = CardWide(z.Width), y = z.Height - Low - CardHigh; _card.Arrange(new Rect(Shown is Much.Line or Much.Row ? Side : (z.Width - w) / 2, y, w, CardHigh)); _sound.Arrange(new Rect(Shown == Much.Row ? Side + w + 8 : z.Width - Side - SoundWide, z.Height - Low - SoundHigh, SoundWide, SoundHigh)); return z;
    }

    /// What is in the panel, line by line.
    sealed class Body(FilmPanel of) : Panel
    {
        const double Gap = 10;
        protected override Size MeasureOverride(Size z) { foreach (var c in Children) c.Measure(c == of._play ? new Size(of.PlaySide, of.PlaySide) : new Size(Math.Max(0, z.Width - 36), double.PositiveInfinity)); return z; }
        protected override Size ArrangeOverride(Size z)
        {
            double play = of.PlaySide; if (of.Shown == Much.Line) { of._play.Arrange(new Rect(3, 3, play, play)); of._time.Arrange(new Rect(play + 8, (z.Height - 30) / 2, Math.Max(0, z.Width - play - 12), 30)); return z; }
            if (of.Shown == Much.Row)
            {   // Play in the middle of its two neighbours at the left, then the time, then the rest.
                int p = of._half; double at = 3, end = z.Width - 6; foreach (int i in new[] { p - 1, p, p + 1 }) { var b = of._buttons[i]; double w = Wide(b); b.Arrange(new Rect(at, (z.Height - (b == of._play ? play : b.DesiredSize.Height)) / 2, w, b == of._play ? play : b.DesiredSize.Height)); at += w + 2; }
                for (int i = of._buttons.Length - 1; i >= 0; i--) if (Math.Abs(i - p) > 1) { var b = of._buttons[i]; double w = Wide(b); end -= w; b.Arrange(new Rect(end, (z.Height - b.DesiredSize.Height) / 2, w, b.DesiredSize.Height)); end -= 2; }
                of._time.Arrange(new Rect(at + 4, (z.Height - 30) / 2, Math.Max(0, end - at - 8), 30)); return z;
            }
            double y = of.Shown == Much.All ? 13 : 7; if (of.Shown == Much.All) { of._name.Arrange(new Rect(18, y, z.Width - 36, 23)); of._under.Arrange(new Rect(18, y + 24, z.Width - 36, 18)); y += 45; }
            of._time.Arrange(new Rect(14, y, z.Width - 28, 30)); y += 32;
            // As many on both sides of play as there is room for.
            int each = of._half; while (each > 0 && All(each) > z.Width - 16) each--; double x = (z.Width - All(each)) / 2; double All(int n) => Shown(n).Sum(b => Wide(b)) + Gap * 2 * n; foreach (var b in of._buttons.Except(Shown(each))) b.Arrange(new Rect(0, -500, 1, 1));
            IEnumerable<Control> Shown(int n) => of._buttons.Skip(of._half - n).Take(2 * n + 1);
            foreach (var b in Shown(each)) { double w = Wide(b), h = b == of._play ? play : b.DesiredSize.Height; b.Arrange(new Rect(x, y + (play - h) / 2, w, h)); x += w + Gap; }
            return z; double Wide(Control b) => b == of._play ? play : b.DesiredSize.Width;
        }
    }
}
