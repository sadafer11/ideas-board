using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// A panel at the right of the board: music, today, the calendar, what you did, the search and the settings. All of them have the same size and place, and one is open at a time.
public sealed class Side
{
    public const double Wide = 352, Room = Wide + 12;
    public readonly Pane Box; public readonly TextBlock Title; public readonly StackPanel Tools = new() { Orientation = Orientation.Horizontal };
    readonly Border _veil = new Border { IsHitTestVisible = false }.Use(Border.BackgroundProperty, "IbSolid"), _tint = new() { Height = 300, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
    public readonly Button? Back; int _turn;
    public bool Open { get; private set; }
    /// What has to be put away with it.
    public Action? Closed;

    public Side(string title, string closes, Control body, Action close, Action? back = null)
    {
        Title = Words(title, 17, "IbInk", Look.Project); Title.TextTrimming = TextTrimming.CharacterEllipsis; Tools.Children.Add(IconBtn("right", closes, close));
        var head = new DockPanel { Height = 40, Margin = new Thickness(0, 0, -8, 4) }; DockPanel.SetDock(Tools, Dock.Right); head.Children.Add(Tools);
        if (back != null) { Back = IconBtn("back", "Back (Esc)", back); Back.Margin = new Thickness(-10, 0, 4, 0); Back.IsVisible = false; DockPanel.SetDock(Back, Dock.Left); head.Children.Add(Back); }
        head.Children.Add(Title); DockPanel.SetDock(head, Dock.Top);
        var all = new DockPanel { Margin = new Thickness(18, 8, 18, 10), Children = { head, body } };
        Box = Panel(new Border { ClipToBounds = true, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel), Child = new Panel { Children = { _veil, _tint, all } } });
        Box.Padding = default; Box.Width = Wide; Box.HorizontalAlignment = HorizontalAlignment.Right; Box.Margin = new Thickness(0, MainWindow.BarHeight, 12, 14); Box.IsVisible = false; Box.Focusable = true; Box.BoxShadow = BoxShadows.Parse("0 14 34 -14 #40000000"); Restyle();
    }
    public void Restyle() { Title.FontFamily = Look.Project; Title.FontSize = Look.ProjectSize(18); _veil.Opacity = Glass.Veil; }
    public void Tint(Color? c) => _tint.Background = c is { } k ? Pictures.Fading(k) : null;
    public void Tint(IBrush? b) => _tint.Background = b;

    /// at once: one takes the place of another, so nothing slides.
    public void Show(bool open, bool atOnce)
    {
        static TransformOperations At(double x) => TransformOperations.Parse("translateX(" + (int)x + "px)"); if (open == Open) return; Open = open; int turn = ++_turn;
        Transitions Slides() => [new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(220), Easing = new CubicEaseOut() }];
        if (atOnce) { Box.Transitions = null; Box.RenderTransform = At(0); Box.IsVisible = open; }
        else if (open) { if (!Box.IsVisible) { Box.Transitions = null; Box.RenderTransform = At(Wide + 24); Box.IsVisible = true; } Dispatcher.UIThread.Post(() => { if (turn == _turn) { Box.Transitions = Slides(); Box.RenderTransform = At(0); } }, DispatcherPriority.Background); }
        else { Box.Transitions = Slides(); Box.RenderTransform = At(Wide + 24); DispatcherTimer.RunOnce(() => { if (turn == _turn) Box.IsVisible = false; }, TimeSpan.FromMilliseconds(230)); }
        if (!open) Closed?.Invoke();
    }

    /// A list that scrolls, as wide as the panel lets it be.
    public static ScrollViewer List(Control inside) => new() { Content = inside, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(-8, 0, -12, 0), Padding = new Thickness(0, 0, 4, 0) };
    public static TextBlock Heading(string text) { var t = Words(text, 12.5, "IbSoft"); t.Margin = new Thickness(8, 12, 8, 3); return t; }

    /// A square for the picture at the start of a line.
    public static Border Tile(Control inside, IBrush ground) => new() { Width = 38, Height = 38, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb), ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center, Child = inside, Background = ground };
    public static Border Tile(Control inside) => new Border { Width = 38, Height = 38, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb), ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center, Child = inside }.Use(Border.BackgroundProperty, "IbGround");
    public static Border Tile(string icon) => Tile(new Icon(icon, 16, true));

    /// A line of a list: its picture, its name with one detail under it, and something short at the end.
    public static Button Line(Control picture, Control name, string? detail, Control? end, Action? act, string? tip = null)
    {
        picture.Margin = new Thickness(0, 0, 12, 0); DockPanel.SetDock(picture, Dock.Left); var line = new DockPanel { Children = { picture } }; if (name is TextBlock n) { n.TextTrimming = TextTrimming.CharacterEllipsis; n.TextWrapping = TextWrapping.NoWrap; }
        if (end != null) { end.Margin = new Thickness(10, 0, 0, 0); end.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(end, Dock.Right); line.Children.Add(end); }
        var words = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { name } }; if (!string.IsNullOrEmpty(detail)) { var d = Words(detail, 12.5, "IbSoft"); d.TextTrimming = TextTrimming.CharacterEllipsis; words.Children.Add(d); } line.Children.Add(words);
        var b = Btn(line, (name as TextBlock)?.Text ?? "", () => act?.Invoke()); ToolTip.SetTip(b, tip); b.MinHeight = 50; b.Padding = new Thickness(8, 5); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Center; return b;
    }
    public static TextBlock Name(string text) => Words(text, 13.5, "IbInk", Look.Title);
}

public sealed partial class MainWindow
{
    Side[] Sides => [_musicSide, _day, _week, _log, _search, _settings]; Side? _side;
    /// What the panel that is open takes from the right side of the board.
    double MusicRoom => _side != null ? Side.Room : 0;

    void OpenSide(Side s, bool focus = true)
    {
        FinishEdit(true); ClosePop(); if (_side == s) return; var was = _side; _side = s; was?.Show(false, true); s.Show(true, was != null); SideChanged(); if (focus) s.Box.Focus();
    }
    void CloseSide(Side s)
    {
        if (_side != s) return; bool had = s.Box.IsKeyboardFocusWithin; _side = null; s.Show(false, false); Across.Forget(); if (had) _board.Focus(); SideChanged();
    }
    void SideChanged()
    {
        ShowHandle(); PlacePage(); Sync();
        foreach (var (b, s) in new[] { (_dayBtn, _day), (_weekBtn, _week), (_logBtn, _log), (_musicBtn, _musicSide), (_menuBtn, _settings) }) if (s.Open) b.Use(Button.BackgroundProperty, "IbChosen"); else b.Background = Brushes.Transparent;
    }
    /// The color of what lies behind the board, for a panel that has none of its own.
    static Color? WallTint => Look.Flat ? null : Palette.Mix(Wall.Of(Settings.Now.WallNow, Palette.Dark, 160).Mean, Palette.Dark ? Color.Parse("#7C8DB8") : Color.Parse("#8FA3D0"), Palette.Dark ? 0.42 : 0.3);
    /// The keys of a panel reach it while it is in use; the board beside it stays usable.
    bool InSide(Side s) => s.Open && s.Box.IsKeyboardFocusWithin;
}
