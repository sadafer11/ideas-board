using System.Text.Json;
using System.Text.Json.Serialization;

namespace IdeasBoard;

public sealed class TrashItem
{
    public DateTimeOffset At { get; set; }
    public string Where { get; set; } = "";
    public string BoardId { get; set; } = "";
    public Note Note { get; set; } = new();
}

public sealed class TrashFile { public List<TrashItem> Items { get; set; } = new(); }

[JsonSourceGenerationOptions(WriteIndented = false, MaxDepth = 4000, UseStringEnumConverter = true)]
[JsonSerializable(typeof(TrashFile))]
public partial class TrashJson : JsonSerializerContext { }

/// Deleted notes with everything that was in them, in trash.json, until the trash is emptied.
public static class Trash
{
    static string FilePath => Path.Combine(Boards.Folder, "trash.json");
    static TrashFile _file = new(); static bool _changed;

    public static void Load()
    {
        _file = new(); _changed = false;
        if (!File.Exists(FilePath)) return;
        try { _file = JsonSerializer.Deserialize(File.ReadAllText(FilePath), TrashJson.Default.TrashFile) ?? new(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {   // Kept beside it, so that nothing in it is lost for good.
            try { File.Copy(FilePath, FilePath + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unreadable", true); } catch (IOException) { }
        }
    }

    public static void Add(Note n, string? where = null)
    {
        // A copy, because undo and later changes must not reach what is in the trash.
        var copy = JsonSerializer.Deserialize(JsonSerializer.Serialize(n, BoardJson.Default.Note), BoardJson.Default.Note)!;
        _file.Items.RemoveAll(i => i.Note.Id == n.Id);
        _file.Items.Add(new TrashItem { At = DateTimeOffset.Now, Where = where ?? Search.PathOf(n.Parent), BoardId = n.Parent?.Id ?? "", Note = copy }); _changed = true;
    }

    /// Newest first. A note that undo brought back is not in the trash.
    public static List<TrashItem> List(Note root)
    {
        var there = new HashSet<string>(); void Walk(Note n) { there.Add(n.Id); foreach (var c in n.Own) Walk(c); } Walk(root);
        return _file.Items.Where(i => !there.Contains(i.Note.Id)).OrderByDescending(i => i.At).ToList();
    }

    public static void Remove(TrashItem i) { _file.Items.Remove(i); _changed = true; }
    public static void Forget(string id) { if (_file.Items.RemoveAll(i => i.Note.Id == id) > 0) _changed = true; }
    public static void Empty() { _file.Items.Clear(); _changed = true; }

    public static void Save()
    {
        if (!_changed) return;
        Directory.CreateDirectory(Boards.Folder);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_file, TrashJson.Default.TrashFile)); File.Move(tmp, FilePath, true);
        _changed = false;
    }
}
