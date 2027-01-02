using System.IO.Compression;
using System.Text.Json;

namespace IdeasBoard;

/// The whole board as it was before a change, for Undo. Notes are mostly the same words again and again, so packed they take a small part
/// of the memory. Packing happens beside the app's own work, so that a change never waits for it.
public sealed class Snap
{
    volatile Held _held; sealed record Held(byte[] Data, bool Packed);
    public long Size => _held.Data.Length; public bool Packed => _held.Packed;
    public Snap(Note root, BoardJson how)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(root, how.Note); _held = new(plain, false);
        _ = Task.Run(() => { using var into = new MemoryStream(); using (var pack = new DeflateStream(into, CompressionLevel.Fastest, true)) pack.Write(plain); _held = new(into.ToArray(), true); });
    }
    public Note Read()
    {
        var h = _held; if (!h.Packed) return JsonSerializer.Deserialize(h.Data, BoardJson.Default.Note)!;
        using var from = new DeflateStream(new MemoryStream(h.Data), CompressionMode.Decompress); return JsonSerializer.Deserialize(from, BoardJson.Default.Note)!;
    }
}
