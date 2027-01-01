using Avalonia;
using Avalonia.Controls;

namespace IdeasBoard;

/// The upper part of the music panel: the cover, what plays, the time, the buttons and the sound.
/// Large: the cover has the room, with the sound upright beside it. Small: a little cover beside the words, so that a list below has the room.
/// Page: the place is for a page that shows itself, such as SoundCloud's.
public sealed class PlayerFace : Panel
{
    public enum Kind { Small, Large, Page }
    Kind _look; double _side = 220; public Kind Look { get => _look; set { if (_look == value) return; _look = value; InvalidateMeasure(); InvalidateArrange(); } }
    /// How large the cover is, or how high the page.
    public double Side { get => _side; set { if (Math.Abs(_side - value) < 1) return; _side = value; InvalidateMeasure(); } }
    readonly Control _cover, _words, _time, _buttons, _sound;
    public PlayerFace(Control cover, Control words, Control time, Control buttons, Control sound) { (_cover, _words, _time, _buttons, _sound) = (cover, words, time, buttons, sound); Children.AddRange([cover, words, time, buttons, sound]); }
    /// The place for a page, in this.
    public Rect Slot => new(0, 0, Bounds.Width, _side);

    const double Little = 60, Words = 46, Time = 30, Buttons = 62, Gap = 12;
    double High => _look switch { Kind.Large => _side + Gap + Words + 4 + Time + 4 + Buttons, Kind.Small => Little + 8 + Time + Buttons + Time, _ => _side };
    protected override Size MeasureOverride(Size z)
    {
        double w = double.IsInfinity(z.Width) ? 316 : z.Width; double cover = _look == Kind.Large ? _side : Little; _cover.Width = _cover.Height = cover; _cover.Measure(new Size(cover, cover)); _words.Measure(new Size(_look == Kind.Large ? w : w - Little - 14, Words)); _time.Measure(new Size(w, Time)); _buttons.Measure(new Size(w, Buttons)); _sound.Measure(_look == Kind.Large ? new Size(36, _side) : new Size(w, Time)); return new(w, High);
    }
    protected override Size ArrangeOverride(Size z)
    {
        double w = z.Width; var none = new Rect(0, -9999, w, 10);
        if (_look == Kind.Page) { foreach (var c in Children) c.Arrange(none); return z; }
        if (_look == Kind.Large)
        {
            double all = _side + 14 + 36, x = Math.Max(0, (w - all) / 2), y = _side + Gap; _cover.Arrange(new Rect(x, 0, _side, _side)); _sound.Arrange(new Rect(x + _side + 14, 0, 36, _side));
            _words.Arrange(new Rect(0, y, w, Words)); y += Words + 4; _time.Arrange(new Rect(0, y, w, Time)); y += Time + 4; _buttons.Arrange(new Rect(0, y, w, Buttons)); return z;
        }
        _cover.Arrange(new Rect(0, 0, Little, Little)); _words.Arrange(new Rect(Little + 14, (Little - Words) / 2, Math.Max(0, w - Little - 14), Words)); double at = Little + 8; _time.Arrange(new Rect(0, at, w, Time)); at += Time; _buttons.Arrange(new Rect(0, at, w, Buttons)); _sound.Arrange(new Rect(0, at + Buttons, w, Time)); return z;
    }
}
