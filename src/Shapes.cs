using Avalonia;
using Avalonia.Media;

namespace IdeasBoard;

public enum Shape { Circle, Square, Rectangle, Pill, Hexagon }

/// The outlines a project can have: how large they are, what lies in them, and how they are drawn.
public static class Shapes
{
    public static readonly string[] Names = ["Circle", "Square", "Rectangle", "Pill", "Hexagon"];
    static double Corner => Rounds.Value(Rounds.Big);

    /// The size a project gets in this shape, close to the one it has. Doing it again changes nothing.
    public static Size Fit(Shape f, double w, double h, bool main)
    {
        double least = main ? Note.NewCircle : 0; bool even = Math.Abs(w - h) < 0.01;
        double across = even ? w : Math.Max(least, Math.Max(w, h * 1.1));
        return f switch
        {
            Shape.Circle or Shape.Square => new(across, across),
            Shape.Hexagon => Math.Abs(h - w * 0.87) < 0.5 ? new(w, h) : new(across, across * 0.87),
            Shape.Pill => w >= h * 1.6 ? new(w, h) : new(across, across * 0.55),
            _ => even || Math.Abs(h - w * 0.87) < 0.5 ? new(w, w * 0.634) : new(w, h),
        };
    }

    /// The largest useful rectangle inside: the room for what the project holds.
    public static Rect Room(Shape f, Rect b)
    {
        double w = b.Width, h = b.Height;
        (w, h) = f switch { Shape.Circle => (w * 0.839, h * 0.5315), Shape.Hexagon => (w * 0.7, h * 0.6), Shape.Pill => (w - h * 0.42, h * 0.76), _ => (w - 16, h - 16) };
        return new Rect(b.Center.X - w / 2, b.Center.Y - h / 2, w, h);
    }

    public static bool Contains(Shape f, Rect b, Point p)
    {
        double x = Math.Abs(p.X - b.Center.X), y = Math.Abs(p.Y - b.Center.Y), w = b.Width / 2, h = b.Height / 2;
        if (x > w || y > h) return false;
        return f switch
        {
            Shape.Circle => x * x / (w * w) + y * y / (h * h) < 1,
            Shape.Hexagon => x <= w - w / 2 * (y / h),
            Shape.Pill => x <= w - h || (x - w + h) * (x - w + h) + y * y < h * h,
            _ => true,
        };
    }

    /// Where a line from the middle leaves the shape.
    public static Point Edge(Shape f, Rect b, Point to)
    {
        var c = b.Center; if (Contains(f, b, to)) return to; double lo = 0, hi = 1;
        for (int i = 0; i < 24; i++) { double t = (lo + hi) / 2; if (Contains(f, b, c + (to - c) * t)) lo = t; else hi = t; }
        return c + (to - c) * lo;
    }

    public static double Radius(Shape f, Rect r, double s) => f == Shape.Pill ? Math.Min(r.Width, r.Height) / 2 : Math.Min(Corner * s, Math.Min(r.Width, r.Height) * 0.3);

    public static Point[] Corners(Rect r) => [new(r.X + r.Width / 4, r.Y), new(r.Right - r.Width / 4, r.Y), new(r.Right, r.Center.Y), new(r.Right - r.Width / 4, r.Bottom), new(r.X + r.Width / 4, r.Bottom), new(r.X, r.Center.Y)];

    /// The outline, for the shapes that are neither round nor straight.
    static Geometry Hexagon(Rect r)
    {
        var p = Corners(r); var all = new StreamGeometry(); using var g = all.Open(); const double cut = 0.1;
        for (int i = 0; i < 6; i++)
        {
            var at = p[i]; var from = at + (p[(i + 5) % 6] - at) * cut; var to = at + (p[(i + 1) % 6] - at) * cut;
            if (i == 0) g.BeginFigure(from, true); else g.LineTo(from); g.QuadraticBezierTo(at, to);
        }
        g.EndFigure(true); return all;
    }

    public static void Draw(DrawingContext g, Shape f, IBrush? fill, IPen? pen, Rect r, double s)
    {
        if (f == Shape.Circle) g.DrawEllipse(fill, pen, r.Center, r.Width / 2, r.Height / 2);
        else if (f == Shape.Hexagon) g.DrawGeometry(fill, pen, Hexagon(r));
        else g.DrawRectangle(fill, pen, new RoundedRect(r, Radius(f, r, s)));
    }

    public static IDisposable Clip(DrawingContext g, Shape f, Rect r, double s) => f switch
    {
        Shape.Circle => g.PushGeometryClip(new EllipseGeometry(r)), Shape.Hexagon => g.PushGeometryClip(Hexagon(r)), _ => g.PushClip(new RoundedRect(r, Radius(f, r, s))),
    };
}
