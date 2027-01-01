using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace IdeasBoard;

/// Something that takes up room on a board, in screen pixels: center, half width, half height.
struct Thing
{
    public double X, Y, A, B; public bool Round; public Color? Light;
}

/// The dotted grid of one board. Dots move aside for everything on the board.
static class Dots
{
    const float Unit = 1.15f; static float Size => Unit * (float)Scale;
    /// On paper everything is drawn larger, and the dots with it.
    public static double Scale = 1;
    const double Reach = 150;

    /// (ox, oy): where the board's zero point is on screen. unit: pixels per board unit.
    public static DotsOperation Build(Rect area, double ox, double oy, double unit, List<Thing> things, double strength, Point mouse, double mousePower)
    {
        double least = Look.DotMinSpacing * Scale, full = unit * Look.DotSpacing, step = full / Math.Pow(2, Math.Floor(Math.Log2(full / least)));
        double between = Math.Clamp((step - least) / (4 * Scale), 0, 1);
        // Key: color, whether it is an in-between dot, and size in steps.
        var plain = new Dictionary<int, List<SKPoint>>(); var lit = new Dictionary<Color, List<SKPoint>>(); var hot = new List<(SKPoint, float, SKColor)>();
        Color ink = Palette.Ink; double alpha = 0.36 * strength;
        static SKColor Sk(Color c, double a) => new(c.R, c.G, c.B, (byte)(255 * Math.Clamp(a, 0, 1)));

        const double margin = 50;
        long i0 = (long)Math.Floor((area.X - ox - margin) / step), i1 = (long)Math.Ceiling((area.Right - ox + margin) / step);
        long j0 = (long)Math.Floor((area.Y - oy - margin) / step), j1 = (long)Math.Ceiling((area.Bottom - oy + margin) / step);
        var row = new List<Thing>();
        for (long j = j0; j <= j1; j++)
        {
            double py = oy + j * step;
            row.Clear();
            foreach (var t in things) if (Math.Abs(py - t.Y) < t.B * 2.5 + margin) row.Add(t);
            for (long i = i0; i <= i1; i++)
            {
                bool odd = i % 2 != 0 || j % 2 != 0;
                if (odd && between <= 0.02) continue;
                double x = ox + i * step, y = py, size = 1; bool gone = false; Color? light = null;
                foreach (var t in row)
                {
                    double nx = (x - t.X) / t.A, ny = (y - t.Y) / t.B;
                    if (nx > 2.2 || nx < -2.2 || ny > 2.2 || ny < -2.2) continue;
                    double q = t.Round ? Math.Sqrt(nx * nx + ny * ny) : Math.Sqrt(Math.Sqrt(nx * nx * nx * nx + ny * ny * ny * ny));
                    if (q >= 2.2) continue;
                    if (q < 0.6) { gone = true; break; }
                    double k = (Math.Cbrt(q * q * q + 1) - q) * Look.Bend * Math.Min(1, 2.2 - q) / q, to = q + k * q;
                    if (to < 1) { gone = true; break; }
                    x += (x - t.X) * k; y += (y - t.Y) * k;
                    size *= Math.Min(1, 0.45 + (to - 1) * 7);
                    if (to < 1.13 && t.Light != null) light = t.Light;
                }
                if (gone || Covered(row, x, y) || x < area.X - 3 || x > area.Right + 3 || y < area.Y - 3 || y > area.Bottom + 3) continue;

                double dx = x - mouse.X, dy = y - mouse.Y, d;
                if (mousePower * Settings.Now.React > 0.01 && Math.Abs(dx) < Reach && (d = Math.Sqrt(dx * dx + dy * dy)) < Reach)
                {
                    double e = Math.Min(1.4, (1 - d / Reach) * (1 - d / Reach) * mousePower * Settings.Now.React);
                    double hx = x + dx / Math.Max(d, 1) * e * 8, hy = y + dy / Math.Max(d, 1) * e * 8;
                    if (!Covered(row, hx, hy))
                        hot.Add((new SKPoint((float)hx, (float)hy), (float)(Size * size + e * 1.7), Sk(e > 0.42 ? Palette.Accent : light ?? ink, (odd ? between : 1) * strength * Math.Min(1, (light != null ? 0.95 : 0.36) + e * 0.8))));
                    continue;
                }
                var p = new SKPoint((float)x, (float)y);
                if (light is { } c) { if (!lit.TryGetValue(c, out var l)) lit[c] = l = new(); l.Add(p); continue; }
                int key = (int)Math.Round(size * 4) * 2 + (odd ? 1 : 0);
                if (!plain.TryGetValue(key, out var list)) plain[key] = list = new();
                list.Add(p);
            }
        }
        var batches = new List<(SKPoint[], float, SKColor)>();
        foreach (var (key, l) in plain) batches.Add((l.ToArray(), Size * 2 * (key / 2) / 4f, Sk(ink, alpha * (key % 2 == 1 ? between : 1))));
        foreach (var (c, l) in lit) batches.Add((l.ToArray(), Size * 2.3f, Sk(c, 0.95 * strength)));
        return new DotsOperation(area.Inflate(4), batches, hot);
    }

    static bool Covered(List<Thing> things, double x, double y)
    {
        foreach (var t in things)
        {
            double a = (x - t.X) / t.A, b = (y - t.Y) / t.B; a *= a; b *= b;
            if (t.Round ? a + b < 0.95 : a * a + b * b < 0.88) return true;
        }
        return false;
    }

    /// The dotted edge of a project: a circle, or a rectangle with corner radius r.
    public static DotsOperation Ring(Rect box, Shape form, double r, double grow, Color light, double strength, double? done = null)
    {
        const int count = 72;
        var b = box.Inflate(grow); r = Math.Min(r + grow, Math.Min(b.Width, b.Height) / 2);
        var pts = new SKPoint[count];
        double straightX = b.Width - 2 * r, straightY = b.Height - 2 * r, corner = r * Math.PI / 2, total = 2 * (straightX + straightY) + 4 * corner;
        var six = Shapes.Corners(b); double side = b.Width / 2, slope = Math.Sqrt(b.Width * b.Width / 16 + b.Height * b.Height / 4), around6 = 2 * side + 4 * slope;
        for (int i = 0; i < count; i++)
        {
            double x, y;
            if (form == Shape.Hexagon)
            {
                double d = i * around6 / count; int k = 0; while (d > (k % 3 == 0 ? side : slope)) d -= k++ % 3 == 0 ? side : slope;
                var at = six[k % 6] + (six[(k + 1) % 6] - six[k % 6]) * (d / (k % 3 == 0 ? side : slope)); (x, y) = (at.X, at.Y);
            }
            else if (form == Shape.Circle) { double n = i * 2 * Math.PI / count - Math.PI / 2; x = b.Center.X + Math.Cos(n) * b.Width / 2; y = b.Center.Y + Math.Sin(n) * b.Height / 2; }
            else
            {
                double d = i * total / count;
                (double, double) Arc(double cx, double cy, double from) => (cx + Math.Cos(from + d / r) * r, cy + Math.Sin(from + d / r) * r);
                if (d < straightX) (x, y) = (b.X + r + d, b.Y);
                else if ((d -= straightX) < corner) (x, y) = Arc(b.Right - r, b.Y + r, -Math.PI / 2);
                else if ((d -= corner) < straightY) (x, y) = (b.Right, b.Y + r + d);
                else if ((d -= straightY) < corner) (x, y) = Arc(b.Right - r, b.Bottom - r, 0);
                else if ((d -= corner) < straightX) (x, y) = (b.Right - r - d, b.Bottom);
                else if ((d -= straightX) < corner) (x, y) = Arc(b.X + r, b.Bottom - r, Math.PI / 2);
                else if ((d -= corner) < straightY) (x, y) = (b.X, b.Bottom - r - d);
                else { d -= straightY; (x, y) = Arc(b.X + r, b.Y + r, Math.PI); }
            }
            pts[i] = new SKPoint((float)x, (float)y);
        }
        float size = (float)Math.Clamp((box.Width + box.Height) / 4 * 0.0135 * 0.8, 0.7, 6);
        SKColor Lit(double a) => new(light.R, light.G, light.B, (byte)(a * strength));
        if (done is not { } part) return new DotsOperation(b.Inflate(8), [(pts, size * 2, Lit(230))], []);
        // Part of the dots are lit: as many as there is work done.
        int on = part >= 1 ? count : Math.Clamp((int)Math.Round(part * count), part > 0 ? 1 : 0, count - 1);
        return new DotsOperation(b.Inflate(8), [(pts[..on], size * 2.3f, Lit(245)), (pts[on..], size * 1.7f, Lit(130))], []);
    }
}

/// Draws many dots in a few calls; thousands of separate shapes would be too slow on a large screen.
sealed class DotsOperation(Rect area, List<(SKPoint[] at, float size, SKColor color)> batches, List<(SKPoint at, float r, SKColor c)> single) : ICustomDrawOperation
{
    public Rect Bounds => area;
    public bool HitTest(Point p) => false;
    public bool Equals(ICustomDrawOperation? other) => false;
    public void Dispose() { }
    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return;
        using var lease = feature.Lease();
        using var paint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round, Style = SKPaintStyle.Stroke };
        foreach (var (at, size, color) in batches) { paint.StrokeWidth = size; paint.Color = color; lease.SkCanvas.DrawPoints(SKPointMode.Points, at, paint); }
        paint.Style = SKPaintStyle.Fill;
        foreach (var (at, r, c) in single) { paint.Color = c; lease.SkCanvas.DrawCircle(at, r, paint); }
    }
}
