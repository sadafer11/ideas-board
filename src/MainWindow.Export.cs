using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using static IdeasBoard.Ui;

namespace IdeasBoard;

public sealed partial class MainWindow
{
    bool _exporting;

    void ShowExport(Note n, Point? at = null)
    {
        FinishEdit(true); if (n.Children.Count == 0) { Tell("There is nothing in here to export yet.", true); return; }
        var menu = new StackPanel { MinWidth = 250 }; var head = Words("Export “" + Short(NameOf(n)) + "”", 14, "IbInk", Look.Title); head.Margin = new Thickness(13, 7, 0, 5); menu.Children.Add(head);
        void Add(string text, string? note, BoardView.Paper how) => menu.Children.Add(Row(text, note, () => { ClosePop(); Export(n, how); }));
        Add("Picture", "PNG", BoardView.Paper.Picture); Add(n.Album != null ? "Pages" : "One page", "PDF", BoardView.Paper.Page);
        if (n.Children.Any(c => c.IsProject && c.Children.Count > 0)) Add("With a page for each project inside", "PDF", BoardView.Paper.Book);
        Pop(menu, at is { } p ? p + new Vector(4, 4) : new Point(Bounds.Width / 2, 120), center: at == null);
    }

    static string NameOf(Note n) => n.Parent == null ? Boards.Open.Name : Search.TitleOf(n);
    static string Short(string s) => s.Length > 30 ? s[..28].TrimEnd() + "…" : s;

    async void Export(Note n, BoardView.Paper how)
    {
        if (_exporting) { Tell("One export is still being made.", true); return; }
        var type = how == BoardView.Paper.Picture ? "png" : "pdf"; var name = new string(NameOf(n).Select(c => char.IsControl(c) || "\\/:*?\"<>|".Contains(c) ? ' ' : c).ToArray()).Trim().TrimEnd('.');
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "Export", SuggestedFileName = (name == "" ? "Board" : Short(name).TrimEnd('…')) + "." + type, DefaultExtension = type, FileTypeChoices = [new FilePickerFileType(type == "png" ? "Picture" : "PDF") { Patterns = ["*." + type] }], ShowOverwritePrompt = true });
        if (file?.TryGetLocalPath() is not { } path) return;
        _exporting = true; Tell("Exporting…");
        try
        {
            var problem = await BoardView.Export(n, how, path, (i, of) => { if (of > 1) Tell($"Exporting… page {i} of {of}"); });
            if (problem != null) { Tell(problem); return; }
            Tell("Saved as " + System.IO.Path.GetFileName(path), true, ("Open", () => Start(path)));
        }
        finally { _exporting = false; }
    }
}
