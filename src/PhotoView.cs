using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using SkiaSharp;

namespace IdeasBoard;

/// One picture to look at closely. It has a zoom and a place of its own, so the board behind it stays still.
public sealed class PhotoView : Control
{
    /// How the picture lies in the view: its left top corner, and the size of one of its pixels.
    public readonly record struct Lie(double X, double Y, double S)
    {
        /// Bigger or smaller, with the spot under p staying where it is.
        public Lie Around(Point p, double s) => new(p.X - (p.X - X) * s / S, p.Y - (p.Y - Y) * s / S, s);
        /// Moving both ends by the same share keeps the spot under the pointer still all the way.
        public static Lie Between(Lie a, Lie b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.S + (b.S - a.S) * t);
    }

    /// A picture as it lies on the board: where all of it would be, the part that shows, how round that is, and how much color it has.
    public sealed record Place(Rect Full, Rect Part, double Round, double Color);

    /// Room around a picture that fits, for the bars.
    public Thickness Room;
    /// Called when the person clicks beside the picture, or drags one that fits.
    public Action? Beside, Carried;
    /// Something on top of the picture, like what was drawn on it.
    public Action<DrawingContext, Rect>? Over;
    public event Action? Changed;
    /// How far the view has come up over the board: 0 to 1.
    public double Shown { get; private set; } = 1;
    /// Draws the board away behind the picture.
    public bool Dims;

    SKImage? _image; double _w = 1, _h = 1; Lie _at, _to; bool _fits = true, _ticking, _ready; double _last; int _turn;
    Place? _from; bool _leaving; Action? _gone;
    Point _press, _was; bool _down, _panned, _inside;

    public PhotoView() { ClipToBounds = true; Focusable = true; }

    public double Fit => Math.Min(2, Math.Min(Math.Max(40, Bounds.Width - Room.Left - Room.Right) / _w, Math.Max(40, Bounds.Height - Room.Top - Room.Bottom) / _h));
    /// Eight times as large as it fits, and always far enough to see its single pixels.
    public double Most => Math.Max(Fit * 8, 3);
    public double Zoom => _to.S; public bool Fits => _fits; public bool Ready => _image != null; public Size Natural => new(_w, _h);
    public Rect Where => new(_at.X, _at.Y, _w * _at.S, _h * _at.S);
    /// Where it is going to lie once it has come to rest.
    public Rect Goal => new(_to.X, _to.Y, _w * _to.S, _h * _to.S);
    double Scaling => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
    static double Now => Environment.TickCount64 / 1000.0;

    Lie Fitted() { double s = Fit; return new((Room.Left + Bounds.Width - Room.Right - _w * s) / 2, (Room.Top + Bounds.Height - Room.Bottom - _h * s) / 2, s); }

    /// A large picture covers the view to its edges; one that is smaller stays in the middle.
    Lie Kept(Lie l)
    {
        static double One(double at, double size, double lo, double hi) => size <= hi - lo ? lo + (hi - lo - size) / 2 : Math.Clamp(at, hi - size, lo);
        return l with { X = One(l.X, _w * l.S, Room.Left, Bounds.Width - Room.Right), Y = One(l.Y, _h * l.S, Room.Top, Bounds.Height - Room.Bottom) };
    }

    /// Shows a picture. First what is in memory already, then all of it from the disk.
    public async void Show(string path, SKImage? first, double w, double h, Place? from = null)
    {
        int turn = ++_turn; _image = first; _leaving = false; _gone = null; _fits = true; _from = from;
        if (w > 0 && h > 0) (_w, _h) = (w, h); else if (first != null) (_w, _h) = (first.Width, first.Height);
        _ready = Bounds.Width > 0; if (_ready) Begin();
        var whole = await Task.Run<(SKImage Image, double W, double H)?>(() => { try { return Pictures.Whole(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OutOfMemoryException) { return null; } });
        if (turn != _turn) return;
        if (whole != null)
        {   // The same place on screen, whatever size was expected before.
            if (_image == null || Math.Abs(whole.Value.W / whole.Value.H - _w / _h) > 0.01) { (_w, _h) = (whole.Value.W, whole.Value.H); _fits = true; _at = _to = Fitted(); }
            _image = whole.Value.Image;
        }
        else if (_image == null) Unreadable?.Invoke();
        InvalidateVisual(); Changed?.Invoke();
    }
    public event Action? Unreadable;

    void Begin()
    {
        _to = Fitted(); _at = _to; Shown = 1;
        if (_from is { Full: { Width: > 1 } f }) { _at = new(f.X, f.Y, f.Width / _w); Shown = 0; }
        InvalidateVisual(); Changed?.Invoke(); Wake();
    }

    /// Goes back to where it came from, and then it is gone.
    public void Leave(Place? to, Action gone)
    {
        _leaving = true; _gone = gone; _turn++; _from = to; if (to is { Full: { Width: > 1 } f }) _to = new(f.X, f.Y, f.Width / _w); Wake();
    }

    public void ZoomBy(double log, Point? at = null) => ZoomTo(_to.S * Math.Exp(log), at);
    public void ZoomTo(double s, Point? at = null)
    {
        if (_leaving) return; double fit = Fit; s = Math.Clamp(s, fit, Math.Max(Most, fit)); _fits = s <= fit * 1.001;
        _to = _fits ? Fitted() : Kept(_to.Around(at ?? new Point(Bounds.Width / 2, Bounds.Height / 2), s)); Wake(); Changed?.Invoke();
    }
    /// The whole picture, or its real size when it is whole already.
    public void Toggle(Point? at = null) => ZoomTo(!_fits ? Fit : 1 / Scaling > Fit * 1.3 ? 1 / Scaling : Fit * 2.5, at);
    public void ShowAll() => ZoomTo(Fit);
    public void Pan(Vector by) { if (_fits || _leaving) return; _to = Kept(_to with { X = _to.X + by.X, Y = _to.Y + by.Y }); Wake(); }

    void Wake() { if (_ticking || TopLevel.GetTopLevel(this) is not { } top) { InvalidateVisual(); return; } _ticking = true; _last = Now; top.RequestAnimationFrame(Tick); }
    void Tick(TimeSpan _)
    {
        _ticking = false; if (TopLevel.GetTopLevel(this) == null) return;
        double now = Now, dt = Math.Clamp(now - _last, 0.001, 0.05), a = 1 - Math.Exp(-dt * (_leaving ? 22 : 18)); _last = now;
        _at = Lie.Between(_at, _to, a); double want = _leaving ? 0 : 1; Shown += (want - Shown) * a;
        bool there = Math.Abs(_at.X - _to.X) + Math.Abs(_at.Y - _to.Y) < 0.3 && Math.Abs(_at.S / _to.S - 1) < 0.0005; if (there) _at = _to;
        if (Math.Abs(Shown - want) < 0.01) Shown = want; InvalidateVisual();
        if (_leaving && Shown < 0.04) { var g = _gone; _gone = null; _image = null; g?.Invoke(); return; }
        if (!there || Shown != want) { _ticking = true; TopLevel.GetTopLevel(this)!.RequestAnimationFrame(Tick); }
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e); if (!_ready) { if (Bounds.Width > 0 && (_image != null || _w > 1)) { _ready = true; Begin(); } return; }
        if (_leaving) return; _to = _fits ? Fitted() : Kept(_to with { X = _to.X + (e.NewSize.Width - e.PreviousSize.Width) / 2, Y = _to.Y + (e.NewSize.Height - e.PreviousSize.Height) / 2 }); if (Shown == 1) _at = _to; InvalidateVisual(); Changed?.Invoke();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        e.Handled = true; if (e.Delta.Y != 0) ZoomBy(Math.Clamp(e.Delta.Y, -4, 4) * 0.24, e.GetPosition(this)); else Pan(new(e.Delta.X * 60, 0));
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var p = e.GetCurrentPoint(this); if (p.Properties.PointerUpdateKind is PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton2Pressed) return;
        e.Handled = true; Focus(); _press = _was = p.Position; _down = true; _panned = false; _inside = Where.Contains(_press); e.Pointer.Capture(this);
        if (e.ClickCount == 2 && _inside && p.Properties.IsLeftButtonPressed) { _down = false; Toggle(_press); }
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (!_down) return; var p = e.GetPosition(this); if (!_panned && Math.Abs(p.X - _press.X) + Math.Abs(p.Y - _press.Y) < 5) return;
        if (!_panned && _fits && Carried != null) { _down = false; e.Pointer.Capture(null); Carried(); return; }
        _panned = true; if (_fits || _leaving) return; Cursor = new Cursor(StandardCursorType.SizeAll);
        // The picture sticks to the hand, without easing.
        var by = p - _was; _was = p; var was = _to; _to = Kept(_to with { X = _to.X + by.X, Y = _to.Y + by.Y }); _at = _at with { X = _at.X + _to.X - was.X, Y = _at.Y + _to.Y - was.Y }; InvalidateVisual();
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        bool click = _down && !_panned && !_inside; _down = false; Cursor = null; e.Pointer.Capture(null); if (click && e.InitialPressMouseButton == MouseButton.Left) Beside?.Invoke();
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { _down = false; Cursor = null; }

    public override void Render(DrawingContext g)
    {
        var view = new Rect(Bounds.Size); g.FillRectangle(Brushes.Transparent, view);
        if (Dims) g.FillRectangle(new ImmutableSolidColorBrush(Palette.Fade(Palette.Dark ? Palette.Mix(Palette.Root, Colors.Black, 0.55) : Palette.Mix(Palette.Root, Colors.White, 0.25), 0.965 * Math.Clamp(Shown, 0, 1))), view);
        var r = Where; if (r.Width < 1) return; double t = _from == null ? 1 : Math.Clamp(Shown, 0, 1), corner = (_from?.Round ?? 0) * (1 - t) + (Dims ? 8 : 0) * t; var part = r;
        // It opens out of the shape it has on the board, and goes back into it.
        if (_from is { } b && t < 1) { double f = r.Width / b.Full.Width, x = r.X + (b.Part.X - b.Full.X) * f, y = r.Y + (b.Part.Y - b.Full.Y) * f; var small = new Rect(x, y, b.Part.Width * f, b.Part.Height * f); part = new Rect(small.X + (r.X - small.X) * t, small.Y + (r.Y - small.Y) * t, small.Width + (r.Width - small.Width) * t, small.Height + (r.Height - small.Height) * t); corner = b.Round * f * (1 - t) + 8 * t; }
        if (_image is { } image) g.Custom(new PictureOperation(image, r, part, corner, _from == null ? 1 : _from.Color + (1 - _from.Color) * t, _leaving && _from == null ? Shown : 1)); else g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Mix(Palette.Panel, Palette.Edge, 0.4)), null, new RoundedRect(part, corner));
        if (Shown > 0.9) Over?.Invoke(g, r);
    }
}
