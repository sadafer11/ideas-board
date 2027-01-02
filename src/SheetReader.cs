using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Shows a spreadsheet, with its sheets along the lower edge.
public sealed class SheetReader : Reader
{
    readonly Cells _cells = new(); readonly ScrollViewer _scroll; readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal, Spacing = 2 }; readonly SelectableTextBlock _said = new() { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0), TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 }; SheetFile? _file; int _page; string? _pageName;

    public SheetReader(string path) : base(path)
    {
        AddEdit("Excel"); _scroll = new ScrollViewer { Content = _cells, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = new ImmutableSolidColorBrush(Paper.Sheet), Focusable = true, FocusAdorner = null }; _cells.In = _scroll; _scroll.ScrollChanged += (_, _) => _cells.InvalidateVisual(); _scroll.SizeChanged += (_, _) => _cells.InvalidateMeasure();
        _said.Use(TextBlock.ForegroundProperty, "IbSoft"); var low = new DockPanel { Height = 34, Margin = new Thickness(4, 0) }; var tabs = new ScrollViewer { Content = _tabs, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, MaxWidth = 460 }; DockPanel.SetDock(tabs, Dock.Left); low.Children.Add(tabs); low.Children.Add(_said);
        tabs.AddHandler(PointerWheelChangedEvent, (_, e) => { tabs.Offset = tabs.Offset.WithX(tabs.Offset.X - (e.Delta.Y + e.Delta.X) * 60); e.Handled = true; }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        var all = new DockPanel(); DockPanel.SetDock(low, Dock.Bottom); all.Children.Add(low); all.Children.Add(_scroll); Children.Add(all); _cells.Chosen += () => _said.Text = _cells.Says() is { Length: > 0 } s ? s : Cut(); WheelZooms(_scroll);
    }
    string Cut() => _file != null && _file.Pages[_page].Cut ? "Only the first part of this very large table is shown." : "";
    public override async Task Open()
    {
        var file = await Task.Run(() => SheetFile.Read(Path)); bool again = _file != null; _file = file; int at = again ? file.Pages.FindIndex(p => p.Name == _pageName) : -1; Turn(at >= 0 ? at : file.First, at >= 0); if (!again) _scroll.Focus();
    }
    void Turn(int page, bool stay = false)
    {
        _page = page; _pageName = _file!.Pages[page].Name; _tabs.Children.Clear(); for (int i = 0; i < _file.Pages.Count; i++) { int to = i; var b = Tool(Btn(_file.Pages[i].Name, "Show this sheet", () => Turn(to))); ToolTip.SetTip(b, null); if (i == page) b.Use(Button.BackgroundProperty, "IbChosen"); _tabs.Children.Add(b); }
        _tabs.IsVisible = _file.Pages.Count > 1; if (!stay) _scroll.Offset = default; _cells.Show(_file, _file.Pages[page]); _said.Text = Cut();
    }
    protected override void Zoomed() => _cells.Scale(Zoom);
    public override bool Key(KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Avalonia.Input.Key.C && string.IsNullOrEmpty(_said.SelectedText) && _cells.Copied() is { } text) { _ = TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(text); return true; }
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key is Avalonia.Input.Key.PageDown or Avalonia.Input.Key.PageUp && e.KeyModifiers.HasFlag(KeyModifiers.Control) && _file != null) { Turn(Math.Clamp(_page + (e.Key == Avalonia.Input.Key.PageDown ? 1 : -1), 0, _file.Pages.Count - 1)); return true; }
        return ZoomKey(e);
    }
    public override void Gone() { _cells.Show(null, null); _file = null; }

    /// The cells. As large as the whole sheet for the scroll bars, but only what is in view is drawn.
    sealed class Cells : Control
    {
        const double Head = 22; public ScrollViewer In = null!; SheetFile? _file; SheetPage? _of; double[] _x = [0], _y = [0]; double _k = 1; (int R, int C) _from = (-1, -1), _to = (-1, -1); bool _held; public event Action? Chosen; readonly Dictionary<(int, int), (int Down, int Across)> _wide = []; readonly Dictionary<(int, int), (int, int)> _under = []; readonly Dictionary<(string, int, double), TextLayout> _laid = [];
        double Side => Math.Max(34, 14 + 7.5 * (_of?.Down ?? 1).ToString().Length);
        public void Show(SheetFile? f, SheetPage? p)
        {
            _file = f; _of = p; _from = _to = (-1, -1); Forget(); _wide.Clear(); _under.Clear(); if (p == null) return; int down = Math.Min(1_048_576, p.Down + 20), across = Math.Min(16_384, Math.Max(p.Across, 1) + 4); _x = new double[across + 1]; _y = new double[down + 1];
            for (int i = 0; i < across; i++) _x[i + 1] = _x[i] + p.Wide.GetValueOrDefault(i, p.UsualWide); for (int i = 0; i < down; i++) _y[i + 1] = _y[i] + High(p, i);
            foreach (var (r, c, d, a) in p.Merged) { if (r >= down || c >= across) continue; _wide[(r, c)] = (d, a); if ((long)d * a < 20_000) for (int i = 0; i < d; i++) for (int j = 0; j < a; j++) if (i + j > 0) _under[(r + i, c + j)] = (r, c); } InvalidateMeasure(); InvalidateVisual();
        }
        /// A row without a height of its own is as high as its largest words.
        double High(SheetPage p, int row)
        {
            if (p.High.TryGetValue(row, out var h)) return h; h = p.UsualHigh; if (p.Rows.TryGetValue(row, out var cells)) foreach (var (c, cell) in cells) { var l = LookOf(cell); if (l.Size * 1.35 > h) h = l.Size * 1.35; if (cell.Text.Length > 0 && (l.Wrap || cell.Text.Contains('\n'))) { double w = Math.Max(20, p.Wide.GetValueOrDefault(c, p.UsualWide) - 8); int lines = cell.Text.Split('\n').Sum(s => Math.Max(1, (int)Math.Ceiling(s.Length * l.Size * 0.5 / w))); h = Math.Max(h, Math.Min(400, lines * l.Size * 1.3 + 4)); } } return h;
        }
        CellLook LookOf(SheetCell c) => _file!.Looks.ElementAtOrDefault(c.Look) ?? _file.Looks[0];
        public void Scale(double k) { var at = In.Offset / _k; _k = k; Forget(); InvalidateMeasure(); InvalidateVisual(); In.Offset = at * k; }
        void Forget() { foreach (var l in _laid.Values) l.Dispose(); _laid.Clear(); }
        protected override Size MeasureOverride(Size z) => new Size(Math.Max((_x[^1] + Side) * _k, In.Viewport.Width), Math.Max((_y[^1] + Head) * _k, In.Viewport.Height));
        static int At(double[] all, double v) { int i = Array.BinarySearch(all, v); if (i < 0) i = ~i - 1; else while (i + 1 < all.Length && all[i + 1] == all[i]) i++; return Math.Clamp(i, 0, all.Length - 2); }

        public override void Render(DrawingContext g)
        {
            if (_of is not { } p || _file == null) return; var o = In.Offset; var view = In.Viewport; g.FillRectangle(new ImmutableSolidColorBrush(Paper.Sheet), new Rect(o.X, o.Y, view.Width, view.Height)); using var clip = g.PushClip(new Rect(o.X, o.Y, view.Width, view.Height)); using var move = g.PushTransform(Matrix.CreateScale(_k, _k) * Matrix.CreateTranslation(o.X, o.Y));
            double w = view.Width / _k, h = view.Height / _k, ox = o.X / _k, oy = o.Y / _k; int sr = Math.Min(p.StillDown, _y.Length - 1), sc = Math.Min(p.StillAcross, _x.Length - 1); double sy = _y[sr], sx = _x[sc]; if (sy > h * 0.6) { sr = 0; sy = 0; } if (sx > w * 0.6) { sc = 0; sx = 0; }
            // What was frozen in the file stays where it is, and the rest moves below it.
            void Part(bool stillX, bool stillY)
            {
                var box = new Rect(Side + (stillX ? 0 : sx), Head + (stillY ? 0 : sy), stillX ? sx : Math.Max(0, w - Side - sx), stillY ? sy : Math.Max(0, h - Head - sy)); if (box.Width <= 0 || box.Height <= 0) return; double dx = stillX ? 0 : ox, dy = stillY ? 0 : oy; using var c = g.PushClip(box); using var t = g.PushTransform(Matrix.CreateTranslation(Side - dx, Head - dy));
                Draw(g, p, stillY ? 0 : Math.Max(sr, At(_y, dy + sy)), stillY ? sr - 1 : At(_y, dy + h - Head), stillX ? 0 : Math.Max(sc, At(_x, dx + sx)), stillX ? sc - 1 : At(_x, dx + w - Side));
            }
            Part(false, false); if (sr > 0) Part(false, true); if (sc > 0) Part(true, false); if (sr > 0 && sc > 0) Part(true, true); var line = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Mix(Paper.Line, Paper.Ink, 0.25)), 1);
            if (sr > 0) g.DrawLine(line, new(0, Head + sy), new(w, Head + sy)); if (sc > 0) g.DrawLine(line, new(Side + sx, 0), new(Side + sx, h)); var strip = new ImmutableSolidColorBrush(Paper.Strip); g.FillRectangle(strip, new Rect(0, 0, w, Head)); g.FillRectangle(strip, new Rect(0, 0, Side, h)); var (r0, r1, c0, c1) = Box(); var on = new ImmutableSolidColorBrush(Palette.Mix(Paper.Strip, Paper.Link, 0.22)); var thin = new ImmutablePen(new ImmutableSolidColorBrush(Paper.Line), 1);
            void Names(int from, int to, double off, double least, bool across)
            {
                using var c = g.PushClip(across ? new Rect(Side + least, 0, Math.Max(0, w - Side - least), Head) : new Rect(0, Head + least, Side, Math.Max(0, h - Head - least)));
                for (int i = from; i <= to; i++) { double a = (across ? _x[i] : _y[i]) - off + (across ? Side : Head), b = (across ? _x[i + 1] : _y[i + 1]) - (across ? _x[i] : _y[i]); if (b < 1) continue; var box = across ? new Rect(a, 0, b, Head) : new Rect(0, a, Side, b); if (r0 >= 0 && (across ? i >= c0 && i <= c1 : i >= r0 && i <= r1)) g.FillRectangle(on, box); g.DrawLine(thin, across ? box.TopRight : box.BottomLeft, box.BottomRight); var name = Lay(across ? SheetPage.Letter(i) : (i + 1).ToString(), -1, 0); g.DrawText_(name, new(box.Center.X - name.Width / 2, box.Center.Y - name.Height / 2)); }
            }
            Names(Math.Max(sc, At(_x, ox + sx)), At(_x, ox + w - Side), ox, sx, true); if (sc > 0) Names(0, sc - 1, 0, 0, true); Names(Math.Max(sr, At(_y, oy + sy)), At(_y, oy + h - Head), oy, sy, false); if (sr > 0) Names(0, sr - 1, 0, 0, false); g.FillRectangle(strip, new Rect(0, 0, Side, Head)); g.DrawLine(thin, new(0, Head), new(w, Head)); g.DrawLine(thin, new(Side, 0), new(Side, h));
            if (_laid.Count > 6000) Forget();
        }

        void Draw(DrawingContext g, SheetPage p, int r0, int r1, int c0, int c1)
        {
            if (r1 < r0 || c1 < c0) return; var thin = new ImmutablePen(new ImmutableSolidColorBrush(Paper.Line), 1); var strong = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Mix(Paper.Line, Paper.Ink, 0.45)), 1); var all = new List<(int R, int C, SheetCell Cell, Rect Box)>(); var tops = new HashSet<(int, int)>();
            if (p.Grid) { for (int c = c0; c <= c1 + 1; c++) g.DrawLine(thin, new(_x[c] - 0.5, _y[r0]), new(_x[c] - 0.5, _y[r1 + 1])); for (int r = r0; r <= r1 + 1; r++) g.DrawLine(thin, new(_x[c0], _y[r] - 0.5), new(_x[c1 + 1], _y[r] - 0.5)); }
            Rect BoxOf(int r, int c) { var (d, a) = _wide.GetValueOrDefault((r, c), (1, 1)); int rr = Math.Min(_y.Length - 1, r + d), cc = Math.Min(_x.Length - 1, c + a); return new(_x[c], _y[r], _x[cc] - _x[c], _y[rr] - _y[r]); }
            for (int r = r0; r <= r1; r++)
            {
                if (_y[r + 1] == _y[r]) continue; p.Rows.TryGetValue(r, out var row);
                // Words that are too long run on from cells on the left that are not in view themselves.
                int start = c0; if (row != null) for (int c = c0 - 1; c >= 0 && c > c0 - 40; c--) if (row.ContainsKey(c)) { start = c; break; }
                for (int c = start; c <= c1; c++) { if (_under.TryGetValue((r, c), out var top)) { if (tops.Add(top) && p.At(top.Item1, top.Item2) is { } t) all.Add((top.Item1, top.Item2, t, BoxOf(top.Item1, top.Item2))); else if (tops.Add(top)) { } continue; } if (row == null || !row.TryGetValue(c, out var cell)) continue; if (_wide.ContainsKey((r, c)) && !tops.Add((r, c))) continue; all.Add((r, c, cell, BoxOf(r, c))); }
            }
            foreach (var (r, c, cell, box) in all) { var l = LookOf(cell); if (l.Back is { } k) g.FillRectangle(new ImmutableSolidColorBrush(k), new Rect(box.X - 1, box.Y - 1, box.Width + 1, box.Height + 1)); else if (_wide.ContainsKey((r, c))) g.FillRectangle(new ImmutableSolidColorBrush(Paper.Sheet), new Rect(box.X, box.Y, box.Width - 1, box.Height - 1)); }
            foreach (var (_, _, cell, box) in all) if (LookOf(cell).Lined) g.DrawRectangle(strong, new Rect(box.X - 0.5, box.Y - 0.5, box.Width, box.Height));
            foreach (var (r, c, cell, box) in all)
            {
                if (cell.Text == "" || box.Width < 2) continue; var l = LookOf(cell); bool wraps = l.Wrap || cell.Text.Contains('\n'); var align = l.Align ?? (cell.Amount ? TextAlignment.Right : cell.Text is "TRUE" or "FALSE" ? TextAlignment.Center : TextAlignment.Left); double pad = 4 + l.Indent * 9, inside = Math.Max(4, box.Width - 4 - pad); var t = Lay(cell.Text, cell.Look, wraps ? inside : 0); double wide = t.WidthIncludingTrailingWhitespace, space = box.Width;
                // An amount that does not fit is never cut: half of it would look like another one.
                if (cell.Amount && wide > inside + 3) { t = Lay(new string('#', Math.Max(1, (int)(inside / 9))), cell.Look, 0); wide = t.Width; }
                else if (!wraps && wide > inside && align == TextAlignment.Left && !_wide.ContainsKey((r, c))) { int k = c + 1; while (k < _x.Length - 1 && space < wide + 8 && !(p.At(r, k) is { Text: not "" }) && !_under.ContainsKey((r, k))) space += _x[k + 1] - _x[k++]; }
                double x = align switch { TextAlignment.Right => box.Right - pad - wide, TextAlignment.Center => box.Center.X - wide / 2, _ => box.X + pad }, y = l.Upright switch { 0 => box.Y + 2, 1 => box.Center.Y - t.Height / 2, _ => box.Bottom - t.Height - 2 }; if (wraps) { x = box.X + pad; if (align != TextAlignment.Left) x = align == TextAlignment.Right ? box.Right - 4 - t.Width : box.Center.X - t.Width / 2; } if (t.Height > box.Height && l.Upright != 2) y = box.Y + 1;
                using var clip = g.PushClip(new Rect(box.X, box.Y, space, box.Height)); if (space > box.Width && l.Back == null && !l.Lined) g.FillRectangle(new ImmutableSolidColorBrush(Paper.Sheet), new Rect(box.X + 1, box.Y, Math.Min(space - 2, pad + wide + 2), box.Height - 1)); g.DrawText_(t, new(x, y));
            }
            var (s0, s1, s2, s3) = Box(); if (s0 >= 0) { var b = new Rect(_x[s2], _y[s0], _x[s3 + 1] - _x[s2], _y[s1 + 1] - _y[s0]); g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Fade(Paper.Link, 0.12)), new ImmutablePen(new ImmutableSolidColorBrush(Paper.Link), 1.6), b.Deflate(0.5)); }
        }
        /// look -1: the names of rows and columns.
        TextLayout Lay(string text, int look, double wraps)
        {
            if (_laid.TryGetValue((text, look, wraps), out var had)) return had; if (look < 0) return _laid[(text, look, wraps)] = new TextLayout(text, new Typeface(Look.Text), 11.5, new ImmutableSolidColorBrush(Paper.Soft)); var l = _file!.Looks.ElementAtOrDefault(look) ?? _file.Looks[0]; var lines = new TextDecorationCollection(); if (l.Under) lines.AddRange(TextDecorations.Underline); if (l.Struck) lines.AddRange(TextDecorations.Strikethrough); if (text.Length > 4000) text = text[..4000];
            return _laid[(text, look, wraps)] = new TextLayout(wraps > 0 ? text : text.ReplaceLineEndings(" "), new Typeface(Look.Text, l.Slanted ? FontStyle.Italic : FontStyle.Normal, l.Bold ? FontWeight.Bold : FontWeight.Normal), l.Size * 0.94, new ImmutableSolidColorBrush(l.Ink ?? Paper.Ink), TextAlignment.Left, wraps > 0 ? TextWrapping.Wrap : TextWrapping.NoWrap, textDecorations: lines, maxWidth: wraps > 0 ? wraps : double.PositiveInfinity);
        }

        // ---------- choosing cells ----------

        (int R0, int R1, int C0, int C1) Box() => _from.R < 0 ? (-1, -1, -1, -1) : (Math.Min(_from.R, _to.R), Math.Max(_from.R, _to.R), Math.Min(_from.C, _to.C), Math.Max(_from.C, _to.C));
        (int, int) CellAt(Point p)
        {
            var o = In.Offset; double x = (p.X - o.X) / _k - Side, y = (p.Y - o.Y) / _k - Head; int sr = _of!.StillDown, sc = _of.StillAcross; if (sr >= _y.Length || _y[sr] > In.Viewport.Height / _k * 0.6) sr = 0; if (sc >= _x.Length || _x[sc] > In.Viewport.Width / _k * 0.6) sc = 0; if (x > _x[sc]) x += o.X / _k; if (y > _y[sr]) y += o.Y / _k; var at = (At(_y, y), At(_x, x)); return _under.TryGetValue(at, out var top) ? top : at;
        }
        protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); if (_of == null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return; In.Focus(); _held = true; _to = CellAt(e.GetPosition(this)); if (!e.KeyModifiers.HasFlag(KeyModifiers.Shift) || _from.R < 0) _from = _to; e.Pointer.Capture(this); e.Handled = true; InvalidateVisual(); Chosen?.Invoke(); }
        protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); if (!_held || _of == null) return; var to = CellAt(e.GetPosition(this)); if (to != _to) { _to = to; InvalidateVisual(); Chosen?.Invoke(); } }
        protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); _held = false; e.Pointer.Capture(null); }
        /// The whole of one cell, which may be cut in the table.
        public string Says() { var (r0, r1, c0, c1) = Box(); return _of == null || r0 < 0 ? "" : r0 == r1 && c0 == c1 ? SheetPage.Letter(c0) + (r0 + 1) + "   " + (_of.At(r0, c0)?.Text.ReplaceLineEndings(" ") ?? "") : SheetPage.Letter(c0) + (r0 + 1) + " to " + SheetPage.Letter(c1) + (r1 + 1) + "   Ctrl+C copies them, also for a table on the board"; }
        public string? Copied()
        {
            var (r0, r1, c0, c1) = Box(); if (_of == null || r0 < 0) return null; r1 = Math.Min(r1, _of.Down - 1); c1 = Math.Min(c1, Math.Max(c0, _of.Across - 1)); var all = new StringBuilder(); for (int r = r0; r <= r1 && all.Length < 20_000_000; r++) { for (int c = c0; c <= c1; c++) { if (c > c0) all.Append('\t'); var s = _of.At(r, c)?.Text ?? ""; all.Append(s.Contains('\t') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s); } if (r < r1) all.Append('\n'); } return all.ToString();
        }
    }
}
static class TextLayoutDraw { public static void DrawText_(this DrawingContext g, TextLayout t, Point at) => t.Draw(g, at); }
