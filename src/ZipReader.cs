using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Looks into a zip file. Everything in it can be dragged out, one at a time or together.
public sealed class ZipReader : Reader
{
    readonly ListBox _list; readonly StackPanel _way = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock _said = Words("", 12.5, "IbSoft"); readonly Button _take; List<Unpack.Item> _all = []; string _at = ""; CancellationTokenSource _stop = new(); bool _busy;
    PointerPressedEventArgs? _press; Point _from; bool _keep; Button? _show;

    public ZipReader(string path) : base(path)
    {
        Unpack.Tidy(); Tools.Children.Add(_take = Tool(Btn("Take out all", "Choose a folder for what is in it", TakeOut)));
        _list = new ListBox { SelectionMode = SelectionMode.Multiple, Background = Brushes.Transparent, Padding = new Thickness(8, 0, 8, 8), ItemTemplate = new FuncDataTemplate<Unpack.Item>((i, _) => i == null ? null : Line(i), false) }; _list.Styles.Add(new Style(x => x.OfType<ListBoxItem>()) { Setters = { new Setter(TemplatedPadding, new Thickness(10, 7)), new Setter(ListBoxItem.CornerRadiusProperty, new CornerRadius(8)) } });
        _said.Margin = new Thickness(16, 0); _said.TextTrimming = TextTrimming.CharacterEllipsis; _show = Tool(Btn("Show", "Open the folder", () => { })); _show.IsVisible = false; var low = new DockPanel { Height = 36 }; DockPanel.SetDock(_show, Dock.Right); _show.Margin = new Thickness(0, 0, 8, 0); low.Children.Add(_show); low.Children.Add(_said);
        var way = new ScrollViewer { Content = _way, Height = 38, Margin = new Thickness(10, 2), HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }; var all = new DockPanel(); DockPanel.SetDock(way, Dock.Top); DockPanel.SetDock(low, Dock.Bottom); all.Children.Add(way); all.Children.Add(low); all.Children.Add(_list); Children.Add(all);
        _list.DoubleTapped += (_, e) => { if ((e.Source as Control)?.DataContext is Unpack.Item i) Into(i); }; _list.SelectionChanged += (_, _) => Count(); _list.AddHandler(PointerPressedEvent, Press, RoutingStrategies.Tunnel); _list.AddHandler(PointerMovedEvent, Move, RoutingStrategies.Tunnel, true); _list.AddHandler(PointerReleasedEvent, Release, RoutingStrategies.Tunnel, true);
    }
    static readonly AvaloniaProperty TemplatedPadding = Avalonia.Controls.Primitives.TemplatedControl.PaddingProperty;
    static string Size(long n) => n >= 1_000_000_000 ? FormattableString.Invariant($"{n / 1e9:0.0} GB") : n >= 1_000_000 ? FormattableString.Invariant($"{n / 1e6:0.0} MB") : n == 0 ? "0 KB" : $"{Math.Max(1, n / 1000)} KB";
    static string SignOf(Unpack.Item i) => i.Dir ? "folder" : BoardView.SignOf(i.Name);
    Control Line(Unpack.Item i)
    {
        var sign = new Icon(SignOf(i), 17, true) { Margin = new Thickness(0, 0, 12, 0) }.Use(Avalonia.Controls.Documents.TextElement.ForegroundProperty, i.Dir ? "IbAccent" : "IbSoft"); var size = Words(i.Dir ? "" : Size(i.Size), 12, "IbSoft"); size.Margin = new Thickness(12, 0, 0, 0); var name = Words(i.Name, 13.5); name.TextTrimming = TextTrimming.CharacterEllipsis; DockPanel.SetDock(sign, Dock.Left); DockPanel.SetDock(size, Dock.Right); var row = new DockPanel { Children = { sign, size, name }, Background = Brushes.Transparent }; if (i.Locked) ToolTip.SetTip(row, "Locked with a password"); return row;
    }

    public override async Task Open() { _all = await Task.Run(() => Unpack.List(Path)); if (_at != "" && !_all.Any(i => i.Dir && i.Path == _at)) _at = ""; Show(); _list.Focus(); }
    void Show()
    {
        _list.ItemsSource = _all.Where(i => Unpack.Up(i.Path) == _at).OrderByDescending(i => i.Dir).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); _way.Children.Clear(); void Step(string text, string to) { var b = Tool(Btn(text, "Go here", () => Go(to))); ToolTip.SetTip(b, null); _way.Children.Add(b); }
        Step(System.IO.Path.GetFileName(Path), ""); var so = ""; foreach (var p in _at.Split('/', StringSplitOptions.RemoveEmptyEntries)) { so = so == "" ? p : so + "/" + p; _way.Children.Add(Words("›", 13, "IbSoft")); Step(p, so); } Count();
    }
    void Go(string to) { _at = to; Show(); }
    List<Unpack.Item> Picked => _list.SelectedItems?.OfType<Unpack.Item>().ToList() ?? [];
    void Count()
    {
        int n = Picked.Count; _take.Content = n == 0 ? "Take out all" : n == 1 ? "Take out" : "Take out " + n; if (_busy) return; if (_show != null) _show.IsVisible = false; var files = _all.Where(i => !i.Dir).ToList(); _said.Text = files.Count == 0 ? "This zip file is empty." : files.All(f => f.Locked) ? "Locked with a password, so it can only be looked at here." : n > 0 ? "Drag " + (n == 1 ? "it" : "them") + " onto the board or into a folder." : (files.Count == 1 ? "1 file" : files.Count + " files") + "  ·  " + Size(files.Sum(f => f.Size));
    }

    async void Into(Unpack.Item i)
    {
        if (i.Dir) { Go(i.Path); return; } if (i.Locked) { Tell("It is locked with a password."); return; }
        // Nothing starts from inside of a zip file that the app cannot show itself. Programs are taken out first, on purpose.
        if (Playable.FromFile(System.IO.Path.GetFullPath(i.Name)) is not { Kind: not Playable.Music }) { Tell("Take it out to open it in its own program."); return; }
        if (await Passing([i]) is { Count: > 0 } at && OpenFile?.Invoke(at[0]) != true) Tell("It could not be shown here.");
    }
    void Tell(string what) { if (_show != null) _show.IsVisible = false; _said.Text = what; }
    async Task<List<string>?> Passing(List<Unpack.Item> what) => await Work("Getting it ready…", stop => Unpack.TakePassing(Path, what.Select(i => i.Path).ToList(), stop));
    async Task<List<string>?> Work(string says, Func<CancellationToken, List<string>> does)
    {
        if (_busy) return null; _busy = true; Tell(says); var stop = _stop.Token;
        try { return await Task.Run(() => does(stop)); } catch (OperationCanceledException) { return null; } catch (Exception e) when (IsFileTrouble(e)) { _busy = false; Tell("It could not be taken out: " + e.Message); return null; } finally { if (_busy) { _busy = false; Count(); } }
    }

    async void TakeOut()
    {
        if (_busy || TopLevel.GetTopLevel(this) is not { } top) return; var what = Picked.Select(i => i.Path).ToList(); var start = await top.StorageProvider.TryGetFolderFromPathAsync(System.IO.Path.GetDirectoryName(Path)!);
        var got = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Where to put it", SuggestedStartLocation = start }); if (got.FirstOrDefault()?.TryGetLocalPath() is not { } folder) return; var to = folder;
        // All of it goes in a folder of its own, unless it has just one thing in it anyway.
        if (what.Count == 0 && _all.Count(i => Unpack.Up(i.Path) == "") > 1) to = RealFiles.Free(folder, System.IO.Path.GetFileNameWithoutExtension(Path), true);
        if (await Work("Taking it out…", stop => Unpack.Take(Path, what, to, stop)) is not { } done) return; Tell((done.Count == 1 ? "“" + System.IO.Path.GetFileName(done[0]) + "” is" : done.Count + " things are") + " in “" + System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(to)) + "” now.");
        if (_show != null) { var show = Tool(Btn("Show", "Open the folder", () => OpenFolder?.Invoke(to))); show.Margin = _show.Margin; var row = (DockPanel)_show.Parent!; row.Children[row.Children.IndexOf(_show)] = show; DockPanel.SetDock(show, Dock.Right); _show = show; }
    }
    public Action<string>? OpenFolder;

    // ---------- dragging out ----------

    void Press(object? sender, PointerPressedEventArgs e)
    {
        _press = null; _keep = false; if (!e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed || (e.Source as Control)?.DataContext is not Unpack.Item i) return; _press = e; _from = e.GetPosition(_list);
        // A press on one of several that are chosen may be the start of dragging them all, so they stay chosen until the button is let go.
        if (e.ClickCount == 1 && e.KeyModifiers == KeyModifiers.None && Picked is { Count: > 1 } p && p.Contains(i)) { _keep = true; e.Handled = true; _list.Focus(); }
    }
    void Release(object? sender, PointerReleasedEventArgs e) { if (_keep && _press?.Source is Control { DataContext: Unpack.Item i }) { _list.SelectedItems!.Clear(); _list.SelectedItem = i; } _press = null; _keep = false; }
    async void Move(object? sender, PointerEventArgs e)
    {
        if (_press is not { } press || _busy || !e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed) return; var p = e.GetPosition(_list); if (Math.Abs(p.X - _from.X) + Math.Abs(p.Y - _from.Y) < 7) return; _press = null; _keep = false; if ((press.Source as Control)?.DataContext is not Unpack.Item on) return; var what = Picked; if (!what.Contains(on)) what = [on]; if (what.Any(i => i.Locked)) { Tell("It is locked with a password."); return; }
        if (TopLevel.GetTopLevel(this) is not { } top || await Passing(what) is not { Count: > 0 } files) return;
        // Taking out something large takes a moment, and the button may be up again.
        if (Pointing.Read(out _, out bool down) && !down) { Tell("It is ready now. Drag it once more."); return; }
        var data = new DataTransfer(); foreach (var f in files) if ((Directory.Exists(f) ? (IStorageItem?)await top.StorageProvider.TryGetFolderFromPathAsync(f) : await top.StorageProvider.TryGetFileFromPathAsync(f)) is { } item) data.Add(DataTransferItem.CreateFile(item));
        try { await DragDrop.DoDragDropAsync(press, data, DragDropEffects.Copy); } catch (Exception x) when (x is InvalidOperationException or System.Runtime.InteropServices.COMException) { ProblemLog.Add("drag out of zip", x); }
    }
    public override bool Key(KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter && Picked is [var one]) { Into(one); return true; } if (e.Key == Avalonia.Input.Key.Back && _at != "") { Go(Unpack.Up(_at)); return true; } return false;
    }
    public override void Gone() { _stop.Cancel(); _list.ItemsSource = null; }
}
