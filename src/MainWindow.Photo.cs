using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The photo viewer: one picture over the board, with the others of the same place a button away.
public sealed partial class MainWindow
{
    readonly Panel _photo = new() { IsVisible = false }; readonly PhotoView _view = new() { Dims = true, Room = new Thickness(28, 72, 28, 84) };
    readonly TextBlock _photoZoom = Words("100%", 13), _photoCount = Words("", 12, "IbSoft"), _photoName = Words("", 13); Pane _photoBar = null!, _photoCaption = null!; Button _photoBack = null!, _photoOn = null!, _photoWindow = null!; Note? _photoOf, _photoBoard;
    readonly DispatcherTimer _photoRest = new() { Interval = TimeSpan.FromSeconds(2.6) };

    void BuildPhoto()
    {
        _photoBack = IconBtn("left", "The picture before (Left)", () => NextPhoto(-1)); _photoOn = IconBtn("right", "The next picture (Right)", () => NextPhoto(1));
        _photoZoom.Width = 46; _photoZoom.TextAlignment = TextAlignment.Center; _photoCount.Margin = new Thickness(2, 0); _photoWindow = IconBtn("float", "Keep it in a window while you look at other things", () => { if (_photoOf is { } n) { ClosePhoto(); Float(n); } });
        static Control Gap() => new Border { Width = 1, Height = 18, Margin = new Thickness(7, 0), Opacity = 0.6 }.Use(Border.BackgroundProperty, "IbEdge");
        _photoBar = Panel(new StackPanel { Orientation = Orientation.Horizontal, Children = { _photoBack, _photoCount, _photoOn, Gap(), IconBtn("minus", "Smaller (Minus)", () => _view.ZoomBy(-0.4)), _photoZoom, IconBtn("plus", "Larger (Plus)", () => _view.ZoomBy(0.4)), IconBtn("fit", "The whole picture, or its real size (Space)", () => _view.Toggle()),
            Gap(), _photoWindow, IconBtn("out", "Open in its usual app", () => { if (_photoOf is { } n && PhotoPath(n) is { } f) Start(f); }), IconBtn("close", "Back to the board (Esc)", ClosePhoto) } });
        _photoBar.HorizontalAlignment = HorizontalAlignment.Center; _photoBar.VerticalAlignment = VerticalAlignment.Bottom; _photoBar.Margin = new Thickness(0, 0, 0, 20);
        _photoName.TextTrimming = TextTrimming.CharacterEllipsis; _photoName.MaxWidth = 420; _photoCaption = Panel(_photoName, 15); _photoCaption.Padding = new Thickness(13, 6); _photoCaption.IsHitTestVisible = false; _photoCaption.HorizontalAlignment = HorizontalAlignment.Center; _photoCaption.VerticalAlignment = VerticalAlignment.Bottom; _photoCaption.Margin = new Thickness(0, 0, 0, 72);
        foreach (var p in new Control[] { _photoBar, _photoCaption, _dock, _corner, _hint }) p.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(180) }]; _corner.Transitions!.Add(new ThicknessTransition { Property = MarginProperty, Duration = TimeSpan.FromMilliseconds(160) });
        _photo.Children.Add(_view); _photo.Children.Add(_photoCaption); _photo.Children.Add(_photoBar);
        _view.Beside = ClosePhoto; _view.Changed += () => _photoZoom.Text = Math.Round(_view.Zoom * Ui.Sharp(_view) * 100) + "%"; _view.Unreadable += () => { ClosePhoto(); Tell("This picture could not be read.", true); };
        _view.Over = (g, r) => { if (_photoOf is { } n) _board.DrawOnPicture(g, n, r); };
        _photo.AddHandler(PointerMovedEvent, (_, _) => WakePhoto(), Avalonia.Interactivity.RoutingStrategies.Tunnel); _photoRest.Tick += (_, _) => { _photoRest.Stop(); if (!_photoBar.IsPointerOver) _photoBar.Opacity = _photoCaption.Opacity = 0; };
    }
    void WakePhoto() { if (_photoOf == null) return; _photoBar.Opacity = 1; _photoCaption.Opacity = _photoName.Text == "" ? 0 : 1; _photoRest.Stop(); _photoRest.Start(); }

    static string? PhotoPath(Note n) => n.Kind == ElementKind.Image && n.Media != null ? System.IO.Path.Combine(Store.Media, n.Media) : n.Kind == ElementKind.File && n.FilePath is { } f && Pictures.IsPicture(f) ? f : null;
    /// The pictures one can go through: those in the same place, in the order in which one reads them.
    static List<Note> PhotosWith(Note n)
    {
        var all = (n.Parent?.Children ?? [n]).Where(c => PhotoPath(c) != null); if (n.Parent?.Album != null) return all.OrderBy(c => Math.Round(c.Y / 20)).ThenBy(c => c.X).ToList();
        // Pictures about as high as each other count as one row.
        var left = all.OrderBy(c => c.Y).ToList(); var rows = new List<Note>(); while (left.Count > 0) { var top = left[0]; var row = left.Where(c => c.Y < top.Y + top.H / 2).OrderBy(c => c.X).ToList(); rows.AddRange(row); left.RemoveAll(row.Contains); } return rows;
    }

    /// False when there is no such picture any more.
    bool ShowPhoto(Note n, bool fromBoard = true)
    {
        if (PhotoPath(n) is not { } path || !File.Exists(path)) return false; FinishEdit(true); ClosePop(); _board.Select(null);
        var at = fromBoard ? _board.PictureOnScreen(n) : null; _photoOf = n; _photoBoard = _board.Current; _photo.IsVisible = true; _photo.IsHitTestVisible = true; _dock.Opacity = _corner.Opacity = _hint.Opacity = 0;
        _photoName.Text = n.Title != "" ? n.Title : n.Kind == ElementKind.File ? n.FileName ?? "" : ""; _view.Room = new Thickness(28, 72, 28, _photoName.Text == "" ? 84 : 116);
        _view.Show(path, n.Media != null ? Pictures.Get(n.Media, 4000, out _) : null, n.Kind == ElementKind.Image ? n.MediaW : 0, n.Kind == ElementKind.Image ? n.MediaH : 0, at); _board.Lent = at != null ? n : null;
        var all = PhotosWith(n); _photoBack.IsVisible = _photoOn.IsVisible = _photoCount.IsVisible = all.Count > 1; _photoCount.Text = all.IndexOf(n) + 1 + " of " + all.Count;
        WakePhoto(); _view.Focus(); Sync(); return true;
    }
    void NextPhoto(int by)
    {
        if (_photoOf is not { } n) return; var all = PhotosWith(n); if (all.Count < 2) return; int i = all.IndexOf(n);
        for (int k = 1; k < all.Count; k++) if (ShowPhoto(all[((i + by * k) % all.Count + all.Count) % all.Count], false)) return;
    }
    void ClosePhoto()
    {
        if (_photoOf is not { } n) return; _photoOf = null; _photoRest.Stop(); _photoBar.Opacity = _photoCaption.Opacity = 0; _photo.IsHitTestVisible = false; _dock.Opacity = _corner.Opacity = _hint.Opacity = 1;
        var back = _board.PictureOnScreen(n); _board.Lent = back != null ? n : null; _view.Leave(back, () => { _photo.IsVisible = false; _board.Lent = null; }); _board.Focus(); Sync();
    }
    /// The board went somewhere else, or the picture was deleted.
    void CheckPhoto() { if (_photoOf is { } n && (_board.Current != _photoBoard || n.Parent == null || !n.Parent.Children.Contains(n))) ClosePhoto(); }

    void PhotoKey(KeyEventArgs e)
    {
        e.Handled = true; WakePhoto();
        switch (e.Key)
        {
            case Key.Escape or Key.Enter or Key.Back: ClosePhoto(); break;
            case Key.Left or Key.PageUp: NextPhoto(-1); break; case Key.Right or Key.PageDown: NextPhoto(1); break;
            case Key.OemPlus or Key.Add: _view.ZoomBy(0.4); break; case Key.OemMinus or Key.Subtract: _view.ZoomBy(-0.4); break;
            case Key.Space: _view.Toggle(); break; case Key.D0 or Key.NumPad0 or Key.Home: _view.ShowAll(); break;
            default: e.Handled = false; break;
        }
    }
}
