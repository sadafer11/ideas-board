using SkiaSharp;

namespace IdeasBoard;

/// Small pictures for the cards of files that Windows has none for: a 3D model, and the first page that some Office files carry with them.
public static class Previews
{
    public static bool Knows(string path) => Playable.OfType(Path.GetExtension(path)) is Playable.Solid or Playable.Word or Playable.Sheet or Playable.Slides && !path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase);
    public static (string File, double W, double H)? Of(string path)
    {
        try
        {
            if (Playable.OfType(Path.GetExtension(path)) == Playable.Solid)
            {
                if (new FileInfo(path).Length > 60_000_000) return null; var still = new SolidPicture(SolidFile.Read(path)).Still(512, SolidPicture.Usual); using (still) { using var data = still.Encode(SKEncodedImageFormat.Png, 100); using var s = data.AsStream(); return Pictures.Import(s, "preview", ".png"); }
            }
            using var pack = new OfficePack(path); return pack.Bytes("docProps/thumbnail.jpeg", 20_000_000) is { } b && Says(b) ? Pictures.Import(new MemoryStream(b), "preview", ".jpg") : null;
        }
        catch (Exception e) when (Reader.IsFileTrouble(e)) { return null; }
    }
    /// Some programs put an empty page there.
    static bool Says(byte[] picture) { using var b = SKBitmap.Decode(picture); if (b == null) return false; var first = b.GetPixel(0, 0); for (int y = 0; y < b.Height; y += 2) for (int x = 0; x < b.Width; x += 2) { var p = b.GetPixel(x, y); if (Math.Abs(p.Red - first.Red) + Math.Abs(p.Green - first.Green) + Math.Abs(p.Blue - first.Blue) > 40) return true; } return false; }
}
