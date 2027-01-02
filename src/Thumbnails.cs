using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SkiaSharp;

namespace IdeasBoard;

/// The preview Windows itself has of a file: a frame of a video, the cover of a song, the first page of a document.
public static class Thumbnails
{
    /// Puts the preview in the media folder. Null when Windows has none, and on other systems.
    public static Task<(string File, double W, double H)?> Of(string path, int size = 1024) => Ask(() => OperatingSystem.IsWindows() ? Make(path, size) : null);

    /// The preview of Windows, or else one the app makes itself.
    public static async Task<(string File, double W, double H)?> Any(string path, int size = 1024) => await Of(path, size) ?? await Task.Run(() => Small(path));

    /// Icons start with this, so that they are not cut to fill a cover.
    public const string IconMark = "icon-";
    static readonly string[] Own = [".exe", ".lnk", ".ico", ".url", ".appref-ms"];
    /// The icon Windows shows for a file. Programs and shortcuts have one of their own, everything else one for its kind. here: the file may be looked into.
    public static Task<(string File, double W, double H)?> Icon(string path, bool here)
    {
        var type = Path.GetExtension(path).ToLowerInvariant(); bool own = Own.Contains(type); if (own && !here) return Task.FromResult<(string, double, double)?>(null);
        var key = own ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToLowerInvariant())))[..16].ToLowerInvariant() : type.Length is > 1 and < 14 && type[1..].All(char.IsAsciiLetterOrDigit) ? type[1..] : "none";
        var name = IconMark + (own ? "own-" : "") + key + ".png"; var file = Path.Combine(Store.Media, name);
        return File.Exists(file) ? Task.FromResult<(string, double, double)?>((name, 256, 256)) : Ask(() => OperatingSystem.IsWindows() ? Newer(path, name, file) ?? Older(path, here, name, file) : null);
    }

    /// A picture made smaller by the app itself, where Windows has no preview.
    public static (string File, double W, double H)? Small(string path)
    {
        try
        {
            if (Previews.Knows(path)) return Previews.Of(path); if (!Pictures.IsPicture(path)) return null; using var whole = Foreign.Is(path) ? new FileInfo(path).Length > 300_000_000 ? null : Foreign.Read(path, 1024) : Plain(path); if (whole == null) return null; double f = Math.Min(1, 512.0 / Math.Max(whole.Width, whole.Height));
            using var small = f == 1 ? whole.Copy() : whole.Resize(new SKImageInfo(Math.Max(1, (int)(whole.Width * f)), Math.Max(1, (int)(whole.Height * f))), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)); if (small == null) return null;
            bool clear = small.AlphaType != SKAlphaType.Opaque; using var data = small.Encode(clear ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg, 88); using var s = data.AsStream(); return Pictures.Import(s, "preview", clear ? ".png" : ".jpg");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException or OutOfMemoryException) { return null; }
    }

    static SKBitmap? Plain(string path)
    {
        if (new FileInfo(path).Length > 60_000_000) return null; using var codec = SKCodec.Create(path); return codec == null || (long)codec.Info.Width * codec.Info.Height > 80_000_000 ? null : SKBitmap.Decode(codec);
    }

    static Task<(string File, double W, double H)?> Ask(Func<(string, double, double)?> make)
    {
        var done = new TaskCompletionSource<(string, double, double)?>();
        if (!OperatingSystem.IsWindows()) { done.SetResult(null); return done.Task; }
        // The parts of Windows that make previews expect a thread of this kind.
        var t = new Thread(() =>
        {
            try { done.SetResult(make()); }
            catch (Exception) { done.SetResult(null); }   // a preview is a bonus: any trouble in another program's preview maker just means none
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start();
        return done.Task;
    }

    [SupportedOSPlatform("windows")]
    static (string, double, double)? Make(string path, int size)
    {
        var id = typeof(IShellItemImageFactory).GUID;
        SHCreateItemFromParsingName(path, 0, ref id, out var item);
        const int biggerIsFine = 1, onlyPreview = 8;   // no plain file icons
        if (item.GetImage(new Size { W = size, H = size }, biggerIsFine | onlyPreview, out nint bitmap) != 0 || bitmap == 0) return null;
        nint dc = 0;
        try
        {
            if (GetObject(bitmap, Marshal.SizeOf<Bitmap>(), out var b) == 0 || b.Width <= 0 || b.Height == 0 || b.Width > 8000 || Math.Abs(b.Height) > 8000) return null;
            int w = b.Width, h = Math.Abs(b.Height);
            using var into = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque));
            var head = new Header { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
            dc = CreateCompatibleDC(0);
            if (GetDIBits(dc, bitmap, 0, (uint)h, into.GetPixels(), ref head, 0) == 0 || Math.Max(w, h) < 48) return null;
            using var data = into.Encode(SKEncodedImageFormat.Jpeg, 90); using var s = data.AsStream();
            return Pictures.Import(s, "preview", ".jpg");
        }
        finally { DeleteObject(bitmap); if (dc != 0) DeleteDC(dc); Marshal.ReleaseComObject(item); }
    }

    [SupportedOSPlatform("windows")]
    static (string, double, double)? Newer(string path, string name, string file)
    {
        try { return MakeIcon(path, name, file); } catch (Exception e) when (e is COMException or InvalidCastException or IOException or UnauthorizedAccessException or ArgumentException or NotImplementedException) { return null; }
    }

    /// The older way to ask for an icon, up to 48 dots wide, for when the newer one has none.
    [SupportedOSPlatform("windows")]
    static (string, double, double)? Older(string path, bool here, string name, string file)
    {
        const uint place = 0x4000, icon = 0x100, byNameOnly = 0x10; var info = new FileInfoW();
        if (SHGetFileInfo(path, 0x80, ref info, (uint)Marshal.SizeOf<FileInfoW>(), place | icon | (here ? 0 : byNameOnly)) == 0) return null;
        nint big = 0, dc = 0; IconInfo parts = default;
        try
        {
            var id = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"); const int extraLarge = 2;
            if (SHGetImageList(extraLarge, ref id, out nint list) == 0 && list != 0) big = ImageList_GetIcon(list, info.Index, 1);
            if (!GetIconInfo(big != 0 ? big : info.Icon, out parts) || parts.Color == 0 || GetObject(parts.Color, Marshal.SizeOf<Bitmap>(), out var b) == 0 || b.Width is <= 0 or > 1024 || b.Height is <= 0 or > 1024) return null;
            int w = b.Width, h = b.Height; dc = CreateCompatibleDC(0); var dots = new byte[w * h * 4]; var mask = new byte[w * h * 4]; Header Head() => new() { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
            var head = Head(); if (GetDIBits(dc, parts.Color, 0, (uint)h, dots, ref head, 0) == 0) return null;
            bool clear = false; for (int i = 3; i < dots.Length; i += 4) clear |= dots[i] != 0;
            if (!clear) { head = Head(); if (GetDIBits(dc, parts.Mask, 0, (uint)h, mask, ref head, 0) == 0) return null; for (int i = 0; i < dots.Length; i += 4) dots[i + 3] = mask[i] == 0 ? (byte)255 : (byte)0; }
            using var into = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Unpremul)); Marshal.Copy(dots, 0, into.GetPixels(), dots.Length);
            Directory.CreateDirectory(Store.Media); using var data = into.Encode(SKEncodedImageFormat.Png, 100); var tmp = file + ".tmp"; File.WriteAllBytes(tmp, data.ToArray()); File.Move(tmp, file, true); return (name, w, h);
        }
        finally { if (parts.Color != 0) DeleteObject(parts.Color); if (parts.Mask != 0) DeleteObject(parts.Mask); if (big != 0) DestroyIcon(big); if (info.Icon != 0) DestroyIcon(info.Icon); if (dc != 0) DeleteDC(dc); }
    }

    [SupportedOSPlatform("windows")]
    static (string, double, double)? MakeIcon(string path, string name, string file)
    {
        var id = typeof(IShellItemImageFactory).GUID; SHCreateItemFromParsingName(path, 0, ref id, out var item); const int biggerIsFine = 1, onlyIcon = 4; nint bitmap = 0, dc = 0;
        try
        {
            if (item.GetImage(new Size { W = 256, H = 256 }, biggerIsFine | onlyIcon, out bitmap) != 0 || bitmap == 0) return null;
            if (GetObject(bitmap, Marshal.SizeOf<Bitmap>(), out var b) == 0 || b.Width is <= 0 or > 1024 || Math.Abs(b.Height) is 0 or > 1024) return null; int w = b.Width, h = Math.Abs(b.Height);
            using var into = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul)); var head = new Header { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 }; dc = CreateCompatibleDC(0);
            if (GetDIBits(dc, bitmap, 0, (uint)h, into.GetPixels(), ref head, 0) == 0) return null; if (into.Bytes.Where((_, i) => i % 4 == 3).All(a => a == 0)) return null;
            Directory.CreateDirectory(Store.Media); using var data = into.Encode(SKEncodedImageFormat.Png, 100); var tmp = file + ".tmp"; File.WriteAllBytes(tmp, data.ToArray()); File.Move(tmp, file, true); return (name, w, h);
        }
        finally { if (bitmap != 0) DeleteObject(bitmap); if (dc != 0) DeleteDC(dc); Marshal.ReleaseComObject(item); }
    }

    [StructLayout(LayoutKind.Sequential)] struct Size { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] struct Bitmap { public int Type, Width, Height, WidthBytes; public ushort Planes, Bits; public nint Data; }
    [StructLayout(LayoutKind.Sequential)] struct Header { public int Size, Width, Height; public short Planes, Bits; public int Compression, SizeImage, Px, Py, Used, Important; public int Room1, Room2, Room3, Room4; }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(Size size, int flags, out nint bitmap); }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, nint context, ref Guid id, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] static extern int GetObject(nint h, int size, out Bitmap b);
    [DllImport("gdi32.dll")] static extern int GetDIBits(nint dc, nint bitmap, uint start, uint lines, nint bits, ref Header head, uint use);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileInfoW { public nint Icon; public int Index; public uint Attributes; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type; }
    [StructLayout(LayoutKind.Sequential)] struct IconInfo { public int IsIcon, X, Y; public nint Mask, Color; }
    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW", CharSet = CharSet.Unicode)] static extern nint SHGetFileInfo(string path, uint attributes, ref FileInfoW info, uint size, uint flags);
    [DllImport("shell32.dll")] static extern int SHGetImageList(int which, ref Guid id, out nint list);
    [DllImport("comctl32.dll")] static extern nint ImageList_GetIcon(nint list, int index, uint flags);
    [DllImport("user32.dll")] static extern bool GetIconInfo(nint icon, out IconInfo info);
    [DllImport("user32.dll")] static extern bool DestroyIcon(nint icon);
    [DllImport("gdi32.dll")] static extern int GetDIBits(nint dc, nint bitmap, uint start, uint lines, byte[] bits, ref Header head, uint use);
}
