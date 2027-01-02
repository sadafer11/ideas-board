using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace IdeasBoard;

/// Words in one style. Size in points of the screen, or 0 for the usual one.
public sealed record Snip(string Text, bool Bold = false, bool Slanted = false, bool Under = false, bool Struck = false, bool Mono = false, string? Link = null, Color? Ink = null, Color? Mark = null, double Size = 0, string? Font = null, int Raised = 0);

/// A part of a document that runs from top to bottom.
public abstract record Part
{
    /// A paragraph. Head: 1 to 6 for a heading, 0 for plain words. Sign: what stands before it in a list.
    public sealed record Words(List<Snip> Pieces, int Head = 0, string? Sign = null, double Left = 0, TextAlignment Align = TextAlignment.Left, double Before = 0, double After = 8, int Quoted = 0, double Spacing = 0, Color? Back = null, bool? Ticked = null) : Part;
    public sealed record Code(string Text, string? Language = null) : Part;
    /// Load: gives the bytes of the picture when it comes into view. Zero for a size that is not known.
    public sealed record Picture(Func<byte[]?> Load, double W, double H, string About = "", TextAlignment Align = TextAlignment.Left, double Left = 0) : Part;
    public sealed record Cell(List<Part> Parts, int Across = 1, int Down = 1, Color? Back = null, int At = 0);
    public sealed record Table(List<List<Cell>> Rows, double[] Widths, bool Lines = true, bool Head = false) : Part;
    public sealed record Line : Part;
}

/// How a document looks: its colors, its lettering, and the sheet it lies on.
public sealed record FlowLook(Color Ink, Color Soft, Color Link, Color Edge, Color Tint, FontFamily Text, FontFamily Title, double Size, double Wide, Color? Sheet)
{
    public static FlowLook Page => new(Palette.Ink, Palette.SoftInk, Palette.Accent, Palette.Edge, Palette.Fade(Palette.Ink, 0.07), IdeasBoard.Look.Text, IdeasBoard.Look.Title, 15, 720, null);
    public static FlowLook Paper(double wide, double size) => new(IdeasBoard.Paper.Ink, IdeasBoard.Paper.Soft, IdeasBoard.Paper.Link, IdeasBoard.Paper.Line, IdeasBoard.Paper.Strip, IdeasBoard.Look.Text, IdeasBoard.Look.Text, size, wide, IdeasBoard.Paper.Sheet);
}

/// Shows a document. Only the part in view is made, so that a long one opens as fast as a short one.
public sealed class FlowView : Panel
{
    public static readonly FontFamily Mono = FontFamily.Parse("avares://IdeasBoard/Fonts#GeistMono, Consolas, monospace");
    readonly ScrollViewer _scroll; readonly ItemsControl _items; readonly LayoutTransformControl _sized; readonly Border _sheet; FlowLook _look = FlowLook.Page; readonly Dictionary<Part.Picture, Bitmap?> _made = [];
    public Action<string>? Follow;

    public FlowView()
    {
        _items = new ItemsControl { ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()), ItemTemplate = new FuncDataTemplate<Part>((p, _) => p == null ? null : Make(p, _look.Wide), false) };
        _sheet = new Border { Child = _items, HorizontalAlignment = HorizontalAlignment.Center }; _sized = new LayoutTransformControl { Child = _sheet }; _scroll = new ScrollViewer { Content = _sized, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = true, FocusAdorner = null }; Children.Add(_scroll);
        _scroll.SizeChanged += (_, _) => Room();
    }
    public ScrollViewer Scroll => _scroll;
    static InlineCollection Colored(Part.Code c)
    {
        var to = new InlineCollection(); var text = c.Text.TrimEnd('\n', '\r'); if (c.Language is not { Length: > 0 } l || Tongue.Called(l) is not { } t) { to.Add(new Run(text)); return to; } int state = 0; bool first = true;
        foreach (var line in text.Split('\n'))
        {
            if (!first) to.Add(new Run("\n")); first = false; int at = 0; foreach (var (from, n, ink) in t.Line(line, ref state)) { if (from > at) to.Add(new Run(line[at..from])); to.Add(new Run(line.Substring(from, n)) { Foreground = new SolidColorBrush(Tongue.Shade(ink)) }); at = from + n; } if (at < line.Length) to.Add(new Run(line[at..]));
        }
        return to;
    }
    double _zoom = 1;
    public void Scale(double zoom) { _zoom = zoom; _sized.LayoutTransform = zoom == 1 ? null : new ScaleTransform(zoom, zoom); Room(); }
    /// The words are never wider than the window, and a sheet has room around it when there is some.
    void Room()
    {
        double w = _scroll.Bounds.Width / _zoom; if (w < 10) return; bool sheet = _look.Sheet != null; double side = Math.Clamp(w * 0.07, 16, sheet ? 64 : 40); double wide = Math.Min(w - (sheet && w > _look.Wide + 2 * side ? 32 : 0), _look.Wide + 2 * side);
        _sheet.Width = Math.Max(120, wide); _sheet.Padding = new Thickness(side, sheet ? 44 : 26, side, 60); bool apart = sheet && wide < w - 1; _sheet.Margin = apart ? new Thickness(0, 16, 0, 24) : default; _sheet.CornerRadius = new CornerRadius(apart ? 4 : 0); _sheet.MinHeight = _scroll.Bounds.Height / _zoom - (apart ? 40 : 0);
    }
    public void Show(IReadOnlyList<Part> parts, FlowLook look, bool stay = false)
    {
        var at = _scroll.Offset; _look = look; _sheet.Background = look.Sheet is { } c ? new SolidColorBrush(c) : Brushes.Transparent; _items.ItemsSource = null; _made.Clear(); _items.ItemsSource = parts; Room(); _scroll.Offset = stay ? at : default;
    }
    public void Clean() { _items.ItemsSource = null; foreach (var b in _made.Values) b?.Dispose(); _made.Clear(); }

    static IBrush B(Color c) => new SolidColorBrush(c);
    static readonly double[] Heads = [1, 1.85, 1.5, 1.25, 1.1, 1, 0.95];

    public Control Make(Part p, double wide) => p switch
    {
        Part.Words w => Words(w), Part.Code c => new Border { Background = B(_look.Tint), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 11), Margin = new Thickness(0, 4, 0, 12), Child = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = new SelectableTextBlock { Inlines = Colored(c), FontFamily = Mono, FontSize = _look.Size * 0.88, Foreground = B(_look.Ink), LineHeight = _look.Size * 1.4, SelectionBrush = Picked } } },
        Part.Picture i => Picture(i), Part.Table t => Table(t, wide), _ => new Border { Height = 1, Background = B(_look.Edge), Margin = new Thickness(0, 14) },
    };
    IBrush Picked => B(Palette.Fade(_look.Link, 0.3));

    Control Words(Part.Words w)
    {
        double size = w.Head > 0 && _look.Sheet == null ? _look.Size * Heads[Math.Min(6, w.Head)] : _look.Size; double most = Math.Max(size, w.Pieces.Count == 0 ? 0 : w.Pieces.Max(p => p.Size));
        var t = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, FontSize = size, FontFamily = w.Head > 0 && _look.Sheet == null ? _look.Title : _look.Text, Foreground = B(w.Quoted > 0 ? _look.Soft : _look.Ink), TextAlignment = w.Align, LineHeight = most * (w.Spacing > 0 ? w.Spacing * 1.2 : w.Head > 0 ? 1.3 : _look.Sheet != null ? 1.3 : 1.55), SelectionBrush = Picked };
        var spots = new List<(int From, int To, string Link)>(); int at = 0;
        foreach (var p in w.Pieces)
        {
            if (p.Text == "") continue; var r = new Run(p.Text); if (p.Bold) r.FontWeight = FontWeight.Bold; if (p.Slanted) r.FontStyle = FontStyle.Italic; if (p.Size > 0) r.FontSize = p.Raised != 0 ? p.Size * 0.68 : p.Size; else if (p.Raised != 0) r.FontSize = size * 0.68; if (p.Raised != 0) r.BaselineAlignment = p.Raised > 0 ? BaselineAlignment.Superscript : BaselineAlignment.Subscript;
            if (p.Mono) { r.FontFamily = Mono; if (p.Size == 0) r.FontSize = size * 0.9; r.Background = B(_look.Tint); } else if (p.Font != null) r.FontFamily = Named(p.Font, _look.Text);
            if (p.Mark is { } m) r.Background = B(m); if (p.Ink is { } k) r.Foreground = B(k); if (p.Link != null) { r.Foreground = B(_look.Link); spots.Add((at, at + p.Text.Length, p.Link)); }
            if (p.Under || p.Struck || p.Link != null) { var lines = new TextDecorationCollection(); if (p.Under || p.Link != null) lines.AddRange(TextDecorations.Underline); if (p.Struck) lines.AddRange(TextDecorations.Strikethrough); r.TextDecorations = lines; }
            t.Inlines!.Add(r); at += p.Text.Length;
        }
        if (spots.Count > 0)
        {
            string? On(PointerEventArgs e) { var h = t.TextLayout.HitTestPoint(e.GetPosition(t)); return h.IsInside ? spots.FirstOrDefault(s => h.TextPosition >= s.From && h.TextPosition < s.To).Link : null; } string? down = null;
            t.PointerMoved += (_, e) => { var l = On(e); t.Cursor = new Cursor(l != null ? StandardCursorType.Hand : StandardCursorType.Ibeam); ToolTip.SetTip(t, l); }; t.AddHandler(InputElement.PointerPressedEvent, (_, e) => down = On(e), Avalonia.Interactivity.RoutingStrategies.Tunnel);
            t.AddHandler(InputElement.PointerReleasedEvent, (_, e) => { if (down != null && On(e) == down && string.IsNullOrEmpty(t.SelectedText)) Follow?.Invoke(down); down = null; }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        }
        else t.Cursor = new Cursor(StandardCursorType.Ibeam);
        double before = w.Before > 0 ? w.Before : w.Head > 0 && _look.Sheet == null ? size * 0.7 : 0; Control all = t; if (w.Pieces.Count == 0) t.MinHeight = most * 1.3;
        if (w.Ticked != null || w.Sign != null)
        {
            Control sign = w.Ticked is { } on ? new Border { Width = size * 0.95, Height = size * 0.95, CornerRadius = new CornerRadius(4), BorderBrush = B(on ? _look.Link : _look.Soft), BorderThickness = new Thickness(1.4), Background = on ? B(_look.Link) : Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, size * 0.28, 9, 0), Child = on ? new Icon("tick", size * 0.7, true) { [TextElement.ForegroundProperty] = B(_look.Sheet ?? Palette.Root) } : null }
                : new TextBlock { Text = w.Sign, FontSize = w.Pieces.FirstOrDefault()?.Size is > 0 and var z ? z : size, FontFamily = _look.Text, Foreground = B(_look.Soft), LineHeight = t.LineHeight, TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 0, 8, 0) };
            var row = new Grid { ColumnDefinitions = [new ColumnDefinition(Math.Max(26, w.Left), GridUnitType.Pixel), new ColumnDefinition(1, GridUnitType.Star)] }; Grid.SetColumn(t, 1); row.Children.Add(sign); row.Children.Add(t); row.Margin = new Thickness(0, before, 0, w.After); all = row;
        }
        else t.Margin = new Thickness(w.Left, before, 0, w.After);
        if (w.Back is { } back) all = new Border { Background = B(back), Child = all };
        for (int q = 0; q < w.Quoted; q++) all = new Border { BorderBrush = B(Palette.Fade(_look.Link, 0.55)), BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(14, 2, 0, 0), Child = all };
        return all;
    }
    static readonly Dictionary<string, FontFamily> Fonts = [];
    /// The lettering a document asks for, or the app's own where this PC has none of that name.
    public static FontFamily Named(string name, FontFamily or)
    {
        if (Fonts.TryGetValue(name, out var had)) return had; if (name.Length > 60 || name.Any(c => !char.IsLetterOrDigit(c) && c is not (' ' or '-' or '_'))) return or;
        bool here; try { here = FontManager.Current.SystemFonts.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); } catch (InvalidOperationException) { here = false; } return Fonts[name] = here ? new FontFamily(name) : or;
    }

    Control Picture(Part.Picture p)
    {
        if (!_made.TryGetValue(p, out var made)) _made[p] = made = Made(p.Load, 1600);
        if (made == null) return Words(new Part.Words([new Snip(p.About == "" ? "[A picture that cannot be shown here]" : "[" + p.About + "]", Slanted: true, Ink: _look.Soft)]));
        var size = made.Size; double w = p.W > 0 ? p.W : size.Width, h = p.H > 0 ? p.H : size.Height; if (p.W > 0 && p.H <= 0) h = w * size.Height / size.Width;
        return new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = p.Align switch { TextAlignment.Center => HorizontalAlignment.Center, TextAlignment.Right => HorizontalAlignment.Right, _ => HorizontalAlignment.Left }, Margin = new Thickness(p.Left, 4, 0, 10), Child = new Image { Source = made, Width = w, Height = h, Stretch = Stretch.Fill } };
    }
    /// A picture out of a document, no larger than it is needed. null when it is of a kind that cannot be drawn.
    public static Bitmap? Made(Func<byte[]?> load, int most)
    {
        try
        {
            if (load() is not { Length: > 0 } bytes) return null; using var codec = SkiaSharp.SKCodec.Create(new MemoryStream(bytes)); if (codec == null || (long)codec.Info.Width * codec.Info.Height > 120_000_000) return null;
            using var s = new MemoryStream(bytes); return codec.Info.Width > most ? Bitmap.DecodeToWidth(s, most) : new Bitmap(s);
        }
        catch (Exception e) when (Reader.IsFileTrouble(e)) { return null; }
    }

    Control Table(Part.Table t, double wide)
    {
        var g = new Grid { Margin = new Thickness(0, 2, 0, 0) }; double sum = Math.Max(1, t.Widths.Sum()); foreach (var w in t.Widths) g.ColumnDefinitions.Add(new ColumnDefinition(Math.Max(0.02, w / sum), GridUnitType.Star)); var edge = B(_look.Edge);
        for (int r = 0; r < t.Rows.Count; r++)
        {
            g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            foreach (var c in t.Rows[r])
            {
                if (c.At >= t.Widths.Length) continue; var inside = new StackPanel { Margin = new Thickness(7, 5) }; foreach (var p in c.Parts) inside.Children.Add(Make(p, wide * t.Widths[c.At] / sum)); int down = Math.Min(c.Down, t.Rows.Count - r);
                var b = new Border { Child = inside, Background = c.Back is { } k ? B(k) : t.Head && r == 0 ? B(_look.Tint) : null, BorderBrush = edge, BorderThickness = t.Lines ? new Thickness(c.At == 0 ? 1 : 0, r == 0 ? 1 : 0, 1, 1) : default };
                Grid.SetRow(b, r); Grid.SetColumn(b, c.At); Grid.SetColumnSpan(b, Math.Max(1, Math.Min(c.Across, t.Widths.Length - c.At))); Grid.SetRowSpan(b, Math.Max(1, down)); g.Children.Add(b);
            }
        }
        return g;
    }
}
