using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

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
