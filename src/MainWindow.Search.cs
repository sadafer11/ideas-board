using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// One box that finds everything, by words, by date, or both.
public sealed partial class MainWindow
{
    readonly Panel _search = new() { IsVisible = false };
    readonly TextBox _query = new() { PlaceholderText = "Search notes, checklists, links and pictures", FontSize = 17, FontFamily = Look.Text, Padding = new Thickness(10, 9), VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _results = new() { Spacing = 1 };
    readonly TextBlock _found = Words("", 12, "IbSoft");
    readonly Border _calendar = new() { IsVisible = false, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4, 2) };
    readonly ScrollViewer _resultScroll = new() { MaxHeight = 430, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    readonly Panel _chips = new();
    readonly List<(Button Row, Action? Act)> _rows = new(); int _row;
    Search? _index; List<Deed>? _deeds; DateTime? _from, _to; int _when; DateTime _month = DateTime.Today;
    const int MostRows = 60;

    void BuildSearch()
    {
        var back = new Border { Background = Brushes.Transparent }; back.PointerPressed += (_, _) => CloseSearch();
        _resultScroll.Content = _results; _found.Margin = new Thickness(14, 6, 0, 4);
        var top = new DockPanel { Margin = new Thickness(12, 4, 6, 0), Children = { Docked(new Icon("search", 18), Dock.Left), Docked(IconBtn("close", "Close (Esc)", CloseSearch), Dock.Right), _query } };
        var box = Panel(new StackPanel { Spacing = 4, Children = { top, _where, _chips, _tagRow, _calendar, _resultScroll, _found, _foot } }, 26);
        box.Width = 640; box.Padding = new Thickness(8); box.VerticalAlignment = VerticalAlignment.Top; box.HorizontalAlignment = HorizontalAlignment.Center; box.Margin = new Thickness(0, 10, 0, 0);
        _search.Children.Add(back); _search.Children.Add(box);
        _query.TextChanged += (_, _) => { if (_search.IsVisible) Refresh(); };
    }

    /// What can be searched: the board, films and books.
    readonly Panel _where = new() { HorizontalAlignment = HorizontalAlignment.Left, Width = 250 };
    Note? _inside;                  // the search looks only in here
    void Where(int on)
    {
        // on: 0 the board, 1 films, 2 books. Films and books are only there when their apps are on.
        var also = new List<int>(); if (on == 1 || AddIns.On(AddIns.Tmdb) || AddIns.On(AddIns.Letterboxd)) also.Add(1); if (on == 2 || AddIns.On(AddIns.Books)) also.Add(2);
        string[] names = also.Select(k => k == 1 ? "Films" : "Books").ToArray(); void Go(int k, Action board) { var typed = _query.Text; if (k < 0) board(); else if (also[k] == 1) ShowFilms(); else ShowBooks(null); _query.Text = typed; _query.CaretIndex = typed?.Length ?? 0; }
        var near = _inside ?? (_board.Current is { Parent: not null, Rule: null } ? _board.Current : null);
        if (near != null)
        {   // In a project there is one more: only what is in it.
            _where.Width = 290 + 112 * also.Count; _where.IsVisible = true; _where.Children.Clear(); var name = Search.TitleOf(near); if (name.Length > 18) name = name[..16].TrimEnd() + "…";
            _where.Children.Add(Choice(["In " + name, "Everywhere", .. names], on > 0 ? also.IndexOf(on) + 2 : _inside != null ? 0 : 1, i => Go(i - 2, () => SearchIn(i == 0 ? near : null))));
            return;
        }
        _where.Children.Clear(); _where.IsVisible = also.Count > 0; if (also.Count == 0) return; _where.Width = 130 + 122 * also.Count;
        _where.Children.Add(Choice(["On the board", .. names], on > 0 ? also.IndexOf(on) + 1 : 0, i => Go(i - 1, ShowSearch)));
    }

    /// Inside a project, the search starts with what is in it.
    void ShowSearch() => SearchIn(_board.Current is { Parent: not null, Rule: null } ? _board.Current : null);

    void SearchIn(Note? inside)
    {
        if (inside?.Rule != null) inside = null; FinishEdit(true); ClosePop(); _inside = inside; Ask(inside == null ? "Search notes, checklists, links and pictures" : "Search in " + Search.TitleOf(inside), null); Where(0);
        _index = new Search(inside ?? _board.Root); FillTagRow(); _deeds = null; _query.Text = ""; Pick(0);
        _search.IsVisible = true; Refresh();
        Dispatcher.UIThread.Post(() => _query.Focus(), DispatcherPriority.Input);
    }

    void CloseSearch() { _search.IsVisible = false; _list = null; _inside = null; _foot.Children.Clear(); _index = null; _deeds = null; _results.Children.Clear(); _rows.Clear(); _board.Focus(); }

    void Pick(int when)
    {
        _when = when; var today = DateTime.Today;
        (_from, _to) = when switch { 1 => (today, today), 2 => (today.AddDays(-1), today.AddDays(-1)), 3 => (today.AddDays(-6), today), 4 => (today.AddDays(-29), today), 5 => (_from ?? today, _to ?? today), _ => ((DateTime?)null, (DateTime?)null) };
        _deeds = null; _calendar.IsVisible = when == 5; if (when == 5) DrawCalendar();
        _chips.Children.Clear();
        _chips.Children.Add(Choice(["Any time", "Today", "Yesterday", "7 days", "30 days", when == 5 ? Span() : "Pick dates"], when, i => { Pick(i); Refresh(); _query.Focus(); }));
    }

    string Span() => _from == _to ? Day(_from!.Value) : Day(_from!.Value) + " – " + Day(_to!.Value);
    static readonly string[] Months = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    static string Day(DateTime d) => d.Day + " " + Months[d.Month - 1][..3] + (d.Year == DateTime.Today.Year ? "" : " " + d.Year);
    static string LongDay(DateTime d) => d.Date == DateTime.Today ? "Today" : d.Date == DateTime.Today.AddDays(-1) ? "Yesterday" : d.DayOfWeek + " " + d.Day + " " + Months[d.Month - 1] + (d.Year == DateTime.Today.Year ? "" : " " + d.Year);
    static string Hour(DateTimeOffset t) => $"{t.LocalDateTime.Hour}:{t.LocalDateTime.Minute:00}";

    // ---------- choosing dates ----------

    bool _second;   // the next click ends the span
    void DrawCalendar()
    {
        var days = new UniformGrid { Columns = 7 }; var first = new DateTime(_month.Year, _month.Month, 1);
        foreach (var d in new[] { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" }) days.Children.Add(new Border { Height = 24, Child = Centered(Words(d, 11.5, "IbSoft")) });
        for (int i = 0; i < ((int)first.DayOfWeek + 6) % 7; i++) days.Children.Add(new Border());
        var busy = Activity.Days(_month.Year, _month.Month, _board.Root);
        for (int n = 1; n <= DateTime.DaysInMonth(_month.Year, _month.Month); n++)
        {
            var d = first.AddDays(n - 1); bool on = d >= _from && d <= _to;
            var mark = new Avalonia.Controls.Shapes.Ellipse { Width = 4, Height = 4, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 2), Opacity = busy.Contains(n) ? 1 : 0 }.Use(Avalonia.Controls.Shapes.Shape.FillProperty, on ? "IbOnAccent" : "IbAccent");
            var b = Btn(new Panel { Children = { Centered(new TextBlock { Text = n.ToString(), FontSize = 12.5 }), mark } }, busy.Contains(n) ? LongDay(d) + ", worked on" : LongDay(d), () =>
            {
                if (_second && d >= _from) { _to = d; _second = false; } else { _from = _to = d; _second = true; }
                Pick(5); Refresh();
            });
            b.Width = 38; b.Height = 32; b.Padding = new Thickness(0); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Stretch; b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item);
            if (on) Strong(b);
            days.Children.Add(b);
        }
        void Turn(int by) { _month = first.AddMonths(by); DrawCalendar(); }
        var name = Words(Months[_month.Month - 1] + " " + _month.Year, 14); name.HorizontalAlignment = HorizontalAlignment.Center;
        var head = new DockPanel { Children = { Docked(Btn("‹", "Month before", () => Turn(-1)), Dock.Left), Docked(Btn("›", "Month after", () => Turn(1)), Dock.Right), name } };
        var help = Words("Click the first day, then the last. A dot marks a day you worked on something.", 12, "IbSoft"); help.TextWrapping = TextWrapping.Wrap; help.Width = 250; help.Margin = new Thickness(22, 34, 0, 0); help.VerticalAlignment = VerticalAlignment.Top;
        _calendar.Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { new StackPanel { Width = 270, Children = { head, days } }, help } };
    }
    static T Centered<T>(T c) where T : Control { c.HorizontalAlignment = HorizontalAlignment.Center; c.VerticalAlignment = VerticalAlignment.Center; return c; }

    // ---------- results ----------

    void Refresh()
    {
        if (_list != null) { _results.Children.Clear(); _rows.Clear(); _found.Text = ""; _list(_query.Text ?? ""); _resultScroll.Offset = default; Choose(_rows.FindIndex(r => r.Act != null)); return; }
        if (_index == null) return;
        var query = _query.Text ?? ""; var words = Search.Words(query);
        _results.Children.Clear(); _rows.Clear(); int all;
        if (_from == null)
        {
            var hits = _index.Find(query); all = hits.Count;
            if (words.Length == 0 && all > 0) Heading("Last changed");
            foreach (var h in hits.Take(MostRows))
                AddRow(h.Note, Marked(h.Title, words, 15), h.Snippet == null ? null : Marked(h.Snippet, words, 13), Search.PathOf(h.Note.Parent), Day(h.Note.Modified.LocalDateTime));
            _found.Text = words.Length == 0 || all == 0 ? "" : Count(all, "note");
            if (_inside != null && words.Length > 0)
            {   // What is elsewhere is one step away.
                int more = new Search(_board.Root).Find(query).Count - all;
                if (more > 0) { if (all == 0) Heading("Nothing in here"); all = Math.Max(1, all); AddRow("search", Marked(Count(more, "more note") + " outside", [], 14), null, null, "", () => { var typed = _query.Text; SearchIn(null); _query.Text = typed; _query.CaretIndex = typed?.Length ?? 0; }); }
            }
        }
        else
        {
            _deeds ??= Activity.Between(_from.Value, _to!.Value, _board.Root);
            var notes = new Dictionary<string, Note>(); void Walk(Note n) { foreach (var c in n.Own) { notes[c.Id] = c; Walk(c); } } Walk(_inside ?? _board.Root);
            HashSet<string>? match = words.Length == 0 ? null : _index.Find(query).Select(h => h.Note.Id).ToHashSet();
            var list = _deeds.Where(d => _inside == null || notes.ContainsKey(d.Id)).Where(d => match == null || match.Contains(d.Id) || Search.Has(d.Title + "\n" + d.Item, words)).ToList(); all = list.Count;
            DateTime day = default;
            foreach (var d in list.Take(MostRows))
            {
                var on = d.At.LocalDateTime.Date; if (on != day) { day = on; Heading(LongDay(day)); }
                var note = notes.GetValueOrDefault(d.Id);
                string what = d.What switch { "created" => "Added", "edited" => "Edited", "moved" => "Moved", "checked" => "Checked off", "deleted" => "Deleted", "restored" => "Put back", _ => d.What };
                var title = Marked(d.What == "checked" ? d.Item ?? "" : note == null ? d.Title : Search.TitleOf(note), words, 15);
                title.Inlines!.Insert(0, new Run(what + "  ") { Foreground = new SolidColorBrush(Palette.SoftInk) });
                string where = note == null ? d.Where + (d.What == "deleted" ? "" : ", deleted since") : Search.PathOf(d.What == "checked" ? note : note.Parent);
                AddRow(note, title, null, where, Hour(d.At) + (d.Until - d.At > TimeSpan.FromMinutes(1) ? " to " + Hour(d.Until) : ""));
            }
            _found.Text = all == 0 ? "" : Count(all, "action");
        }
        if (all == 0) Heading(_from == null && words.Length == 0 ? "The board is still empty" : words.Length == 0 ? "Nothing was done then" : "Nothing found");
        else if (all > MostRows) _found.Text += $", the first {MostRows} shown";
        _resultScroll.Offset = default; Choose(_rows.FindIndex(r => r.Act != null));
    }
    static string Count(int n, string what) => n + " " + what + (n == 1 ? "" : "s");

    void Heading(string text) { var t = Words(text, 12.5, "IbSoft"); t.Margin = new Thickness(14, 10, 0, 4); _results.Children.Add(t); }

    /// The text with the words that were searched for in the accent color.
    static TextBlock Marked(string text, string[] words, double size)
    {
        var t = Words("", size, size > 14 ? "IbInk" : "IbSoft", size > 14 ? Look.Title : Look.Text); t.TextTrimming = TextTrimming.CharacterEllipsis; t.Inlines = new InlineCollection();
        var folded = Search.Fold(text); int at = 0;
        while (at < text.Length)
        {
            int next = -1, length = 0;
            foreach (var w in words) { int i = folded.IndexOf(w, at, StringComparison.Ordinal); if (i >= 0 && (next < 0 || i < next || i == next && w.Length > length)) { next = i; length = w.Length; } }
            if (next < 0) { t.Inlines.Add(new Run(text[at..])); break; }
            if (next > at) t.Inlines.Add(new Run(text[at..next]));
            t.Inlines.Add(new Run(text.Substring(next, length)) { Foreground = new SolidColorBrush(Palette.Accent) }); at = next + length;
        }
        return t;
    }

    void AddRow(Note? note, TextBlock title, TextBlock? snippet, string path, string time)
    {
        if (note is { Media: { } file } && note.Kind != ElementKind.File)
        {   // What has a picture is shown by its picture.
            var picture = new Image { Stretch = Stretch.UniformToFill, Width = 36, Height = note.IsCard ? 54 : 36 }; ShowSmallFile(picture, file);
            AddRow(new Border { Width = 36, Height = picture.Height, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb), ClipToBounds = true, Child = picture }.Use(Border.BackgroundProperty, "IbGround"), title, snippet, path, time, () => Go(note));
            return;
        }
        AddRow(note == null ? "close" : IconOf(note), title, snippet, path, time, note == null ? null : () => Go(note));
    }
    static string IconOf(Note n) => n.Album != null ? "album" : n.Kind switch { ElementKind.Checklist => "check", ElementKind.Roadmap => "road", ElementKind.Image => "image", ElementKind.Link => n.Film != null ? "film" : "out", ElementKind.File => "file", _ => "text" };

    void AddRow(string picture, TextBlock title, TextBlock? snippet, string? path, string time, Action? act) => AddRow(new Icon(picture, 17), title, snippet, path, time, act);
    void AddRow(Control icon, TextBlock title, TextBlock? snippet, string? path, string time, Action? act)
    {
        icon.Margin = new Thickness(2, 0, 13, 0);
        var text = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { title } }; if (snippet != null) text.Children.Add(snippet);
        if (path != null) { var where = Words(path, 12, "IbSoft"); where.TextTrimming = TextTrimming.PrefixCharacterEllipsis; text.Children.Add(where); }
        var when = Words(time, 12, "IbSoft"); when.Margin = new Thickness(12, 0, 2, 0);
        var b = Btn(new DockPanel { Children = { Docked(icon, Dock.Left), Docked(when, Dock.Right), text } }, title.Text ?? "", () => act?.Invoke()); ToolTip.SetTip(b, null);
        b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Padding = new Thickness(12, 7); b.IsEnabled = act != null; b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item);
        _rows.Add((b, act)); _results.Children.Add(b);
    }

    void Choose(int i)
    {
        if (_row < _rows.Count && _row >= 0) _rows[_row].Row.Background = Brushes.Transparent;
        _row = i; if (i < 0 || i >= _rows.Count) return;
        _rows[i].Row.Use(Button.BackgroundProperty, "IbChosen"); if (i > 0) _rows[i].Row.BringIntoView();
    }

    void Go(Note? n) { if (n == null) return; CloseSearch(); _board.Reveal(n); }

    void SearchKey(KeyEventArgs e, bool ctrl)
    {
        if (e.Key == Key.Escape || (ctrl && e.Key is Key.F or Key.K)) CloseSearch();
        else if (e.Key is Key.Down or Key.Up)
        {
            int d = e.Key == Key.Down ? 1 : -1;
            for (int i = _row + d; i >= 0 && i < _rows.Count; i += d) if (_rows[i].Act != null) { Choose(i); break; }
        }
        else if (e.Key == Key.Enter && _query.IsFocused) { if (_row >= 0 && _row < _rows.Count) _rows[_row].Act?.Invoke(); }
        else return;
        e.Handled = true;
    }
}
