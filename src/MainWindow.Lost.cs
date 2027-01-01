using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Files and folders that were moved on the PC: "Find it" connects their cards again.
public sealed partial class MainWindow
{
    static bool IsLost(Note n) => BoardView.PlaceOf(n) is { } p && !Path.Exists(p.Path);

    /// The button comes a moment after the others, as a slow drive must not hold up the board.
    async void OfferFind(Note n)
    {
        if (BoardView.PlaceOf(n) is not { } place || !await Task.Run(() => !Path.Exists(place.Path)) || _toolsFor != n || _toolRow.Children.Count == 0 || _toolRow.Children[0].Tag as string == "find") return;
        var b = Strong(Btn("Find it", "It was moved or renamed on your PC. This connects the card to it again", () => FindIt(n))); b.Tag = "find"; b.Margin = new Thickness(0, 0, 6, 0); _toolRow.Children.Insert(0, b); Sync();
    }

    void TellLost(Note n)
    {
        bool folder = Sets.FolderOf(BoardView.PlaceOf(n)?.Card ?? n) != null;
        Tell((folder ? "This folder is no longer where it was: " : "This file is no longer where it was: ") + (BoardView.PlaceOf(n)?.Path ?? n.FilePath ?? n.FileName), false, ("Find it", () => FindIt(n)));
    }

    CancellationTokenSource? _finding;
    /// Looks for it by itself first. One clear answer is taken at once, and otherwise the person chooses.
    async void FindIt(Note n)
    {
        if (BoardView.PlaceOf(n) is not { } place) return; _notice.IsVisible = false; FinishEdit(true); _finding?.Cancel(); var stop = _finding = new CancellationTokenSource();
        var (card, old) = place; bool folder = Sets.FolderOf(card) != null; string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(old));
        var inside = folder ? card.Shelf!.Had.Where(h => Path.GetDirectoryName(h) is { } d && d.Equals(Path.TrimEndingDirectorySeparator(old), StringComparison.OrdinalIgnoreCase)).Select(h => Path.GetFileName(h)).ToList() : null;
        Show("Looking for “" + name + "” on your PC…", "Around its old place, in your own folders and on your drives. This takes a few seconds.", []);
        var found = await Task.Run(() => Lost.Search(old, folder ? null : card.Body, inside, Lost.Places(old), TimeSpan.FromSeconds(10), stop.Token));
        if (stop.IsCancellationRequested) return; Offer(found, "");

        void Offer(List<Lost.Found> list, string where)
        {
            if (list.Count(f => f.Exact) == 1) { Take(list.First(f => f.Exact).Path); return; }
            if (list.Count == 0) Show("“" + name + "” was not found" + where + ".", "It may have a new name, or be on a drive that is not connected. You can also choose it yourself.", list);
            else if (list.All(f => f.Renamed)) Show("Is it one of these?", "Nothing is called “" + name + "” any more, but these have the same type and size.", list);
            else Show("Which one is “" + name + "”?", "Choose the one this card should open.", list);
        }
        void Take(string path) { stop.Cancel(); ClosePop(); Connect(card, old, path); }
        void Show(string title, string about, List<Lost.Found> list)
        {
            var head = Words(title, 17); head.TextWrapping = TextWrapping.Wrap; head.FontWeight = FontWeight.SemiBold; var more = Words(about, 13.5, "IbSoft"); more.TextWrapping = TextWrapping.Wrap; more.Margin = new Thickness(0, 6, 0, 12);
            var all = new StackPanel { Width = 460, Margin = new Thickness(14, 12), Children = { head, more } };
            if (list.Count > 0)
            {
                var rows = new StackPanel(); foreach (var f in list)
                {
                    var sub = Words(Path.GetDirectoryName(f.Path) ?? f.Path, 12, "IbSoft"); sub.TextTrimming = TextTrimming.PathSegmentEllipsis; var line = Words(Path.GetFileName(f.Path), 14); line.TextTrimming = TextTrimming.CharacterEllipsis;
                    var b = Btn(new StackPanel { Spacing = 2, Children = { line, sub } }, f.Path, () => Take(f.Path)); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Padding = new Thickness(12, 7); rows.Children.Add(b);
                }
                all.Children.Add(new ScrollViewer { MaxHeight = 300, Content = rows, Margin = new Thickness(-8, 0, -8, 12) });
            }
            var show = Btn("Choose it yourself…", folder ? "Show the app where the folder is now" : "Show the app where the file is now", () => { stop.Cancel(); ClosePop(); _ = Choose(); }); if (list.Count == 0 && !title.StartsWith("Looking")) show = Strong(show); show.Padding = new Thickness(16, 9);
            var look = Btn("Look in a folder…", "Searches one folder and everything in it", () => { stop.Cancel(); ClosePop(); _ = LookIn(); }); look.Padding = new Thickness(14, 9); var no = Btn("Cancel", "Change nothing", ClosePop); no.Padding = new Thickness(14, 9);
            all.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { show, look, no } });
            Pop(all, new Point(Bounds.Width / 2, Bounds.Height * 0.26), center: true);
            _popClosed = () => { if (_finding == stop) stop.Cancel(); };
        }
        async Task Choose()
        {
            string? path = folder ? (await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Where is the folder “" + name + "” now?" })).FirstOrDefault()?.TryGetLocalPath()
                : (await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Where is “" + name + "” now?" })).FirstOrDefault()?.TryGetLocalPath();
            if (path != null) Connect(card, old, Path.TrimEndingDirectorySeparator(path));
        }
        async Task LookIn()
        {
            if ((await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Look for “" + name + "” in" })).FirstOrDefault()?.TryGetLocalPath() is not { } place) return;
            stop = _finding = new CancellationTokenSource(); var mine = stop; Show("Looking for “" + name + "”…", "In " + place + " and everything in it.", []);
            var got = await Task.Run(() => Lost.Search(old, folder ? null : card.Body, inside, [place], TimeSpan.FromMinutes(1), mine.Token)); if (!mine.IsCancellationRequested) Offer(got, " there");
        }
    }

    /// Connects the card, and with it every other card that lost its file through the same move.
    async void Connect(Note n, string old, string now)
    {
        var (from, to) = Lost.Move(old, now); var places = _board.Places().Select(p => (p.Card.Id, p.Path)).ToList();
        var moved = await Task.Run(() => places.Where(p => p.Id != n.Id && !Path.Exists(p.Path)).Select(p => (p.Id, Path: Lost.After(p.Path, old, now) ?? Lost.After(p.Path, from, to))).Where(p => p.Path != null && Path.Exists(p.Path)).Select(p => (p.Id, p.Path!)).ToList());
        while (_board.Busy || _editing != null) await Task.Delay(60); if (_board.Root.Find(n.Id) is not { } card) return;
        moved.Insert(0, (n.Id, now)); _board.Reconnect(moved); _toolsFor = null; Sync(); SaveSoon();
        string what = "“" + Search.TitleOf(card) + "” is connected again. It is in " + (Path.GetDirectoryName(now) ?? now) + "."; int others = moved.Count - 1;
        Tell(others == 0 ? what : what + (others == 1 ? " One more card that moved with it is connected too." : " " + others + " more cards that moved with it are connected too."), true, ("Open", () => { if (_board.Root.Find(n.Id) is { } c) _board.Open(c); }));
        foreach (var (id, path) in moved)
        {
            if (_board.Root.Find(id) is not { } c) continue;
            if (Sets.FolderOf(c) != null) await ReadInto(c, false); else if ((c.Media == null || BoardView.IsIcon(c)) && await Thumbnails.Of(path) is { } preview) _board.SetPreview(id, preview);
        }
    }
}
