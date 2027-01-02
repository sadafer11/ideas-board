using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace IdeasBoard;

/// The grounds of the liquid look: long waves with clear edges, so that there is something for the glass to bend.
public static class Waves
{
    public sealed record Water(string Name, uint[] Light, uint[] Dark);
    public static readonly Water[] All =
    [
        new("Tide", [0xE6F4FF, 0xBFE0FF, 0x8CC6FA, 0x6BA9F2, 0xA9E6EC], [0x060C1E, 0x0C2452, 0x134290, 0x1F63C6, 0x1C8AA8]),
        new("Sunset", [0xFFEEDD, 0xFFD3AC, 0xFFB094, 0xF794A6, 0xD6A4E8], [0x190B14, 0x46162C, 0x8A2A44, 0xC2543E, 0x5E2D8A]),
        new("Orchid", [0xF7EAFF, 0xE3C8FF, 0xC7A6F8, 0xA990F4, 0xF7BCE2], [0x120B22, 0x2C1858, 0x51309A, 0x7A42B6, 0xA8438E]),
        new("Fern", [0xEDF9E8, 0xC9EDC2, 0x97DBAC, 0x67BFA4, 0xDFF1A8], [0x07140F, 0x0D3427, 0x155A41, 0x208563, 0x5E892E]),
        new("Glacier", [0xF4F8FB, 0xDCE8F0, 0xBCD1DE, 0x9CB9CB, 0xE9F1F6], [0x0C1116, 0x1C2933, 0x2D4250, 0x466171, 0x5C7682]),
        new("Graphite", [0xF3F3F5, 0xDFDFE4, 0xC6C6CF, 0xB0B0BB, 0xEAEAEE], [0x0C0C0E, 0x1C1C21, 0x2E2E35, 0x45454F, 0x5A5A66]),
    ];

    public static (SKImage, Color) Paint(Water w, bool dark, int wide)
    {
        int W = wide * 2, H = W * 5 / 8; var c = (dark ? w.Dark : w.Light).Select(x => new SKColor(x | 0xFF000000)).ToArray(); using var to = SKSurface.Create(new SKImageInfo(W, H, SKColorType.Bgra8888, SKAlphaType.Premul)); var g = to.Canvas; float k = W / 1600f;
        using var paint = new SKPaint { IsAntialias = true }; void Fade(SKPoint a, SKPoint b, params SKColor[] colors) { paint.Shader?.Dispose(); paint.Shader = SKShader.CreateLinearGradient(a, b, colors, SKShaderTileMode.Clamp); }
        Fade(new(0, 0), new(W * 0.5f, H), c[0], c[1]); g.DrawRect(0, 0, W, H, paint);
        // From far to near: each wave throws a soft shadow on the one behind it and has a bright crest.
        (double At, double High, double Long, double Slip, int A, int B)[] waves = [(0.20, 0.13, 1.15, 0.4, 1, 2), (0.40, 0.16, 0.95, 2.3, 2, 4), (0.55, 0.13, 1.3, 4.0, 3, 2), (0.72, 0.12, 0.85, 5.6, 4, 3), (0.88, 0.09, 1.1, 1.4, 2, 3)];
        foreach (var v in waves)
        {
            using var crest = new SKPath(); double Y(double x) => H * (v.At + v.High * Math.Sin(x / W * Math.PI * 2 * v.Long + v.Slip) + 0.35 * v.High * Math.Sin(x / W * Math.PI * 2 * v.Long * 2.1 + v.Slip * 1.7) - 0.10 * (x / W - 0.5));
            crest.MoveTo(-20, (float)Y(-20)); for (int x = -10; x <= W + 20; x += 10) crest.LineTo(x, (float)Y(x));
            using var body = new SKPath(crest); body.LineTo(W + 20, H + 20); body.LineTo(-20, H + 20); body.Close();
            using (var shade = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, (byte)(dark ? 110 : 26)), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 26 * k) }) { g.Save(); g.Translate(0, -8 * k); g.DrawPath(body, shade); g.Restore(); }
            float top = (float)(H * (v.At - v.High)); Fade(new(0, top), new(W * 0.35f, top + H * 0.62f), c[v.A], c[v.B], c[0]); g.DrawPath(body, paint);
            using var glow = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 34 * k, Color = SKColors.White.WithAlpha((byte)(dark ? 34 : 105)), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 15 * k) }; g.Save(); g.ClipPath(body, SKClipOperation.Intersect, true); g.DrawPath(crest, glow);
            using var line = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.6f * k, Color = SKColors.White.WithAlpha((byte)(dark ? 70 : 170)) }; g.DrawPath(crest, line); g.Restore();
        }
        paint.Shader?.Dispose(); var done = to.Snapshot(); return (done, Wall.MeanOf(done));
    }
}

/// Clear glass with a thick rounded edge, which bends what is behind it and catches the light.
public sealed class LiquidOperation(Rect box, double round, Color top, Color bottom, double blur, double strength, (SKImage Image, Rect Area, Color Room)? wall) : ICustomDrawOperation
{
    public Rect Bounds => box.Inflate(1); public bool HitTest(Point p) => false; public bool Equals(ICustomDrawOperation? other) => false; public void Dispose() { _kept?.Image.Dispose(); _kept = null; }
    /// What was under the whole panel. When only a part is drawn again, such as the time of a song, the canvas around that part has the panel itself on it, so the part is made from this.
    /// Anything new under the panel makes a new operation (Glass.Touch).
    (SKImage Image, float[] Map, SKMatrix At, GRContext? On)? _kept;
    readonly bool _dark = Palette.Dark; readonly double _solid = BoardView.Solid;

    const string Source = """
        uniform shader img;
        uniform float2 org; uniform float2 size; uniform float radius; uniform float4 map;
        uniform float lens; uniform float bend; uniform float4 top; uniform float4 bottom; uniform float4 room;
        uniform float lift; uniform float keep; uniform float shine; uniform float op;
        half4 main(float2 xy) {
            float2 h = size * 0.5; float2 q = xy - org - h; float2 a = abs(q) - h + radius;
            float d = length(max(a, float2(0))) + min(max(a.x, a.y), 0.0) - radius;
            float2 s = float2(q.x < 0 ? -1.0 : 1.0, q.y < 0 ? -1.0 : 1.0); float2 n;
            if (a.x > 0 && a.y > 0) { n = normalize(a) * s; } else if (a.x > a.y) { n = float2(s.x, 0); } else { n = float2(0, s.y); }
            float t = clamp(1.0 + d / lens, 0.0, 1.0); float k = (1.0 - sqrt(max(0.0, 1.0 - t * t))) * bend;
            float3 c = float3(img.eval((xy - n * k * 0.84) * map.xy + map.zw).r, img.eval((xy - n * k) * map.xy + map.zw).g, img.eval((xy - n * k * 1.16) * map.xy + map.zw).b);
            float al = img.eval((xy - n * k) * map.xy + map.zw).a; c = clamp(c / max(al, 0.004), 0.0, 1.0);
            c = mix(c, room.rgb, room.a);
            float away = 1.0 - dot(c, float3(0.2126, 0.7152, 0.0722)); c = c * keep; c += (1.0 - c) * lift * away * away;
            float4 tint = mix(top, bottom, clamp((xy.y - org.y) / size.y, 0.0, 1.0)); c = mix(c, tint.rgb, tint.a);
            float l = abs(dot(n, float2(0.62, 0.785))); float spec = l * l * l;
            float line = 1.0 - smoothstep(0.7, 2.0, -d); float soft = t * t * t;
            c += line * (0.22 + 0.78 * spec) * shine + soft * (0.04 + 0.16 * spec) * shine;
            c -= soft * (1.0 - spec) * 0.05;
            al = tint.a + al * (1.0 - tint.a); return half4(half3(clamp(c, 0.0, 1.0)) * op * al, op * al);
        }
        """;
    static readonly SKRuntimeEffect? Effect = SKRuntimeEffect.CreateShader(Source, out _);
    static readonly bool Forced = Environment.GetEnvironmentVariable("IDEASBOARD_BEND") == "1";   // for pictures of it on a machine without a graphics card
    public static bool Works => Effect != null;
    static float[] F(Color c) => [c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f];

    /// Whether all of the panel is being drawn, as far as it is in the window.
    bool Covers(SKCanvas c, SKMatrix m)
    {
        var r = m.MapRect(new SKRect((float)box.X, (float)box.Y, (float)box.Right, (float)box.Bottom)); var clip = c.DeviceClipBounds;
        return clip.Left <= Math.Max(1, r.Left + 1) && clip.Top <= Math.Max(1, r.Top + 1) && clip.Right >= r.Right - 1 && clip.Bottom >= r.Bottom - 1;
    }

    public void Render(ImmediateDrawingContext context)
    {
        if (Effect == null || context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return; using var lease = feature.Lease(); var c = lease.SkCanvas; var m = c.TotalMatrix; double op = strength * lease.CurrentOpacity;
        SKImage? own = null; float[] map; SKImage image; bool whole = wall == null && Covers(c, m); Color room = Colors.Transparent;
        if (wall is { } w) { image = w.Image; room = w.Room; float kx = (float)(image.Width / w.Area.Width), ky = (float)(image.Height / w.Area.Height); map = [kx, ky, (float)-w.Area.X * kx, (float)-w.Area.Y * ky]; }
        else if (!whole && _kept is { } k && k.At == m && ReferenceEquals(k.On, lease.GrContext) && k.Image.IsValid(lease.GrContext)) { image = k.Image; map = k.Map; }
        else
        {   // What was drawn under this panel is on the canvas already.
            if (lease.SkSurface is not { } under) return; var all = under.Canvas.DeviceClipBounds; var r = m.MapRect(new SKRect((float)box.X, (float)box.Y, (float)box.Right, (float)box.Bottom)); float unit = Math.Max(0.1f, m.ScaleX), room_ = (float)blur * 2 * unit + 4;
            var part = SKRectI.Intersect(SKRectI.Ceiling(SKRect.Inflate(r, room_, room_)), new SKRectI(0, 0, all.Right, all.Bottom)); if (part.Width < 2 || part.Height < 2) return;
            /* what is far out of focus needs few points */ float half = blur * unit >= 10 ? 0.25f : 0.5f; var small = new SKImageInfo(Math.Max(1, (int)(part.Width * half)), Math.Max(1, (int)(part.Height * half)), SKColorType.Bgra8888, SKAlphaType.Premul);
            using var seen = under.Snapshot(part); using var to = (lease.GrContext != null ? SKSurface.Create(lease.GrContext, false, small) : null) ?? SKSurface.Create(small); if (seen == null || to == null) return;
            float sigma = (float)blur * unit * half; using var soft = sigma > 0.3f ? SKImageFilter.CreateBlur(sigma, sigma, SKShaderTileMode.Clamp) : null; using var lay = new SKPaint { ImageFilter = soft };
            to.Canvas.DrawImage(seen, new SKRect(0, 0, small.Width, small.Height), new SKSamplingOptions(SKFilterMode.Linear), lay); image = to.Snapshot();
            float fx = small.Width / (float)part.Width, fy = small.Height / (float)part.Height; map = [m.ScaleX * fx, m.ScaleY * fy, (m.TransX - part.Left) * fx, (m.TransY - part.Top) * fy];
            if (whole) { _kept?.Image.Dispose(); _kept = (image, map, m, lease.GrContext); } else own = image;
        }
        double low = Math.Min(box.Width, box.Height), rad = Math.Min(round, low / 2), lens = Math.Min(Math.Max(10, rad * 0.8), Math.Min(26, low * 0.42));
        using var look = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear));
        var set = new SKRuntimeEffectUniforms(Effect)
        {
            ["org"] = new[] { (float)box.X, (float)box.Y }, ["size"] = new[] { (float)box.Width, (float)box.Height }, ["radius"] = (float)rad, ["map"] = map, ["lens"] = (float)lens, ["bend"] = (float)(lens * 1.7),
            ["top"] = F(top), ["bottom"] = F(bottom), ["room"] = F(room), ["lift"] = _dark ? 0f : Lift, ["keep"] = _dark ? Keep : 1f, ["shine"] = _dark ? 0.62f : 0.95f, ["op"] = (float)op,
        };
        using var shader = lease.GrContext == null && !Forced ? null : Effect.ToShader(set, new SKRuntimeEffectChildren(Effect) { ["img"] = look }); using var paint = new SKPaint { IsAntialias = true, Shader = shader };
        using var shape = new SKRoundRect(new SKRect((float)box.X, (float)box.Y, (float)box.Right, (float)box.Bottom), (float)rad); 
        // With the desktop behind the window, what is sharp under the glass goes away first.
        if (_solid < 1 && wall == null) { using var wipe = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.DstOut, Color = SKColors.Black.WithAlpha((byte)(255 * op)) }; c.DrawRoundRect(shape, wipe); }
        // Bending takes a graphics card. Without one the glass is as clear, but flat, so that the board stays quick.
        if (lease.GrContext != null || Forced) { c.DrawRoundRect(shape, paint); own?.Dispose(); return; }
        var mid = shape.Rect;
        float ra = room.A / 255f, keep = _dark ? Keep : 1, by = keep * (1 - ra); float Off(byte v) => keep * ra * v / 255f;
        using var hue = SKColorFilter.CreateColorMatrix([by, 0, 0, 0, Off(room.R), 0, by, 0, 0, Off(room.G), 0, 0, by, 0, Off(room.B), 0, 0, 0, 1, 0]); using var up = _dark ? null : SKColorFilter.CreateTable(Same, Up, Up, Up); using var tone = up == null ? null : SKColorFilter.CreateCompose(up, hue);
        c.Save(); c.ClipRoundRect(shape, SKClipOperation.Intersect, true); using var plain = new SKPaint { ColorFilter = tone ?? hue, Color = SKColors.White.WithAlpha((byte)(255 * op)) };
        c.DrawImage(image, new SKRect(-map[2] / map[0], -map[3] / map[1], (image.Width - map[2]) / map[0], (image.Height - map[3]) / map[1]), new SKSamplingOptions(SKFilterMode.Linear), plain);
        SKColor Sk(Color k) => new(k.R, k.G, k.B, (byte)(k.A * op)); using var fade = SKShader.CreateLinearGradient(new SKPoint(0, (float)box.Y), new SKPoint(0, (float)box.Bottom), [Sk(top), Sk(bottom)], SKShaderTileMode.Clamp); using var over = new SKPaint { Shader = fade }; c.DrawRect(mid, over);
        byte A(double a) => (byte)(255 * a * op); double lit = _dark ? 0.42 : 0.9; using var rim = SKShader.CreateLinearGradient(new SKPoint(mid.Left, mid.Top), new SKPoint(mid.Left + Math.Min(mid.Width, mid.Height * 3), mid.Bottom), [SKColors.White.WithAlpha(A(lit)), SKColors.White.WithAlpha(A(lit * 0.25)), SKColors.White.WithAlpha(A(lit * 0.8))], SKShaderTileMode.Clamp);
        using var edge = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 3, Shader = rim }; c.DrawRoundRect(shape, edge); c.Restore(); own?.Dispose();
    }
    /// The glass takes out the darkest (or brightest) of what is behind it, so that words stay readable however clear it is.
    /// In the light it lifts only what is dark, so that bright colors come through as they are.
    public const float Lift = 0.47f, Keep = 0.58f;
    static readonly byte[] Same = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
    static readonly byte[] Up = Enumerable.Range(0, 256).Select(i => { double v = i / 255.0; return (byte)Math.Round(255 * (v + Lift * Math.Pow(1 - v, 3))); }).ToArray();
    public static Color Lifted(Color c) { double away = 1 - (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255; return Palette.Mix(c, Colors.White, Lift * away * away); }
}
