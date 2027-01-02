using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

namespace IdeasBoard;

/// Icons made of dots, seven by seven. '#' is ink, '+' the accent color.
public static class DotIcon
{
    static readonly Dictionary<string, string[]> All = new()
    {
        ["code"] = [".......", "..#..+.", ".#...+.", "#...+..", ".#..+..", "..#+...", "......."],
        ["turn"] = ["..###.#", ".#...##", "#...###", "#......", "#.....#", ".#...#.", "..###.."],
        ["solid"] = ["...#...", ".##.##.", "##...##", "#.#.#.#", "#..+..#", ".#.+.#.", "..###.."],
        ["save"] = ["######.", "#.##.##", "#.##..#", "#.....#", "#.+++.#", "#.+++.#", "#######"],
        ["zip"] = ["####...", "#..##..", "#.+.##.", "#..+.#.", "#.+..#.", "#..+.#.", "######."],
        ["shuffle"] = [".......", "##...##", "..#.#..", "...#...", "..#.#..", "##...##", "......."],
        ["repeat"] = ["....#..", ".#####.", "#...#.#", "#.....#", "#.#...#", ".#####.", "..#...."],
        ["repeat1"] = ["....#..", ".####..", "#...#..", "#....+.", "#.#.++.", ".###.+.", "..#..+."],
        ["sort"] = [".#.....", "###..#.", ".#...#.", ".#...#.", ".#...#.", ".#..###", ".....#."],
        ["plus"] = [".......", "...#...", "...#...", ".#####.", "...#...", "...#...", "......."],
        ["minus"] = [".......", ".......", ".......", ".#####.", ".......", ".......", "......."],
        ["min"] = [".......", ".......", ".......", ".......", ".......", ".#####.", "......."],
        ["full"] = ["....###", ".....##", "....#.#", ".......", "#.#....", "##.....", "###...."],
        ["unfull"] = ["....#.#", "....##.", "....###", ".......", "###....", ".##....", "#.#...."],
        ["max"] = [".......", ".#####.", ".#...#.", ".#...#.", ".#...#.", ".#####.", "......."],
        ["restore"] = ["..#####", "......#", "#####.#", "#...#.#", "#...#.#", "#...#..", "#####.."],
        ["close"] = [".......", ".#...#.", "..#.#..", "...#...", "..#.#..", ".#...#.", "......."],
        ["search"] = [".###...", "#...#..", "#...#..", "#...#..", ".###...", "....#..", ".....#."],
        ["settings"] = ["....#..", "###.###", "....#..", ".......", "..#....", "#.#####", "..#...."],
        ["text"] = ["+++++..", ".......", "#######", ".......", "######.", ".......", "####..."],
        ["check"] = [".......", "......+", ".....+.", "#...+..", ".#.+...", "..+....", "......."],
        ["road"] = ["#.#####", "#......", "#......", "+.+++..", ".......", ".......", "#.####."],
        ["image"] = ["#######", "#...+.#", "#.....#", "#.#...#", "####.##", "#######", "......."],
        ["out"] = ["..#####", ".....##", "....#.#", "...#..#", "..#....", ".#.....", "#......"],
        ["file"] = ["####...", "#..##..", "#...##.", "#....#.", "#.++.#.", "#....#.", "######."],
        ["run"] = [".#.....", ".##....", ".###...", ".####..", ".###...", ".##....", ".#....."],
        ["trash"] = ["..###..", "#######", ".......", ".#.#.#.", ".#.#.#.", ".#.#.#.", ".#####."],
        ["board"] = ["..###..", ".#...#.", "#.....#", "#..+..#", "#.....#", ".#...#.", "..###.."],
        ["film"] = ["#######", "#.#.#.#", "#######", "#..+..#", "#######", "#.#.#.#", "#######"],
        ["game"] = [".......", ".#####.", "#######", "#+###+#", "#######", "##...##", "......."],
        ["music"] = ["..#####", "..#...#", "..#...#", "..#...#", "###.+++", "###.+++", "......."],
        ["tv"] = ["..#.#..", "...#...", "#######", "#.....#", "#..+..#", "#.....#", "#######"],
        ["folder"] = [".......", "###....", "#######", "#.....#", "#.+++.#", "#.....#", "#######"],
        ["page"] = ["#######", "#.++..#", "#.++..#", "#.....#", "#.###.#", "#.##..#", "#######"],
        ["tasks"] = ["##.....", "##.####", ".......", "++.....", "++.####", ".......", "##.###."],
        ["book"] = ["##...##", "#.#.#.#", "#..#..#", "#..#..#", "#..#+.#", "##.#.##", "..###.."],
        ["week"] = ["#.....#", "#######", "#.....#", "#.+...#", "#.....#", "#...+.#", "#######"],
        ["tidy"] = ["##.##.#", "##.##.#", ".......", "##.++.#", "##.++.#", ".......", "##.##.#"],
        ["tag"] = ["####...", "#..##..", "#.+.##.", "#....##", "##..##.", ".####..", "..##..."],
        ["smart"] = ["...#...", "...#...", "..###..", "#######", "..###..", "...#..+", "...#.+."],
        ["map"] = ["##.####", "#.#...#", "#.#.+.#", "#.#...#", "#.#...#", "#.#...#", "####.##"],
        ["reset"] = [".####.+", "#....##", "#...###", ".......", "###...#", "##....#", "+.####."],
        ["bell"] = ["..###..", ".#...#.", ".#...#.", ".#...#.", "#######", ".......", "..++..."],
        ["album"] = ["..####.", "#.#..#.", "#.#..##", "#.#..##", "#.#..##", "..####.", "...++.."],
        ["days"] = [".......", "#.#.#.#", ".......", "#.#.+.#", ".......", "#.+.#..", "......."],
        ["kit"] = [".#####.", "#.....#", "#.##.+#", "#.##..#", "#....##", "#.##..#", ".#####."],
        ["link"] = [".......", ".###...", "#...#..", "#..+.+.", "..#...#", "...###.", "......."],
        ["pen"] = [".....##", "....#.#", "...#.#.", "..#.#..", ".#.#...", "+#.....", "++....."],
        ["menu"] = [".......", "#######", ".......", "#######", ".......", "#######", "......."],
        ["undo"] = ["..#....", ".#.....", "#####..", ".#...#.", "..#...#", "......#", "...###."],
        ["redo"] = ["....#..", ".....#.", "..#####", ".#...#.", "#...#..", "#......", ".###..."],
        ["back"] = ["...#...", "..#....", ".#.....", "#######", ".#.....", "..#....", "...#..."],
        ["export"] = ["...#...", "..###..", ".#.#.#.", "...#...", "#..#..#", "#.....#", "#######"],
        ["paste"] = ["..###..", "###.###", "#.....#", "#.+++.#", "#.....#", "#.++..#", "#######"],
        ["arrow"] = ["..#####", "......#", ".....##", "....#.#", "...#..#", "..#....", ".#....."],
        ["line"] = ["......#", ".....#.", "....#..", "...#...", "..#....", ".#.....", "#......"],
        ["box"] = ["#######", "#.....#", "#.....#", "#.....#", "#.....#", "#.....#", "#######"],
        ["round"] = ["..###..", ".#...#.", "#.....#", "#.....#", "#.....#", ".#...#.", "..###.."],
        ["sticky"] = ["#######", "#.....#", "#.++..#", "#.....#", "#...###", "#...##.", "#####.."],
        ["eraser"] = ["....##.", "...#..#", "..#...#", ".+...#.", "+++.#..", ".+++...", "..+.###"],
        ["move"] = ["#......", "##.....", "###....", "####...", "#####..", "##.....", "#.#...."],
        ["bold"] = [".####..", ".#...#.", ".#...#.", ".####..", ".#...#.", ".#...#.", ".####.."],
        ["slanted"] = ["..####.", "....#..", "....#..", "...#...", "..#....", "..#....", ".####.."],
        ["heading"] = ["#...#..", "#...#..", "#...#..", "#####.+", "#...#.+", "#...#.+", "#...#.+"],
        ["list"] = ["+.#####", ".......", ".......", "+.#####", ".......", ".......", "+.#####"],
        ["float"] = ["#######", "#.....#", "#.....#", "#..####", "#..####", "#..####", "#######"],
        ["globe"] = ["..###..", ".#.#.#.", "#..#..#", "#######", "#..#..#", ".#.#.#.", "..###.."],
        ["play"] = [".#.....", ".###...", ".#####.", ".######", ".#####.", ".###...", ".#....."],
        ["pause"] = [".##.##.", ".##.##.", ".##.##.", ".##.##.", ".##.##.", ".##.##.", ".##.##."],
        ["before"] = ["#....#.", "#...##.", "#..###.", "#.####.", "#..###.", "#...##.", "#....#."],
        ["next"] = [".#....#", ".##...#", ".###..#", ".####.#", ".###..#", ".##...#", ".#....#"],
        ["fit"] = ["##...##", "#.....#", "..###..", "..###..", "..###..", "#.....#", "##...##"],
        ["left"] = ["....#..", "...#...", "..#....", ".#.....", "..#....", "...#...", "....#.."],
        ["right"] = ["..#....", "...#...", "....#..", ".....#.", "....#..", "...#...", "..#...."],
        ["skipback"] = ["...#..#", "..##.##", ".######", "#######", ".######", "..##.##", "...#..#"],
        ["skipon"] = ["#..#...", "##.##..", "######.", "#######", "######.", "##.##..", "#..#..."],
        ["speaker"] = ["...#..#", "..##.#.", "####.#.", "####.#.", "####.#.", "..##.#.", "...#..#"],
        ["mute"] = ["...#...", "..##...", "####.#.", "####..#", "####.#.", "..##...", "...#..."],
        ["pin"] = ["...##..", "...###.", "..#..##", ".#..#..", "#####..", "..#....", ".#....."],
        ["draw"] = ["..##...", ".#..#..", ".#..#..", "..##.++", ".....++", "##...++", "##....."],
        ["devices"] = [".######", ".#....#", "###...#", "#.#...#", "#.#####", "#.#.#..", "#####.."],
        ["pc"] = ["#######", "#.....#", "#.....#", "#.....#", "#######", "...#...", ".#####."],
        ["phone"] = [".#####.", ".#...#.", ".#...#.", ".#...#.", ".#...#.", ".#.#.#.", ".#####."],
        ["soundbox"] = [".#####.", ".#.#.#.", ".#...#.", ".#.#.#.", ".##.##.", ".#.#.#.", ".#####."],
        ["drawer"] = [".#####.", ".#...#.", "#.....#", "##...##", "#.+++.#", "#.....#", "#######"],
        ["tick"] = [".......", "......#", ".....#.", "#...#..", ".#.#...", "..#....", "......."],
        ["today"] = ["#..#..#", ".......", "..+++..", "#.+++.#", "..+++..", ".......", "#..#..#"],
        ["table"] = ["#######", "#+.+.+#", "#######", "#..#..#", "#######", "#..#..#", "#######"],
        ["columns"] = ["##.##.#", "##.##.#", "##.++.#", "##.++.#", "##.....", "##.....", "......."],
        ["part"] = ["..###..", ".#.+.#.", "#..++.#", "#..++.#", "#..++.#", ".#.+.#.", "..###.."],
        ["clock"] = ["..###..", ".#...#.", "#..+..#", "#..+++#", "#.....#", ".#...#.", "..###.."],
        ["more"] = [".......", ".......", ".......", ".#.#.#.", ".......", ".......", "......."],
    };

    public static void Draw(DrawingContext g, string name, Rect box, Color ink, Color accent)
    {
        if (Look.Glass) { LineIcon.Draw(g, name, box, ink); return; }
        double step = box.Width / 7, r = step * 0.42; var rows = All[name];
        IBrush a = new ImmutableSolidColorBrush(ink), b = new ImmutableSolidColorBrush(accent);
        for (int y = 0; y < 7; y++)
            for (int x = 0; x < 7; x++)
                if (rows[y][x] != '.') g.DrawEllipse(rows[y][x] == '+' ? b : a, null, new Point(box.X + (x + 0.5) * step, box.Y + (y + 0.5) * step), r, r);
    }
}

public sealed class Icon : Control
{
    readonly string _name; readonly bool _plain;
    string _shown = ""; public string Name2 { get => _shown; set { if (_shown == value) return; _shown = value; InvalidateVisual(); } }
    /// plain: all dots in the color of the text around it.
    public Icon(string name, double size = 16, bool plain = false) { _name = Name2 = name; _plain = plain; Width = Height = size; VerticalAlignment = VerticalAlignment.Center; HorizontalAlignment = HorizontalAlignment.Center; IsHitTestVisible = false; }
    public override void Render(DrawingContext g)
    {
        var ink = (Avalonia.Controls.Documents.TextElement.GetForeground(this) as ISolidColorBrush)?.Color ?? Palette.Ink;
        DotIcon.Draw(g, Name2, new Rect(Bounds.Size), ink, _plain ? ink : Palette.Accent);
    }
}

/// A slider made of dots: lit up to its value, with a larger dot to hold.
public sealed class DotSlider : Control
{
    public double Low, High = 1, Step; double _value; bool _held, _over; public bool Held => _held;
    public Func<double, Color>? ColorAt;
    /// Upright: its low end is at the bottom.
    public bool Upright;
    public event Action<double>? Changed;
    public double Value { get => _value; set { _value = Math.Clamp(value, Low, High); InvalidateVisual(); } }

    public DotSlider(double low, double high, double value) { Low = low; High = high; _value = Math.Clamp(value, low, high); Step = (high - low) / 40; Height = 30; Focusable = true; Cursor = new Cursor(StandardCursorType.Hand); }

    public override void Render(DrawingContext g)
    {
        g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        // Upright it is the same slider, turned.
        using var turned = Upright ? g.PushTransform(Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(0, Bounds.Height)) : default(DrawingContext.PushedState?);
        double w = (Upright ? Bounds.Height : Bounds.Width) - 18, y = (Upright ? Bounds.Width : Bounds.Height) / 2, part = (Value - Low) / (High - Low);
        if (Look.Glass)
        {
            if (ColorAt == null)
            {
                g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Fade(Palette.Ink, 0.13)), null, new RoundedRect(new Rect(9, y - 2, w, 4), 2)); g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Accent), null, new RoundedRect(new Rect(9, y - 2, w * part, 4), 2));
            }
            else for (int i = 0; i < 48; i++) g.DrawRectangle(new ImmutableSolidColorBrush(ColorAt(Low + (i + 0.5) / 48 * (High - Low))), null, new RoundedRect(new Rect(9 + i * w / 48, y - 4, w / 48 + 0.6, 8), i == 0 ? 4 : 0, i == 47 ? 4 : 0, i == 47 ? 4 : 0, i == 0 ? 4 : 0));
            double k = _held ? 6 : _over || IsFocused ? 5.5 : 4.5; g.DrawEllipse(new ImmutableSolidColorBrush(Palette.Dark ? Color.Parse("#3A3A44") : Colors.White), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Palette.Ink, 0.18)), 1), new Point(9 + part * w, y), 9, 9);
            g.DrawEllipse(new ImmutableSolidColorBrush(ColorAt?.Invoke(Value) ?? Palette.Accent), null, new Point(9 + part * w, y), k, k); return;
        }
        int count = Math.Max(2, (int)(w / 8));
        for (int i = 0; i <= count; i++)
        {
            double t = i / (double)count; bool on = t <= part;
            var c = ColorAt?.Invoke(Low + t * (High - Low)) ?? (on ? Palette.Ink : Palette.Mix(Palette.Edge, Palette.SoftInk, 0.35));
            g.DrawEllipse(new ImmutableSolidColorBrush(c), null, new Point(9 + t * w, y), ColorAt != null || on ? 2 : 1.5, ColorAt != null || on ? 2 : 1.5);
        }
        var at = new Point(9 + part * w, y); var knob = ColorAt?.Invoke(Value) ?? Palette.Accent; double r = _held ? 8 : _over || IsFocused ? 7.5 : 6.5;
        g.DrawEllipse(new ImmutableSolidColorBrush(knob), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Panel), 2.5), at, r, r);
        if (IsFocused) g.DrawEllipse(null, new ImmutablePen(new ImmutableSolidColorBrush(Palette.Ink), 1.2), at, r + 0.5, r + 0.5);
    }

    void Set(double v) { v = Math.Clamp(v, Low, High); if (v == _value) return; _value = v; InvalidateVisual(); Changed?.Invoke(v); }
    void At(PointerEventArgs e) => Set(Low + (Upright ? (Bounds.Height - e.GetPosition(this).Y - 9) / Math.Max(1, Bounds.Height - 18) : (e.GetPosition(this).X - 9) / Math.Max(1, Bounds.Width - 18)) * (High - Low));
    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); _held = true; e.Pointer.Capture(this); Focus(); At(e); e.Handled = true; }
    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); if (_held) At(e); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); _held = false; e.Pointer.Capture(null); InvalidateVisual(); }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); _held = false; InvalidateVisual(); }
    protected override void OnPointerEntered(PointerEventArgs e) { base.OnPointerEntered(e); _over = true; InvalidateVisual(); }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); _over = false; InvalidateVisual(); }
    protected override void OnGotFocus(FocusChangedEventArgs e) { base.OnGotFocus(e); InvalidateVisual(); }
    protected override void OnLostFocus(FocusChangedEventArgs e) { base.OnLostFocus(e); InvalidateVisual(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int d = e.Key is Key.Right or Key.Up ? 1 : e.Key is Key.Left or Key.Down ? -1 : 0;
        if (d != 0) { Set(_value + d * Step); e.Handled = true; }
    }
}

/// The parts every panel is made of, all in the board's own look.
public static class Ui
{
    /// How large the person wants the app's own buttons, panels and words.
    public static double Unit = 1;
    /// How many points of the screen there are to one of this control, for pictures that have to be sharp.
    public static double Sharp(Visual v) => TopLevel.GetTopLevel(v) is { } top ? top.RenderScaling * (v.TransformToVisual(top)?.M11 is > 0.1 and var by ? by : 1) : 1;

    /// Colors and shapes of the few ready-made controls in use. Everything named here follows the theme.
    public static void Apply()
    {
        var r = Application.Current!.Resources;
        void Set(Color c, params string[] keys) { var b = new ImmutableSolidColorBrush(c); foreach (var k in keys) r[k] = b; }
        Set(Palette.Panel, "IbPanel", "ToolTipBackground", "MenuFlyoutPresenterBackground", "FlyoutPresenterBackground");
        Set(Palette.Panel, "IbSolid");
        Set(Palette.Ink, "IbInk", "ToolTipForeground", "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused",
            "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed", "MenuFlyoutItemForeground", "MenuFlyoutItemForegroundPointerOver", "MenuFlyoutItemForegroundPressed");
        Set(Palette.SoftInk, "IbSoft", "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused", "MenuFlyoutItemKeyboardAcceleratorTextForeground", "ButtonForegroundDisabled");
        Set(Palette.Edge, "IbEdge", "ToolTipBorderBrush", "MenuFlyoutPresenterBorderBrush", "FlyoutBorderThemeBrush");
        Set(Palette.Accent, "IbAccent", "SystemControlFocusVisualPrimaryBrush");
        Set(Palette.OnAccent, "IbOnAccent");
        Set(Palette.Mix(Palette.Accent, Palette.Ink, 0.16), "IbAccentPointerOver"); Set(Palette.Mix(Palette.Accent, Palette.Ink, 0.28), "IbAccentPressed");
        bool clear = Look.Liquid; Set(clear ? Colors.Transparent : Palette.Accent, "IbPlay"); Set(clear ? Palette.Ink : Palette.OnAccent, "IbOnPlay");
        Set(clear ? Palette.Fade(Palette.Ink, 0.075) : Palette.Mix(Palette.Accent, Palette.Ink, 0.16), "IbPlayPointerOver"); Set(clear ? Palette.Fade(Palette.Ink, 0.17) : Palette.Mix(Palette.Accent, Palette.Ink, 0.28), "IbPlayPressed");
        Set(Palette.Root, "IbGround");
        Set(Palette.Fade(Palette.Ink, 0.10), "ButtonBackgroundPointerOver", "MenuFlyoutItemBackgroundPointerOver", "IbChosen");
        Set(Palette.Fade(Palette.Ink, 0.17), "ButtonBackgroundPressed", "MenuFlyoutItemBackgroundPressed");
        if (Look.Glass)
        {   // On glass everything is a little more light or a little more shade, never a color of its own.
            Set(Palette.Fade(Colors.White, Palette.Dark ? 0.17 : 0.88), "IbPanel"); Set(Palette.Dark ? Palette.Fade(Colors.White, 0.075) : Palette.Fade(Colors.Black, 0.055), "IbGround"); Set(Palette.Dark ? Palette.Fade(Colors.White, 0.13) : Palette.Fade(Colors.Black, 0.10), "IbEdge");
            Set(Palette.Fade(Palette.Ink, 0.075), "ButtonBackgroundPointerOver", "MenuFlyoutItemBackgroundPointerOver", "IbChosen");
        }
        Set(Colors.Transparent, "SystemControlFocusVisualSecondaryBrush", "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
            "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused", "ScrollBarBackground", "ScrollBarBackgroundPointerOver", "ScrollBarTrackFill", "ScrollBarTrackFillPointerOver",
            "ScrollBarTrackStroke", "ScrollBarTrackStrokePointerOver", "ScrollBarButtonBackground", "ScrollBarButtonBackgroundPointerOver", "ScrollBarButtonBackgroundPressed", "ScrollBarButtonArrowForeground", "ScrollBarButtonArrowForegroundPointerOver", "ScrollBarButtonArrowForegroundPressed");
        Set(Palette.Mix(Palette.Edge, Palette.SoftInk, 0.3), "ScrollBarThumbFill", "ScrollBarPanningThumbBackground", "ScrollBarThumbBackgroundColor");
        Set(Palette.SoftInk, "ScrollBarThumbFillPointerOver", "ScrollBarThumbFillPressed");
        Set(Palette.Fade(Palette.Accent, 0.32), "TextControlSelectionHighlightColor");
        foreach (var k in new[] { "TextControlBorderThemeThickness", "TextControlBorderThemeThicknessFocused", "ButtonBorderThemeThickness" }) r[k] = new Thickness(0);
        r["OverlayCornerRadius"] = new CornerRadius(Rounds.Value(Rounds.Item)); foreach (var k in Rounds.All) r[k] = new CornerRadius(Rounds.Value(k)); r["ToolTipBorderThemeThickness"] = new Thickness(1); r["ToolTipContentThemeFontSize"] = 12.5 * Unit;
        r["MenuFlyoutItemThemePadding"] = new Thickness(14, 7); r["ContentControlThemeFontFamily"] = Look.Buttons; r["SystemAccentColor"] = Palette.Accent;
    }

    public static T Use<T>(this T c, AvaloniaProperty p, string key) where T : Control { c.Bind(p, c.GetResourceObservable(key)); return c; }

    public static TextBlock Words(string text, double size = 13, string color = "IbInk", FontFamily? font = null)
    {
        var t = new TextBlock { Text = text, FontSize = size, VerticalAlignment = VerticalAlignment.Center }.Use(TextBlock.ForegroundProperty, color);
        if (font != null) t.FontFamily = font;
        return t;
    }

    public static Pane Panel(Control child, double radius = 20) =>
        new Pane { Child = child, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel), Padding = new Thickness(5, 4), BoxShadow = BoxShadows.Parse("0 8 22 -10 #30000000") }.Use(Border.BackgroundProperty, "IbPanel");

    public static Button Btn(object content, string tip, Action act)
    {
        var b = new Button { Content = content, FontSize = 13, Padding = new Thickness(10, 6), Background = Brushes.Transparent, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item), Focusable = false, VerticalAlignment = VerticalAlignment.Center };
        // Beside the button, never over it or the next one: a click must not land on the words.
        ToolTip.SetPlacement(b, PlacementMode.Bottom); ToolTip.SetVerticalOffset(b, 6); ToolTip.SetBetweenShowDelay(b, -1);
        ToolTip.SetTip(b, tip); AutomationProperties.SetName(b, content as string ?? tip);
        b.Click += (_, _) => act();
        return b;
    }

    public static Button IconBtn(string icon, string tip, Action act)
    {
        var b = Btn(new Icon(icon, 15, true), tip, act); b.Padding = new Thickness(0); b.Width = 38; b.Height = 32; b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item);
        b.HorizontalContentAlignment = HorizontalAlignment.Center; b.VerticalContentAlignment = VerticalAlignment.Center;
        return b;
    }

    public static Button Strong(Button b) => Filled(b, "IbAccent", "IbOnAccent");
    /// Play and pause: filled like that, but in Crystal glass like everything there.
    public static Button Playing(Button b) => Filled(b, "IbPlay", "IbOnPlay");
    static Button Filled(Button b, string ground, string ink)
    {
        b.Use(Button.BackgroundProperty, ground).Use(Button.ForegroundProperty, ink);
        foreach (var state in new[] { "PointerOver", "Pressed" })
            b.Styles.Add(new Style(x => x.OfType<Button>().Class(":" + state.ToLowerInvariant()).Template().Name("PART_ContentPresenter"))
            {
                Setters = { new Setter(Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, new DynamicResourceExtension(ground + state)), new Setter(Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, new DynamicResourceExtension(ink)) },
            });
        return b;
    }

    /// A button with a soft ground of its own, so that it does not read as plain words.
    public static Button Soft(Button b) { b.Padding = new Thickness(14, 8); return b.Use(Button.BackgroundProperty, "IbGround"); }

    /// Something that is on or off.
    public static Button Switch(bool on, string name, Action act)
    {
        var knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Margin = new Thickness(3), HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left }.Use(Border.BackgroundProperty, on ? "IbOnAccent" : "IbPanel");
        var b = Btn(new Border { Width = 36, Height = 20, CornerRadius = new CornerRadius(10), Child = knob, Opacity = on ? 1 : 0.55 }.Use(Border.BackgroundProperty, on ? "IbAccent" : "IbSoft"), on ? "Turn off " + name : "Turn on " + name, act);
        b.Padding = new Thickness(5, 4); b.Focusable = true; ToolTip.SetTip(b, null); return b;
    }

    /// A row in a menu.
    public static Button Row(string text, string? keys, Action act, string? icon = null)
    {
        var line = new DockPanel(); if (icon != null) { var i = new Icon(icon, 15, true) { Margin = new Thickness(0, 0, 12, 0) }; DockPanel.SetDock(i, Dock.Left); line.Children.Add(i); }
        if (keys != null) { var k = Words(keys, 12, "IbSoft"); k.Margin = new Thickness(26, 0, 0, 0); DockPanel.SetDock(k, Dock.Right); line.Children.Add(k); }
        line.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        var b = Btn(line, text, act); ToolTip.SetTip(b, null); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Padding = new Thickness(13, 8);
        return b;
    }

    /// A choice between a few things, one of them always chosen.
    public static Control Choice(string[] names, int chosen, Action<int> act, bool wrap = false, Action<int, Button>? dress = null)
    {
        var all = new List<Button>(); Panel row = wrap ? new WrapPanel() : new UniformGrid { Rows = 1 };
        void Mark(int on) { for (int i = 0; i < all.Count; i++) { all[i].Background = Brushes.Transparent; if (i == on) all[i].Use(Button.BackgroundProperty, "IbPanel"); } }
        for (int i = 0; i < names.Length; i++)
        {
            int k = i; var b = Btn(names[i], names[i], () => { Mark(k); act(k); }); ToolTip.SetTip(b, null);
            b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Center; b.Focusable = true;
            dress?.Invoke(i, b); all.Add(b); row.Children.Add(b);
        }
        Mark(chosen);
        return new Border { Child = row, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Padding = new Thickness(3) }.Use(Border.BackgroundProperty, "IbGround");
    }
}

/// Nothing of the standard title bar: the window's buttons are part of the board's own top bar.
sealed class NoFrame : IWindowDrawnDecorationsTemplate
{
    public TemplateResult<WindowDrawnDecorationsContent> Build() => new(new WindowDrawnDecorationsContent(), new NameScope());
    object? ITemplate.Build() => Build();
    public static ControlTheme Theme() => new(typeof(WindowDrawnDecorations)) { Setters = { new Setter(WindowDrawnDecorations.TemplateProperty, new NoFrame()) } };
}
