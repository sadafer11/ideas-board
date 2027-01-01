using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Goodreads, calendars and GitHub.
public sealed partial class MainWindow
{
    readonly DispatcherTimer _often = new() { Interval = TimeSpan.FromMinutes(1) }; DateTime _calendarAsked;

    void StartConnections()
    {
        async void Look()
        {
            await DailyBackup(); await FreshCalendars(5); _board.RefreshUpcoming();
            await RefreshRepos(); await RefreshSets(); await FreshTasks(5);
        }
        _board.StepTicked += TickTask;
        _often.Tick += (_, _) => Look(); _often.Start(); Look();
        // Coming back from the calendar in the browser, one sees what changed there.
        Activated += (_, _) => { _ = FreshCalendars(1); _ = FreshTasks(1); };
    }

    // ---------- books ----------

    async Task ImportBooks(string path)
    {
        if (_connecting) return; _connecting = true; RefillConnections(); var problem = await Books.Import(path); _connecting = false;
        if (problem != null) { Tell(problem); RefillConnections(); return; } AddIns.Turn(AddIns.Goodreads, true);
        while (_board.Busy || _editing != null) await Task.Delay(300);
        _board.BeforeFill(); int added = _board.FillBooks(); SaveSoon(); RefillConnections(); if (_settings.IsVisible) ToggleSettings();
        Tell(added == 0 ? "Your books are up to date." : Count(added, "book") + " added to your Books. Their covers come in one by one.", true);
        if (_board.ShelfOf(Books.Group) is { } books) { if (!BoardView.Within(_board.Current, books)) _board.FlyTo(books); }
    }

    async void PickBooks()
    {
        var got = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose your Goodreads export", FileTypeFilter = [new FilePickerFileType("Goodreads export") { Patterns = ["*.csv"] }] });
        if (got.FirstOrDefault()?.TryGetLocalPath() is { } path) await ImportBooks(path);
    }

    /// Open Library asks for about one question a second, so covers come one at a time, those on screen first.
    readonly Stack<string> _coverWanted = new(); readonly HashSet<string> _coverAsked = new(); bool _coverWork; DateTime _coverPause;
    void WantCover(Note n)
    {
        if (!Settings.Now.LinkPreviews || DateTime.UtcNow < _coverPause || !_coverAsked.Add(n.Id)) return;
        _coverWanted.Push(n.Id); if (!_coverWork) { _coverWork = true; Dispatcher.UIThread.Post(FetchCovers); }
    }
    async void FetchCovers()
    {
        try
        {
            while (_coverWanted.TryPop(out var id))
            {
                if (_board.Root.Find(id) is not { Book: { } info } n) continue;
                var book = Books.Of(n) ?? new Book { Title = n.Title, Author = info.Author, Year = info.Year, Isbn = info.Isbn }; bool asked = false;
                if (book.CoverUrl == null)
                {
                    if (book.CoverCheckedAt > DateTimeOffset.Now.AddDays(-30)) continue;
                    asked = true; var (_, problem) = await Connection.Try(() => Books.Covers.FillCover(book)); Books.Touch(); _late.Start();
                    if (problem != null) { _coverPause = DateTime.UtcNow.AddMinutes(5); _coverWanted.Clear(); _coverAsked.Clear(); return; }
                }
                if (book.CoverUrl is { } url)
                    try { if (await Films.Poster(url) is { } p) { _board.SetCover(id, p); _late.Start(); _coverAsked.Remove(id); } else { book.CoverUrl = null; book.CoverCheckedAt = DateTimeOffset.Now; } }
                    catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException) { _coverPause = DateTime.UtcNow.AddMinutes(2); _coverWanted.Clear(); _coverAsked.Clear(); return; }
                if (asked) await Task.Delay(1000);
            }
        }
        finally { _coverWork = false; }
    }

    string _booksFor = ""; List<Book>? _booksFound; string? _booksProblem; CancellationTokenSource? _booksStop;
    void ShowBooks(Point? at)
    {
        _booksFor = ""; _booksFound = null; _booksProblem = null; ShowList("Find a book to put on the board", query => ListBooks(query.Trim(), at)); Where(2);
    }
    void ListBooks(string query, Point? at)
    {
        var words = Search.Words(query); var mine = AddIns.On(AddIns.Goodreads) ? Books.Library.Books : [];
        void Row(Book b, string state)
        {
            var picture = new Image { Stretch = Avalonia.Media.Stretch.UniformToFill, Width = 36, Height = 54 }; var frame = new Border { Width = 36, Height = 54, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb), ClipToBounds = true, Child = new Panel { Children = { new Icon("book", 15), picture } } }.Use(Border.BackgroundProperty, "IbGround");
            if (b.CoverUrl != null) ShowSmall(picture, b.CoverUrl);
            AddRow(frame, Marked(b.Title, words, 15), null, string.Join(" · ", new[] { b.Author, b.Year?.ToString() }.OfType<string>()), state, () => { CloseSearch(); _board.AddElements([Books.Card(b)], at ?? _board.FreeSpot(), true, at == null, at != null); });
        }
        static string State(Book b) => b.Shelf switch { BookShelf.Read => "Read", BookShelf.Reading => "Reading", BookShelf.ToRead => "To read", _ => "" };
        if (query.Length < 3) { _booksStop?.Cancel(); _booksFor = ""; var next = mine.Where(b => b.Shelf is BookShelf.Reading or BookShelf.ToRead).OrderBy(b => b.Shelf == BookShelf.Reading ? 0 : 1).Take(15).ToList(); Heading(next.Count > 0 ? "From your Goodreads" : "Type a title or an author"); foreach (var b in next) Row(b, State(b)); return; }
        var known = mine.Where(b => Search.Has(b.Title + " " + b.Author, words)).Take(8).ToList(); if (known.Count > 0) { Heading("In your Goodreads"); foreach (var b in known) Row(b, State(b)); }
        if (!Settings.Now.LinkPreviews) { if (known.Count == 0) Heading("Searching all books needs the internet. You can turn it on in Settings."); return; }
        if (_booksFor != query) LookUpBook(query);
        if (_booksProblem != null) { Heading(_booksProblem); return; }
        if (_booksFound == null) { Heading("Looking on Open Library…"); return; }
        var others = _booksFound.Where(b => known.All(k => Search.Fold(k.Title) != Search.Fold(b.Title))).ToList();
        if (others.Count > 0) { Heading(known.Count > 0 ? "Other books" : "Books"); foreach (var b in others) Row(b, ""); } else if (known.Count == 0) Heading("No book by that name");
    }
    async void LookUpBook(string query)
    {
        _booksStop?.Cancel(); var stop = _booksStop = new CancellationTokenSource(); _booksFor = query; _booksProblem = null; _booksFound = null;
        try { await Task.Delay(600, stop.Token); } catch (OperationCanceledException) { return; }
        var (found, problem) = await Connection.Try(() => Books.Covers.Search(query, stop.Token)); if (stop.IsCancellationRequested || _list == null || !_search.IsVisible) return;
        _booksFound = found ?? (problem == null ? null : []); _booksProblem = problem; Refresh();
    }

    // ---------- calendars ----------

    /// Reads the calendars again when that was longer ago than this.
    async Task FreshCalendars(int minutes) { if (AddIns.On(AddIns.Calendar) && DateTime.UtcNow - _calendarAsked >= TimeSpan.FromMinutes(minutes) - TimeSpan.FromSeconds(5)) await UpdateCalendars(false); }
    async Task UpdateCalendars(bool asked)
    {
        _calendarAsked = DateTime.UtcNow; var before = Calendars.Events; var problem = await Calendars.Update(); while (_board.Busy) await Task.Delay(200);
        _board.RefreshUpcoming(); if (_week.IsVisible && !before.SequenceEqual(Calendars.Events)) FillWeek(); if (asked) RefillConnections();
        if (asked) { if (problem != null) Tell(problem); else Tell("Your calendar is up to date.", true); }
    }
    void AddUpcoming(Point? at) { if (Calendars.Count == 0) ShowConnections("Google Calendar"); else _board.AddUpcoming(at); }

    /// An event in the week: only to look at, or to make a note of.
    Border EventCard(CalendarEntry e, DateOnly day)
    {
        var time = Words(Calendars.Time(e), 11.5, "IbSoft"); var name = Words(e.Title, 13.5, "IbInk", Look.Text); name.TextWrapping = Avalonia.Media.TextWrapping.Wrap; name.MaxLines = 3; name.TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis; name.LineHeight = 17;
        var words = new StackPanel { Spacing = 1, Children = { time, name } }; if (e.Place != null) { var p = Words(e.Place, 11.5, "IbSoft"); p.TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis; words.Children.Add(p); }
        var card = new Border { Child = words, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item), Padding = new Thickness(10, 7, 8, 8), BorderThickness = new Thickness(1.2), Background = Avalonia.Media.Brushes.Transparent, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) }.Use(Border.BorderBrushProperty, "IbEdge");
        ToolTip.SetTip(card, e.Title + "\n" + Calendars.Time(e) + (e.Place == null ? "" : "\n" + e.Place) + (e.Calendar == "" ? "" : "\nCalendar: " + e.Calendar));
        card.PointerPressed += (_, a) =>
        {
            a.Handled = true; Pop(new StackPanel { MinWidth = 200, Children = { Row("Make a note of it", null, () =>
            {
                ClosePop(); CloseWeek(); if (_board.Current.IsAuto) _board.FlyTo(_board.Root);
                _board.AddElements([new Note { Title = e.Title, Body = string.Join("\n", new[] { e.AllDay ? null : Calendars.Time(e), e.Place }.OfType<string>()), Due = day }], _board.FreeSpot(), inside: false);
            }) } }, a.GetPosition(this));
        };
        return card;
    }

    // ---------- GitHub ----------

    bool _repoWork; DateTime _repoPause;
    async Task RefreshRepos()
    {
        if (_repoWork || !AddIns.On(AddIns.GitHub) || !Settings.Now.LinkPreviews || DateTime.UtcNow < _repoPause) return; _repoWork = true;
        try
        {
            foreach (var n in _board.RepoCards().Where(n => !(n.Repo?.ReadAt > DateTimeOffset.Now.AddHours(-1))).OrderBy(n => n.Repo?.ReadAt).Take(20).ToList())
                if (!await ReadRepo(n, false)) { _repoPause = DateTime.UtcNow.AddMinutes(30); break; }
        }
        finally { _repoWork = false; }
    }
    async Task<bool> ReadRepo(Note n, bool asked)
    {
        if (n.Url is not { } url) return true; var (info, problem) = await Repos.Get(url);
        if (info != null) { while (_board.Busy) await Task.Delay(200); _board.SetRepo(n.Id, url, info); return true; }
        if (asked && problem != null) Tell(problem);
        // One that is gone or private does not keep the others from being read.
        return problem?.Contains("no such project") == true;
    }
}
