using System.Security.Cryptography;
using System.Text;

namespace IdeasBoard;

/// A text file as it lies on the PC: its words, and how they are written there, so that it is saved in the same way.
public sealed record WrittenFile(string Text, Encoding How, bool Sign)
{
    public const long Most = 30_000_000;
    static Encoding Old { get { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); return Encoding.GetEncoding(1252); } }

    /// null when it is no text at all.
    public static WrittenFile? From(byte[] b)
    {
        foreach (var (mark, how) in new (byte[], Encoding)[] { ([0xEF, 0xBB, 0xBF], new UTF8Encoding(false)), ([0xFF, 0xFE], new UnicodeEncoding(false, false)), ([0xFE, 0xFF], new UnicodeEncoding(true, false)) })
            if (b.AsSpan().StartsWith(mark)) return new(how.GetString(b, mark.Length, b.Length - mark.Length), how, true);
        if (b.AsSpan(0, Math.Min(b.Length, 200_000)).Contains((byte)0)) return null;
        try { return new(new UTF8Encoding(false, true).GetString(b), new UTF8Encoding(false), false); } catch (DecoderFallbackException) { return new(Old.GetString(b), Old, false); }
    }
    public static WrittenFile? Read(string path) { var f = new FileInfo(path); if (f.Length > Most) throw new Reader.Cannot("This file is very large, so it opened in its own program."); using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var b = new byte[s.Length]; int n = s.ReadAtLeast(b, b.Length, false); return From(n == b.Length ? b : b[..n]); }

    /// Letters that the old way of writing does not have make it a file of today.
    public byte[] Bytes()
    {
        var how = How; if (how.CodePage == 1252 && how.GetString(how.GetBytes(Text)) != Text) how = new UTF8Encoding(false); var body = how.GetBytes(Text); if (!Sign) return body;
        byte[] mark = how.CodePage switch { 1200 => [0xFF, 0xFE], 1201 => [0xFE, 0xFF], _ => [0xEF, 0xBB, 0xBF] }; return [.. mark, .. body];
    }
    /// A full drive: then the old file is not touched at all.
    static bool Full(Exception e) => (e.HResult & 0xFFFF) is 112 or 39 or 28;
    /// The old file stays until all of the new one is on the disk.
    public void Save(string path)
    {
        if (File.ResolveLinkTarget(path, true) is { } real) path = real.FullName; var bytes = Bytes(); var part = Path.Combine(Path.GetDirectoryName(path)!, "~" + Guid.NewGuid().ToString("N")[..10] + ".tmp");
        try
        {
            if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly)) throw new UnauthorizedAccessException("The file may only be read.");
            bool whole = false; try { using (var s = new FileStream(part, FileMode.CreateNew)) { s.Write(bytes); s.Flush(true); } if (File.Exists(path)) File.Replace(part, path, null); else File.Move(part, path); whole = true; }
            // Some folders let one change a file but not make another one.
            catch (Exception e) when ((e is IOException or UnauthorizedAccessException or PlatformNotSupportedException) && !Full(e)) { }
            if (!whole) { PutAside(path, Text); using var s = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read); s.Write(bytes); s.Flush(true); }
        }
        finally { try { if (File.Exists(part)) File.Delete(part); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    // ---------- what was written and not saved ----------

    static string Aside(string path) => Path.Combine(Store.Folder, "drafts", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToLowerInvariant())))[..32] + ".txt");
    public static void PutAside(string path, string text) { try { Directory.CreateDirectory(Path.GetDirectoryName(Aside(path))!); File.WriteAllText(Aside(path), text); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ProblemLog.Add("draft", e); } }
    public static string? PutAside(string path) { try { return File.Exists(Aside(path)) ? File.ReadAllText(Aside(path)) : null; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; } }
    public static void Forget(string path) { try { File.Delete(Aside(path)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
}
