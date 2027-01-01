using Avalonia.Controls;
using Avalonia.Platform.Storage;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Todoist, Trakt, Notion, Figma and folders on this PC.
public sealed partial class MainWindow
{
    // ---------- Todoist ----------

    DateTime _tasksAsked; int _ticks; bool _tasksWork; string? _tasksTrouble;
    static Todoist? TodoistNow(string? token = null) => (token ?? Secrets.Read("todoist")) is { } t ? new Todoist(Films.Http, t) : null;

    async Task FreshTasks(int minutes) { if (AddIns.On(AddIns.Todoist) && DateTime.UtcNow - _tasksAsked > TimeSpan.FromMinutes(minutes) && _board.ShelfOf(BoardView.Todo) != null) await ReadTasks(null, false); }

    /// Returns what went wrong.
    async Task<string?> ReadTasks(string? token, bool make)
    {
        if (_tasksWork || TodoistNow(token) is not { } api) return null; _tasksWork = true; _tasksAsked = DateTime.UtcNow;
        try
        {
            int ticks = _ticks; var (projects, problem) = await Connection.Try(() => api.Projects()); if (projects == null) return _tasksTrouble = problem;
            var (tasks, wrong) = await Connection.Try(() => api.Tasks()); if (tasks == null) return _tasksTrouble = wrong; _tasksTrouble = null;
            if (token != null && !Secrets.Write("todoist", token.Trim())) return "The token could not be stored on this PC.";
            while (_board.Busy || _editing != null) await Task.Delay(300);
            // Something was checked off while Todoist was answering: its answer is old already.
            if (ticks != _ticks && !make) { _tasksAsked = default; return null; }
            if (make) _board.BeforeFill(); _board.FillTasks(projects, tasks, make); SaveSoon(); return null;
        }
        finally { _tasksWork = false; }
    }

    async void TickTask(Note list, CheckItem step, bool done)
    {
        if (step.Id is not { } id || list.Shelf?.Of.StartsWith(BoardView.TodoList, StringComparison.Ordinal) != true || TodoistNow() is not { } api) return; if (!AddIns.On(AddIns.Todoist)) { Tell("Todoist is turned off, so this only changed here.", true); return; } _ticks++;
        var (_, problem) = await Connection.Try(async () => { await (done ? api.Complete(id) : api.Reopen(id)); return ""; });
        if (problem != null) { _board.PutBack(id, !done); Tell(problem); return; }
        // A task that repeats is open again, on its next day.
        await Task.Delay(1500); await ReadTasks(null, false);
    }

    void ShowTasks() { if (_board.ShelfOf(BoardView.Todo) is { } home) _board.FlyTo(home); else ShowConnections("Todoist"); }

    // ---------- folders ----------

    async Task<string?> ChooseFolder()
    {
        var got = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose a folder" });
        return got.FirstOrDefault()?.TryGetLocalPath() is { } path ? await Bring(() => Sets.ReadFolder(path)) : null;
    }
    /// A folder picked from the Add menu goes where the person is.
    async Task PickFolder(Avalonia.Point? at)
    {
        var p = at ?? _board.FreeSpot(); var got = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose a folder" });
        if (got.FirstOrDefault()?.TryGetLocalPath() is { } path) await AddFiles([path], p, at != null);
    }
    void OpenFolder(string path) { if (System.IO.Directory.Exists(path)) Start(path); else if (_board.Places().FirstOrDefault(p => p.Path == path).Card is { } lost) TellLost(lost); else Tell("This folder is not there right now: " + path); }

    /// Reads what is in a folder into its album. open: it was just opened, so a first look also fits the view to it.
    async Task ReadInto(Note a, bool open)
    {
        if (Sets.FolderOf(a) is not { } path || a.Album == null) return; bool first = !a.Album.Read && a.Children.Count == 0;
        var (s, problem) = await Sets.ReadFolder(path); if (s == null) { if (a.Children.Count == 0 || open) Tell(problem!, false, await Task.Run(() => Directory.Exists(path)) ? null : ("Find it", () => FindIt(a))); return; }
        while (_board.Handling || _editing != null) await Task.Delay(100);
        Sets.Keep(s); _board.FillFolder(s); SaveSoon();
        if (open && first && a.Album is { Open: true } && _board.Root.Find(a.Id) == a) _board.FlyTo(a);
    }

    // The previews of files are made as they come into view, one after the other.
    readonly Stack<string> _tileWanted = new(); readonly HashSet<string> _tileAsked = new(); bool _tiling;
    void WantTile(Note n)
    {
        if (n.Thing is not { } t || !_tileAsked.Add(n.Id + t.Fact + t.On)) return; _tileWanted.Push(n.Id);
        if (!_tiling) { _tiling = true; Avalonia.Threading.Dispatcher.UIThread.Post(MakeTiles); }
    }
    async void MakeTiles()
    {
        try
        {
            while (_tileWanted.TryPop(out var id))
            {
                if (_board.Root.Find(id) is not { FilePath: { } path } n) continue;
                // Looking into a file that is only online would download it.
                bool here = Sets.Of(n)?.Local == true; var p = here ? await Thumbnails.Of(path, 512) ?? await Task.Run(() => Thumbnails.Small(path)) : null; p ??= await Thumbnails.Icon(path, here);
                if (p is { } got && n.FilePath == path) { _board.SetPreview(id, got); _late.Start(); }
            }
        }
        finally { _tiling = false; }
    }

    /// The design on a Figma card. False when there is no token.
    async Task<bool> LookAtFigma(Note n, string url)
    {
        if (!AddIns.On(AddIns.Figma) || Secrets.Read("figma") is not { } token) return false;
        var (file, problem) = await Connection.Try(() => new Figma(Films.Http, token).Get(url)); if (file == null) { if (problem != null) Tell(problem); return false; }
        (string File, double W, double H)? p = null; try { if (file.Picture != null) p = await Films.Poster(file.Picture); } catch (Exception e) when (e is System.Net.Http.HttpRequestException or OperationCanceledException or System.IO.IOException) { }
        _board.SetPreview(n.Id, url, new Web.Page(file.Name, p?.File, p?.W ?? 0, p?.H ?? 0, file.Folder)); return true;
    }
}
