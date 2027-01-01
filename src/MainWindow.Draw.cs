using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The drawing bar, the buttons of a drawing, writing on it, and the buttons that dress the words of a note.
public sealed partial class MainWindow
{
    readonly Pane _pens = Panel(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 }, 24); readonly List<(Tool Tool, Button B)> _penBtns = new();
    readonly StackPanel _inks = new() { Orientation = Orientation.Horizontal }, _widths = new() { Orientation = Orientation.Horizontal }; readonly Border _inkGap = Upright(), _widthGap = Upright();
    static readonly int[] Inks = [0, 14, 9, 2, 7, 5, 10], Papers = [1, 2, 9, 10, 5, 7, 14]; static readonly double[] Wides = [2, 3.5, 7];
    readonly TextBox _markBox = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, PlaceholderText = "Write something", Background = Brushes.Transparent, BorderThickness = new Thickness(0) }; readonly Border _markPaper = new() { IsVisible = false, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb), BorderThickness = new Thickness(2) }; Mark? _marking, _toolsMark; bool _markingNew;
    bool Drawing => _board.Tool != Tool.None;

    static Border Upright() => new Border { Width = 1, Height = 18, Margin = new Thickness(6, 0), VerticalAlignment = VerticalAlignment.Center }.Use(Border.BackgroundProperty, "IbEdge");

    void BuildDraw()
    {
        var row = (StackPanel)_pens.Child!;
        void Add(Tool tool, string icon, string name, string tip) { var b = IconBtn(icon, name + ": " + tip, () => { _board.Tool = tool; MarkPens(); }); _penBtns.Add((tool, b)); row.Children.Add(b); }
        Add(Tool.Move, "move", "Move", "pick, move and change what is there"); row.Children.Add(Upright());
        Add(Tool.Sticky, "sticky", "Sticky note", "click where it should go. On a note it sticks to it");
        Add(Tool.Arrow, "arrow", "Arrow", "drag from one thing to another, or click for a ready-made one");
        Add(Tool.Line, "line", "Line", "drag, or click for a ready-made one");
        Add(Tool.Box, "box", "Box", "drag around something, or click for a ready-made one");
        Add(Tool.Round, "round", "Circle", "drag around something, or click for a ready-made one");
        Add(Tool.Pen, "pen", "Pen", "draw freely");
        Add(Tool.Erase, "eraser", "Eraser", "click or drag over a drawing. Notes stay");
        row.Children.AddRange([_inkGap, _inks, _widthGap, _widths, Upright()]);
        var done = Strong(Btn("Done", "Back to your notes (Esc)", StopDrawing)); done.Padding = new Thickness(15, 7); done[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); row.Children.Add(done);
        _pens.SizeChanged += (_, _) => Dispatcher.UIThread.Post(Places, DispatcherPriority.Loaded); _pens.IsVisible = false; _pens.Margin = new Thickness(14, 14, 14, 18); _pens.HorizontalAlignment = HorizontalAlignment.Center; _pens.VerticalAlignment = VerticalAlignment.Bottom;
        _markBox.Padding = new Thickness(10, 8); _markBox.FontSize = 15; _markPaper.Child = _markBox; _markPaper.Use(Border.BorderBrushProperty, "IbAccent");
        _markBox.AddHandler(KeyDownEvent, (_, e) => { if (e.Key == Key.Escape || e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { FinishMark(); _board.Focus(); e.Handled = true; } }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _markBox.LostFocus += (_, _) => FinishMark(); _markBox.TextChanged += (_, _) => PlaceMarkBox();
        _overlay.Children.Add(_markPaper);
        _board.ToolDone += () => { _board.Tool = Tool.Move; MarkPens(); };
        _board.MarkTextRequested += WriteMark; _board.WebRequested += Start;
        BuildDress();
    }

    void StartDrawing(Tool tool)
    {
        FinishEdit(true); ClosePop();
        if (!_board.CanDraw) { Tell(_board.Current.Album != null ? "An album lays its things out by itself, so there is nothing to draw on. Go out to the board first." : "Go out to the board first, then you can draw on it.", true); return; }
        _board.Tool = tool; MarkPens(); _board.Focus();
    }
    void StopDrawing() { FinishMark(); _board.PickMark(null); _board.Tool = Tool.None; MarkPens(); _board.Focus(); }

    void MarkPens()
    {
        var tool = _board.Tool; _pens.IsVisible = tool != Tool.None; _dock.IsVisible = tool == Tool.None; if (tool == Tool.None) { Sync(); return; }
        foreach (var (t, b) in _penBtns) { b.Background = Brushes.Transparent; if (t == tool) b.Use(Button.BackgroundProperty, "IbChosen"); }
        bool paper = tool == Tool.Sticky, colors = tool is not (Tool.Move or Tool.Erase), widths = colors && !paper;
        // What does not fit the tool goes pale but stays, so that no button moves away under the pointer.
        void Fits(Control c, bool yes) { c.Opacity = yes ? 1 : 0.3; c.IsHitTestVisible = yes; } Fits(_inks, colors); Fits(_widths, widths); _inks.Children.Clear(); _widths.Children.Clear();
        foreach (var c in paper ? Papers : Inks) _inks.Children.Add(ColorBtn(c, paper, c == (paper ? _board.PaperColor : _board.InkColor), () => { if (paper) _board.PaperColor = c; else _board.InkColor = c; MarkPens(); }));
        foreach (var w in Wides) _widths.Children.Add(WidthBtn(w, Math.Abs(w - _board.InkWidth) < 0.1, () => { _board.InkWidth = w; MarkPens(); }));
        Sync();
    }
    static Button ColorBtn(int c, bool paper, bool on, Action act) { var b = Btn(Dot(paper ? BoardView.PaperOf(c) : BoardView.InkOf(c), on, 19), c == 0 && !paper ? "Ink" : Palette.Names[c], act); b.Padding = new Thickness(5); return b; }
    static Button WidthBtn(double w, bool on, Action act)
    {
        var line = new Border { Width = 18, Height = Math.Max(1.5, w * 0.8), CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center }.Use(Border.BackgroundProperty, on ? "IbAccent" : "IbInk");
        var b = Btn(line, w < 3 ? "Thin" : w < 5 ? "Medium" : "Thick", act); b.Width = 32; b.Height = 32; b.Padding = new Thickness(0); b.HorizontalContentAlignment = HorizontalAlignment.Center; b.VerticalContentAlignment = VerticalAlignment.Center; if (on) b.Use(Button.BackgroundProperty, "IbChosen"); return b;
    }

    // ---------- the buttons of a drawing ----------

    void BuildMarkTools(Mark m)
    {
        _toolsMark = m; _toolsFor = null; _toolRow.Children.Clear(); bool paper = m.Kind == MarkKind.Sticky;
        void Again() { _toolsMark = null; Sync(); }
        if (m.HasText) _toolRow.Children.Add(Btn(m.Text == null ? "Write" : "Edit", "Write on it. A double-click does the same", () => WriteMark(m, false)));
        foreach (var c in paper ? Papers : Inks) _toolRow.Children.Add(ColorBtn(c, paper, m.Color == c, () => { _board.ChangeMark(m, x => x.Color = c); if (paper) _board.PaperColor = c; else _board.InkColor = c; Again(); }));
        if (!paper) { _toolRow.Children.Add(Upright()); double now = m.Thick; foreach (var (name, f) in new[] { ("Thinner", 1 / 1.5), ("Thicker", 1.5) }) _toolRow.Children.Add(IconBtn(f < 1 ? "minus" : "plus", name, () => { _board.ChangeMark(m, x => x.Thick *= f); Again(); })); }
        if (m.HasText) _toolRow.Children.Add(Btn("Size", "Ready-made sizes, so that drawings match", () => ShowSizes(BoardView.SizeOf(m), i => _board.SetSize(m, i), m.Kind != MarkKind.Box, m.Kind == MarkKind.Round, _board.MarkRect(m))));
        _toolRow.Children.Add(Upright());
        var on = _board.StuckTo(m); string what = on == null ? "" : "“" + Short(Search.TitleOf(on)) + "”";
        if (on != null) _toolRow.Children.Add(Btn("Unstick", "It sticks to " + what + " and moves with it. Unstick leaves it on the board", () => { _board.SetLoose(m, true); Again(); }));
        else if (m.Loose) _toolRow.Children.Add(Btn("Let it stick", "Sticks to the note it lies on, and moves with it", () => { _board.SetLoose(m, false); if (_board.StuckTo(m) == null) Tell("There is no note under it yet. It will stick to the one you put it on.", true); Again(); }));
        _toolRow.Children.Add(Btn("Copy", "Another one like it", () => _board.CopyMark(m)));
        _toolRow.Children.Add(IconBtn("trash", "Take it away (Delete)", () => _board.RemoveMark()));
    }

    void WriteMark(Mark m, bool isNew)
    {
        FinishEdit(true); _marking = m; _markingNew = isNew; _markBox.Text = m.Text ?? ""; _markBox.FontFamily = Look.Text; _markPaper.IsVisible = true;
        if (m.Kind == MarkKind.Sticky) _markPaper.Background = new SolidColorBrush(BoardView.PaperOf(m.Color)); else _markPaper.Use(Border.BackgroundProperty, "IbSolid");
        PlaceMarkBox(); Sync(); Dispatcher.UIThread.Post(() => { _markBox.Focus(); _markBox.CaretIndex = _markBox.Text?.Length ?? 0; }, DispatcherPriority.Input);
    }
    void PlaceMarkBox()
    {
        if (_marking is not { } m) return; var r = _board.MarkRect(m); double w = Clamp(r.Width, 130, 420); _markPaper.Width = w; _markBox.MinHeight = Clamp(r.Height, 60, 380);
        _markPaper.Measure(new Size(w, double.PositiveInfinity)); double h = Math.Max(_markBox.MinHeight, _markPaper.DesiredSize.Height);
        Canvas.SetLeft(_markPaper, Clamp(r.Center.X - w / 2, 10, _board.Bounds.Width - w - 10)); Canvas.SetTop(_markPaper, Clamp(r.Center.Y - h / 2, BarHeight + 4, Math.Max(BarHeight + 5, _board.Bounds.Height - h - 84)));
    }
    void FinishMark()
    {
        if (_marking is not { } m) return; _marking = null; _markPaper.IsVisible = false; _board.SetMarkText(m, _markBox.Text ?? "", _markingNew); SaveSoon(); _toolsMark = null; Sync();
    }

    // ---------- dressing the words of a note ----------

    readonly StackPanel _dress = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 2, 0, 0) };
    void BuildDress()
    {
        void Add(string icon, string tip, Action act) { var b = IconBtn(icon, tip, act); b.Width = 34; b.Height = 30; _dress.Children.Add(b); }
        void Do(Func<string, int, int, (string, int, int)> how)
        {
            var (text, a, b) = how(_body.Text ?? "", _body.SelectionStart, _body.SelectionEnd); _body.Text = text; _body.Focus(); _body.SelectionStart = a; _body.SelectionEnd = b; if (a == b) _body.CaretIndex = a;
        }
        _bold = () => Do((t, a, b) => Rich.Around(t, a, b, "**")); _slant = () => Do((t, a, b) => Rich.Around(t, a, b, "_"));
        Add("bold", "Bold: select words first (Ctrl+B)", _bold); Add("slanted", "Slanted: select words first (Ctrl+I)", _slant);
        Add("heading", "Heading: makes this line one", () => Do((t, a, b) => Rich.Lines(t, a, b, "# "))); Add("list", "List: makes these lines one", () => Do((t, a, b) => Rich.Lines(t, a, b, "- ")));
        Add("link", "Link: puts the address you copied under the selected words", async () =>
        {
            string? url = null; try { url = Web.Address((Clipboard == null ? null : await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(Clipboard))?.Trim() ?? ""); } catch (Exception) { }
            if (_editing == null) return; if (url == null) { Tell("Copy a web address first, then select the words and press this.", true); return; }
            Do((t, a, b) => { if (a > b) (a, b) = (b, a); var words = b > a ? t[a..b] : Web.Site(url); var now = "[" + words + "](" + url + ")"; return (t[..a] + now + t[b..], a + now.Length, a + now.Length); });
        });
        // Enter in a list goes on with it; on an empty line it ends it.
        _body.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (_editing is not { Holds: true }) return; var text = _body.Text ?? "";
            if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.B) { _bold(); e.Handled = true; return; } if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.I) { _slant(); e.Handled = true; return; }
            if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || _body.SelectionStart != _body.SelectionEnd) return;
            int at = Math.Min(_body.CaretIndex, text.Length), from = at == 0 ? 0 : text.LastIndexOf('\n', at - 1) + 1; if (!text.AsSpan(from).StartsWith("- ") || at < from + 2) return; e.Handled = true;
            if (text[from..at].Trim() == "-") { _body.Text = text.Remove(from, at - from); _body.CaretIndex = from; return; }
            _body.Text = text.Insert(at, "\n- "); _body.CaretIndex = at + 3;
        }, RoutingStrategies.Tunnel);
    }
    Action _bold = () => { }, _slant = () => { };
}
