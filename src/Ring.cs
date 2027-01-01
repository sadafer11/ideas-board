using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;

namespace IdeasBoard;

/// A clear band around a floating window, wide enough to take hold of. Every side and corner of it makes the window larger or smaller.
/// The film is not under it: the middle of the band is cut out.
public sealed class Ring
{
    /// How far it reaches out of the window, and into it where something of ours may lie there.
    public const double Out = 12, In = 6, Corner = 26;
    readonly FloatWindow _of; readonly double _in; readonly bool _bar; readonly Window _own; readonly Face _face; bool _gone, _here = true; bool _clear = true; string _cut = ""; PixelPoint _at;
    /// Where one pulls: -1, 0 or 1 across and down.
    public Action<int, int>? Pulled;

    public Ring(FloatWindow of, bool over, bool bar)
    {
        _of = of; _in = over ? In : 0; _bar = bar; _face = new Face(this);
        _own = new Window { WindowDecorations = WindowDecorations.None, TransparencyLevelHint = [WindowTransparencyLevel.Transparent], Background = Brushes.Transparent, ShowActivated = false, ShowInTaskbar = false, CanResize = false, WindowStartupLocation = WindowStartupLocation.Manual, Content = _face, Title = of.Title };
        _own.AddHandler(InputElement.KeyDownEvent, of.OnKey, Avalonia.Interactivity.RoutingStrategies.Tunnel); _own.Closing += (_, e) => { if (!_gone && !e.IsProgrammatic) { e.Cancel = true; of.Close(); } };
    }
    public Window Own => _own;
    public void Open(bool above) { _own.Topmost = above; _own.Show(_of); _clear = _own.ActualTransparencyLevel != WindowTransparencyLevel.None; }
    public void Above(bool above) => _own.Topmost = above;
    public void Gone() { _gone = true; _own.Close(); }
    public void Restyle() => _face.InvalidateVisual();
    /// The marks at the corners are seen together with the bars.
    public void Mark(bool on) { if (_face.On == on) return; _face.On = on; _face.Ease(); }

    /// film: the window, in points of the screen. Full screen has no edges to pull.
    public void Place(PixelRect film, double scale, bool full)
    {
        if (_gone) return; if (full || !_clear) { if (_here) { _here = false; _own.Position = new(-9000, -9000); } return; } _here = true;
        int o = (int)Math.Round(Out * scale); var size = new Size(film.Width / scale + 2 * Out, film.Height / scale + 2 * Out);
        if (double.IsNaN(_own.Width) || Math.Abs(_own.Width - size.Width) > 0.4 || Math.Abs(_own.Height - size.Height) > 0.4) { _own.Width = size.Width; _own.Height = size.Height; }
        var at = new PixelPoint(film.X - o, film.Y - o); if (_own.Position != at || _at != at) { _at = at; _own.Position = at; } Cut(film.Width + 2 * o, film.Height + 2 * o, o, scale);
    }
    [DllImport("user32.dll")] static extern int SetWindowRgn(nint window, nint shape, bool draw);
    [DllImport("gdi32.dll")] static extern nint CreateRectRgn(int x, int y, int right, int bottom);
    [DllImport("gdi32.dll")] static extern int CombineRgn(nint into, nint a, nint b, int how);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint what);
    void Cut(int w, int h, int o, double scale)
    {
        if (_own.TryGetPlatformHandle() is not { Handle: not 0 } at) return; var said = w + " " + h + " " + o; if (said == _cut) return; _cut = said; int i = o + (int)Math.Round(_in * scale);
        if (OperatingSystem.IsWindows()) { var all = CreateRectRgn(0, 0, w, h); var middle = CreateRectRgn(i, i, w - i, h - i); CombineRgn(all, all, middle, 4); DeleteObject(middle); SetWindowRgn(at.Handle, all, true); }
#if FAKE
        else Shape(at.Handle, [(0, 0, w, i), (0, h - i, w, i), (0, i, i, h - 2 * i), (w - i, i, i, h - 2 * i)]);
#endif
    }
#if FAKE
    [StructLayout(LayoutKind.Sequential)] struct Part { public short X, Y; public ushort W, H; }
    [DllImport("libX11.so.6")] static extern nint XOpenDisplay(nint name);
    [DllImport("libX11.so.6")] static extern int XFlush(nint display);
    [DllImport("libXext.so.6")] static extern void XShapeCombineRectangles(nint display, nint window, int kind, int x, int y, Part[] parts, int count, int op, int order);
    static nint _display;
    static void Shape(nint window, (int X, int Y, int W, int H)[] parts) { if (_display == 0) _display = XOpenDisplay(0); XShapeCombineRectangles(_display, window, 0, 0, 0, parts.Select(p => new Part { X = (short)p.X, Y = (short)p.Y, W = (ushort)p.W, H = (ushort)p.H }).ToArray(), parts.Length, 0, 0); XFlush(_display); }
#endif

    /// Which side or corner is at this place.
    public static (int X, int Y) Side(Point p, Size z)
    {
        double c = Out + Corner; bool left = p.X < c, right = p.X > z.Width - c, top = p.Y < c, bottom = p.Y > z.Height - c; double edge = Out + In + 1; int x = p.X < edge ? -1 : p.X > z.Width - edge ? 1 : 0, y = p.Y < edge ? -1 : p.Y > z.Height - edge ? 1 : 0;
        if (x != 0 && y == 0) y = top ? -1 : bottom ? 1 : 0; else if (y != 0 && x == 0) x = left ? -1 : right ? 1 : 0; return (x, y);
    }

    sealed class Face : Control
    {
        readonly Ring _of; (int X, int Y) _over; public bool On; double _seen; readonly DispatcherTimer _fade = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(15) };
        public Face(Ring of)
        {
            _of = of; _fade.Tick += (_, _) => { _seen = Math.Clamp(_seen + (On ? 0.12 : -0.12), 0, 1); InvalidateVisual(); if (_seen == (On ? 1 : 0)) _fade.Stop(); };
            PointerMoved += (_, e) => Over(Side(e.GetPosition(this), Bounds.Size)); PointerExited += (_, _) => Over((0, 0));
            PointerPressed += (_, e) => { if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return; var s = Side(e.GetPosition(this), Bounds.Size); if (s != (0, 0)) _of.Pulled?.Invoke(s.X, s.Y); e.Pointer.Capture(null); };
        }
        public void Ease() => _fade.Start();
        void Over((int X, int Y) s)
        {
            if (s == _over) return; _over = s; Cursor = s == (0, 0) ? Cursor.Default : new Cursor(s.X == 0 ? StandardCursorType.SizeNorthSouth : s.Y == 0 ? StandardCursorType.SizeWestEast : s.X == s.Y ? StandardCursorType.TopLeftCorner : StandardCursorType.TopRightCorner); InvalidateVisual();
        }
        public override void Render(DrawingContext g)
        {
            var box = new Rect(Bounds.Size); g.FillRectangle(Brushes.Transparent, box); if (_seen == 0 || box.Width < 100) return; var at = box.Deflate(Out - 5); const double r = 12, l = 10;
            foreach (var (x, y) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            {
                if (y < 0 && _of._bar) continue; bool hot = _over == (x, y); var c = new Point(x < 0 ? at.X : at.Right, y < 0 ? at.Y : at.Bottom); var line = new StreamGeometry();
                using (var d = line.Open()) { d.BeginFigure(new(c.X, c.Y - y * (r + l)), false); d.LineTo(new(c.X, c.Y - y * r)); d.ArcTo(new(c.X - x * r, c.Y), new Size(r, r), 0, false, x == y ? SweepDirection.Clockwise : SweepDirection.CounterClockwise); d.LineTo(new(c.X - x * (r + l), c.Y)); d.EndFigure(false); }
                // Light with a dark edge, so that it is seen on any background.
                g.DrawGeometry(null, new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Colors.Black, 0.4 * _seen)), hot ? 7 : 5, null, PenLineCap.Round), line); g.DrawGeometry(null, new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Colors.White, (hot ? 1 : 0.85) * _seen)), hot ? 4 : 2.5, null, PenLineCap.Round), line);
            }
        }
    }
}
