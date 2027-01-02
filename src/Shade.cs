using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace IdeasBoard;

/// The soft shadow around something with round corners. It looks like a BoxShadow of Avalonia, which draws each one on a sheet of its own and puts
/// all of that out of focus, every frame. Here the graphics card works out from the distance to the edge how dark each point is, in one go.
public sealed class Shade(Rect box, double round, Shade.Kind kind, double strength = 1) : ICustomDrawOperation
{
    public sealed record Kind(double Down, double Blur, double Spread, uint Color);
    public static readonly Kind Low = new(6, 18, -6, 0x2A101028), High = new(18, 40, -10, 0x50101028), Panel = new(10, 28, -6, 0x30101028);

    public static void Draw(DrawingContext g, Rect box, double round, Kind kind) { if (box.Width > 0 && box.Height > 0) g.Custom(new Shade(box, round, kind)); }

    Rect Thrown => box.Inflate(kind.Spread).Translate(new Vector(0, kind.Down));
    public Rect Bounds => Thrown.Inflate(kind.Blur * 1.2 + 2); public bool HitTest(Point p) => false; public bool Equals(ICustomDrawOperation? other) => false; public void Dispose() { }

    // How much of a wide soft edge lies over a point depends nearly only on how far the edge is away. erf is worked out with a short formula.
    const string Source = """
        uniform float2 mid; uniform float2 size; uniform float radius; uniform float2 mid2; uniform float2 size2; uniform float radius2; uniform float soft; uniform float px; uniform float4 color;
        float away(float2 p, float2 h, float r) { float2 a = abs(p) - h + r; return length(max(a, float2(0))) + min(max(a.x, a.y), 0.0) - r; }
        half4 main(float2 xy) {
            float out_ = clamp(away(xy - mid, size, radius) * px + 0.5, 0.0, 1.0); if (out_ <= 0.0) return half4(0);
            float d = away(xy - mid2, size2, radius2) * soft; float x = abs(d); float q = 1.0 + x * (0.278393 + x * (0.230389 + x * (0.000972 + x * 0.078108))); q = 0.5 / (q * q * q * q);
            return half4(color * (out_ * (d > 0 ? q : 1.0 - q)));
        }
        """;
    static readonly SKRuntimeEffect? Effect = SKRuntimeEffect.CreateShader(Source, out _);
    static double Erf(double x) { double q = 1 + x * (0.278393 + x * (0.230389 + x * (0.000972 + x * 0.078108))); return 1 - 1 / (q * q * q * q); }

    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return; var t = Thrown; if (t.Width <= 0 || t.Height <= 0) return; using var lease = feature.Lease(); var c = lease.SkCanvas;
        static SKRoundRect Form(Rect r, double q) { float k = (float)Math.Max(0, Math.Min(q, Math.Min(r.Width, r.Height) / 2)); return new SKRoundRect(new SKRect((float)r.X, (float)r.Y, (float)r.Right, (float)r.Bottom), k, k); }
        float sigma = 0.288675f * (float)kind.Blur + 0.5f; double seen = Math.Clamp(strength * lease.CurrentOpacity, 0, 1);
        if (Effect != null && lease.GrContext != null)
        {
            static float[] Two(double a, double b) => [(float)a, (float)b]; double k = 1 / (sigma * Math.Sqrt(2)), low = Math.Min(t.Width, t.Height) / 2;
            // Something small never gets as dark as the middle of something large.
            double a = (kind.Color >> 24) / 255.0 * seen * Erf(t.Width / 2 * k) * Erf(t.Height / 2 * k); float On(int at) => (float)(((kind.Color >> at) & 255) / 255.0 * a);
            var set = new SKRuntimeEffectUniforms(Effect)
            {
                ["mid"] = Two(box.Center.X, box.Center.Y), ["size"] = Two(box.Width / 2, box.Height / 2), ["radius"] = (float)Math.Min(round, Math.Min(box.Width, box.Height) / 2),
                ["mid2"] = Two(t.Center.X, t.Center.Y), ["size2"] = Two(t.Width / 2, t.Height / 2), ["radius2"] = (float)Math.Clamp(round + kind.Spread, 0, low), ["soft"] = (float)k, ["px"] = Math.Max(0.01f, Math.Abs(c.TotalMatrix.ScaleX)), ["color"] = new[] { On(16), On(8), On(0), (float)a },
            };
            using var shader = Effect.ToShader(set); using var fill = new SKPaint { Shader = shader }; var all = Bounds; c.DrawRect(new SKRect((float)all.X, (float)all.Y, (float)all.Right, (float)all.Bottom), fill); return;
        }
        using var hole = Form(box, round); using var form = Form(t, round + kind.Spread); using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma);
        var color = new SKColor(kind.Color); using var paint = new SKPaint { IsAntialias = true, MaskFilter = blur, Color = color.WithAlpha((byte)(color.Alpha * seen)) };
        // Nothing of it under the thing itself, which one can look through.
        c.Save(); c.ClipRoundRect(hole, SKClipOperation.Difference, true); c.DrawRoundRect(form, paint); c.Restore();
    }
}
