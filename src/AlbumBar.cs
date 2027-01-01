using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace IdeasBoard;

/// The scroll bar of a tall album: a column of dots at the edge of its panel.
public sealed class AlbumBar : Control
{
    readonly BoardView _board; bool _held, _over; double _grip; (double At, double Part) _now;
    public AlbumBar(BoardView board) { _board = board; Width = 26; Cursor = new Cursor(StandardCursorType.Hand); }

    public void Refresh()
    {
        var r = _held ? _board.Rolled ?? _now : _board.Rolled; if (r is { } now) { if (now != _now) { _now = now; InvalidateVisual(); } var p = _board.RollPlace; Margin = new Thickness(Math.Round(p.X), Math.Round(p.Y), 0, 0); Height = Math.Round(p.Height); }
        IsVisible = r != null;
    }

    double Long => Math.Max(40, _now.Part * Bounds.Height);
    double Top => _now.At * (Bounds.Height - Long);

    public override void Render(DrawingContext g)
    {
        g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); double x = Bounds.Width - 13, big = _held || _over ? 2.6 : 2.1; int count = (int)(Bounds.Height / 8);
        var rest = new ImmutableSolidColorBrush(Palette.Mix(Palette.Edge, Palette.SoftInk, 0.35)); var here = new ImmutableSolidColorBrush(_held || _over ? Palette.Accent : Palette.Ink);
        if (Look.Glass) { double w = _held || _over ? 6 : 4; g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Fade(Palette.Ink, _held || _over ? 0.6 : 0.35)), null, new RoundedRect(new Rect(x - w / 2, Top, w, Long), w / 2)); return; }
        for (int i = 0; i <= count; i++) { double y = i * Bounds.Height / count; bool on = y >= Top - 1 && y <= Top + Long + 1; g.DrawEllipse(on ? here : rest, null, new Point(x, y), on ? big : 1.4, on ? big : 1.4); }
    }

    void Go(PointerEventArgs e) => _board.RollTo((e.GetPosition(this).Y - _grip) / Math.Max(1, Bounds.Height - Long));
    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); double y = e.GetPosition(this).Y; _grip = y >= Top && y <= Top + Long ? y - Top : Long / 2; _held = true; e.Pointer.Capture(this); Go(e); e.Handled = true; }
    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); if (_held) Go(e); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); _held = false; e.Pointer.Capture(null); InvalidateVisual(); }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); _held = false; InvalidateVisual(); }
    protected override void OnPointerEntered(PointerEventArgs e) { base.OnPointerEntered(e); _over = true; InvalidateVisual(); }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); _over = false; InvalidateVisual(); }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e) { base.OnPointerWheelChanged(e); _board.RollBy(-e.Delta.Y); e.Handled = true; }
}
