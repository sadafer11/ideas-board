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
public sealed class WindowPill : Floating
{
    public const double Off = 10, Row = 34; public WindowPill(Control buttons) => Children.Add(new Bubble(buttons, Row));
    public override double HighAt(Size window) => Off + Row + 4;
    protected override Size MeasureOverride(Size z) { Children[0].Measure(Size.Infinity); return new(0, HighAt(z)); }
    protected override Size ArrangeOverride(Size z) { var d = Children[0].DesiredSize; double off = z.Width < 420 ? 6 : Off; Children[0].Arrange(new Rect(z.Width - off - d.Width, off, d.Width, Row)); return z; }
}

/// A bar as wide as the film, that stands just above it: the name at the left, the buttons at the right. One can take hold of it anywhere.
public sealed class TopBar : Floating
{
    public const double Row = 40, Gap = 8;
    public TopBar(Control row) { Children.Add(new Bubble(row, 0)); Cursor = new Cursor(StandardCursorType.SizeAll); }
    public override double HighAt(Size window) => Row + Gap;
    protected override Size MeasureOverride(Size z) { Children[0].Measure(new Size(double.IsInfinity(z.Width) ? 640 : z.Width, Row)); return new(0, Row + Gap); }
    protected override Size ArrangeOverride(Size z) { Children[0].Arrange(new Rect(0, 0, z.Width, Row)); return z; }
}

/// What plays a film, laid out like the music panel: its name, the time and the buttons in one glass panel, the sound upright at the right.
/// A smaller window gets less of it: first without the name, then only play, the time and the sound in one line.
public sealed class FilmPanel : Floating
{
    public enum Much { All, Buttons, Line } public Much Shown { get; private set; } = Much.All;
    readonly Control _name, _under, _time, _play; readonly Control[] _buttons; readonly Body _body; readonly Bubble _card, _sound; readonly DotSlider _volume; readonly Control _loud;

    public FilmPanel(Control name, Control under, Control time, Control repeat, Control back, Button play, Control on, Control speed, DotSlider volume, Control loud)
    {
        (_name, _under, _time, _volume, _loud) = (name, under, time, volume, loud); _play = new Bubble(play, 58); _buttons = [repeat, back, _play, on, speed]; _volume.Upright = true;
        _body = new Body(this); _body.Children.AddRange([name, under, time, .. _buttons]); _card = new Bubble(_body, 0) { Flat = true }; var sound = new Panel { Children = { volume, loud } }; _sound = new Bubble(sound, 0) { Filled = true };
        loud.VerticalAlignment = VerticalAlignment.Bottom; loud.HorizontalAlignment = HorizontalAlignment.Center; volume.HorizontalAlignment = HorizontalAlignment.Center; volume.VerticalAlignment = VerticalAlignment.Stretch; volume.Height = double.NaN; volume.Width = 30; Children.AddRange([_card, _sound]); Fit();
    }
    double Low => Shown switch { Much.All => 18, Much.Buttons => 12, _ => 8 }; double Side => Shown switch { Much.All => 16, Much.Buttons => 12, _ => 8 };
    double CardHigh => Shown switch { Much.All => 166, Much.Buttons => 98, _ => 44 }; double SoundHigh => Shown == Much.Buttons ? 142 : CardHigh; double SoundWide => Shown switch { Much.All => 46, Much.Buttons => 42, _ => 44 }; double PlaySide => Shown switch { Much.All => 58, Much.Buttons => 46, _ => 38 };
    public static Much For(Size window) => window.Width >= 640 && window.Height >= 330 ? Much.All : window.Width >= 400 && window.Height >= 210 ? Much.Buttons : Much.Line;
    public override double HighAt(Size window) { var now = For(window); if (now != Shown) { Shown = now; Fit(); } return SoundHigh + Low + 6; }
    void Fit()
    {
        _name.IsVisible = _under.IsVisible = Shown == Much.All; foreach (var b in _buttons) if (b != _play) b.IsVisible = Shown != Much.Line; _volume.IsVisible = Shown != Much.Line; _volume.Margin = new Thickness(0, 10, 0, 42); _loud.Margin = new Thickness(0, 0, 0, 6);
        var play = (Button)((Bubble)_play).Child!; play.Width = play.Height = PlaySide - 4; _card.InvalidateMeasure(); _sound.InvalidateMeasure(); _body.InvalidateMeasure(); InvalidateMeasure(); InvalidateArrange(); _card.InvalidateVisual();
    }
    double CardWide(double wide) => Shown switch { Much.All => 470, Much.Buttons => Math.Min(420, wide - 2 * (Side + SoundWide + 10)), _ => Math.Max(100, wide - 2 * Side - SoundWide - 8) };
    protected override Size MeasureOverride(Size z)
    {
        double wide = double.IsInfinity(z.Width) ? 640 : z.Width; _card.Measure(new Size(CardWide(wide), CardHigh)); _sound.Measure(new Size(SoundWide, SoundHigh)); return new(0, SoundHigh + Low + 6);
    }
    protected override Size ArrangeOverride(Size z)
    {
        double w = CardWide(z.Width), y = z.Height - Low - CardHigh; _card.Arrange(new Rect(Shown == Much.Line ? Side : (z.Width - w) / 2, y, w, CardHigh)); _sound.Arrange(new Rect(z.Width - Side - SoundWide, z.Height - Low - SoundHigh, SoundWide, SoundHigh)); return z;
    }

    /// What is in the panel, line by line.
    sealed class Body(FilmPanel of) : Panel
    {
        const double Gap = 10;
        protected override Size MeasureOverride(Size z) { foreach (var c in Children) c.Measure(c == of._play ? new Size(of.PlaySide, of.PlaySide) : new Size(Math.Max(0, z.Width - 36), double.PositiveInfinity)); return z; }
        protected override Size ArrangeOverride(Size z)
        {
            double play = of.PlaySide; if (of.Shown == Much.Line) { of._play.Arrange(new Rect(3, 3, play, play)); of._time.Arrange(new Rect(play + 8, (z.Height - 30) / 2, Math.Max(0, z.Width - play - 12), 30)); return z; }
            double y = of.Shown == Much.All ? 13 : 7; if (of.Shown == Much.All) { of._name.Arrange(new Rect(18, y, z.Width - 36, 23)); of._under.Arrange(new Rect(18, y + 24, z.Width - 36, 18)); y += 45; }
            of._time.Arrange(new Rect(14, y, z.Width - 28, 30)); y += 32; double all = of._buttons.Sum(b => Wide(b)) + Gap * (of._buttons.Length - 1), x = (z.Width - all) / 2;
            foreach (var b in of._buttons) { double w = Wide(b), h = b == of._play ? play : b.DesiredSize.Height; b.Arrange(new Rect(x, y + (play - h) / 2, w, h)); x += w + Gap; }
            return z; double Wide(Control b) => b == of._play ? play : b.DesiredSize.Width;
        }
    }
}
