using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Writing in a table: a grid of boxes over the board. Tab goes to the next cell, Enter to the one below, and both add a row at the end.
public sealed partial class MainWindow
{
    Pane _tableBox = null!; readonly TextBox _tableName = new() { PlaceholderText = "Name (optional)", FontSize = 16, Padding = new Thickness(8, 6) }; readonly Grid _tableGrid = new(); ScrollViewer _tableScroll = null!; readonly Border _tableSum = new() { VerticalAlignment = VerticalAlignment.Center };
    Note? _tabling; bool _tablingNew, _sums; List<List<TextBox>> _cells = []; (int Row, int Column) _cellAt; Button _rowBtn = null!, _columnBtn = null!;

    void BuildTable()
    {
        _tableScroll = new ScrollViewer { Content = _tableGrid, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var done = Strong(Btn("Done", "Save (Ctrl+Enter)", () => FinishEdit(true))); done.Padding = new Thickness(16, 7); _rowBtn = Btn("Row", "Add, move or remove the row you are in", () => From(_rowBtn, () => TableMenu(true))); _columnBtn = Btn("Column", "Add, move or remove the column you are in", () => From(_columnBtn, () => TableMenu(false)));
        foreach (var b in new[] { _rowBtn, _columnBtn }) { Soft(b); b.Padding = new Thickness(12, 7); }
        var foot = new DockPanel { Margin = new Thickness(2, 8, 0, 0), Children = { Docked(done, Dock.Right), new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { _rowBtn, _columnBtn, _tableSum } } } };
        _tableBox = Panel(new DockPanel { Children = { Docked(_tableName, Dock.Top), Docked(foot, Dock.Bottom), _tableScroll } }, 26); _tableBox.IsVisible = false; _tableBox.Padding = new Thickness(10, 8); _tableBox.BorderThickness = new Thickness(2); _tableBox.Use(Border.BorderBrushProperty, "IbAccent"); _overlay.Children.Add(_tableBox);
        _tableName.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Down) { e.Handled = true; Cell(0, 0); } }; _tableName.TextChanged += (_, _) => TableTyped();
    }
    void TableTyped() { if (_tabling != null && !_writing.IsEnabled) _writing.Start(); }

    void StartTable(Note n, bool isNew)
    {
        _tabling = n; _board.Edited = n; _tablingNew = isNew; _cellAt = (0, 0); _tableName.FontFamily = Look.Title; _tableName.Text = n.Title; _sums = n.Table!.Sum; PutCells(n.Table.Rows); PutSum(); _tableBox.IsVisible = true; _tableScroll.Offset = default; Sync(); if (isNew) Cell(0, 0); else Dispatcher.UIThread.Post(() => Cell(0, 0), DispatcherPriority.Input);
    }
    /// What is written right now, without the empty rows and columns at the end.
    (string Title, TableInfo Table) TableNow()
    {
        var rows = _cells.Select(r => r.Select(b => (b.Text ?? "").Trim()).ToList()).ToList(); while (rows.Count > 1 && rows[^1].All(c => c == "")) rows.RemoveAt(rows.Count - 1);
        while (rows[0].Count > 1 && rows.All(r => r[^1] == "")) foreach (var r in rows) r.RemoveAt(r.Count - 1); return ((_tableName.Text ?? "").Trim(), new TableInfo { Rows = rows, Sum = _sums });
    }
    void FinishTable(bool keep)
    {
        if (_tabling is not { } n) return; var (title, table) = TableNow(); _tabling = null; _board.Edited = null; _tableBox.IsVisible = false; _cells = []; _tableGrid.Children.Clear();
        if (_tablingNew && title == "" && Tables.IsBlank(table)) _board.Discard(n); else if (keep) _board.SetTable(n, title, table, _tablingNew); SaveSoon(); _board.Focus(); Sync();
    }
    void PlaceTable()
    {
        if (_tabling is not { } n) return; var r = _board.ScreenRect(n); double most = Math.Min(_board.Free - 28, 860), high = Math.Max(220, _board.Bounds.Height - BarHeight - 100); _tableBox.Width = Clamp(Math.Max(r.Width, _cells.Count == 0 ? 0 : _cells[0].Count * 118 + 30), 360, most); _tableScroll.MaxHeight = high - 110;
        _tableBox.Measure(new Size(_tableBox.Width, double.PositiveInfinity)); Canvas.SetLeft(_tableBox, Clamp(r.X, 10, _board.Free - _tableBox.Width - 10)); Canvas.SetTop(_tableBox, Clamp(r.Y, BarHeight + 4, _board.Bounds.Height - _tableBox.DesiredSize.Height - 84));
    }

    void PutSum() { var s = Switch(_sums, "the total", () => { _sums = !_sums; PutSum(); TableTyped(); }); _tableSum.Child = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), Children = { Words("Total", 13), s } }; ToolTip.SetTip(_tableSum, "Adds up the columns that hold numbers"); }

    void PutCells(List<List<string>> rows)
    {
        int across = Math.Max(1, rows.Count == 0 ? 1 : rows.Max(r => r.Count)); if (rows.Count == 0) rows = [[""]]; _tableGrid.Children.Clear(); _tableGrid.RowDefinitions.Clear(); _tableGrid.ColumnDefinitions.Clear(); _cells = [];
        for (int c = 0; c < across; c++) _tableGrid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star) { MinWidth = 92 });
        for (int r = 0; r < rows.Count; r++)
        {
            _tableGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); var line = new List<TextBox>(); _cells.Add(line);
            for (int c = 0; c < across; c++)
            {
                int y = r, x = c; var b = new TextBox { Text = c < rows[r].Count ? rows[r][c] : "", FontSize = 13.5, Padding = new Thickness(9, 7), Margin = new Thickness(1.5), TextWrapping = TextWrapping.Wrap, FontFamily = r == 0 ? Look.Title : Look.Text, PlaceholderText = r == 0 ? "Column " + (c + 1) : "", [!TextBox.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb) }.Use(TextBox.BackgroundProperty, r == 0 ? "IbChosen" : "IbGround");
                b.GotFocus += (_, _) => _cellAt = (y, x); b.TextChanged += (_, _) => TableTyped(); b.AddHandler(KeyDownEvent, (_, e) => CellKey(e, y, x), RoutingStrategies.Tunnel); b.PastingFromClipboard += (_, e) => { e.Handled = true; PasteCells(b, y, x); };
                Grid.SetRow(b, r); Grid.SetColumn(b, c); _tableGrid.Children.Add(b); line.Add(b);
            }
        }
    }
    List<List<string>> Typed() => _cells.Select(r => r.Select(b => b.Text ?? "").ToList()).ToList();
    void Cell(int row, int column, bool all = true) { if (_cells.Count == 0) return; row = Math.Clamp(row, 0, _cells.Count - 1); column = Math.Clamp(column, 0, _cells[0].Count - 1); _cellAt = (row, column); var b = _cells[row][column]; Dispatcher.UIThread.Post(() => { b.Focus(); if (all) b.SelectAll(); b.BringIntoView(); }, DispatcherPriority.Input); }
    /// Puts other rows in place, and goes to one of their cells.
    void Retable(List<List<string>> rows, int row, int column) { PutCells(rows); TableTyped(); PlaceTable(); Cell(row, column); }

    void CellKey(KeyEventArgs e, int row, int column)
    {
        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift), ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control); int last = _cells.Count - 1, wide = _cells[0].Count; if (ctrl) return; void More() { var rows = Typed(); rows.Add(Enumerable.Repeat("", wide).ToList()); Retable(rows, last + 1, e.Key == Key.Tab ? 0 : column); }
        switch (e.Key)
        {
            case Key.Tab when shift: if (column > 0) Cell(row, column - 1); else if (row > 0) Cell(row - 1, wide - 1); break;
            case Key.Tab: if (column < wide - 1) Cell(row, column + 1); else if (row < last) Cell(row + 1, 0); else More(); break;
            case Key.Enter when shift: Cell(row - 1, column); break;
            case Key.Enter: if (row < last) Cell(row + 1, column); else More(); break;
            case Key.Up: if (row == 0) _tableName.Focus(); else Cell(row - 1, column); break; case Key.Down: Cell(row + 1, column); break;
            default: return;
        }
        e.Handled = true;
    }

    /// Cells copied from a spreadsheet fill the cells from here on, and the table grows for them.
    async void PasteCells(TextBox box, int row, int column)
    {
        string? text = null; try { if (Clipboard is { } c) text = await c.TryGetTextAsync(); } catch (Exception e) when (e is TimeoutException or System.Runtime.InteropServices.COMException) { } if (string.IsNullOrEmpty(text) || _tabling == null) return; text = text.ReplaceLineEndings("\n").TrimEnd('\n');
        if (!text.Contains('\t') && !text.Contains('\n')) { box.SelectedText = text; return; }
        var some = text.Split('\n').Take(300).Select(Tables.Cells).ToList(); var rows = Typed(); int wide = Math.Min(30, Math.Max(rows[0].Count, column + some.Max(s => s.Count))); while (rows.Count < row + some.Count) rows.Add([]); foreach (var r in rows) while (r.Count < wide) r.Add("");
        for (int y = 0; y < some.Count; y++) for (int x = 0; x < some[y].Count && column + x < wide; x++) rows[row + y][column + x] = some[y][x]; Retable(rows, row, column);
    }

    void TableMenu(bool row)
    {
        var (y, x) = _cellAt; var rows = Typed(); int high = rows.Count, wide = rows[0].Count; y = Math.Min(y, high - 1); x = Math.Min(x, wide - 1); var menu = new StackPanel { MinWidth = 190 }; void Add(string text, bool can, Action act, int toY, int toX) { if (!can) return; menu.Children.Add(Row(text, null, () => { ClosePop(); act(); Retable(rows, toY, toX); })); }
        void Shift(int by) { foreach (var r in rows) (r[x], r[x + by]) = (r[x + by], r[x]); } List<string> Blank() => Enumerable.Repeat("", wide).ToList();
        if (row) { Add("Add above", true, () => rows.Insert(y, Blank()), y, x); Add("Add below", true, () => rows.Insert(y + 1, Blank()), y + 1, x); Part(menu); Add("Move up", y > 0, () => (rows[y], rows[y - 1]) = (rows[y - 1], rows[y]), y - 1, x); Add("Move down", y < high - 1, () => (rows[y], rows[y + 1]) = (rows[y + 1], rows[y]), y + 1, x); Part(menu); Add("Remove this row", high > 1, () => rows.RemoveAt(y), Math.Max(0, y - 1), x); }
        else { Add("Add before", wide < 30, () => rows.ForEach(r => r.Insert(x, "")), y, x); Add("Add after", wide < 30, () => rows.ForEach(r => r.Insert(x + 1, "")), y, x + 1); Part(menu); Add("Move left", x > 0, () => Shift(-1), y, x - 1); Add("Move right", x < wide - 1, () => Shift(1), y, x + 1); Part(menu); Add("Remove this column", wide > 1, () => rows.ForEach(r => r.RemoveAt(x)), y, Math.Max(0, x - 1)); }
        Pop(menu, default);
    }
}
