using System.Runtime.InteropServices;
using ImageMagick;
using SkiaSharp;

namespace IdeasBoard;

/// Pictures that the drawing part of the app cannot read by itself: photos of an iPhone, drawings made of lines, scans, and files of Photoshop.
/// The large part that reads them is only loaded with the first such picture.
public static class Foreign
{
    public static readonly string[] Types = [".heic", ".heif", ".svg", ".tif", ".tiff", ".psd"];
    public static bool Is(string path) => Types.Contains(Path.GetExtension(path).ToLowerInvariant());
    /// Someone goes on working in this file, so the board shows the file and no copy of it.
    public static bool Works(string path) => Path.GetExtension(path).Equals(".psd", StringComparison.OrdinalIgnoreCase);

    const long MostBytes = 1_000_000_000, MostText = 40_000_000;
    /// The whole picture, upright, in the usual colors, and no larger than this.
    public static SKBitmap Read(string path, int most)
    {
        var type = Path.GetExtension(path).ToLowerInvariant(); var f = new FileInfo(path); if (!f.Exists || f.Length == 0 || f.Length > (type == ".svg" ? MostText : MostBytes)) throw new InvalidDataException();
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        try { return type == ".svg" ? Lines(file, most) : Dots(file, type, most); }
        // Each of these formats can be broken in a hundred ways, and its reader has its own word for each.
        catch (Exception e) when (e is not (OutOfMemoryException or InvalidDataException)) { throw new InvalidDataException(e.Message, e); }
    }

    static bool _set;
    static SKBitmap Dots(Stream file, string type, int most)
    {
        if (!_set) { _set = true; ResourceLimits.Memory = 1_500_000_000; ResourceLimits.Disk = 4_000_000_000; ResourceLimits.Width = ResourceLimits.Height = 40_000; ResourceLimits.Thread = (ulong)Math.Clamp(Environment.ProcessorCount / 2, 1, 4); }
        // The kind is told, never guessed, so that a file can not pose as something else.
        var how = new MagickReadSettings { Format = type switch { ".psd" => MagickFormat.Psd, ".tif" or ".tiff" => MagickFormat.Tiff, _ => MagickFormat.Heic }, FrameIndex = 0, FrameCount = 1 };
        using var image = new MagickImage(); image.Warning += (_, _) => { }; image.Read(file, how); image.AutoOrient();
        if (image.GetColorProfile() != null) image.TransformColorSpace(ColorProfiles.SRGB); else if (image.ColorSpace is not (ColorSpace.sRGB or ColorSpace.Gray)) image.ColorSpace = ColorSpace.sRGB;
        if (Math.Max(image.Width, image.Height) > most) image.Resize(new MagickGeometry((uint)most, (uint)most));
        bool clear = image.HasAlpha; int w = (int)image.Width, h = (int)image.Height; using var all = image.GetPixelsUnsafe(); var dots = all.ToByteArray(PixelMapping.BGRA) ?? throw new InvalidDataException();
        using var plain = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, clear ? SKAlphaType.Unpremul : SKAlphaType.Opaque)); if (dots.Length != plain.ByteCount) throw new InvalidDataException(); Marshal.Copy(dots, 0, plain.GetPixels(), dots.Length);
        var done = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, clear ? SKAlphaType.Premul : SKAlphaType.Opaque)); if (!plain.CopyTo(done)) { using var c = new SKCanvas(done); c.Clear(); c.DrawBitmap(plain, 0, 0); } return Same(done, clear);
    }
    static SKBitmap Same(SKBitmap b, bool clear)
    {
        if (b.Info.AlphaType == (clear ? SKAlphaType.Premul : SKAlphaType.Opaque) && b.ColorType == SKColorType.Bgra8888) return b;
        var to = new SKBitmap(new SKImageInfo(b.Width, b.Height, SKColorType.Bgra8888, clear ? SKAlphaType.Premul : SKAlphaType.Opaque)); using (var c = new SKCanvas(to)) { c.Clear(); c.DrawBitmap(b, 0, 0); } b.Dispose(); return to;
    }

    /// How large a drawing made of lines gets: it is sharp in any size, so it is drawn with room to look closer.
    const int Drawn = 2400;
    static SKBitmap Lines(Stream file, int most)
    {
        // It is a picture and nothing else: it loads nothing from elsewhere and runs nothing.
        Svg.SvgDocument.DisableDtdProcessing = true; Svg.SvgDocument.ResolveExternalImages = Svg.SvgDocument.ResolveExternalElements = Svg.SvgDocument.ResolveExternalXmlEntites = Svg.ExternalType.None;
        using var svg = new Svg.Skia.SKSvg(); svg.Settings.EnableJavaScript = svg.Settings.EnableExternalJavaScript = false; var picture = svg.Load(file); if (picture == null || picture.CullRect is not { Width: > 0, Height: > 0 } r || !float.IsFinite(r.Width * r.Height)) throw new InvalidDataException();
        float k = Math.Min(most, Drawn) / Math.Max(r.Width, r.Height); var to = new SKBitmap(new SKImageInfo(Math.Max(1, (int)Math.Round(r.Width * k)), Math.Max(1, (int)Math.Round(r.Height * k)), SKColorType.Bgra8888, SKAlphaType.Premul));
        using var c = new SKCanvas(to); c.Clear(); c.Scale(k); c.Translate(-r.Left, -r.Top); c.DrawPicture(picture); return to;
    }

    /// As a file that everything can read: a photo stays small, and what can be looked through stays so.
    public static (byte[] Bytes, string Type) Plain(string path, int most = 8000)
    {
        using var b = Read(path, most); bool clear = b.AlphaType != SKAlphaType.Opaque; using var data = b.Encode(clear ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg, 93) ?? throw new InvalidDataException(); return (data.ToArray(), clear ? ".png" : ".jpg");
    }
}
