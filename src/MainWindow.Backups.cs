using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The backups page: what there is, a look at one, and going back to it.
public sealed partial class MainWindow
{
    bool _backingUp; DateTime _backupAsked; bool _mayBackup = true;
    /// Once a day, soon after the app opens or when the day changes. Not when the board could not be read: the older backups are needed then.
    async Task DailyBackup()
    {
        if (!_mayBackup || _backingUp || !Backups.DueNow || DateTime.UtcNow - _backupAsked < TimeSpan.FromMinutes(20)) return;
        _backingUp = true; _backupAsked = DateTime.UtcNow; try { await Backups.Make(false); } finally { _backingUp = false; }
    }

    void ShowBackups()
    {
        FinishEdit(true); _notice.IsVisible = false; var page = new StackPanel { Width = 390, Margin = new Thickness(10, 8), Spacing = 4 }; string sure = ""; bool open = true;
        void Fill(string? note = null)
        {
            if (!open) return; page.Children.Clear();
            TextBlock Say(string s, string color = "IbSoft") { var t = Words(s, 13, color, Look.Text); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(6, 2, 6, 4); page.Children.Add(t); return t; }
            page.Children.Add(new Border { Child = Words("Backups", 16, "IbInk", Look.Title), Margin = new Thickness(6, 2, 0, 0) }); Say("A copy of your boards every day. The last two weeks are kept, and one a week for half a year.");
            if ((note ?? Backups.Trouble) is { } n) Say(n, "IbAccent");
            Row2(Btn("Back up now", "Saves a copy of this moment", async () => { if (!SaveNow()) return; Fill("Saving…"); var p = await Backups.Make(true); Fill(p); }));
            var rows = new StackPanel();
            foreach (var b in Backups.List())
            {
                var name = Words(LongDay(b.When) + (b.ByHand ? ", " + b.When.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) : ""), 14, "IbInk"); name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new Thickness(6, 0);
                var look = Btn("Look", "Opens it as a board of its own. Nothing else changes", () => LookAt(b.Path, b.When));
                var back = sure == b.Path ? Strong(Btn("Sure?", "Click again. A copy of how it is now is made first", () => _ = GoBack(b.Path))) : Btn("Go back to it", "The board you are in becomes what it was then", () => { sure = b.Path; Fill(); });
                back.MinWidth = 134; back.HorizontalContentAlignment = HorizontalAlignment.Center;
                rows.Children.Add(new DockPanel { Children = { Docked(back, Dock.Right), Docked(look, Dock.Right), name } });
            }
            if (rows.Children.Count == 0) Say("There is none yet. The first one is made a moment after the app opens.");
            else page.Children.Add(new ScrollViewer { Content = rows, MaxHeight = Math.Clamp(Bounds.Height - 420, 120, 330), HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
            page.Children.Add(Gap());
            if (Backups.Second is { } second)
            {
                Say("Second copy, with your pictures, in " + second + ".");
                Row2(Btn("Open that folder", second, () => { if (System.IO.Directory.Exists(second)) Start(second); else Fill("That folder is not there right now."); }), Btn("Stop", "What is there stays there", () => { Settings.Now.BackupInto = null; SaveSoon(); Fill(); }));
            }
            else
            {
                Say("These copies are on this PC. For a second one, with your pictures, choose another place, such as OneDrive or a USB drive.");
                var places = SyncedFolders.Find().Select(d => Btn(d.Name, d.Path, () => _ = CopyInto(d.Path))).ToList(); places.Add(Btn("Choose a folder", "A folder is made inside it", async () => { if ((await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Where should the second copy go?" })).FirstOrDefault()?.TryGetLocalPath() is { } p) await CopyInto(p); })); Row2(places.ToArray());
            }
            Row2(Btn("Open a backup file", "From another PC or folder. It opens as a board of its own", async () =>
            {
                var got = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose a backup", FileTypeFilter = [new FilePickerFileType("Ideas Board backup") { Patterns = ["*.zip"] }] });
                if (got.FirstOrDefault()?.TryGetLocalPath() is { } p) LookAt(p, System.IO.File.GetLastWriteTime(p));
            }));
        }
        void Row2(params Button[] all) { var w = new WrapPanel { Margin = new Thickness(6, 2, 0, 4) }; foreach (var b in all) { Soft(b); b.Margin = new Thickness(0, 0, 7, 5); } w.Children.AddRange(all); page.Children.Add(w); }
        async Task CopyInto(string folder) { Settings.Now.BackupInto = folder; SaveSoon(); Fill("Copying…"); Fill(await Backups.Make(false)); }
        Fill(); Pop(page, new Point(Bounds.Width / 2, 90), center: true, closed: () => open = false);
    }

    /// Every board of the backup is added to the boards, under its name and day.
    async void LookAt(string path, DateTime when)
    {
        ClosePop(); var found = await Task.Run(() => Backups.Read(path)); if (found == null) { Tell("This backup could not be read."); return; }
        var here = Boards.Open.Id; BoardEntry? show = null; string day = " on " + when.Day + " " + Months[when.Month - 1][..3];
        // What was in the drawer comes as a project of its own, on the board that is shown.
        if (Backups.DrawerOf(path) is { Count: > 0 } kept && (found.Find(f => f.Board.Id == here).File ?? found[0].File) is { } first) BoardView.AddProject(first.Root, "Drawer", kept.Select(i => i.Note).ToList());
        try
        {
            foreach (var (b, f) in found)
            {
                f.Inbox = null; Backups.BringPictures(f, path); string name = b.Name + day; for (int i = 2; Boards.All.Any(o => o.Name == name); i++) name = b.Name + day + " " + i;
                f.Root.Title = name; var made = Boards.Add(name); Store.Write(f, Boards.FolderFor(made)); if (show == null || b.Id == here) show = made;
            }
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Tell("The backup could not be opened: " + e.Message); return; }
        OpenBoard(show!); Tell("This is your backup, as a board of its own. Send to moves things from here to your other board. When you are done, open the other one and remove this one, with the name at the top left.");
    }

    async Task GoBack(string path)
    {
        ClosePop(); if (!SaveNow()) return; var found = await Task.Run(() => Backups.Read(path)); int at = found?.FindIndex(b => b.Board.Id == Boards.Open.Id) ?? -1;
        if (at < 0) { Tell(found == null ? "This backup could not be read. Nothing was changed." : "The board you are in is not in this backup. Nothing was changed."); return; }
        // The way it is now is kept first. Without that, nothing happens.
        if (await Backups.Make(true) is { } problem && !problem.StartsWith("The folder for", StringComparison.Ordinal) && !problem.StartsWith("The second", StringComparison.Ordinal)) { Tell(problem + " So nothing was changed."); return; }
        if (!SaveNow()) return; var file = found![at].File; file.Inbox = null; Backups.BringPictures(file, path);
        _toolsFor = null; _crumbFor = null; _board.Show(file); SaveNow(); _board.RefreshFilms(); _board.RefreshUpcoming(); Sync(); _board.Focus();
        Tell("The board is back to how it was. How it was before this is the newest one in Backups.");
    }
}
