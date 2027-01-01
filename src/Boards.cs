using System.Text.Json;
using System.Text.Json.Serialization;

namespace IdeasBoard;

public sealed class BoardEntry { public string Id { get; set; } = ""; public string Name { get; set; } = "Main board"; }
public sealed class BoardList { public string Open { get; set; } = ""; public List<BoardEntry> Boards { get; set; } = new(); }

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(BoardList))]
public partial class BoardListJson : JsonSerializerContext { }

/// The boards there are. The first one lies in the data folder itself, as it always did; each other one has a folder
/// of its own with its notes, its log and its trash. Settings, templates, pictures and films are shared by all.
public static class Boards
{
    static string FilePath => Path.Combine(Store.Folder, "boards.json");
    static BoardList _list = new();
    public static IReadOnlyList<BoardEntry> All => _list.Boards;
    public static BoardEntry Open => _list.Boards.First(b => b.Id == _list.Open);
    /// Where the open board keeps its files.
    public static string Folder => FolderOf(_list.Open);
    static string FolderOf(string id) => id == "" ? Store.Folder : Path.Combine(Store.Folder, "boards", id);

    public static void Load()
    {
        _list = new();
        if (File.Exists(FilePath))
            try { _list = JsonSerializer.Deserialize(File.ReadAllText(FilePath), BoardListJson.Default.BoardList) ?? new(); }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
            { try { File.Copy(FilePath, FilePath + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unreadable", true); } catch (IOException) { } }
        // Ids are also folder names, so nothing else is accepted.
        _list.Boards.RemoveAll(b => b.Id != "" && (!Guid.TryParseExact(b.Id, "N", out _) || !Directory.Exists(FolderOf(b.Id))));
        // A board whose list was lost is still there.
        var folder = Path.Combine(Store.Folder, "boards");
        if (Directory.Exists(folder)) foreach (var d in Directory.GetDirectories(folder).Select(Path.GetFileName))
            if (Guid.TryParseExact(d, "N", out _) && _list.Boards.All(b => b.Id != d)) _list.Boards.Add(new BoardEntry { Id = d!, Name = "Found board" });
        if (_list.Boards.All(b => b.Id != "")) _list.Boards.Insert(0, new BoardEntry());
        if (_list.Boards.All(b => b.Id != _list.Open)) _list.Open = "";
    }

    static void Save()
    {
        Directory.CreateDirectory(Store.Folder); var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_list, BoardListJson.Default.BoardList)); File.Move(tmp, FilePath, true);
    }

    public static BoardEntry Add(string name)
    {
        var b = new BoardEntry { Id = Guid.NewGuid().ToString("N"), Name = name };
        Directory.CreateDirectory(FolderOf(b.Id)); _list.Boards.Add(b); Save();
        return b;
    }
    public static void Choose(BoardEntry b) { _list.Open = b.Id; Save(); }
    public static void Rename(BoardEntry b, string name) { b.Name = name; Save(); }

    /// Takes a board off the list. Its folder is kept under another name, so nothing is lost for good.
    public static void Remove(BoardEntry b)
    {
        if (b.Id == "" || b.Id == _list.Open) return;
        Directory.Move(FolderOf(b.Id), Path.Combine(Store.Folder, "boards", "removed-" + b.Id)); _list.Boards.Remove(b); Save();
    }

    /// Puts notes on a board that is not open, below what is there.
    public static void Send(BoardEntry b, IReadOnlyList<Note> list)
    {
        var file = Store.Read(b) ?? throw new IOException("That board could not be read.");
        BoardView.PutBelow(file.Root, list); Store.Write(file, FolderOf(b.Id));
    }
    public static string FolderFor(BoardEntry b) => FolderOf(b.Id);
}
