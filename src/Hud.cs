using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace IdeasBoard;

/// A bar with buttons over a floating window, that can go away. Windows draws films over everything in their own window,
/// so there the bar is a small window of its own, just as large as it looks.
sealed class Hud
{
    readonly FloatWindow _of; readonly Control _body; readonly LayoutTransformControl _sized = new(); double _unit = 1; readonly DispatcherTimer _fade = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(15) };
    public Window? Own { get; private set; } public bool On { get; private set; } = true; PixelPoint _at; bool _gone, _away; long _last, _begins; double _seen = 1;

    public Hud(FloatWindow of, Control body, bool own, bool top)
    {
        _of = of; _body = body; _sized.Child = body; _fade.Tick += (_, _) => Fade();
        if (!own) { _sized.VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Bottom; ((Panel)of.Content!).Children.Add(_sized); return; }
        // A hint has no room in a window as small as its bar: it would lie on the buttons beside it.
        if (body is Floating) ToolTip.SetServiceEnabled(body, false);
        body.VerticalAlignment = VerticalAlignment.Stretch; body.Height = double.NaN; if (body is Floating) body.LayoutUpdated += (_, _) => Outline();
        Own = new Window { WindowDecorations = WindowDecorations.None, TransparencyLevelHint = [WindowTransparencyLevel.Transparent], Background = Brushes.Transparent, ShowActivated = false, ShowInTaskbar = false, CanResize = false, WindowStartupLocation = WindowStartupLocation.Manual, Content = _sized, Title = of.Title };
        TextOptions.SetTextRenderingMode(Own, TextRenderingMode.Antialias); Own.AddHandler(InputElement.KeyDownEvent, of.OnKey, RoutingStrategies.Tunnel); Own.Closing += (_, e) => { if (!_gone && !e.IsProgrammatic) { e.Cancel = true; of.Close(); } };
    }
    /// As large as the app's other buttons.
    public void Scale(double unit) { _unit = unit; _sized.LayoutTransform = unit == 1 ? null : new ScaleTransform(unit, unit); _outline = ""; }
    public void Open(bool above) { if (Own is not { } w) return; w.Topmost = above; w.Show(_of); if (w.ActualTransparencyLevel == WindowTransparencyLevel.None) w.Use(Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty, "IbSolid"); }
    public void Above(bool above) { if (Own != null) Own.Topmost = above; }
    public void Gone() { _gone = true; _fade.Stop(); Own?.Close(); Own = null; }
    public void Restyle() { if (Own is { } w) { w.FontFamily = Look.Buttons; foreach (var v in w.GetVisualDescendants()) v.InvalidateVisual(); } }

    /// The window of a bar is never closed or hidden while the film is open: it only turns clear, and lets the pointer through.
    /// Hiding and showing it again and again left it empty now and then.
    /// wait: so many milliseconds later, when the film first has to make room.
    public void Show(bool on, int wait = 0)
    {
        if (on == On || _gone) return; On = on; _begins = Environment.TickCount64 + (on ? wait : 0); _body.IsHitTestVisible = on; if (on) Away(false); _last = Environment.TickCount64; _fade.Start(); Fade();
    }
    /// How long it takes, in milliseconds.
    public const double Comes = 180, Goes = 240;
    void Fade()
    {
        long now = Environment.TickCount64; if (now < _begins) { _last = now; return; } double by = Math.Clamp((now - _last) / (On ? Comes : Goes), 0, 1); _last = now; _seen = Math.Clamp(_seen + (On ? by : -by), 0, 1); _body.Opacity = _seen * _seen * (3 - 2 * _seen); _body.InvalidateVisual();
        if (_seen == (On ? 1 : 0)) { _fade.Stop(); if (!On) Away(true); }
    }
    [DllImport("user32.dll")] static extern int SetWindowRgn(nint window, nint shape, bool draw);
    [DllImport("gdi32.dll")] static extern nint CreateRectRgn(int x, int y, int right, int bottom);
    [DllImport("gdi32.dll")] static extern nint CreateRoundRectRgn(int x, int y, int right, int bottom, int w, int h);
    [DllImport("gdi32.dll")] static extern int CombineRgn(nint into, nint a, nint b, int how);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint what);
    string _outline = "";
    /// Between bubbles the pointer reaches the film below.
    void Outline()
    {
        if (!OperatingSystem.IsWindows() || _away || _gone || Own is not { } w || _body is not Floating all || w.TryGetPlatformHandle() is not { } h) return; double s = w.RenderScaling * _unit;
        var said = s + "/" + string.Join("/", all.Children.Select(b => b.Bounds)); if (said == _outline) return; _outline = said; nint sum = CreateRectRgn(0, 0, 0, 0);
        foreach (var b in all.All) { var r = b.Bounds.Inflate(1.5); int d = (int)(2 * (b.Around(b.Bounds.Size) + 1.5) * s); var one = CreateRoundRectRgn((int)(r.X * s), (int)(r.Y * s), (int)Math.Ceiling(r.Right * s) + 1, (int)Math.Ceiling(r.Bottom * s) + 1, d, d); CombineRgn(sum, sum, one, 2); DeleteObject(one); }
        SetWindowRgn(h.Handle, sum, true);
    }
    void Away(bool away)
    {
        if (away == _away || Own is not { } w) return; _away = away;
        if (!OperatingSystem.IsWindows()) w.Position = away ? new(-9000, -9000) : _at; else if (w.TryGetPlatformHandle() is { } h) SetWindowRgn(h.Handle, away ? CreateRectRgn(0, 0, 0, 0) : 0, true); _outline = ""; Outline();
    }
    public double High(Size window) => (_body is Floating b ? b.HighAt(window / _unit) : FloatWindow.Top) * _unit;
    public void Shape(double corner) { if (_body is EdgeBar b && b.Corner != corner) { b.Corner = corner; b.InvalidateVisual(); } }
    public void Place(PixelPoint at, Size size)
    {
        if (Own is not { } w) return; if (at != _at || size != _size) _tries = 0; (_at, _size) = (at, size);
        // Right away and in one step. Left to the next layout, Windows now and then kept the size of the whole screen after the film had left it.
        if (Actual(out var h, out var is_, out var inner)) { var (x, y) = Wanted(w, is_, inner); if (Off(is_, at, x, y)) SetWindowPos(h, 0, at.X, at.Y, x, y, 0x14); return; }
        if (Math.Abs(w.Width - size.Width) > 0.5 || Math.Abs(w.Height - size.Height) > 0.5 || double.IsNaN(w.Width)) { w.Width = size.Width; w.Height = size.Height; }
        if (w.Position != at && !_away) w.Position = at;
    }
    Size _size; int _tries;
    /// Whether it is not where it was put. Asked now and then, and a few times only: some systems do not let a window go everywhere.
    public bool Astray
    {
        get
        {
            if (Own is not { } w || _gone || _size == default || _tries > 8) return false; bool off;
            if (Actual(out _, out var is_, out var inner)) { var (x, y) = Wanted(w, is_, inner); off = Off(is_, _at, x, y); }
            else off = !_away && w.IsVisible && (w.Position != _at || Math.Abs(w.ClientSize.Width - _size.Width) > 1.5 || Math.Abs(w.ClientSize.Height - _size.Height) > 1.5);
            if (off) _tries++; else _tries = 0; return off;
        }
    }
    (int, int) Wanted(Window w, Edges outer, Edges inner) { double s = w.RenderScaling; return ((int)Math.Round(_size.Width * s) + outer.R - outer.L - inner.R, (int)Math.Round(_size.Height * s) + outer.B - outer.T - inner.B); }
    /// One point more or less is only rounding.
    static bool Off(Edges now, PixelPoint at, int w, int h) => now.L != at.X || now.T != at.Y || Math.Abs(now.R - now.L - w) > 1 || Math.Abs(now.B - now.T - h) > 1;
    bool Actual(out nint h, out Edges outer, out Edges inner)
    {
        h = 0; outer = inner = default; if (!OperatingSystem.IsWindows() || Own is not { IsVisible: true } w || w.TryGetPlatformHandle() is not { Handle: not 0 and var own }) return false; h = own; return GetWindowRect(own, out outer) && GetClientRect(own, out inner);
    }
    [StructLayout(LayoutKind.Sequential)] struct Edges { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint window, out Edges r); [DllImport("user32.dll")] static extern bool GetClientRect(nint window, out Edges r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint how);
    /// Its bubbles as parts of this box on the screen: left, top, width and height from 0 to 1, and how round they are.
    public IEnumerable<(double X, double Y, double W, double H, double Round)> Spots(PixelRect of)
    {
        if (Own is not { } w || _body is not Floating all || of.Width < 1 || of.Height < 1) yield break; double s = w.RenderScaling * _unit;
        foreach (var b in all.All) { var r = b.Bounds; if (r.Width < 4 || r.X < 0) continue; yield return ((_at.X - of.X + r.X * s) / of.Width, (_at.Y - of.Y + r.Y * s) / of.Height, r.Width * s / of.Width, r.Height * s / of.Height, b.Around(r.Size) * _unit); }
    }
    /// What is behind its glass has changed.
    public void Touch() { if (On && _body is Floating all) foreach (var b in all.All) b.InvalidateVisual(); }
    public PixelRect Box() => Own is { } w ? new(_at, PixelSize.FromSize(w.ClientSize, w.RenderScaling)) : _body.IsEffectivelyVisible ? new(_body.PointToScreen(default), PixelSize.FromSize(_body.Bounds.Size * _unit, _of.RenderScaling)) : default;
    /// Near one of its bubbles counts too, so that the way from the film to them does not make them go.
    public bool Holds(PixelPoint p)
    {
        if (!On || !(Box() is var box && box.Contains(p))) return false; if (_body is not Floating all) return true;
        var at = (p - box.Position).ToPoint((Own?.RenderScaling ?? _of.RenderScaling) * _unit); return all.All.Any(b => b.Bounds.Inflate(12).Contains(at));
    }
}

/// The face of a bar: a part of the edge of its window, as wide as the window and with the same round corners.
sealed class EdgeBar : Decorator
{
    public const double Round = 8;   // as Windows rounds a window
    /// Bare: it lies on the frame of the window and needs no face of its own.
    public bool Top, Bare; public double Corner;
    protected override Size MeasureOverride(Size z) { Child?.Measure(z.Deflate(new Thickness(6, 0))); return new(Child?.DesiredSize.Width ?? 0, double.IsNaN(Height) ? 0 : Height); }
    protected override Size ArrangeOverride(Size z) { Child?.Arrange(new Rect(6, 0, Math.Max(0, z.Width - 12), z.Height)); return z; }
    public override void Render(DrawingContext g)
    {
        double w = Bounds.Width, h = Bounds.Height, r = Corner; if (w < 20 || h < 10) return; if (Bare) { g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); return; } var shape = new StreamGeometry();
        using (var c = shape.Open())
        {
            if (Top) { c.BeginFigure(new(0, h), true); c.LineTo(new(0, r)); Arc(c, new(r, 0), r); c.LineTo(new(w - r, 0)); Arc(c, new(w, r), r); c.LineTo(new(w, h)); }
            else { c.BeginFigure(new(0, 0), true); c.LineTo(new(w, 0)); c.LineTo(new(w, h - r)); Arc(c, new(w - r, h), r); c.LineTo(new(r, h)); Arc(c, new(0, h - r), r); }
            c.EndFigure(true);
        }
        g.DrawGeometry(new ImmutableSolidColorBrush(Look.Flat ? Glass.Face : Palette.Fade(Look.Glass ? Glass.Dye : Palette.Panel, Look.Liquid ? 0.72 : 0.88)), null, shape); double y = Top ? h - 0.5 : 0.5;
        g.DrawLine(new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Palette.Edge, 0.55)), 1), new(0, y), new(w, y));
    }
    static void Arc(StreamGeometryContext c, Point to, double r) { if (r > 0) c.ArcTo(to, new Size(r, r), 0, false, SweepDirection.Clockwise); else c.LineTo(to); }
}

/// Where the pointer is on the screen, and whether its left button is down, whichever window has it.
static class Pointing
{
    [StructLayout(LayoutKind.Sequential)] struct Spot { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Spot p);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int what);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Spot p);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint window, uint what);
    [DllImport("libX11.so.6")] static extern nint XOpenDisplay(nint name);
    [DllImport("libX11.so.6")] static extern nint XDefaultRootWindow(nint display);
    [DllImport("libX11.so.6")] static extern bool XQueryPointer(nint display, nint window, out nint root, out nint child, out int x, out int y, out int wx, out int wy, out uint mask);
    static nint _display; static bool _none;

    public static bool Read(out PixelPoint at, out bool down)
    {
        at = default; down = false;
        if (OperatingSystem.IsWindows())
        {   // The main button can be the right one.
            if (!GetCursorPos(out var p)) return false; at = new(p.X, p.Y); down = (GetAsyncKeyState(GetSystemMetrics(23) != 0 ? 2 : 1) & 0x8000) != 0; return true;
        }
        if (_none || !OperatingSystem.IsLinux()) return false;
        try { if (_display == 0) _display = XOpenDisplay(0); if (_display == 0) { _none = true; return false; } if (!XQueryPointer(_display, XDefaultRootWindow(_display), out _, out _, out int x, out int y, out _, out _, out uint mask)) return false; at = new(x, y); down = (mask & 256) != 0; return true; }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { _none = true; return false; }
    }

    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")] static extern nint GetWindow(nint window, uint which); [DllImport("user32.dll")] static extern int GetWindowLongW(nint window, int what);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint how);
    /// Windows opens a window that belongs to another one now and then behind it, and leaves it there until something else changes their order.
    /// These are put right in front of it, the last one foremost. Costs next to nothing when they are there already.
    public static void InFront(Window of, params Window?[] bars)
    {
        if (!OperatingSystem.IsWindows() || of.TryGetPlatformHandle() is not { Handle: not 0 and var film }) return;
        var want = bars.Select(b => b?.TryGetPlatformHandle()?.Handle ?? 0).Where(h => h != 0).ToHashSet(); var above = film; for (int i = 0; i < 40 && want.Count > 0 && (above = GetWindow(above, 3)) != 0; i++) want.Remove(above); if (want.Count == 0) return;
        foreach (var b in bars) if (b?.TryGetPlatformHandle() is { Handle: not 0 and var bar })
        {   // Behind the one that is right in front of the film now, so that other apps stay before all of it.
            var front = film; while ((front = GetWindow(front, 3)) != 0 && bars.Any(o => o?.TryGetPlatformHandle()?.Handle == front)) { } if (front != 0 && !of.Topmost && (GetWindowLongW(front, -20) & 8) != 0) front = 0; SetWindowPos(bar, front, 0, 0, 0, 0, 0x213);
        }
    }
    [StructLayout(LayoutKind.Sequential)] struct Threads { public int Size, Flags; public nint Active, Focus, Capture, Menu, Sizing, Caret; public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref Threads info);
    [DllImport("user32.dll")] static extern bool PostMessageW(nint window, uint what, nint a, nint b);
    /// Ends a press for the window that has it, far outside of it, so that nothing there is clicked.
    public static void LetGo(PixelPoint p)
    {
        if (!OperatingSystem.IsWindows() || WindowFromPoint(new Spot { X = p.X, Y = p.Y }) is not (not 0 and var hit)) return;
        var t = new Threads { Size = Marshal.SizeOf<Threads>() }; var whose = GetGUIThreadInfo(GetWindowThreadProcessId(hit, out _), ref t) && t.Capture != 0 ? t.Capture : hit; bool right = GetSystemMetrics(23) != 0;
        PostMessageW(whose, right ? 0x205u : 0x202u, 0, unchecked((nint)(int)0xF000F000));
    }
    /// Whether something else lies in front there: another app, or one of these other windows of ours. A hint beside a button,
    /// or a small helper window of the page, is a part of the window it belongs to.
    public static bool Covered(PixelPoint p, IEnumerable<Window> others)
    {
        if (!OperatingSystem.IsWindows() || WindowFromPoint(new Spot { X = p.X, Y = p.Y }) is not (not 0 and var hit)) return false; var top = GetAncestor(hit, 2);
        if (others.Any(w => w.TryGetPlatformHandle() is { } h && h.Handle == top)) return true;
        GetWindowThreadProcessId(GetAncestor(top, 3), out uint whose); return whose != Environment.ProcessId;
    }
}
