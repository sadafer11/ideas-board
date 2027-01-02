using System.Text.Json;

namespace IdeasBoard;

/// The boards that are not open, for what looks at all of them: the calendar, the Today page and the search. They are read when that is asked for, and only what changed is read again.
public static class Across
{
    sealed record Held(DateTime Written, BoardFile File);
    static readonly Dictionary<string, Held> Known = [];
    static string FileOf(BoardEntry b) => Path.Combine(Boards.FolderFor(b), "board.json");
    static DateTime Written(BoardEntry b) { try { return File.GetLastWriteTimeUtc(FileOf(b)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return default; } }
    static List<BoardEntry> Others => Boards.All.Where(b => b != Boards.Open).ToList();

    /// What was read of the other boards so far.
    public static List<Note> Roots() => Others.Select(b => Known.GetValueOrDefault(b.Id)?.File.Root).OfType<Note>().ToList();
    /// The board a note lies on, or null when that is the open one.
    public static BoardEntry? BoardOf(Note n)
    {
        while (n.Parent != null) n = n.Parent;
        foreach (var b in Others) if (Known.TryGetValue(b.Id, out var k) && k.File.Root == n) return b; return null;
    }

    static Task<bool>? _reading;
    /// Reads what changed since the last time. False when there was nothing new.
    public static async Task<bool> Read()
    {
        if (_reading is { } busy) await busy;
        var old = Others.Where(b => !Known.TryGetValue(b.Id, out var k) || k.Written != Written(b)).ToList(); if (old.Count == 0) return false;
        _reading = Read(old); try { return await _reading; } finally { _reading = null; }
    }
    static async Task<bool> Read(List<BoardEntry> old)
    {
        var got = await Task.Run(() => old.Select(b => (b.Id, At: Written(b), File: Store.Read(b))).ToList());
        foreach (var (id, at, file) in got) if (file != null) Known[id] = new(at, file); return got.Any(g => g.File != null);
    }
    /// What is due was worked out for other add-ins than are on now.
    public static void Again() => Days.Clear();
    /// Nothing looks at all boards any more.
    public static void Forget() => Known.Clear();

    /// Changes one thing on a board that is not open and saves it. Returns what takes that back, or null when it could not be done.
    public static Action? Change(BoardEntry b, string id, Action<Note> act, string what = "edited", string? item = null)
    {
        try
        {
            if (Store.Read(b) is not { } file || file.Root.Find(id) is not { } n) return null; var before = File.ReadAllBytes(FileOf(b)); act(n); n.Modified = DateTimeOffset.Now; Store.Write(file, Boards.FolderFor(b)); var then = Written(b); Activity.AddTo(b, what, n, item);
            return () => { try { if (b != Boards.Open && Written(b) == then) File.WriteAllBytes(FileOf(b), before); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    // ---------- only what is due, for the reminders ----------

    static readonly Dictionary<string, (DateTime Written, List<Due> All)> Days = [];
    /// What is still to do on the other boards. The boards themselves are not kept for it.
    public static IEnumerable<(BoardEntry Board, Due Due)> Due()
    {
        foreach (var b in Others)
        {
            var at = Written(b); if (!Days.TryGetValue(b.Id, out var k) || k.Written != at) { if (Store.Read(b)?.Root is not { } root) continue; Days[b.Id] = k = (at, Dues.All(root).Where(d => !d.Done).Select(d => new Due(new Note { Title = d.Name }, null, d.On, false, d.At, d.Again)).ToList()); }
            foreach (var d in k.All) yield return (b, d);
        }
    }
}
