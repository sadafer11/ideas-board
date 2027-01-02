using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Linked folders work both ways: what is put into one is copied to the real folder, and what is taken out goes to the Recycle Bin.
public sealed partial class MainWindow
{
    void PrepareFolders()
    {
        _board.FilesRequested += a => _ = ChooseFilesFor(a);
        _board.FilesDropped += (list, a) => _ = CopyInto(list.Select(BoardView.FileOf).OfType<(string, string)>().ToList(), a);
        _board.HiddenRequested += a => _ = ReadInto(a, false);
        _board.ViewChanged += WatchFolder;
    }

    async Task ChooseFilesFor(Note a)
    {
        if (_board.Blocks(a)) return;
        var got = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Add files to " + Search.TitleOf(a), AllowMultiple = true });
        await PutInto(got.Select(f => f.TryGetLocalPath()), a);
    }
    Task PutInto(IEnumerable<string?> paths, Note a) => CopyInto(paths.OfType<string>().Select(Path.TrimEndingDirectorySeparator).Select(p => (p, Path.GetFileName(p))).Where(p => p.Item2 != "").ToList(), a);

    /// Copies files into the real folder behind an album, and shows them there.
    async Task CopyInto(IReadOnlyList<(string Path, string Name)> files, Note a)
    {
        if (_board.Blocks(a)) return;
        if (files.Count == 0 || Sets.FolderOf(a) is not { } folder) return; string name = Search.TitleOf(a);
        Tell(files.Count == 1 ? "Copying “" + files[0].Name + "”…" : "Copying " + files.Count + " files…"); var r = await Task.Run(() => RealFiles.Copy(files, folder));
        // It may have been undone or read anew in the meantime.
        if (_board.Root.Find(a.Id) is not { } now) now = a; while (_board.Handling || _editing != null) await Task.Delay(100);
        _board.Expect(now, r.Done.Concat(r.There)); await ReadInto(now, false); _board.ShowNew(now, r.Done.Count > 0 ? r.Done : r.There);
        if (r.Done.Count == 0) { Tell(r.Problem ?? (r.There.Count == 1 ? "It is in this folder already." : "They are in this folder already."), r.Problem == null); return; }
        var said = (r.Done.Count == 1 ? "“" + Path.GetFileName(r.Done[0]) + "” is" : r.Done.Count + " files are") + " now also in the folder “" + name + "” on your PC."; var done = r.Done;
        Tell(r.Problem == null ? said : said + " " + r.Problem, r.Problem == null, ("Take back", () => _ = TakeBack(done, now)));
    }
    async Task TakeBack(IReadOnlyList<string> paths, Note a)
    {
        var gone = await RealFiles.Recycle(paths, Handle_()); await ReadInto(_board.Root.Find(a.Id) ?? a, false);
        Tell(gone.Count == paths.Count ? (gone.Count == 1 ? "The copy is" : "The copies are") + " in the Recycle Bin." : "Not everything could be taken back. Something may still be open in another app.", gone.Count == paths.Count);
    }
    nint Handle_() => TryGetPlatformHandle()?.Handle ?? 0;

    /// Every way to delete goes through here: for files that really lie in a folder, the person chooses what happens to them.
    void Delete(IReadOnlyList<Note> list)
    {
        var real = list.Where(n => BoardView.IsReal(n) && Path.Exists(n.Thing!.Id)).ToList(); if (real.Count == 0) { _board.Delete(list); return; }
        var rest = list.Except(real).ToList(); bool dir = real.Count == 1 && real[0].Album != null; string home = Search.TitleOf(real[0].Parent!);
        var head = Words(real.Count == 1 ? "Remove “" + Search.TitleOf(real[0]) + "”?" : "Remove these " + real.Count + " files?", 17); head.TextWrapping = TextWrapping.Wrap; head.FontWeight = FontWeight.SemiBold;
        var about = Words((dir ? "This is a real folder on your PC, and everything in it goes with it. " : real.Count == 1 ? "This is a real file in the folder “" + home + "” on your PC. " : "These are real files in the folder “" + home + "” on your PC. ") + "You can put " + (real.Count == 1 ? "it" : "them") + " back from the Recycle Bin.", 13.5, "IbSoft"); about.TextWrapping = TextWrapping.Wrap; about.Margin = new Thickness(0, 6, 0, 14);
        var bin = Strong(Btn("Move to the Recycle Bin", "Also removes it from the real folder", () => { ClosePop(); _ = ToBin(real, rest); })); bin.Padding = new Thickness(16, 9); ToolTip.SetTip(bin, null);
        var hide = Btn("Only hide here", "The real file stays where it is", () => { ClosePop(); _board.Delete(list); }); Soft(hide); var no = Btn("Cancel", "Change nothing", ClosePop); no.Padding = new Thickness(14, 9);
        Pop(new StackPanel { Width = 400, Margin = new Thickness(14, 12), Children = { head, about, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { bin, hide, no } } } }, new Point(Bounds.Width / 2, Bounds.Height * 0.3), center: true); bin.Focus();
    }
    async Task ToBin(List<Note> real, List<Note> rest)
    {
        // A file that plays in a window here is in use, and Windows would not let go of it.
        var paths = real.Select(n => n.Thing!.Id).ToList(); foreach (var f in _floats.Where(f => paths.Any(p => IsAt(f.Key, p))).ToList()) f.Leave(false);
        foreach (var t in _music.Queue.Songs.Where(t => t.File != null && paths.Any(p => IsAt(t.Key, p))).ToList()) _music.Remove(_music.Queue.Songs.IndexOf(t));
        var gone = (await RealFiles.Recycle(paths, Handle_())).ToHashSet(); while (_board.Busy || _editing != null) await Task.Delay(60);
        var cards = real.Where(n => gone.Contains(n.Thing!.Id)).Select(n => _board.Root.Find(n.Id)).OfType<Note>().ToList(); string what = cards.Count == 1 ? "“" + Search.TitleOf(cards[0]) + "” is" : cards.Count + " files are";
        if (rest.Count > 0) _board.Delete(rest); _board.Gone(cards); SaveSoon();
        if (cards.Count == real.Count) Tell(what + " in the Recycle Bin now.", true); else Tell((cards.Count > 0 ? what + " in the Recycle Bin now. " : "") + (real.Count - cards.Count == 1 ? "One file" : real.Count - cards.Count + " files") + " could not be moved there. Close it in other apps and try again.");
    }
    static bool IsAt(string key, string path) => Uri.TryCreate(key, UriKind.Absolute, out var u) && u.IsFile && (u.LocalPath.Equals(path, StringComparison.OrdinalIgnoreCase) || u.LocalPath.StartsWith(path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

    // ---------- what changes outside ----------

    FileSystemWatcher? _watch; string? _watched; readonly DispatcherTimer _look = new() { Interval = TimeSpan.FromMilliseconds(700) };
    /// While a folder is open here, changes in the real one show by themselves.
    void WatchFolder()
    {
        var open = _board.OpenFolder; var path = open == null ? null : Sets.FolderOf(open); if (path == _watched) return; _watched = path; _watch?.Dispose(); _watch = null; _look.Stop(); if (path == null) return;
        try
        {
            var w = new FileSystemWatcher(path) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite };
            void Soon(object? s, EventArgs e) => Dispatcher.UIThread.Post(() => { if (_watch == w) { _look.Stop(); _look.Start(); } });
            w.Created += Soon; w.Deleted += Soon; w.Renamed += Soon; w.Changed += Soon; _watch = w; w.EnableRaisingEvents = true;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException or PlatformNotSupportedException) { _watch?.Dispose(); _watch = null; }
    }
    void LookAgain() { _look.Stop(); if (_board.OpenFolder is { } a && Sets.FolderOf(a) == _watched) _ = ReadInto(a, false); }
}
