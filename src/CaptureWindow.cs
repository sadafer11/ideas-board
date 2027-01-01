using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// A small window over whatever one is doing: write, Enter, and the idea is on the board.
public sealed class CaptureWindow : Window
{
    readonly TextBox _text = new() { AcceptsReturn = false, TextWrapping = TextWrapping.Wrap, FontSize = 17, FontFamily = Look.Text, MinHeight = 40, MaxHeight = 220, Padding = new Thickness(8, 9), PlaceholderText = "What's on your mind?" };
    readonly WrapPanel _places = new(), _with = new() { Margin = new Thickness(4, 0) };
    readonly List<(string Name, string? File, Note? Picture)> _added = new(); Button? _offer;
    readonly List<(string? Id, string Name)> _targets; int _to;
    /// The words, files and pictures, and where they go: the id of a project, "" for the main board, null for quick notes.
    public Action<string, List<string>, List<Note>, string?>? Kept;

    public CaptureWindow(List<(string? Id, string Name)> targets, int to)
    {
        _targets = targets; _to = to;
        Title = "Quick capture"; Width = 580; SizeToContent = SizeToContent.Height; CanResize = false; Topmost = true; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowDecorations = WindowDecorations.None; TransparencyLevelHint = [WindowTransparencyLevel.Transparent]; Background = Brushes.Transparent; FontFamily = Look.Buttons;
        var dot = new Avalonia.Controls.Shapes.Ellipse { Width = 9, Height = 9, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 20, 4, 0) }.Use(Avalonia.Controls.Shapes.Shape.FillProperty, "IbAccent");
        DockPanel.SetDock(dot, Dock.Left);
        var keep = Strong(Btn("Keep", "Enter", Keep)); keep.Padding = new Thickness(18, 8); keep.VerticalAlignment = VerticalAlignment.Bottom; DockPanel.SetDock(keep, Dock.Right);
        var hint = Words("Shift+Enter for a new line, Tab for another place", 12, "IbSoft"); hint.Margin = new Thickness(10, 7, 0, 2);
        var body = new StackPanel { Spacing = 5, Children = { new DockPanel { Children = { dot, _text } }, _with, new DockPanel { Children = { keep, new StackPanel { Children = { _places, hint } } } } } };
        var card = Panel(body, 26); card.Alone = true; card.Padding = new Thickness(12, 9, 12, 11); card.Margin = new Thickness(18, 10, 18, 26); card.BorderThickness = new Thickness(1); card.Use(Border.BorderBrushProperty, "IbEdge");
        card.PointerPressed += (_, e) => { if (e.Source is not TextBox && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e); };
        Content = card; Fill();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        DragDrop.SetAllowDrop(this, true);
        DragDrop.AddDragOverHandler(this, (_, e) => e.DragEffects = e.DataTransfer.Contains(DataFormat.File) || e.DataTransfer.Contains(DataFormat.Text) ? DragDropEffects.Copy : DragDropEffects.None);
        DragDrop.AddDropHandler(this, (_, e) =>
        {
            e.Handled = true; if (e.DataTransfer.TryGetFiles() is { Length: > 0 } files) AddFiles(files.Select(f => f.TryGetLocalPath()));
            else if (e.DataTransfer.TryGetText() is { } t) { _text.Text = (_text.Text + " " + t).Trim(); _text.CaretIndex = _text.Text.Length; }
        });
        Opened += async (_, _) =>
        {
            // Without see-through windows the corners would be black.
            if (ActualTransparencyLevel == WindowTransparencyLevel.None) { this.Use(BackgroundProperty, "IbSolid"); card.Margin = default; card.BoxShadow = default; card.CornerRadius = default; }
            Activate(); if (OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } h) Hotkey.SetForegroundWindow(h.Handle);
            _text.Focus(); await Offer();
        };
    }

    void Fill()
    {
        _places.Children.Clear();
        for (int i = 0; i < _targets.Count; i++)
        {
            int k = i; var b = Btn(new TextBlock { Text = _targets[i].Name, MaxWidth = 150, TextTrimming = TextTrimming.CharacterEllipsis }, "Put it in " + _targets[i].Name, () => { _to = k; Fill(); _text.Focus(); });
            b.Padding = new Thickness(12, 6); b.Margin = new Thickness(0, 0, 4, 4); if (i == _to) { b.Use(Button.BackgroundProperty, "IbInk"); b.Use(Button.ForegroundProperty, "IbSolid"); } else b.Use(Button.BackgroundProperty, "IbGround");
            _places.Children.Add(b);
        }
    }

    void Chips()
    {
        _with.Children.Clear();
        foreach (var a in _added)
        {
            var b = Btn(a.Name + "   ×", "Leave it out", () => { _added.Remove(a); Chips(); }); b.Use(Button.BackgroundProperty, "IbGround"); b.Margin = new Thickness(0, 0, 4, 4); _with.Children.Add(b);
        }
        if (_offer != null) _with.Children.Add(_offer);
    }

    /// A page from the browser, and the words that were selected on it.
    public void Take(SentPage p)
    {
        if (_added.All(a => a.Picture?.Url != p.Url)) _added.Add((p.Title != "" ? p.Title.Length > 60 ? p.Title[..58].TrimEnd() + "…" : p.Title : Web.Site(p.Url), null, new Note { Kind = ElementKind.Link, Url = p.Url, Title = p.Title }));
        _paged = true; _offer = null; _text.PlaceholderText = "Say something about it (optional)"; if (p.Text != "" && !(_text.Text ?? "").Contains(p.Text)) { _text.Text = ((_text.Text ?? "").Trim() + "\n" + p.Text).Trim(); _text.CaretIndex = _text.Text.Length; }
        Chips();
    }
    bool _paged;

    /// What was copied just before is often what the idea is about.
    async Task Offer()
    {
        if (_paged || Clipboard is not { } c) return;
        try
        {
            string? text = await c.TryGetTextAsync(); string? name = null;
            if (await c.TryGetFilesAsync() is { Length: > 0 } files) name = files.Length == 1 ? "the file you copied" : "the " + files.Length + " files you copied";
            else if (string.IsNullOrWhiteSpace(text)) { using var map = await c.TryGetBitmapAsync(); if (map != null) name = "the picture you copied"; }
            else if (text.Trim() is { Length: < 2000 } t && t.Contains("://") && Web.Address(t) != null) name = "the link you copied";
            if (name == null) return;
            _offer = Btn("+ Add " + name, "Ctrl+V", () => { _offer = null; Chips(); Paste(); _text.Focus(); }); _offer.Use(Button.ForegroundProperty, "IbSoft"); Chips();
        }
        catch (Exception e) when (e is TimeoutException or IOException or System.Runtime.InteropServices.COMException) { }
    }

    async void Paste()
    {
        if (Clipboard is not { } c) return;
        try
        {
            if (await c.TryGetFilesAsync() is { Length: > 0 } files) { AddFiles(files.Select(f => f.TryGetLocalPath())); return; }
            if (await c.TryGetTextAsync() is { } text && !string.IsNullOrWhiteSpace(text)) { Insert(text.Trim()); return; }
            using var map = await c.TryGetBitmapAsync(); if (map == null) return;
            using var m = new MemoryStream(); map.Save(m, new PngBitmapEncoderOptions()); m.Position = 0;
            if (Pictures.Import(m, "captured", ".png") is { } i) { _added.Add(("Picture", null, MainWindow.PictureNote(i, "Pasted picture"))); Chips(); }
        }
        catch (Exception e) when (e is TimeoutException or IOException or System.Runtime.InteropServices.COMException) { }
    }

    void AddFiles(IEnumerable<string?> paths) { foreach (var p in paths.OfType<string>().Take(50)) if (_added.All(a => a.File != p)) _added.Add((System.IO.Path.GetFileName(p.TrimEnd('/', '\\')), p, null)); _offer = null; Chips(); }
    void Insert(string s) { int a = Math.Min(_text.SelectionStart, _text.SelectionEnd), b = Math.Max(_text.SelectionStart, _text.SelectionEnd); var t = _text.Text ?? ""; s = s.Replace("\r\n", "\n"); _text.Text = t[..a] + s + t[b..]; _text.CaretIndex = a + s.Length; }

    void OnKey(object? sender, KeyEventArgs e)
    {
        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift), ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        else if (e.Key == Key.Enter && shift) { e.Handled = true; Insert("\n"); }
        else if (e.Key == Key.Enter) { e.Handled = true; Keep(); }
        else if (e.Key == Key.Tab) { e.Handled = true; _to = (_to + (shift ? _targets.Count - 1 : 1)) % _targets.Count; Fill(); }
        else if (ctrl && e.Key == Key.V) { e.Handled = true; _offer = null; Chips(); Paste(); }
    }

    void Keep()
    {
        var text = (_text.Text ?? "").Trim(); if (text == "" && _added.Count == 0) { Close(); return; }
        var kept = Kept; Kept = null; Close();
        kept?.Invoke(text, _added.Select(a => a.File).OfType<string>().ToList(), _added.Select(a => a.Picture).OfType<Note>().ToList(), _targets[_to].Id);
    }
}
