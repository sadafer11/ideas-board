using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Text and Markdown, to read and to write in. Code only to read, with colors.
public sealed class WriteReader : Reader
{
    readonly bool _code, _marked, _fixed; readonly TextEditor _pen; readonly FlowView? _page; readonly Button? _flip, _save; readonly Border _ask; WrittenFile? _file; string _was = ""; bool _writing, _opened;

    public WriteReader(string path, bool code) : base(path)
    {
        var type = System.IO.Path.GetExtension(path); _code = code; _marked = type.ToLowerInvariant() is ".md" or ".markdown"; _fixed = code || Unpack.IsPassing(path);
        _pen = new TextEditor { IsReadOnly = _fixed, ShowLineNumbers = code, WordWrap = !code, HorizontalScrollBarVisibility = code ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled, Padding = code ? new Thickness(8, 12, 12, 12) : new Thickness(26, 20), Background = Brushes.Transparent, BorderThickness = default };
        _pen.Styles.Add(new StyleInclude(new Uri("avares://IdeasBoard")) { Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml") });
        _pen.Options.EnableHyperlinks = _pen.Options.EnableEmailHyperlinks = false; _pen.Options.AllowScrollBelowDocument = false; _pen.Options.HighlightCurrentLine = false; if (code && Tongue.Of(type) is { } t) _pen.TextArea.TextView.LineTransformers.Add(new Colors_(t));
        _ask = new Border { IsVisible = false, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14), HorizontalAlignment = HorizontalAlignment.Center };
        Children.Add(_pen); if (_marked) { _page = new FlowView { Follow = Follow }; Children.Add(_page); } Children.Add(_ask);
        if (!_fixed)
        {
            if (_marked) Tools.Children.Add(_flip = Tool(Btn("Edit", "Write in it (Ctrl+E)", Flip))); Tools.Children.Add(_save = Tool(Strong(Btn("Save", "Save the file (Ctrl+S)", () => Save(null))))); _save.IsVisible = false; _save.Margin = new Thickness(4, 0);
            _pen.TextChanged += (_, _) => { if (_file != null) _save!.IsVisible = Unsaved; };
        }
        else if (!code) _writing = !_marked;
        if (!_marked) _writing = true; WheelZooms(this); Show(); Restyle();
    }

    public override async Task Open()
    {
        var read = await Task.Run(() => WrittenFile.Read(Path)) ?? throw new Cannot("This is not a text file, so it opened in its own program."); _file = read; _was = read.Text; double at = _pen.TextArea.TextView.ScrollOffset.Y; var draft = _opened || _fixed ? null : WrittenFile.PutAside(Path); bool first = !_opened; _opened = true;
        _pen.Document = new TextDocument(draft ?? read.Text); _pen.Document.UndoStack.ClearAll(); if (!first) _pen.ScrollToVerticalOffset(at); if (_save != null) _save.IsVisible = Unsaved;
        if (draft != null && Unsaved) { _writing = true; Ask("You wrote this before, and it is not in the file yet.", ("Keep it", () => { }, true), ("Use the file instead", () => { WrittenFile.Forget(Path); _pen.Document.Text = _was; }, false)); } else if (draft != null) WrittenFile.Forget(Path);
        Show(!first); if (_writing && first) _pen.TextArea.Focus();
    }
    public override bool Unsaved => _file != null && !_fixed && _pen.Document is { } d && (d.TextLength != _was.Length || d.Text != _was);

    void Show(bool stay = false)
    {
        _pen.IsVisible = _writing; if (_page != null) { _page.IsVisible = !_writing; if (!_writing && _file != null) _page.Show(MarkdownFile.Read(_pen.Document.Text, System.IO.Path.GetDirectoryName(Path) ?? ""), FlowLook.Page, stay); }
        if (_flip != null) { _flip.Content = _writing ? "Read" : "Edit"; ToolTip.SetTip(_flip, _writing ? "See it laid out (Ctrl+E)" : "Write in it (Ctrl+E)"); }
    }
    void Flip() { _writing = !_writing; Show(); if (_writing) _pen.TextArea.Focus(); else _page!.Scroll.Focus(); }
    void Follow(string link)
    {
        if (Uri.TryCreate(link, UriKind.Absolute, out var u) && u.Scheme is "https" or "http" or "mailto") { OpenPage?.Invoke(u.AbsoluteUri); return; }
        if (MarkdownFile.Near(link, System.IO.Path.GetDirectoryName(Path) ?? "") is { } file && OpenFile?.Invoke(file) != true) Say?.Invoke("The app cannot show “" + System.IO.Path.GetFileName(file) + "”.");
    }

    // ---------- saving ----------

    void Save(Action? then, bool sure = false)
    {
        if (_file == null || _fixed) return; if (!Unsaved) { then?.Invoke(); return; }
        if (!sure && ChangedOutside) { Ask("Another program has changed this file in the meantime.", ("Save mine", () => Save(then, true), true), ("Use the other one", async () => { WrittenFile.Forget(Path); _file = null; try { await Start(); then?.Invoke(); } catch (Exception e) when (IsFileTrouble(e)) { Say?.Invoke("The file could not be read: " + e.Message); } }, false), ("Cancel", () => { }, false)); return; }
        try { var now = _file with { Text = _pen.Document.Text }; now.Save(Path); _file = now; _was = now.Text; Seen(); WrittenFile.Forget(Path); _save!.IsVisible = false; then?.Invoke(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException) { Ask("It could not be saved: " + e.Message, ("Try again", () => Save(then, sure), true), ("Cancel", () => { }, false)); }
    }
    public override void Settle(Action then)
    {
        if (!Unsaved) { then(); return; } Ask("Save what you changed?", ("Save", () => Save(then), true), ("Don't save", () => { WrittenFile.Forget(Path); _pen.Document.Text = _was; then(); }, false), ("Cancel", () => { }, false));
    }
    public override void PutAside() { if (Unsaved) WrittenFile.PutAside(Path, _pen.Document.Text); }
    /// A question at the lower edge. It goes with any answer.
    void Ask(string what, params (string Text, Action Act, bool Main)[] answers)
    {
        var words = Words(what, 13.5); words.TextWrapping = TextWrapping.Wrap; words.MaxWidth = 300; words.Margin = new Thickness(12, 4, 10, 4); var row = new WrapPanel { Children = { words } };
        foreach (var (text, act, main) in answers) { var b = Btn(text, text, () => { _ask.IsVisible = false; act(); }); ToolTip.SetTip(b, null); b.Padding = new Thickness(13, 7); b.Margin = new Thickness(2); row.Children.Add(main ? Strong(b) : b); }
        _ask.Child = new Border { Child = row, Padding = new Thickness(6), BorderThickness = new Thickness(1), BoxShadow = BoxShadows.Parse("0 8 22 -8 #50000000"), [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel) }.Use(Border.BackgroundProperty, "IbSolid").Use(Border.BorderBrushProperty, "IbEdge"); _ask.IsVisible = true;
    }

    public override bool Key(KeyEventArgs e)
    {
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control); if (e.Key == Avalonia.Input.Key.Escape && _ask.IsVisible) { _ask.IsVisible = false; return true; } if (e.Key == Avalonia.Input.Key.Escape && _pen.SearchPanel is { IsOpened: true } s) { s.Close(); return true; }
        if (ctrl && e.Key == Avalonia.Input.Key.S && !_fixed) { Save(null); return true; } if (ctrl && e.Key == Avalonia.Input.Key.E && _flip != null) { Flip(); return true; } return ZoomKey(e);
    }
    protected override void Zoomed() { _pen.FontSize = (_code ? 13.5 : 15) * Zoom; _page?.Scale(Zoom); }
    public override void Restyle()
    {
        _pen.FontFamily = _code ? FlowView.Mono : Look.Text; _pen.Foreground = new ImmutableSolidColorBrush(Palette.Ink); _pen.LineNumbersForeground = new ImmutableSolidColorBrush(Palette.Fade(Palette.SoftInk, 0.6)); var a = _pen.TextArea; a.SelectionBrush = new ImmutableSolidColorBrush(Palette.Fade(Palette.Accent, 0.32)); a.SelectionForeground = null; a.SelectionBorder = null; a.SelectionCornerRadius = 2; a.CaretBrush = new ImmutableSolidColorBrush(Palette.Ink);
        Zoomed(); a.TextView.Redraw(); if (_file != null && !_writing) Show(true);
    }
    public override void Gone() { _page?.Clean(); _file = null; _pen.Document = new TextDocument(); }

    /// Gives each line its colors. It remembers what every line was still in the middle of, as far as it was needed.
    sealed class Colors_(Tongue tongue) : DocumentColorizingTransformer
    {
        readonly List<int> _states = [0]; TextDocument? _of;
        protected override void ColorizeLine(DocumentLine line)
        {
            var d = CurrentContext.Document; if (_of != d) { _of = d; _states.Clear(); _states.Add(0); }
            // A single line of a megabyte, as some machines write them, stays plain.
            string Of_(DocumentLine l) => l.Length > 20_000 ? "" : d.GetText(l);
            while (_states.Count < line.LineNumber) { int s = _states[^1]; tongue.Line(Of_(d.GetLineByNumber(_states.Count)), ref s); _states.Add(s); }
            int state = _states[line.LineNumber - 1]; foreach (var (at, length, ink) in tongue.Line(Of_(line), ref state)) ChangeLinePart(line.Offset + at, line.Offset + at + length, e => e.TextRunProperties.SetForegroundBrush(new ImmutableSolidColorBrush(Tongue.Shade(ink))));
        }
    }
}
