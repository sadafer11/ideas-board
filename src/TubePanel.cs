using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace IdeasBoard;

/// What plays a video of YouTube: one slim row just under the picture, as wide as that. On the whole screen it is the lowest line of it.
/// A narrow window shows fewer buttons, and the sound then opens in the place of the time.
public sealed class TubePanel : Floating
{
    public const double Line = 46, Gap = 10, Foot = 8, Most = 820;
    /// Full: the film fills the screen. Spare: what the buttons of the window take there, in the same line.
    public bool Full; public double Spare;
    readonly Control _play, _time, _loud; readonly DotSlider _volume; readonly (Control Button, int Rank)[] _left, _right; readonly Body _body; readonly DispatcherTimer _shut = new() { Interval = TimeSpan.FromSeconds(3) };
    /// Rank: the lowest stays the longest when there is less room. Play is always there.
    public TubePanel(Control play, (Control Button, int Rank)[] before, (Control Button, int Rank)[] after, Control time, (Control Button, int Rank)[] right, DotSlider volume, Control loud)
    {
        (_play, _time, _volume, _loud, _right) = (play, time, volume, loud, right); _left = [.. before, (play, -1), .. after]; volume.Width = volume.Height = double.NaN;
        _body = new Body(this); _body.Children.AddRange([.. _left.Select(b => b.Button), time, .. right.Select(b => b.Button), loud, volume]); Children.Add(new Bubble(_body, 0) { Firm = true });
        volume.Changed += _ => { if (Opened) { _shut.Stop(); _shut.Start(); } }; _shut.Tick += (_, _) => { if (volume.Held) return; _shut.Stop(); if (Opened) Open(); };
    }
    /// Whether the slider for the sound stands beside its button. If not, the button opens it.
    public bool Beside { get; private set; } public bool Opened { get; private set; }
    public void Open() { Opened = !Opened; _shut.Stop(); if (Opened) _shut.Start(); _body.InvalidateMeasure(); _body.InvalidateArrange(); }

    public override double HighAt(Size window) => Full ? Line + 2 * Foot : Gap + Line + 4;
    double Wide(double z) => Full ? Math.Max(100, z - 2 * Foot - (Spare > 0 ? Spare + 8 : 0)) : Math.Min(Most, z);
    protected override Size MeasureOverride(Size z) { Children[0].Measure(new Size(Wide(double.IsInfinity(z.Width) ? 640 : z.Width), Line)); return new(0, HighAt(z)); }
    protected override Size ArrangeOverride(Size z) { double w = Wide(z.Width); Children[0].Arrange(new Rect(Full ? Foot : (z.Width - w) / 2, Full ? Foot : Gap, w, Line)); return z; }

    sealed class Body(TubePanel of) : Panel
    {
        const double Side = 5, Sound = 84, Least = 150, Good = 230;
        protected override Size MeasureOverride(Size z) { foreach (var c in Children) c.Measure(new Size(z.Width, z.Height)); return z; }
        protected override Size ArrangeOverride(Size z)
        {
            double room = z.Width - 2 * Side - Least - of._loud.DesiredSize.Width; var there = new HashSet<Control>();
            foreach (var (b, rank) in of._left.Concat(of._right).OrderBy(b => b.Rank)) { double w = b.DesiredSize.Width; if (rank >= 0 && w > room) break; there.Add(b); room -= w; }
            // The slider only comes in when all the buttons are there and the time keeps a good length.
            of.Beside = there.Count == of._left.Length + of._right.Length && room >= Sound + Good - Least; if (of.Beside) of.Opened = false;
            double x = Side; foreach (var (b, _) in of._left) Put(b, there.Contains(b)); double from = x + 2; double end = z.Width - Side;
            if (of.Beside) { end -= Sound; of._volume.Arrange(new Rect(end, (z.Height - 30) / 2, Sound, 30)); }
            end -= of._loud.DesiredSize.Width; of._loud.Arrange(Mid(of._loud, end));
            foreach (var (b, _) in of._right.Reverse()) if (there.Contains(b)) { end -= b.DesiredSize.Width; b.Arrange(Mid(b, end)); } else Away(b);
            var time = new Rect(from, (z.Height - 30) / 2, Math.Max(0, end - from - 4), 30); if (of.Opened) { of._volume.Arrange(time); Away(of._time); } else { of._time.Arrange(time); if (!of.Beside) Away(of._volume); }
            return z;
            void Put(Control b, bool on) { if (!on) { Away(b); return; } b.Arrange(Mid(b, x)); x += b.DesiredSize.Width; }
            Rect Mid(Control b, double at) => new(at, (z.Height - b.DesiredSize.Height) / 2, b.DesiredSize.Width, b.DesiredSize.Height);
            static void Away(Control b) => b.Arrange(new Rect(0, -500, 1, 1));
        }
    }
}
