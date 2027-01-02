using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace IdeasBoard;

public enum Skin { Dots, Glass, Liquid }

/// What lies behind the board, the same choice for every look. The soft grounds: each is a color with a few wide spots of light in it.
public static class Wall
{
    public sealed record Spot(double X, double Y, double R, uint C);
    public sealed record Ground(string Name, uint Light, Spot[] LightSpots, uint Dark, Spot[] DarkSpots);
    public static readonly Ground[] All =
    [
        new("Aurora", 0xE9E4F2, [new(0.02, 0.1, 0.55, 0xFCD2BE), new(0.95, 0.02, 0.6, 0xC3D2FC), new(0.45, 1, 0.55, 0xC6E5EE), new(1, 0.95, 0.5, 0xFCC4D0), new(0.45, 0.25, 0.35, 0xEAD8F8)],
            0x13131E, [new(0.05, 0.1, 0.6, 0x3A2E92), new(0.7, 0.05, 0.45, 0x5E2A78), new(1, 0.35, 0.42, 0x8C3058), new(0.35, 1.05, 0.5, 0x1B468E), new(1, 1.05, 0.4, 0x84502F)]),
        new("Sea", 0xDDEAF1, [new(0, 0, 0.6, 0xBFE3EA), new(1, 0.1, 0.55, 0xC2D4F6), new(0.6, 1, 0.6, 0xCDEFE2), new(0.05, 1, 0.4, 0xE6E9FA)],
            0x0D1720, [new(0.05, 0, 0.6, 0x125A6C), new(1, 0.15, 0.5, 0x23407F), new(0.55, 1.05, 0.5, 0x14604F), new(0, 1, 0.35, 0x232F66)]),
        new("Meadow", 0xE6ECDD, [new(0, 0.05, 0.6, 0xF3EBB8), new(1, 0, 0.55, 0xC3E4CB), new(0.5, 1.05, 0.6, 0xD3E9B8), new(1, 1, 0.45, 0xC3E3E4)],
            0x111A14, [new(0, 0, 0.55, 0x4B5A20), new(1, 0.05, 0.55, 0x1C5B3D), new(0.5, 1.05, 0.5, 0x2B5423), new(1, 1, 0.4, 0x16525A)]),
        new("Dawn", 0xF4E6DD, [new(0, 0, 0.6, 0xFFD9A8), new(1, 0.05, 0.6, 0xF9C6CB), new(0.45, 1.05, 0.55, 0xF6D9EA), new(1, 1, 0.4, 0xDCD2F8)],
            0x1C1315, [new(0, 0, 0.55, 0x82481B), new(1, 0.1, 0.5, 0x84303F), new(0.5, 1.05, 0.5, 0x5C2A5C), new(1, 1, 0.35, 0x35306F)]),
        new("Mist", 0xE8EAEE, [new(0, 0, 0.6, 0xF4F4F6), new(1, 0.1, 0.6, 0xDDE2EA), new(0.5, 1.1, 0.6, 0xE1E6EA)],
            0x15171B, [new(0, 0, 0.6, 0x262A32), new(1, 0.1, 0.55, 0x2B3140), new(0.5, 1.1, 0.5, 0x222A30)]),
        new("Lilac", 0xEAE2F4, [new(0, 0, 0.6, 0xD9CCFA), new(1, 0.05, 0.6, 0xF3CDEB), new(0.5, 1.05, 0.55, 0xD2D9FB), new(1, 1, 0.4, 0xE6DCFA)],
            0x16121F, [new(0, 0, 0.55, 0x4A3093), new(1, 0.05, 0.55, 0x742F75), new(0.5, 1.05, 0.5, 0x2A3785), new(1, 1, 0.4, 0x502A6A)]),
    ];
    public const int Mist = 4;
    /// One more after these: the picture on the person's own desktop.
    public static int Own => All.Length;
    /// From here on they are the ones of the liquid look, with the desktop picture last again.
    public const int Liquid = 100; public static int LiquidOwn => Liquid + Waves.All.Length;
    /// Single calm colors. The last one is a color of the person's own.
    public const int PlainWall = 200, PlainOwn = 299;
    public static readonly (string Name, uint Light, uint Dark)[] Plains =
        [("Pure", 0xFFFFFF, 0x000000), ("Stone", 0xECECEE, 0x1A1A1D), ("Concrete", 0xDCDCDA, 0x262627), ("Fog", 0xD5DCE2, 0x20262C), ("Sand", 0xF1E9DB, 0x1F1A13), ("Sage", 0xDEE9DE, 0x111E17), ("Sky", 0xDCE8F5, 0x101B2C), ("Rose", 0xF5E0E4, 0x26141B), ("Lilac", 0xE6E0F5, 0x1A1530)];
    public static bool IsPlain(int which) => which >= PlainWall;
    public static bool Exists(int which) => which >= 0 && which <= Own || which >= Liquid && which < LiquidOwn || which >= PlainWall && which < PlainWall + Plains.Length || which == PlainOwn;
    /// Up to version 0.18 every style had backgrounds of its own, with numbers of its own.
    public static int FromBefore(Skin style, int theme)
    {
        if (style == Skin.Dots) return PlainWall + (theme is >= 0 and < 6 ? new[] { 2, 4, 3, 5, 8, 7 }[theme] : 2);
        if (theme >= 50) return theme - 50 is var k && k < 7 ? PlainWall + new[] { 0, 1, 4, 6, 5, 7, 8 }[k] : PlainOwn;
        return style == Skin.Liquid ? theme >= Waves.All.Length ? Own : Liquid + theme : theme;
    }
    public static string NameOf(int which) => which == Own || which == LiquidOwn ? "My desktop" : which == PlainOwn ? "Your own color" : IsPlain(which) ? Plains[which - PlainWall].Name : which >= Liquid ? Waves.All[which - Liquid].Name : "Soft " + All[which].Name.ToLowerInvariant();
    /// A color of the person's own: light or dark enough for the words on it.
    public static Color OwnColor(double hue, double strength, bool dark) => dark ? new HslColor(1, hue, strength * 0.6, 0.11).ToRgb() : new HslColor(1, hue, strength * 0.85, 0.90).ToRgb();
    static (SKImage, Color) Flat(int k, bool dark, int wide)
    {
        var c = k < Plains.Length ? Color.FromUInt32(0xFF000000 | (dark ? Plains[k].Dark : Plains[k].Light)) : OwnColor(Settings.Now.PlainHue, Settings.Now.PlainStrength, dark);
        using var to = SKSurface.Create(new SKImageInfo(wide, wide * 5 / 8, SKColorType.Bgra8888, SKAlphaType.Premul)); to.Canvas.Clear(new SKColor(c.R, c.G, c.B)); return (to.Snapshot(), c);
    }
    public static void ForgetOwnColor() { foreach (var k in Made.Keys.Where(k => k.Item1 == PlainOwn).ToList()) Made.Remove(k); }

    public static string? OwnFile
    {
        get
        {
            if (Environment.GetEnvironmentVariable("IDEASBOARD_WALLPAPER") is { Length: > 0 } test) return test;
            var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Themes", "TranscodedWallpaper"); return OperatingSystem.IsWindows() && File.Exists(f) ? f : null;
        }
    }

    static readonly Dictionary<(int, bool, int), (SKImage Image, Color Mean)> Made = new(); static DateTime _ownAt;
    public static (SKImage Image, Color Mean) Of(int which, bool dark, int wide = 800)
    {
        if (which == Own || which == LiquidOwn)
        {   // A new desktop picture counts as soon as the look is applied again.
            var at = OwnFile is { } f && File.Exists(f) ? File.GetLastWriteTimeUtc(f) : default; if (at != _ownAt) { _ownAt = at; foreach (var k in Made.Keys.Where(k => k.Item1 == Own || k.Item1 == LiquidOwn).ToList()) Made.Remove(k); }
        }
        if (Made.TryGetValue((which, dark, wide), out var m)) return m; if (which >= PlainWall) return Made[(which, dark, wide)] = Flat(which - PlainWall, dark, wide);
        return Made[(which, dark, wide)] = (which == Own || which == LiquidOwn ? FromOwn(dark, wide, which == LiquidOwn) : null) ?? (which >= Liquid ? Waves.Paint(Waves.All[which == LiquidOwn ? 0 : which - Liquid], dark, wide) : Paint(All[which == Own ? 0 : which], dark, wide));
    }

    static (SKImage, Color) Paint(Ground g, bool dark, int wide)
    {
        int w = wide, h = wide * 5 / 8; var px = new byte[w * h * 4]; var (ground, spots) = dark ? (g.Dark, g.DarkSpots) : (g.Light, g.LightSpots); double sr = 0, sg = 0, sb = 0;
        static (double, double, double) Rgb(uint c) => ((c >> 16) & 255, (c >> 8) & 255, c & 255);
        var lights = spots.Select(s => (s.X, s.Y, K: 1 / (s.R * s.R * 0.36), C: Rgb(s.C))).ToArray(); uint seed = 7;
        for (int y = 0, i = 0; y < h; y++)
            for (int x = 0; x < w; x++, i += 4)
            {
                var (r, gr, b) = Rgb(ground); double u = (x + 0.5) / w, v = (y + 0.5) / h;
                foreach (var l in lights) { double dx = u - l.X, dy = (v - l.Y) * 0.8, a = Math.Exp(-(dx * dx + dy * dy) * l.K); r += (l.C.Item1 - r) * a; gr += (l.C.Item2 - gr) * a; b += (l.C.Item3 - b) * a; }
                // A trace of noise keeps the wide transitions free of steps.
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; double n = (seed & 255) / 255.0; px[i] = (byte)Math.Clamp(b + n, 0, 255); px[i + 1] = (byte)Math.Clamp(gr + n, 0, 255); px[i + 2] = (byte)Math.Clamp(r + n, 0, 255); px[i + 3] = 255; sr += r; sg += gr; sb += b;
            }
        double all = w * h; return (SKImage.FromPixelCopy(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque), px), Color.FromRgb((byte)(sr / all), (byte)(sg / all), (byte)(sb / all)));
    }

    public static Color MeanOf(SKImage image)
    {
        using var one = SKBitmap.FromImage(image); long r = 0, g = 0, b = 0, n = 0; for (int y = 0; y < one.Height; y += 9) for (int x = 0; x < one.Width; x += 9) { var p = one.GetPixel(x, y); r += p.Red; g += p.Green; b += p.Blue; n++; }
        return Color.FromRgb((byte)(r / n), (byte)(g / n), (byte)(b / n));
    }

    /// The desktop picture, far out of focus and brought towards light or dark, so that words stay easy to read on it.
    static (SKImage, Color)? FromOwn(bool dark, int wide, bool clear)
    {
        try
        {
            if (OwnFile is not { } file) return null; using var codec = SKCodec.Create(file); if (codec == null) return null;
            var size = codec.GetScaledDimensions(Math.Min(1, (clear ? 1600f : 640f) / Math.Max(1, codec.Info.Width))); using var raw = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
            if (codec.GetPixels(raw.Info, raw.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) return null;
            int w = wide * (clear ? 2 : 1), h = w * 5 / 8; using var to = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul)); var c = to.Canvas; float f = Math.Max(w / (float)raw.Width, h / (float)raw.Height), dw = raw.Width * f, dh = raw.Height * f, blur = w * (clear ? 0.002f : 0.05f);
            using (var paint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(blur, blur, SKShaderTileMode.Clamp) }) using (var image = SKImage.FromBitmap(raw)) c.DrawImage(image, new SKRect((w - dw) / 2, (h - dh) / 2, (w + dw) / 2, (h + dh) / 2), new SKSamplingOptions(SKFilterMode.Linear), paint);
            c.DrawColor(dark ? new SKColor(14, 14, 20, 128) : new SKColor(250, 250, 253, (byte)(clear ? 100 : 140)), SKBlendMode.SrcOver);
            var done = to.Snapshot(); return (done, MeanOf(done));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}

/// Everything the glass shows of what is behind it. Only colors: nothing sharp comes through.
sealed class Scene(SKImage wall, double w, double h)
{
    public readonly List<(Rect Box, double Round, SKColor Color, SKImage? Picture)> Parts = new(); SKImage? _blurred;
    const float Small = 10;
    public double W => w; public double H => h;

    /// Made once for all panels, when the first one is drawn.
    public SKImage Blurred()
    {
        lock (Parts)
        {
            if (_blurred != null) return _blurred;
            var size = new SKImageInfo(Math.Max(8, (int)(w / Small)), Math.Max(8, (int)(h / Small)), SKColorType.Bgra8888, SKAlphaType.Premul); float fx = size.Width / (float)w, fy = size.Height / (float)h;
            using var sharp = SKSurface.Create(size); var c = sharp.Canvas; var smooth = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear); using var paint = new SKPaint { IsAntialias = true };
            c.DrawImage(wall, new SKRect(0, 0, size.Width, size.Height), smooth, paint); c.Scale(fx, fy);
            foreach (var (b, round, color, picture) in Parts)
            {
                var r = new SKRect((float)b.X, (float)b.Y, (float)b.Right, (float)b.Bottom); paint.Color = color;
                if (picture != null) c.DrawImage(picture, r, smooth, paint); else c.DrawRoundRect(r, (float)round, (float)round, paint);
            }
            using var soft = SKSurface.Create(size); using var image = sharp.Snapshot(); using var blur = SKImageFilter.CreateBlur(2.6f, 2.6f, SKShaderTileMode.Clamp); using var lens = new SKPaint { ImageFilter = blur };
            soft.Canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), lens); return _blurred = soft.Snapshot();
        }
    }
}

/// The wide soft ground.
sealed class WallOperation(Rect area, SKImage image, double strength, double round = 0) : ICustomDrawOperation
{
    public Rect Bounds => area; public bool HitTest(Point p) => area.Contains(p); public bool Equals(ICustomDrawOperation? other) => false; public void Dispose() { }
    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return; using var lease = feature.Lease(); var c = lease.SkCanvas;
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.White.WithAlpha((byte)(255 * Math.Clamp(strength * lease.CurrentOpacity, 0, 1))) }; var r = new SKRect((float)area.X, (float)area.Y, (float)area.Right, (float)area.Bottom);
        if (round > 0) { c.Save(); using var shape = new SKRoundRect(r, (float)round); c.ClipRoundRect(shape, SKClipOperation.Intersect, true); }
        c.DrawImage(image, r, new SKSamplingOptions(SKFilterMode.Linear), paint); if (round > 0) c.Restore();
    }
}

/// Takes away what was drawn so far, or a part of it, so that the window gets clear there.
sealed class WipeOperation(Rect area, double strength) : ICustomDrawOperation
{
    public Rect Bounds => area; public bool HitTest(Point p) => false; public bool Equals(ICustomDrawOperation? other) => false; public void Dispose() { }
    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return; using var lease = feature.Lease();
        using var paint = new SKPaint { Color = SKColors.Black.WithAlpha((byte)(255 * Math.Clamp(strength, 0, 1))), BlendMode = SKBlendMode.DstOut }; lease.SkCanvas.DrawRect(new SKRect((float)area.X, (float)area.Y, (float)area.Right, (float)area.Bottom), paint);
    }
}

/// A pane of glass: what is behind it out of focus, a tint, and a fine bright edge.
sealed class GlassOperation(Rect box, double round, bool see, Color top, Color bottom) : ICustomDrawOperation
{
    public Rect Bounds => box.Inflate(1); public bool HitTest(Point p) => false; public bool Equals(ICustomDrawOperation? other) => false; public void Dispose() { }
    static SKColor Sk(Color c, double a) => new(c.R, c.G, c.B, (byte)(c.A * Math.Clamp(a, 0, 1)));
    readonly bool _dark = Palette.Dark; readonly double _solid = see ? BoardView.Solid : 1;

    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return; using var lease = feature.Lease(); var c = lease.SkCanvas; double o = lease.CurrentOpacity;
        var r = new SKRect((float)box.X, (float)box.Y, (float)box.Right, (float)box.Bottom); float rad = (float)Math.Min(round, Math.Min(box.Width, box.Height) / 2);
        c.Save(); using var shape = new SKRoundRect(r, rad); c.ClipRoundRect(shape, SKClipOperation.Intersect, true); using var paint = new SKPaint { IsAntialias = true };
        if (see && Glass.Now is { } scene)
        {
            // With the desktop behind the window, the pane first takes away what is sharp, and then shows it out of focus and as clear as the ground.
            if (_solid < 1) { paint.BlendMode = SKBlendMode.DstOut; paint.Color = SKColors.Black.WithAlpha((byte)(255 * o)); c.DrawRect(r, paint); paint.BlendMode = SKBlendMode.SrcOver; }
            // The canvas knows where on the window this pane is, also while it moves.
            var m = c.TotalMatrix; float kx = m.ScaleX == 0 ? 1 : m.ScaleX, ky = m.ScaleY == 0 ? 1 : m.ScaleY, unit = (float)Glass.Scaling, x = -m.TransX / kx, y = -m.TransY / ky;
            paint.Color = SKColors.White.WithAlpha((byte)(255 * o * _solid)); c.DrawImage(scene.Blurred(), new SKRect(x, y, x + (float)scene.W * unit / kx, y + (float)scene.H * unit / ky), new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        }
        paint.Color = SKColors.Black; using (var tint = SKShader.CreateLinearGradient(new SKPoint(0, r.Top), new SKPoint(0, r.Bottom), [Sk(top, o), Sk(bottom, o)], SKShaderTileMode.Clamp)) { paint.Shader = tint; c.DrawRect(r, paint); }
        c.Restore();
        r.Inflate(-0.5f, -0.5f); paint.Style = SKPaintStyle.Stroke; paint.StrokeWidth = 1;
        using (var rim = SKShader.CreateLinearGradient(new SKPoint(0, r.Top), new SKPoint(0, r.Bottom), [SKColors.White.WithAlpha((byte)((_dark ? 46 : 205) * o)), SKColors.White.WithAlpha((byte)((_dark ? 15 : 80) * o))], SKShaderTileMode.Clamp)) { paint.Shader = rim; c.DrawRoundRect(r, Math.Max(0, rad - 0.5f), Math.Max(0, rad - 0.5f), paint); }
    }
}

/// The edge of a project as one line, lit as far as its work is done.
sealed class EdgeOperation(Rect box, Shape form, double round, Color light, double width, double part, double strength) : ICustomDrawOperation
{
    public Rect Bounds => box.Inflate(width + 1); public bool HitTest(Point p) => false; public bool Equals(ICustomDrawOperation? other) => false; public void Dispose() { }
    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return; using var lease = feature.Lease(); var c = lease.SkCanvas; double o = strength * lease.CurrentOpacity;
        using var path = new SKPath(); var r = new SKRect((float)box.X, (float)box.Y, (float)box.Right, (float)box.Bottom); float x = r.MidX, y = r.Top;
        if (form == Shape.Circle) { path.AddArc(r, -90, 359.9f); }
        else
        {
            float q = (float)Math.Min(round, Math.Min(box.Width, box.Height) / 2); path.MoveTo(x, y);
            path.LineTo(r.Right - q, r.Top); path.ArcTo(new SKRect(r.Right - 2 * q, r.Top, r.Right, r.Top + 2 * q), -90, 90, false); path.LineTo(r.Right, r.Bottom - q); path.ArcTo(new SKRect(r.Right - 2 * q, r.Bottom - 2 * q, r.Right, r.Bottom), 0, 90, false);
            path.LineTo(r.Left + q, r.Bottom); path.ArcTo(new SKRect(r.Left, r.Bottom - 2 * q, r.Left + 2 * q, r.Bottom), 90, 90, false); path.LineTo(r.Left, r.Top + q); path.ArcTo(new SKRect(r.Left, r.Top, r.Left + 2 * q, r.Top + 2 * q), 180, 90, false); path.Close();
        }
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = (float)width, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, Color = new SKColor(light.R, light.G, light.B, (byte)(48 * o)) };
        c.DrawPath(path, paint); if (part <= 0) return; paint.Color = new SKColor(light.R, light.G, light.B, (byte)(240 * o)); if (part >= 1) { c.DrawPath(path, paint); return; }
        using var along = new SKPathMeasure(path); using var some = new SKPath(); if (along.GetSegment(0, along.Length * (float)part, some, true)) c.DrawPath(some, paint);
    }
}

public static class Glass
{
    /// What is behind the panels right now. The board makes it, the panels read it while they are drawn.
    internal static volatile Scene? Now; public static double Scaling = 1;
    static readonly HashSet<Control> Panes = new();
    public static void Add(Control c) => Panes.Add(c); public static void Remove(Control c) => Panes.Remove(c);
    /// The board is about to change, so what shines through does too.
    public static void Touch() { if (Look.Glass) foreach (var p in Panes) if (p.IsEffectivelyVisible) p.InvalidateVisual(); }

    /// How much covers what is behind: the person's choice, never so little that words get hard to read.
    static double Body => Look.Liquid ? Palette.Dark ? 0.73 - 0.40 * Settings.Now.ClearNow : 0.70 - 0.55 * Settings.Now.ClearNow : Palette.Dark ? 0.86 - 0.19 * Settings.Now.GlassClear : 0.88 - 0.22 * Settings.Now.GlassClear;
    /// How a panel looks with this color behind it.
    public static Color Over(Color behind) => Look.Liquid ? Palette.Mix(Palette.Dark ? Palette.Mix(Colors.Black, behind, LiquidOperation.Keep) : LiquidOperation.Lifted(behind), Dye, Body) : Palette.Mix(behind, Dye, Body);
    /// How solid a layer large panels with many words have on their glass. With "See-through" on there is hardly any, so that what is behind them comes through as it does in a menu.
    public static double Veil => !Look.Glass || Look.Flat ? 0 : Settings.Now.SeeThrough > 0 ? Look.Liquid ? 0.16 : 0.06 : Look.Liquid ? 0.66 : 0.3;
    internal static Color Dye => Palette.Dark ? Palette.Mix(Palette.Root, Colors.Black, 0.25) : Palette.Mix(Palette.Root, Colors.White, 0.78);
    /// The faces of Minimal: one step away from the ground, and the thin line around what lies over the board.
    internal static Color Face => Palette.Dark ? Palette.Mix(Palette.Root, Colors.White, 0.055) : Palette.Mix(Palette.Root, Colors.White, 0.8);
    internal static Color Hair => Palette.Mix(Palette.Root, Palette.Ink, Palette.Dark ? 0.14 : 0.12);
    public static void Draw(DrawingContext g, Rect box, double round, bool see = true, Color? tint = null, double more = 0)
    {
        if (Look.Flat) { var face = tint ?? Face; g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Fade(face, more < 0 && more > -1 ? -more : 1)), new ImmutablePen(new ImmutableSolidColorBrush(Hair), 1), new RoundedRect(box.Deflate(0.5), round)); return; }
        double a = see ? Math.Min(0.97, Body + more) * (BoardView.Solid < 1 ? 0.35 + 0.65 * BoardView.Solid : 1) : more < 0 ? more <= -1 ? Body : -more : 0.96; var top = tint ?? Dye; var bottom = Palette.Dark ? Palette.Mix(top, Colors.Black, 0.2) : Palette.Mix(top, Palette.Root, 0.3);
        if (Look.Liquid && see && LiquidOperation.Works) { Pour(g, box, round, Palette.Fade(top, a), Palette.Fade(bottom, Math.Min(0.97, a + 0.06))); return; }
        g.Custom(new GlassOperation(box, round, see, Palette.Fade(top, a), Palette.Fade(bottom, Math.Min(0.97, a + 0.06))));
    }

    /// The same glass in a window that stands apart, such as the buttons of a film: the picture is what it shows instead of the board.
    /// clear: what is below that window comes through as well, as the desktop does on the board, but never so much that words get hard to read.
    internal static void Apart(DrawingContext g, Rect box, double round, SKImage behind, Rect area, bool clear)
    {
        double solid = clear ? BoardView.SolidNow : 1, body = Body + (box.Height > 90 ? 0.18 : 0), a = ApartTint(solid, clear || BoardView.Solid >= 1 ? body : body * (0.35 + 0.65 * BoardView.Solid), Palette.Dark); var top = Dye; var bottom = Palette.Dark ? Palette.Mix(top, Colors.Black, 0.2) : Palette.Mix(top, Palette.Root, 0.3);
        g.Custom(new LiquidOperation(box, round, Palette.Fade(top, a), Palette.Fade(bottom, Math.Min(0.97, a + 0.06)), 0, 1, (Thinned(behind, solid), area, Colors.Transparent)));
    }
    /// The background alone, as far out of focus as the board is behind a panel.
    internal static SKImage Soft(SKImage wall) { if (_soft is { } t && ReferenceEquals(t.Of, wall)) return t.Made; var made = new Scene(wall, 1600, 1000).Blurred(); _soft = (wall, made); return made; }
    static (SKImage Of, SKImage Made)? _soft;
    /// The board out of focus, with the picture of the desktop in it as far as that shows through the board.
    internal static SKImage Through(Scene scene, PixelRect board, PixelRect screen)
    {
        var seen = scene.Blurred(); double solid = BoardView.Solid; if (solid >= 1 || Wall.OwnFile == null) return seen; if (_through is { } t && ReferenceEquals(t.Of, seen) && t.At == (board, screen, solid, Palette.Dark)) return t.Made;
        var desk = Wall.Of(Wall.Own, Palette.Dark).Image; float fx = seen.Width / (float)Math.Max(1, board.Width), fy = seen.Height / (float)Math.Max(1, board.Height), x = (screen.X - board.X) * fx, y = (screen.Y - board.Y) * fy; var smooth = new SKSamplingOptions(SKFilterMode.Linear);
        using var to = SKSurface.Create(new SKImageInfo(seen.Width, seen.Height, SKColorType.Bgra8888, SKAlphaType.Premul)); to.Canvas.DrawImage(desk, new SKRect(x, y, x + screen.Width * fx, y + screen.Height * fy), smooth); using var paint = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * solid)) }; to.Canvas.DrawImage(seen, 0, 0, smooth, paint);
        var made = to.Snapshot(); _through = (seen, (board, screen, solid, Palette.Dark), made); return made;
    }
    static (SKImage Of, (PixelRect, PixelRect, double, bool) At, SKImage Made)? _through;
    /// How strong the tint is when the picture behind it is only this solid. Picture and tint together always cover a good part of a film.
    public static double ApartTint(double solid, double body, bool dark) { body = Math.Min(0.97, body); if (solid >= 1) return body; double least = dark ? 0.62 : 0.74; return Math.Clamp(Math.Max(body * (0.35 + 0.65 * solid), 1 - (1 - least) / (1 - solid)), 0, 0.97); }
    static (SKImage Of, double Solid, SKImage Made)? _thin;
    static SKImage Thinned(SKImage of, double solid)
    {
        if (solid >= 1) return of; if (_thin is { } t && ReferenceEquals(t.Of, of) && t.Solid == solid) return t.Made;
        using var to = SKSurface.Create(new SKImageInfo(of.Width, of.Height, SKColorType.Bgra8888, SKAlphaType.Premul)); to.Canvas.Clear(SKColors.Transparent); using var paint = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * solid)) }; to.Canvas.DrawImage(of, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), paint);
        var made = to.Snapshot(); _thin = (of, solid, made); return made;
    }

    /// The picture behind everything on the board, and the color of the room one is in. Null while there is none.
    internal static (SKImage Image, Rect Area, Color Room)? Behind; public static int Deep;
    /// What is behind large panels with many words is further out of focus than what is behind a bar.
    static void Pour(DrawingContext g, Rect box, double round, Color top, Color bottom) => g.Custom(new LiquidOperation(box, round, top, bottom, (box.Height > 90 ? 11 : 2.5) + (1 - Settings.Now.ClearNow) * 12, 1, null));

    static IImmutableBrush Down(Color a, Color b) => new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(a, 0), new GradientStop(b, 1) } }.ToImmutable();
    static IImmutableBrush _rim = null!; static int _version = -1;
    public static ImmutablePen Rim(double strength = 1)
    {
        if (_version != Look.Version) { _version = Look.Version; _rim = Down(Color.FromArgb((byte)(Palette.Dark ? 48 : 225), 255, 255, 255), Color.FromArgb((byte)(Palette.Dark ? 16 : 95), 255, 255, 255)); }
        return new ImmutablePen(_rim, strength);
    }

    /// The color of a note's own glass on the board.
    static bool Plain(Note n) => n.Color == 0 && n.CustomHue == null;
    public static Color Tint(Note n, bool project)
    {
        if (Palette.Dark) return Plain(n) ? Palette.Fade(Colors.White, project ? 0.07 : 0.085) : Palette.Fade(Palette.Mix(Palette.Card(n), Palette.Led(n), 0.28), project ? 0.40 : 0.44);
        return Plain(n) ? Palette.Fade(Colors.White, project ? 0.42 : 0.60) : Palette.Fade(Palette.Mix(Palette.Card(n), Colors.White, project ? 0.30 : 0.36), project ? 0.58 : 0.66);
    }
    /// The color that the whole window takes on inside a project.
    public static Color Room(Note n) => n.Parent == null || Plain(n) ? Colors.Transparent : Palette.Dark ? Palette.Fade(Palette.Mix(Palette.Card(n), Colors.Black, 0.25), 0.55) : Palette.Fade(Palette.Mix(Palette.Card(n), Colors.White, 0.42), 0.62);

    /// Something on the board, in its own glass.
    public static void Slab(DrawingContext g, Rect r, double round, Color tint, double strength, bool raised, bool over, bool shadow)
    {
        if (Look.Flat)
        {
            round = Math.Min(round, Math.Min(r.Width, r.Height) / 2);
            var face = Palette.Mix(Palette.Root, Color.FromRgb(tint.R, tint.G, tint.B), tint.A / 255.0); if (over || raised) face = Palette.Mix(face, Palette.Ink, 0.05);
            if (Deep > 0 && !raised) face = Color.FromArgb(tint.A, tint.R, tint.G, tint.B);   // in a project it lies on the project's own color
            g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Fade(face, strength)), null, new RoundedRect(r, round)); return;
        }
        if (over) tint = Color.FromArgb((byte)Math.Min(255, tint.A + (Palette.Dark ? 22 : 34)), tint.R, tint.G, tint.B); tint = Palette.Fade(tint, strength); round = Math.Min(round, Math.Min(r.Width, r.Height) / 2);
        if (Look.Liquid && LiquidOperation.Works && Deep == 0 && strength > 0.5 && r.Width > 60 && Behind is { } wall)
        {
            if (shadow) Shade.Draw(g, r, round, raised ? Shade.High : Shade.Low);
            var clear = Color.FromArgb((byte)(tint.A * (Palette.Dark ? 1.02 - 0.45 * Settings.Now.ClearNow : 0.9 - 0.6 * Settings.Now.ClearNow)), tint.R, tint.G, tint.B); g.Custom(new LiquidOperation(r, round, clear, clear, 0, strength * BoardView.Through, wall)); return;
        }
        // With the desktop behind the board, a note gets a ground of its own, so that its words stay easy to read.
        if (BoardView.Solid < 1 && Deep == 0) { double a = tint.A / 255.0; tint = Palette.Fade(Palette.Mix(Palette.Root, Color.FromRgb(tint.R, tint.G, tint.B), a), BoardView.Through * Math.Clamp(strength, 0, 1)); }
        if (shadow && strength > 0.5) Shade.Draw(g, r, round, raised ? Shade.High : Shade.Low);
        g.DrawRectangle(new ImmutableSolidColorBrush(tint), strength > 0.5 ? Rim() : null, new RoundedRect(r, round));
    }
}

/// A panel over the board. In the glass look the board shines through it; otherwise it is a plain surface.
public sealed class Pane : Decorator
{
    public static readonly StyledProperty<IBrush?> BackgroundProperty = Border.BackgroundProperty.AddOwner<Pane>(), BorderBrushProperty = Border.BorderBrushProperty.AddOwner<Pane>();
    public static readonly StyledProperty<Thickness> BorderThicknessProperty = Border.BorderThicknessProperty.AddOwner<Pane>();
    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty = Border.CornerRadiusProperty.AddOwner<Pane>();
    public static readonly StyledProperty<BoxShadows> BoxShadowProperty = Border.BoxShadowProperty.AddOwner<Pane>();
    static Pane() { AffectsRender<Pane>(BackgroundProperty, BorderBrushProperty, BorderThicknessProperty, CornerRadiusProperty, BoxShadowProperty); AffectsMeasure<Pane>(BorderThicknessProperty); }
    public IBrush? Background { get => GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }
    public IBrush? BorderBrush { get => GetValue(BorderBrushProperty); set => SetValue(BorderBrushProperty, value); }
    public Thickness BorderThickness { get => GetValue(BorderThicknessProperty); set => SetValue(BorderThicknessProperty, value); }
    public CornerRadius CornerRadius { get => GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }
    public BoxShadows BoxShadow { get => GetValue(BoxShadowProperty); set => SetValue(BoxShadowProperty, value); }
    /// A window of its own has no board behind it.
    public bool Alone;
    /// It lies on a picture of its own instead of the board.
    public bool OnBackdrop;
    /// How much it hides of a film it lies on: 0 to 1, or 0 for the usual.
    public double Solid;

    protected override Size MeasureOverride(Size available) => LayoutHelper.MeasureChild(Child, available, Padding, BorderThickness);
    protected override Size ArrangeOverride(Size final) => LayoutHelper.ArrangeChild(Child, final, Padding, BorderThickness);
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Glass.Add(this); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Glass.Remove(this); }

    public override void Render(DrawingContext g)
    {
        var box = new Rect(Bounds.Size); double line = BorderThickness.Left; var edge = line > 0 && BorderBrush != null ? new Pen(BorderBrush, line) : null; var part = box.Deflate(line / 2);
        if (!Look.Glass || Background is null) { g.DrawRectangle(Background, edge, new RoundedRect(part, CornerRadius.TopLeft, CornerRadius.TopRight, CornerRadius.BottomRight, CornerRadius.BottomLeft), BoxShadow); return; }
        double round = CornerRadius.TopLeft; g.DrawRectangle(Brushes.Transparent, null, new RoundedRect(box, round)); if (!Look.Flat && BoxShadow.Count > 0) Shade.Draw(g, box, round, Shade.Panel);
        Glass.Draw(g, box, round, !Alone && !OnBackdrop, null, OnBackdrop ? Solid > 0 ? -Solid : -1 : box.Height > 90 ? Look.Liquid ? 0.18 : 0.12 : 0); if (edge != null && !Alone) g.DrawRectangle(null, edge, new RoundedRect(part, round));
    }
}

/// The ground of the board, for a small window of its own.
public sealed class Backdrop : Control
{
    public Backdrop() { ClipToBounds = true; IsHitTestVisible = false; }
    public override void Render(DrawingContext g)
    {
        var view = new Rect(Bounds.Size); double w = Math.Max(view.Width, view.Height * 1.6), h = Math.Max(view.Height, w / 1.6); var area = new Rect((view.Width - w) / 2, (view.Height - h) / 2, w, h); bool plain = Wall.IsPlain(Settings.Now.WallNow);
        if (Look.Flat) { g.FillRectangle(new ImmutableSolidColorBrush(Palette.Root), view); return; }
        if (Look.Glass || !plain) g.Custom(new WallOperation(area, Wall.Of(Settings.Now.WallNow, Palette.Dark).Image, 1)); if (Look.Glass) return;
        g.FillRectangle(new ImmutableSolidColorBrush(plain ? Palette.Root : Palette.Fade(BoardView.VeilColor, BoardView.Veil)), view);
        g.Custom(Dots.Build(view, view.Width / 2, view.Height / 2, 1, [], 1, new Point(-9999, -9999), 0));
    }
}
