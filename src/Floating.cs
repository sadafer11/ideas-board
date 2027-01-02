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
    /// What lies behind a bubble when it stands in a window of its own: a picture, where that is for the bubble, and whether something sharp is below that window.
    /// Without it the bubbles lie on what is drawn below them in the same window.
    internal Func<Bubble, (SkiaSharp.SKImage Image, Rect Area, bool Clear)?>? Ground;
    public virtual IEnumerable<Bubble> All => Children.OfType<Bubble>();
    /// How large the bubbles are that hold one button each, and how far apart from each other and from the edge of the screen.
    public const double One = 42, Apart = 8, Edge = 12;
    readonly List<Bubble> _faces = new();
    /// Puts an empty bubble behind each of these places, for buttons that stand in one row otherwise. Gives the ones in use.
    protected List<Bubble> Behind(IReadOnlyList<Rect> places)
    {
        while (_faces.Count < places.Count) { var f = new Bubble(new Panel(), 0); _faces.Add(f); Children.Insert(0, f); }
        for (int i = 0; i < _faces.Count; i++) { var to = i < places.Count ? places[i] : new Rect(-500, 0, 1, 1); _faces[i].Measure(to.Size); _faces[i].Arrange(to); } return _faces.Take(places.Count).ToList();
    }
    /// How much of the window it needs, from its edge on.
    public abstract double HighAt(Size window);
}

/// The buttons of the window itself, in one bubble at the right of its upper edge.
/// Above: it stands over the window, a little apart from it, and is no wider than it looks. On the whole screen each button has a bubble of its own.
public sealed class WindowPill : Floating
{
    public const double Off = 10, Row = 34, Gap = 13; readonly bool _above; readonly Bubble _one; readonly Panel? _row; List<Bubble> _each = [];
    public WindowPill(Control buttons, bool above = false) { _above = above; _row = buttons as Panel; Children.Add(_one = new Bubble(buttons, 0) { Firm = above }); }
    public double Wide { get { _one.Child!.Measure(Size.Infinity); return Math.Max(Row, _one.Child.DesiredSize.Width + 4); } }
    bool _full, _down;
    /// full: a bubble for each button. down: they stand under each other, where there is only room beside the picture.
    public bool Fill(bool full, bool down) { if ((full, down) == (_full, _down)) return false; (_full, _down) = (full, down); if (_row is StackPanel s) { s.Orientation = full && down ? Avalonia.Layout.Orientation.Vertical : Avalonia.Layout.Orientation.Horizontal; s.Spacing = !full ? 0 : down ? One + Apart - 28 : One + Apart - 32; } _one.Quiet = full; _one.InvalidateVisual(); InvalidateMeasure(); InvalidateArrange(); return true; }
    /// A margin of their own is for the one bubble only.
    List<Control> Seen => _row?.Children.Where(c => c.IsVisible).ToList() ?? [_one.Child!];
    /// What they take on the whole screen.
    public Size Filled { get { double n = Seen.Count * (One + Apart) - Apart; return _down ? new(One, n) : new(n, One); } }
    public override IEnumerable<Bubble> All => _full ? _each : [_one];
    public override double HighAt(Size window) => _above ? Row + Gap : Off + Row + 4;
    protected override Size MeasureOverride(Size z)
    {
        _one.Measure(_full ? Filled : new Size(Wide, Row)); return new(0, _full ? Filled.Height : HighAt(z));
    }
    protected override Size ArrangeOverride(Size z)
    {
        if (_full)
        {
            var size = Filled; var at = new List<Rect>(); for (int i = 0; i < Seen.Count; i++) at.Add(new Rect(_down ? 0 : i * (One + Apart), _down ? i * (One + Apart) : 0, One, One)); _each = Behind(at);
            double a = (One - 32) / 2, b = (One - 28) / 2; _one.Arrange(new Rect(a, b, size.Width - 2 * a, size.Height - 2 * b)); return z;
        }
        Behind([]); double w = Wide, off = _above ? 0 : z.Width < 420 ? 6 : Off; _one.Arrange(new Rect(z.Width - off - w, off, w, Row)); return z;
    }
}
