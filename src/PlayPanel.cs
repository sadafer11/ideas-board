using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace IdeasBoard;

/// What plays a video, of this PC or of YouTube: a low panel just under the picture, with the name, the time and the buttons, and the sound among them.
/// On the whole screen it is one row, the lowest line of it. A narrow window shows fewer buttons, and the sound then opens in the place of the time.
public sealed class PlayPanel : Floating
{
    public const double Line = 46, Gap = 10, Foot = 8, Tall = 106, Most = 500;
    /// Full: the film fills the screen. Spare: what the buttons of the window take there, in the same line.
    public bool Full; public double Spare;
    readonly Control _name, _play, _time, _loud; readonly DotSlider _volume; readonly (Control Button, int Rank)[] _middle, _rest; readonly Body _body; readonly Bubble _card; readonly DispatcherTimer _shut = new() { Interval = TimeSpan.FromSeconds(3) };
    /// Rank: the lowest stays the longest when there is less room. Play is always there.
    public PlayPanel(Control name, Control play, (Control Button, int Rank)[] before, (Control Button, int Rank)[] after, Control time, (Control Button, int Rank)[] rest, DotSlider volume, Control loud)
    {
        (_name, _play, _time, _volume, _loud, _rest) = (name, play, time, volume, loud, rest); _middle = [.. before, (play, -1), .. after]; volume.Width = volume.Height = double.NaN;
        _body = new Body(this); _body.Children.AddRange([name, .. _middle.Select(b => b.Button), time, .. rest.Select(b => b.Button), loud, volume]); Children.Add(_card = new Bubble(_body, 0) { Firm = true });
        volume.Changed += _ => { if (Opened) { _shut.Stop(); _shut.Start(); } }; _shut.Tick += (_, _) => { if (volume.Held) return; _shut.Stop(); if (Opened) Open(); };
    }
    /// Whether the slider for the sound stands beside its button. If not, the button opens it.
    public bool Beside { get; private set; } public bool Opened { get; private set; }
    public void Open() { Opened = !Opened; _shut.Stop(); if (Opened) _shut.Start(); _body.InvalidateMeasure(); _body.InvalidateArrange(); }

    double High => Full ? Line : Tall;
    public override double HighAt(Size window) { if (_card.Flat == Full) { _card.Flat = !Full; _card.InvalidateVisual(); _body.InvalidateArrange(); } return Full ? Line + 2 * Foot : Gap + Tall + 4; }
    double Wide(double z) => Full ? Math.Max(100, z - 2 * Foot - (Spare > 0 ? Spare + 8 : 0)) : Math.Min(Most, z);
    protected override Size MeasureOverride(Size z) { _card.Measure(new Size(Wide(double.IsInfinity(z.Width) ? 640 : z.Width), High)); return new(0, HighAt(z)); }
    protected override Size ArrangeOverride(Size z) { double w = Wide(z.Width); _card.Arrange(new Rect(Full ? Foot : (z.Width - w) / 2, Full ? Foot : Gap, w, High)); return z; }

    sealed class Body(PlayPanel of) : Panel
    {
        const double Side = 5, Sound = 84, Least = 150, Good = 230;
        protected override Size MeasureOverride(Size z) { foreach (var c in Children) c.Measure(z); return z; }
        protected override Size ArrangeOverride(Size z) { if (of.Full) Row(z); else Two(z); return z; }

        /// The name, the time under it, and then play in the very middle with the rest at both sides.
        void Two(Size z)
        {
            const double edge = 6; double mid = z.Height - 7 - 20; bool tight = z.Width < 430;
            var middle = of._middle.Where(b => !tight || b.Rank < 6).Select(b => b.Button).ToList(); foreach (var (b, _) in of._middle) if (!middle.Contains(b)) Away(b);
            double all = middle.Sum(b => b.DesiredSize.Width), x = (z.Width - all) / 2, room = x - edge - 2; foreach (var b in middle) { Put(b, x, mid); x += b.DesiredSize.Width; }
            var left = of._rest[..^1]; var last = of._rest[^1].Button; double before = 0, end = z.Width - edge, free = room; var on = Fit(left, ref free);
            foreach (var (b, _) in left) if (on.Contains(b)) { Put(b, edge + before, mid); before += b.DesiredSize.Width; } else Away(b);
            const double slider = 64; of.Beside = room >= slider + of._loud.DesiredSize.Width + last.DesiredSize.Width; if (of.Beside) of.Opened = false;
            // The last one, for the whole screen, has the corner. The sound is next to it.
            end -= last.DesiredSize.Width; Put(last, end, mid); if (of.Beside) { end -= slider; of._volume.Arrange(new Rect(end, mid - 15, slider, 30)); }
            end -= of._loud.DesiredSize.Width; Put(of._loud, end, mid);
            double high = of._name.DesiredSize.Height; of._name.Arrange(new Rect(18, 10, z.Width - 36, high));
            Times(new Rect(8, 29, z.Width - 16, 30));
        }
        /// Which of these have room, the most needed first.
        static HashSet<Control> Fit((Control Button, int Rank)[] all, ref double room)
        {
            var there = new HashSet<Control>(); foreach (var (b, rank) in all.OrderBy(b => b.Rank)) { double w = b.DesiredSize.Width; if (rank >= 0 && w > room) break; there.Add(b); room -= w; } return there;
        }
        void Times(Rect at) { if (of.Opened) { of._volume.Arrange(at.Deflate(new Thickness(20, 0))); Away(of._time); } else { of._time.Arrange(at); if (!of.Beside) Away(of._volume); } }
        static void Put(Control b, double x, double mid) => b.Arrange(new(x, mid - b.DesiredSize.Height / 2, b.DesiredSize.Width, b.DesiredSize.Height));
        static void Away(Control b) => b.Arrange(new Rect(0, -500, 1, 1));

        void Row(Size z)
        {
            Away(of._name); double mid = z.Height / 2, room = z.Width - 2 * Side - Least - of._loud.DesiredSize.Width; var there = Fit([.. of._middle, .. of._rest], ref room);
            // The slider only comes in when all the buttons are there and the time keeps a good length.
            of.Beside = there.Count == of._middle.Length + of._rest.Length && room >= Sound + Good - Least; if (of.Beside) of.Opened = false;
            double x = Side, end = z.Width - Side; foreach (var (b, _) in of._middle) if (there.Contains(b)) { Put(b, x, mid); x += b.DesiredSize.Width; } else Away(b);
            if (of.Beside) { end -= Sound; of._volume.Arrange(new Rect(end, mid - 15, Sound, 30)); } end -= of._loud.DesiredSize.Width; Put(of._loud, end, mid);
            foreach (var (b, _) in of._rest.Reverse()) if (there.Contains(b)) { end -= b.DesiredSize.Width; Put(b, end, mid); } else Away(b);
            Times(new Rect(x + 2, mid - 15, Math.Max(0, end - x - 6), 30));
        }
    }
}
