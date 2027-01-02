using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Media;

namespace IdeasBoard;

[JsonConverter(typeof(ShapeWord))]
public enum Shape { Circle, Square, Rectangle, Pill }

/// A shape as a word. What older versions could draw and this one cannot becomes a circle.
public sealed class ShapeWord : JsonConverter<Shape>
{
    public override Shape Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => r.TokenType == JsonTokenType.String ? Enum.TryParse<Shape>(r.GetString(), out var f) && Enum.IsDefined(f) ? f : Shape.Circle : r.TryGetInt32(out int i) && i is >= 0 and <= 3 ? (Shape)i : Shape.Circle;
    public override void Write(Utf8JsonWriter w, Shape f, JsonSerializerOptions o) => w.WriteStringValue(f.ToString());
}

/// The outlines a project can have: how large they are, what lies in them, and how they are drawn.
public static class Shapes
{
    public static readonly string[] Names = ["Circle", "Square", "Rectangle", "Pill"];
    static double Corner => Rounds.Value(Rounds.Big);

    /// The size a project gets in this shape, close to the one it has. Doing it again changes nothing.
    public static Size Fit(Shape f, double w, double h, bool main)
    {
        double least = main ? Note.NewCircle : 0; bool even = Math.Abs(w - h) < 0.01;
        double across = even ? w : Math.Max(least, Math.Max(w, h * 1.1));
        return f switch
        {
            Shape.Circle or Shape.Square => new(across, across),
            Shape.Pill => w >= h * 1.6 ? new(w, h) : new(across, across * 0.55),
            _ => even ? new(w, w * 0.634) : new(w, h),
        };
    }

    /// The room for what the project holds: the largest useful rectangle under its name.
    public static Rect Room(Shape f, Rect b)
    {
        double w = b.Width, h = b.Height, x = b.Center.X;
        if (f == Shape.Circle) return new Rect(x - w * 0.375, b.Y + h * 0.27, w * 0.75, h * 0.56);
        if (f == Shape.Pill) return new Rect(x - w / 2 + h * 0.21, b.Y + h * 0.33, w - h * 0.42, h * 0.55);
        double top = Top(h); return new Rect(b.X + 8, b.Y + top, w - 16, h - top - 8);
    }
    static double Top(double h) => Math.Clamp(h * 0.265, 38, 66);
    /// The strip along the top that is kept free for the name, so that it never lies over what is inside.
    public static Rect Head(Shape f, Rect b)
    {
        double w = b.Width, h = b.Height, x = b.Center.X;
        if (f == Shape.Circle) return new Rect(x - w * 0.31, b.Y + h * 0.105, w * 0.62, h * 0.16);
        if (f == Shape.Pill) return new Rect(x - w / 2 + h * 0.28, b.Y + h * 0.1, w - h * 0.56, h * 0.22);
        return new Rect(b.X + 18, b.Y + 14, w - 36, Top(h) - 16);
    }
    /// Round outlines have their name in the middle; the others at the left, like a note.
    public static bool Middle(Shape f) => f is Shape.Circle or Shape.Pill;

    public static bool Contains(Shape f, Rect b, Point p)
    {
        double x = Math.Abs(p.X - b.Center.X), y = Math.Abs(p.Y - b.Center.Y), w = b.Width / 2, h = b.Height / 2;
        if (x > w || y > h) return false;
        return f switch
        {
            Shape.Circle => x * x / (w * w) + y * y / (h * h) < 1,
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

    public static void Draw(DrawingContext g, Shape f, IBrush? fill, IPen? pen, Rect r, double s)
    {
        if (f == Shape.Circle) g.DrawEllipse(fill, pen, r.Center, r.Width / 2, r.Height / 2);
        else g.DrawRectangle(fill, pen, new RoundedRect(r, Radius(f, r, s)));
    }

    public static IDisposable Clip(DrawingContext g, Shape f, Rect r, double s) => f switch
    {
        Shape.Circle => g.PushGeometryClip(new EllipseGeometry(r)), _ => g.PushClip(new RoundedRect(r, Radius(f, r, s))),
    };
}
