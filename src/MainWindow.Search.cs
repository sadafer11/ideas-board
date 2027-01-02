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

/// One box that finds everything, by words, by date, or both, and runs anything the app can do.
public sealed partial class MainWindow
{
    Side _search = null!;
    readonly TextBox _query = new() { FontSize = 14, Padding = new Thickness(10, 7), VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _results = new() { Margin = new Thickness(0, 0, 0, 8) };
    readonly TextBlock _found = Words("", 12, "IbSoft");
    readonly Border _calendar = new() { IsVisible = false, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
    ScrollViewer _resultScroll = null!; Button _whenBtn = null!;
    readonly Panel _chips = new();
    readonly List<(Button Row, Action? Act)> _rows = new(); int _row;
    Search? _index; List<Deed>? _deeds; DateTime? _from, _to; int _when; DateTime _month = DateTime.Today;
    const int MostRows = 60;

    void BuildSearch()
    {
        _resultScroll = Side.List(_results); _found.Margin = new Thickness(0, 6, 0, 0); _query[!TextBox.CornerRadiusProperty] = Rounds.Of(Rounds.Field);
        _whenBtn = IconBtn("week", "Only what you did on some days", () => From(_whenBtn, ShowTimes)); _whenBtn.Width = 34; _whenBtn.Height = 30;
        var box = new Border { MinHeight = 40, Margin = new Thickness(0, 4, 0, 0), [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Child = new DockPanel { Margin = new Thickness(13, 0, 4, 0), Children = { Docked(new Icon("search", 15, true), Dock.Left), Docked(_whenBtn, Dock.Right), _query } } }.Use(Border.BackgroundProperty, "IbGround");
        foreach (var c in new Control[] { box, _where, _reach, _chips, _tagRow, _calendar }) DockPanel.SetDock(c, Dock.Top); foreach (var c in new Control[] { _foot, _found }) DockPanel.SetDock(c, Dock.Bottom);
        _search = new("Search", "Put the search away (Esc)", new DockPanel { Children = { box, _where, _reach, _chips, _tagRow, _calendar, _foot, _found, _resultScroll } }, CloseSearch) { Closed = () => { _list = null; _inside = null; _foot.Children.Clear(); _index = null; _deep?.Stop(); _deep = null; _deeds = null; _commands = []; _results.Children.Clear(); _rows.Clear(); } };
        _query.TextChanged += (_, _) => { if (_search.Open) Refresh(); };
    }

    /// What can be searched: the board, films and books.
    readonly Panel _where = new() { Margin = new Thickness(0, 10, 0, 0) };
    Note? _inside;                  // the search looks only in here
    void Where(int on)
    {
        // on: 0 the board, 1 films, 2 books. Films and books are only there when their apps are on.
        var also = new List<int>(); if (on == 1 || AddIns.On(AddIns.Tmdb) || AddIns.On(AddIns.Letterboxd)) also.Add(1); if (on == 2 || AddIns.On(AddIns.Books)) also.Add(2);
        string[] names = also.Select(k => k == 1 ? "Films" : "Books").ToArray(); void Go(int k, Action board) { var typed = _query.Text; if (k < 0) board(); else if (also[k] == 1) ShowFilms(); else ShowBooks(null); _query.Text = typed; _query.CaretIndex = typed?.Length ?? 0; }
        var near = _inside ?? (_board.Current is { Parent: not null, Rule: null } ? _board.Current : null);
        if (near != null)
        {   // In a project there is one more: only what is in it.
            _where.IsVisible = true; _where.Children.Clear(); var name = Search.TitleOf(near); int fits = also.Count switch { 0 => 18, 1 => 12, _ => 8 }; if (name.Length > fits) name = name[..(fits - 2)].TrimEnd() + "…";
            _where.Children.Add(Choice(["In " + name, also.Count == 2 ? "All" : "Everywhere", .. names], on > 0 ? also.IndexOf(on) + 2 : _inside != null ? 0 : 1, i => Go(i - 2, () => SearchIn(i == 0 ? near : null))));
            return;
        }
        _where.Children.Clear(); _where.IsVisible = also.Count > 0; if (also.Count == 0) return;
        _where.Children.Add(Choice(["On the board", .. names], on > 0 ? also.IndexOf(on) + 1 : 0, i => Go(i - 1, ShowSearch)));
    }

    /// Inside a project, the search starts with what is in it.
    void ShowSearch() => SearchIn(Here_ is { Parent: not null, Rule: null } ? Here_ : null);

    void SearchIn(Note? inside) => SearchIn(inside, false);
    void SearchIn(Note? inside, bool actions)
    {
        if (inside?.Rule != null) inside = null; OpenSide(_search, false); _commands = Commands(); _actionsFirst = actions; _inside = inside; Ask("Search", inside == null ? "Search, or type what to do" : "Search in here, or type what to do", null); Where(0);
        _index = new Search(SearchRoots); Reach_(); FillTagRow(); _deeds = null; _query.Text = ""; Pick(0);
        Refresh(); _search.Tint(inside == null ? WallTint : Palette.Led(TopOf(inside)));
        Dispatcher.UIThread.Post(() => _query.Focus(), DispatcherPriority.Input);
    }

    void CloseSearch() => CloseSide(_search);

    // ---------- how far it looks ----------

    readonly WrapPanel _reach = new() { Margin = new Thickness(0, 8, 0, 0) }; DeepSearch? _deep;
    /// What is searched: one project, this board, or all of them.
    List<Note> SearchRoots => _inside != null ? [_inside] : Settings.Now.SearchAll ? [_board.Root, .. Across.Roots()] : [_board.Root];
    /// Two choices under the search: every board, and the words inside documents.
    void Reach_()
    {
        var s = Settings.Now; _reach.Children.Clear(); _reach.IsVisible = true; void Chip(string icon, string text, string tip, bool on, Action act)
        {
            var b = Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Children = { new Icon(on ? "tick" : icon, 12, true), new TextBlock { Text = text, FontSize = 12.5 } } }, tip, () => { act(); SaveSoon(); Reach_(); Refresh(); _query.Focus(); }); if (on) Strong(b); else b.Use(Button.BackgroundProperty, "IbGround"); b.Padding = new Thickness(11, 6); b.Margin = new Thickness(0, 2, 7, 2); Avalonia.Automation.AutomationProperties.SetName(b, text + (on ? ", on" : ", off")); _reach.Children.Add(b);
        }
        if (_inside == null && Boards.All.Count > 1) Chip("board", "All boards", "Also search the boards that are not open", s.SearchAll, () => s.SearchAll = !s.SearchAll);
        Chip("file", "Inside files", "Deep search: also the words in PDFs, Word, Excel, PowerPoint and text files on the board, and in its folders", s.SearchDeep, () => s.SearchDeep = !s.SearchDeep);
        _index = new Search(SearchRoots); Dig(); if (_inside == null && s.SearchAll) LookAcross(() => { if (!_search.Open || _list != null) return; _index = new Search(SearchRoots); Dig(); Refresh(); });
    }
    /// Starts reading the documents, when that is wanted.
    void Dig()
    {
        _deep?.Stop(); _deep = null; if (!Settings.Now.SearchDeep) return; var deep = _deep = new DeepSearch(); _ = deep.Read(SearchRoots, () => { if (_deep == deep && _search.Open && _list == null && (_query.Text ?? "").Trim() != "") Again(); });
        void Again() { var at = _resultScroll.Offset; int row = _row; Refresh(); _resultScroll.Offset = at; if (row > 0 && row < _rows.Count) Choose(row); }
    }
    /// Where a note lies, with the name of its board when that is another one.
    static string Where_(Note n) { var path = Search.PathOf(n.Parent); return Across.BoardOf(n) is { } far ? far.Name + (path.IndexOf(" › ", StringComparison.Ordinal) is > 0 and var i ? path[i..] : "") : path; }

    static readonly string[] Times = ["Any time", "Today", "Yesterday", "The last 7 days", "The last 30 days"];
    void ShowTimes()
    {
        var menu = new StackPanel { MinWidth = 190 }; void Add(string text, int k) => menu.Children.Add(Row(text, k == _when ? "✓" : null, () => { ClosePop(); Pick(k); Refresh(); _query.Focus(); }));
        for (int i = 0; i < Times.Length; i++) Add(Times[i], i); Add("Pick dates…", 5); Pop(menu, default);
    }

    void Pick(int when)
    {
        _when = when; var today = DateTime.Today;
        (_from, _to) = when switch { 1 => (today, today), 2 => (today.AddDays(-1), today.AddDays(-1)), 3 => (today.AddDays(-6), today), 4 => (today.AddDays(-29), today), 5 => (_from ?? today, _to ?? today), _ => ((DateTime?)null, (DateTime?)null) };
        _deeds = null; _calendar.IsVisible = when == 5; if (when == 5) DrawCalendar();
        _chips.Children.Clear();
        _chips.IsVisible = when > 0; if (when == 0) return;
        // What the search is narrowed to, with a way out of it.
        var off = IconBtn("close", "Any time", () => { Pick(0); Refresh(); _query.Focus(); }); off.Width = 30; off.Height = 28;
        _chips.Children.Add(new DockPanel { Margin = new Thickness(2, 8, 0, 0), Children = { Docked(off, Dock.Right), Words("What you did  ·  " + (when == 5 ? Span() : Times[when].ToLowerInvariant()), 13, "IbSoft") } });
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
        var help = Words("Click the first day, then the last. A dot marks a day you worked on something.", 12, "IbSoft"); help.TextWrapping = TextWrapping.Wrap; help.Margin = new Thickness(4, 6, 0, 0);
        _calendar.Child = new StackPanel { Width = 270, Children = { head, days, help } };
    }
    static T Centered<T>(T c) where T : Control { c.HorizontalAlignment = HorizontalAlignment.Center; c.VerticalAlignment = VerticalAlignment.Center; return c; }

    // ---------- results ----------

    void Refresh()
    {
        if (_list != null) { _results.Children.Clear(); _rows.Clear(); _found.Text = ""; _found.IsVisible = false; _list(_query.Text ?? ""); _resultScroll.Offset = default; Choose(_rows.FindIndex(r => r.Act != null)); return; }
        if (_index == null) return;
        var query = _query.Text ?? ""; var words = Search.Words(query);
        _results.Children.Clear(); _rows.Clear(); int all;
        if (_from == null)
        {
            var hits = _index.Find(query); all = hits.Count;
            // Projects by that name first, then the notes. What the app can do stands between the best ones and the rest.
            if (words.Length > 0) hits = hits.OrderByDescending(h => h.Note.IsProject && Search.Has(h.Title, words)).ToList(); int first = words.Length == 0 ? 6 : 8;
            void Notes(int from, int most, string name) { if (hits.Count <= from) return; Heading(name); foreach (var h in hits.Skip(from).Take(most)) AddRow(h.Note, Marked(h.Title, words, 15), h.Snippet == null ? null : Marked(h.Snippet, words, 13), Where_(h.Note), h.Note is { IsProject: true, Progress: { All: > 0 } p } ? p.Done + "/" + p.All : Day(h.Note.Modified.LocalDateTime)); }
            var acts = _commands.Where(a => Search.Has(a.Name, words)).ToList(); void Actions() { if (acts.Count == 0) return; Heading("Actions"); foreach (var a in acts) AddRow(a.Icon, Marked(a.Name, words, 15), null, null, a.Keys, () => { CloseSearch(); a.Act(); }); }
            if (_actionsFirst) Actions(); Notes(0, first, words.Length == 0 ? "Last changed" : "On the board"); if (!_actionsFirst) Actions(); if (words.Length > 0) Notes(first, MostRows - first, "More on the board"); if (words.Length > 0 && _deep is { } deep) all += Inside_(deep, words, hits);
            _found.Text = words.Length == 0 || all == 0 ? "" : Count(hits.Count, "note") + (all > hits.Count ? ", " + Count(all - hits.Count, "file") + " by what is inside" : "");
            if (_inside != null && words.Length > 0)
            {   // What is elsewhere is one step away.
                int more = new Search(Settings.Now.SearchAll ? [_board.Root, .. Across.Roots()] : [_board.Root]).Find(query).Count - hits.Count;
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
        if (all == 0 && (_from != null || _rows.Count == 0)) Heading(_from == null && words.Length == 0 ? "The board is still empty" : words.Length == 0 ? "Nothing was done then" : "Nothing found");
        else if (all > MostRows) _found.Text += $", the first {MostRows} shown"; _found.IsVisible = _found.Text != "";
        _resultScroll.Offset = default; Choose(_rows.FindIndex(r => r.Act != null));
    }
    /// What was found inside documents, each with the words around it.
    int Inside_(DeepSearch deep, string[] words, List<Hit> hits)
    {
        var found = deep.Find(words, 30); bool still = !deep.Ready; if (found.Count > 0 || still || deep.Online > 0) Heading(still ? "Inside files  ·  read " + deep.Done + " of " + deep.All : "Inside files");
        foreach (var h in found) AddRow("file", Marked(System.IO.Path.GetFileName(h.File), words, 15), Marked(h.Snippet.Replace('\n', ' '), words, 13), Where_(h.Note) + (h.Note.FilePath != h.File ? " › " + Search.TitleOf(h.Note) : ""), h.Page > 0 ? "page " + h.Page : "", () => Go(h.Note));
        if (found.Count == 0 && !still && deep.Online > 0) Heading(Count(deep.Online, "file") + " only online, so not read"); return found.Count;
    }
    static string Count(int n, string what) => n + " " + what + (n == 1 ? "" : "s");

    void Heading(string text) { var t = Side.Heading(text); t.TextWrapping = TextWrapping.Wrap; _results.Children.Add(t); }

    /// The text with the words that were searched for in the accent color.
    static TextBlock Marked(string text, string[] words, double size)
    {
        var t = Words("", size > 14 ? 13.5 : 12.5, size > 14 ? "IbInk" : "IbSoft", size > 14 ? Look.Title : Look.Text); t.TextTrimming = TextTrimming.CharacterEllipsis; t.Inlines = new InlineCollection();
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
            var picture = new Image { Stretch = Stretch.UniformToFill, Width = 38, Height = note.IsCard ? 56 : 38 }; ShowSmallFile(picture, file); var tile = Side.Tile(picture); tile.Height = picture.Height;
            AddRow(tile, title, snippet, path, time, () => Go(note));
            return;
        }
        AddRow(note == null ? "close" : IconOf(note), title, snippet, path, time, note == null ? null : () => Go(note));
    }
    static string IconOf(Note n) => n.Live is { } live ? LiveIcon(live) : n.Album != null ? "album" : n.IsProject ? "board" : n.Kind switch { ElementKind.Checklist => "check", ElementKind.Roadmap => "road", ElementKind.Table => "table", ElementKind.Image => "image", ElementKind.Link => n.Film != null ? "film" : "out", ElementKind.File => "file", _ => "text" };

    void AddRow(string picture, TextBlock title, TextBlock? snippet, string? path, string time, Action? act) => AddRow(Side.Tile(picture), title, snippet, path, time, act);
    void AddRow(Control icon, TextBlock title, TextBlock? snippet, string? path, string time, Action? act)
    {
        var text = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { title } }; title.TextWrapping = TextWrapping.NoWrap; if (snippet != null) text.Children.Add(snippet);
        if (path != null) { var where = Words(path, 12.5, "IbSoft"); where.TextTrimming = TextTrimming.PrefixCharacterEllipsis; text.Children.Add(where); }
        var b = Side.Line(icon, text, null, time == "" ? null : Words(time, 12, "IbSoft"), act, null); Avalonia.Automation.AutomationProperties.SetName(b, title.Inlines is { Count: > 0 } w ? string.Concat(w.OfType<Run>().Select(r => r.Text)) : title.Text ?? ""); b.IsEnabled = act != null;
        _rows.Add((b, act)); _results.Children.Add(b);
    }

    void Choose(int i)
    {
        if (_row < _rows.Count && _row >= 0) _rows[_row].Row.Background = Brushes.Transparent;
        _row = i; if (i < 0 || i >= _rows.Count) return;
        _rows[i].Row.Use(Button.BackgroundProperty, "IbChosen"); if (i > 0) _rows[i].Row.BringIntoView();
    }

    void Go(Note? n) { if (n == null) return; if (Across.BoardOf(n) != null) { GoTo(n); return; } CloseSearch(); if (n is { IsProject: true, Album: null } && n.Children.Count > 0) _board.FlyTo(n); else _board.Reveal(n); }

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
