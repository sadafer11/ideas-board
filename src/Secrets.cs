using System.Runtime.InteropServices;
using System.Text;

namespace IdeasBoard;

/// Keys the person pasted, in their own file. On Windows only this Windows user can read them.
public static class Secrets
{
    static string PathOf(string name) => Path.Combine(Store.Folder, name + ".key");

    public static bool Has(string name) => File.Exists(PathOf(name));
    public static string? Read(string name)
    {
        try
        {
            if (!File.Exists(PathOf(name))) return null;
            var data = File.ReadAllBytes(PathOf(name));
            if (OperatingSystem.IsWindows()) data = Protect(data, false) ?? [];
            return data.Length == 0 ? null : Encoding.UTF8.GetString(data);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// False when it could not be kept. Null removes it.
    public static bool Write(string name, string? value)
    {
        try
        {
            if (value == null) { File.Delete(PathOf(name)); return true; }
            var data = Encoding.UTF8.GetBytes(value);
            if (OperatingSystem.IsWindows()) { if (Protect(data, true) is not { } hidden) return false; data = hidden; }
            Directory.CreateDirectory(Store.Folder); File.WriteAllBytes(PathOf(name), data);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(PathOf(name), UnixFileMode.UserRead | UnixFileMode.UserWrite);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    [StructLayout(LayoutKind.Sequential)] struct Blob { public int Size; public nint Data; }
    [DllImport("crypt32.dll", CharSet = CharSet.Unicode)] static extern bool CryptProtectData(ref Blob from, string? about, nint salt, nint none, nint prompt, int flags, out Blob to);
    [DllImport("crypt32.dll")] static extern bool CryptUnprotectData(ref Blob from, nint about, nint salt, nint none, nint prompt, int flags, out Blob to);
    [DllImport("kernel32.dll")] static extern nint LocalFree(nint p);

    static byte[]? Protect(byte[] data, bool hide)
    {
        var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var from = new Blob { Size = data.Length, Data = pin.AddrOfPinnedObject() };
            if (!(hide ? CryptProtectData(ref from, null, 0, 0, 0, 1, out var to) : CryptUnprotectData(ref from, 0, 0, 0, 0, 1, out to))) return null;
            var got = new byte[to.Size]; Marshal.Copy(to.Data, got, 0, got.Length); LocalFree(to.Data);
            return got;
        }
        finally { pin.Free(); }
    }
}
