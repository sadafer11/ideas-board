using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;

namespace IdeasBoard;

/// The pictures on the board: copies in the media folder, read in the background and kept in memory while in use.
public static class Pictures
{
    public static readonly string[] Types = { ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp" };
    public static bool IsPicture(string path) => Types.Contains(Path.GetExtension(path).ToLowerInvariant()) || Foreign.Is(path);

    /// Three sizes of one picture. The tiny one is always kept, so that hundreds of posters can be in view at once.
    /// The large one takes up to 25 times the room of the small one, so it is only read for a picture that is really shown that large,
    /// no larger than it is needed, and let go again some time after it was last seen.
    /// Level: what was read of it. 0 the tiny one, 1 the small one too, 2 a large one for a part of the window, 3 as large as it gets.
    sealed class Entry { public SKImage? Large, Small, Tiny; public bool Missing, Reading; public long Bytes, Used, Seen; public int Level = -1; }
    static readonly Dictionary<string, Entry> Cache = new();
    static long _bytes, _clock;
    const long Budget = 500_000_000;
    const int TinySide = 96, SmallSide = 480, PartSide = 1200, LargeSide = 2400;
    static readonly SemaphoreSlim Readers = new(3);
    public static event Action? Loaded;

    /// Pictures are still on their way from the disk.
    public static bool Reading => _reading > 0;
    static int _reading;

    /// The picture for the size (its longest side in pixels) in which it is drawn, or the best there is so far.
    /// Null while it is read for the first time; Loaded is raised when there is more.
    public static SKImage? Get(string file, double size, out bool missing)
    {
        if (!Cache.TryGetValue(file, out var e)) Cache[file] = e = new Entry();
        missing = e.Missing; e.Used = ++_clock;
        if (size <= TinySide && e.Tiny != null) return e.Tiny;
        int level = size <= TinySide ? 0 : size <= SmallSide ? 1 : size <= PartSide ? 2 : 3;
        if (level > 1) { e.Seen = Environment.TickCount64; if (!_looking && !Rest.IsEnabled) Rest.Start(); }
        if (e.Level < level && !e.Missing && !e.Reading) Start(file, e, level);
        return (level > 1 ? e.Large ?? e.Small : e.Small) ?? e.Tiny;
    }

    // ---------- letting go ----------

    static DispatcherTimer? _rest; static DispatcherTimer Rest => _rest ??= Resting(); static bool _looking;
    const int Unseen = 20_000;
    static DispatcherTimer Resting() { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Unseen / 2) }; t.Tick += (_, _) => Look_(); return t; }
    /// A board that nobody touches is not drawn, so what was not asked for may still be in view. It is drawn once more to find out.
    static void Look_()
    {
        long now = Environment.TickCount64; var all = Cache.Values.Where(Heavy).ToList(); if (all.Count == 0) { Rest.Stop(); return; } if (all.All(e => now - e.Seen < Unseen)) return;
        Rest.Stop(); _looking = true; Loaded?.Invoke();
        DispatcherTimer.RunOnce(() => { _looking = false; LetGo(now); }, TimeSpan.FromSeconds(1));
    }
    static bool Heavy(Entry e) => e.Large != null && e.Large != e.Small;
    /// Lets go of the large copies that were not seen since then. The small ones stay, so nothing is ever missing.
    static void LetGo(long since)
    {
        bool any = false; foreach (var e in Cache.Values) if (Heavy(e) && !e.Reading && e.Seen < since) { e.Large = null; e.Level = 1; _bytes -= e.Bytes; e.Bytes = Room(e.Small!); _bytes += e.Bytes; any = true; } if (any) Sweep();
    }
    static bool _sweeping;
    /// .NET does not know how large a picture is, so without this one that is let go could stay in memory for a long time.
    public static void Sweep()
    {
        if (_sweeping) return; _sweeping = true; DispatcherTimer.RunOnce(() => { _sweeping = false; GC.Collect(2, GCCollectionMode.Forced, false); }, TimeSpan.FromSeconds(1.5));
    }

    static readonly Dictionary<string, Color> Tints = new();
    /// The color a cover is known by: the strong colors in it count most.
    public static Color Tint(string file, SKImage image)
    {
        if (Tints.TryGetValue(file, out var had)) return had; using var small = new SKBitmap(16, 16); using (var c = new SKCanvas(small)) c.DrawImage(image, new SKRect(0, 0, 16, 16), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        double r = 0, g = 0, b = 0, sum = 0; foreach (var p in small.Pixels) { double top = Math.Max(p.Red, Math.Max(p.Green, p.Blue)), low = Math.Min(p.Red, Math.Min(p.Green, p.Blue)), w = 0.03 + (top - low) / 255 * (0.4 + top / 425); r += p.Red * w; g += p.Green * w; b += p.Blue * w; sum += w; }
        return Tints[file] = Color.FromRgb((byte)(r / sum), (byte)(g / sum), (byte)(b / sum));
    }
    /// From that color at the top to nothing at the bottom, quiet enough for words to stand on it.
    public static IBrush Fading(Color c, double strength = 1)
    {
        c = Palette.Mix(c, Palette.Dark ? Colors.Black : Colors.White, Palette.Dark ? 0.15 : 0.25); double a = Look.Glass ? Palette.Dark ? 0.62 : 0.5 : 0.42; a *= strength;
        return new Avalonia.Media.Immutable.ImmutableLinearGradientBrush([new(0, Palette.Fade(c, a)), new(0.45, Palette.Fade(c, a * 0.45)), new(1, Palette.Fade(c, 0))], 1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative));
    }

    /// The file has changed, or has come back.
    public static void Again(string file) { if (Cache.Remove(file, out var e)) _bytes -= e.Bytes; }

    static void Start(string file, Entry e, int level)
    {
        e.Reading = true; _reading++;
        _ = Task.Run(async () =>
        {
            await Readers.WaitAsync();
            SKImage? large = null, small = null, tiny = null; int got = level;
            try { (large, small, tiny, got) = Read(Path.Combine(Store.Media, file), level); } catch (Exception) { } finally { Readers.Release(); }
            Dispatcher.UIThread.Post(() =>
            {
                e.Reading = false; _reading--; e.Missing = tiny == null; e.Tiny ??= tiny;
                if (tiny != null) e.Level = Math.Max(e.Level, got);
                if (small != null)
                {
                    _bytes -= e.Bytes; if (large != null) e.Large = large; e.Small = large == small ? small : e.Small ?? small;
                    e.Bytes = Room(e.Small) + (e.Large == null || e.Large == e.Small ? 0 : Room(e.Large)); _bytes += e.Bytes; Trim();
                }
                Loaded?.Invoke();
            });
        });
    }

    static long Room(SKImage i) => 4L * i.Width * i.Height;
    static void Trim()
    {   // Frames still on their way to the screen may use a picture, so it is let go, never disposed here.
        if (_bytes < Budget) return;
        foreach (var e in Cache.Values.Where(e => e.Small != null).OrderBy(e => e.Used).ToList())
        {
            if (_bytes < Budget * 0.7 || e.Used > _clock - 40) break;
            e.Large = e.Small = null; e.Level = 0; _bytes -= e.Bytes; e.Bytes = 0;
        }
        Sweep();
    }

    static (SKImage?, SKImage?, SKImage, int) Read(string path, int level)
    {
        using var codec = SKCodec.Create(path) ?? throw new InvalidDataException(); int side = Math.Max(codec.Info.Width, codec.Info.Height);
        // A poster is hardly larger than the small copy would be, so there one copy does for both.
        bool one = side <= SmallSide * 1.25; if (level == 2 && side <= PartSide * 1.25) level = 3;
        using var bitmap = Upright(codec, one ? 4800 : level switch { 3 => LargeSide * 2, 2 => PartSide * 2, _ => SmallSide * 2 });
        var tiny = Shrink(bitmap, TinySide); if (level == 0) return (null, null, tiny, 0); if (one) { var all = Shrink(bitmap, LargeSide); return (all, all, tiny, 3); }
        return (level == 1 ? null : Shrink(bitmap, level == 2 ? PartSide : LargeSide), Shrink(bitmap, SmallSide), tiny, level);
    }

    /// All of a picture, to look at closely, and the size it really has.
    public static (SKImage Image, double W, double H) Whole(string path)
    {
        if (Foreign.Is(path)) { using var read = Foreign.Read(path, 8000); return (Shrink(read, 8000), read.Width, read.Height); }
        using var codec = SKCodec.Create(path) ?? throw new InvalidDataException(); bool turned = (int)codec.EncodedOrigin >= 5; var i = codec.Info;
        using var bitmap = Upright(codec, 8000); return (Shrink(bitmap, 8000), turned ? i.Height : i.Width, turned ? i.Width : i.Height);
    }

    static SKBitmap Upright(SKCodec codec, float most = 4800f)
    {
        // Very large photos are read at a reduced size where the format allows it.
        var info = codec.Info; float want = Math.Min(1, most / Math.Max(info.Width, info.Height));
        var size = codec.GetScaledDimensions(want);
        var raw = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        var got = codec.GetPixels(raw.Info, raw.GetPixels());
        if (got is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) { raw.Dispose(); throw new InvalidDataException(); }
        var o = codec.EncodedOrigin;
        if (o == SKEncodedOrigin.TopLeft) return raw;
        bool turned = (int)o >= 5; int w = raw.Width, h = raw.Height;
        var up = new SKBitmap(new SKImageInfo(turned ? h : w, turned ? w : h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var c = new SKCanvas(up);
        c.SetMatrix(o switch
        {   // As in the EXIF standard: where the stored picture has to go to stand upright.
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            _ => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        });
        c.DrawBitmap(raw, 0, 0); raw.Dispose();
        return up;
    }

    static SKImage Shrink(SKBitmap b, int most)
    {
        double f = Math.Min(1, most / (double)Math.Max(b.Width, b.Height));
        if (f == 1) return SKImage.FromBitmap(b);
        using var s = b.Resize(new SKImageInfo(Math.Max(1, (int)(b.Width * f)), Math.Max(1, (int)(b.Height * f)), SKColorType.Bgra8888, SKAlphaType.Premul), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return SKImage.FromBitmap(s);
    }

    /// Copies a picture into the media folder. Null when it cannot be read as a picture.
    public static (string File, double W, double H)? Import(string path)
    {
        try { if (Foreign.Is(path)) { var (bytes, type) = Foreign.Plain(path); return Import(new MemoryStream(bytes), Path.GetFileNameWithoutExtension(path), type); } using var s = File.OpenRead(path); return Import(s, Path.GetFileNameWithoutExtension(path), Path.GetExtension(path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OutOfMemoryException) { return null; }
    }

    public static (string File, double W, double H)? Import(Stream from, string name, string type)
    {
        Directory.CreateDirectory(Store.Media);
        var plain = new string(name.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').Take(40).ToArray()).Trim('-');
        var file = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}{(plain == "" ? "" : "-" + plain)}{type.ToLowerInvariant()}";
        var full = Path.Combine(Store.Media, file);
        try
        {
            using (var to = File.Create(full)) from.CopyTo(to);
            using var codec = SKCodec.Create(full);
            if (codec is { Info: { Width: > 0, Height: > 0 } i })
            {
                bool turned = (int)codec.EncodedOrigin >= 5;
                return (file, turned ? i.Height : i.Width, turned ? i.Width : i.Height);
            }
        }
        catch (IOException) { }
        try { File.Delete(full); } catch (IOException) { }
        return null;
    }
}

/// One picture: "full" is where the whole of it goes, "window" the part that shows, with rounded corners.
sealed class PictureOperation(SKImage image, Rect full, Rect window, double corner, double color, double opacity) : ICustomDrawOperation
{
    // Read when it is made: drawing happens later, on another thread.
    readonly double color = Palette.Dull ? 0 : color;
    public Rect Bounds => window.Inflate(1);
    public bool HitTest(Point p) => false;
    public bool Equals(ICustomDrawOperation? other) => false;
    public void Dispose() { }
    static SKRect R(Rect r) => new((float)r.X, (float)r.Y, (float)r.Right, (float)r.Bottom);

    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return;
        using var lease = feature.Lease();
        var c = lease.SkCanvas; float s = (float)color, t = 1 - s;
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.White.WithAlpha((byte)(255 * Math.Clamp(opacity * lease.CurrentOpacity, 0, 1))) };
        using var grey = s >= 0.999f ? null : SKColorFilter.CreateColorMatrix([
            s + t * .213f, t * .715f, t * .072f, 0, 0,  t * .213f, s + t * .715f, t * .072f, 0, 0,  t * .213f, t * .715f, s + t * .072f, 0, 0,  0, 0, 0, 1, 0]);
        paint.ColorFilter = grey;
        using var shape = new SKRoundRect(R(window), (float)corner);
        c.Save(); c.ClipRoundRect(shape, SKClipOperation.Intersect, true);
        c.DrawImage(image, R(full), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);
        c.Restore();
    }
}
