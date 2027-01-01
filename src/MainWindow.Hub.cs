using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The hub: every app the board can work with, as icons. Clicking one opens its page, with what it brings and how to connect it.
public sealed partial class MainWindow
{
    /// Name, the few words under its icon, what it brings, what it takes, and what its page shows.
    sealed record App(string Name, string Short, string Brings, string Needs, Action<Page> Fill)
    { public bool On => AddIns.On(Name); public bool Connected => AddIns.Connected(Name); }

    bool _connections; string? _app;
    void ShowConnections() => ShowConnections(null);
    void ShowConnections(string? app) { FinishEdit(true); ClosePop(); _connections = true; _settings.IsVisible = true; OpenApp(app); }
    void OpenApp(string? app)
    {
        _app = app; _settings.Child = null; FillSettings(); if ((_settings.Child as DockPanel)?.Children[1] is not Control body) return;
        body.Opacity = 0; body.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(160) }]; Dispatcher.UIThread.Post(() => body.Opacity = 1, DispatcherPriority.Loaded);
    }
    void RefillConnections() { if (_settings.IsVisible && _connections) FillSettings(); }

    static string When(DateTimeOffset? t) => t is not { } v ? "" : (LongDay(v.LocalDateTime.Date) is "Today" ? "today, " + Hour(v) : Day(v.LocalDateTime.Date));

    (string Group, App[] Apps)[] Apps() =>
    [
        ("Films, series and books", [
            new("Letterboxd", "Your films", "The films you watched and your watchlist, with posters, in albums. New diary entries come in by themselves.", "Your username", LetterboxdPage),
            new("TMDB", "Search and posters", "Search for any film while you type, with scores and posters. It also gives the posters for older Letterboxd films and for Trakt.", "A free key", TmdbPage),
            new("Trakt", "Your series", "The series you watch, with the episodes you have seen, and your watchlist.", "A public profile and a free Client ID", TraktPage),
            new("Goodreads", "Your books", "The books you read, are reading and want to read, with their covers, in albums.", "A file you download from Goodreads", GoodreadsPage),
            new("Books", "Find any book", "Search for any book, and put it on the board with its cover. It comes from Open Library.", "Nothing, no account", BooksPage)]),
        ("Games, videos and music", [
            new("Steam", "Your games", "All your games with covers, the hours you played and when you last did. Press Play on one to start it.", "A free key and your profile", SteamPage),
            new("YouTube", "Playlists, channels", "The videos of a playlist or channel as an album. New ones come in by themselves.", "The address of a playlist or channel", YouTubePage),
            new("Spotify", "Your music", "Your saved albums, playlists and liked songs, with their covers.", "Spotify Premium and a free registration", SpotifyPage)]),
        ("Files", [
            new("Folders", "OneDrive, Drive, PC", "What is in a folder, as an album that keeps itself up to date. It reads the folder that OneDrive or Google Drive keeps on this PC, or any other one. Files you add here are copied to the real folder, and files you remove go to the Recycle Bin after a question.", "Nothing, no account", FoldersPage)]),
        ("Plans and work", [
            new("Google Calendar", "Your events", "Your events in Week, and a card on the board with what is next. Outlook and Apple calendars work too.", "The secret address of your calendar", CalendarPage),
            new("Todoist", "Your tasks", "Your open tasks, a checklist for every project. Checking one off here checks it off in Todoist too.", "Your API token", TodoistPage),
            new("Notion", "Your pages", "The pages you changed last, as cards with their covers.", "A token", NotionPage),
            new("GitHub", "Project progress", "Paste the link of a project on the board, and its card shows the milestones and how far they are.", "Nothing. A token for private projects", GitHubPage),
            new("Figma", "Your designs", "Paste the link of a Figma file on the board, and its card shows the design, private ones too.", "A token", FigmaPage)]),
    ];

    /// In place of the settings, in the middle of the window.
    void FillHub()
    {
        var groups = Apps(); var open = groups.SelectMany(g => g.Apps).FirstOrDefault(a => a.Name == _app); var head = new DockPanel { Margin = new Thickness(26, 14, 12, 4) }; Control body;
        head.Children.Add(Docked(IconBtn("close", "Close", ToggleSettings), Dock.Right));
        if (open != null) { var back = Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, Children = { new Icon("back", 14, true), new TextBlock { Text = "All apps" } } }, "Back to all apps (Esc)", () => OpenApp(null)); back.HorizontalAlignment = HorizontalAlignment.Left; back.Margin = new Thickness(-10, 0, 0, 0); head.Children.Add(back); body = PageOf(open); }
        else { head.Children.Add(Words("Connections", Look.ProjectSize(25), "IbInk", Look.Project)); body = Icons(groups); }
        var old = ((_settings.Child as DockPanel)?.Children[1] as ScrollViewer)?.Offset ?? default;
        var scroll = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        _settings.Child = new DockPanel { Children = { Docked(head, Dock.Top), scroll } }; if (old != default) { _settings.UpdateLayout(); scroll.Offset = old; }
    }

    /// Turns an app on or off. One that is not connected yet shows how to do that instead.
    void Turn(App a)
    {
        if (!a.Connected) { OpenApp(a.Name); return; }
        AddIns.Turn(a.Name, !a.On); _toolsFor = null; SaveSoon(); FillSettings(); Sync(); _board.InvalidateVisual(); if (_week.IsVisible) FillWeek(); if (a.On) { _setsPause = default; if (a.Name == AddIns.Calendar) _ = FreshCalendars(0); }
    }

    static Ellipse Light(bool on) => new Ellipse { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center }.Use(Avalonia.Controls.Shapes.Shape.FillProperty, on ? "IbAccent" : "IbEdge");

    Control Icons((string Group, App[] Apps)[] groups)
    {
        var all = new StackPanel { Margin = new Thickness(20, 0, 20, 20) };
        var say = Words("Choose the apps you want. The ones that are off have no buttons. Click an icon to see how it works.", 13.5, "IbSoft", Look.Text); say.Margin = new Thickness(6, 0, 0, 4); all.Children.Add(say);
        StackPanel? line = null; int used = 0;
        foreach (var (name, apps) in groups)
        {
            var title = Words(name, 13.5, "IbInk", Look.Title); title.Margin = new Thickness(8, 12, 0, 1); var tiles = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var a in apps)
            {
                var under = Words(a.Short, 11, "IbSoft", Look.Text); under.HorizontalAlignment = HorizontalAlignment.Center; var flip = Switch(a.On, a.Name, () => Turn(a)); flip.HorizontalAlignment = HorizontalAlignment.Center;
                var label = Words(a.Name, 13, "IbInk", Look.Title); label.HorizontalAlignment = HorizontalAlignment.Center; label.Margin = new Thickness(0, 9, 0, 1);
                var b = Btn(new StackPanel { Children = { new AppIcon(a.Name, 60), label, under } }, a.Name, () => OpenApp(a.Name)); ToolTip.SetTip(b, null); b.Width = 134; b.Padding = new Thickness(2, 8, 2, 5); b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); b.HorizontalContentAlignment = HorizontalAlignment.Center; b.Focusable = true; tiles.Children.Add(new StackPanel { Children = { b, flip } });
            }
            var part = new StackPanel { Children = { title, tiles } };
            if (line == null || used + apps.Length > 5) { all.Children.Add(line = new StackPanel { Orientation = Orientation.Horizontal }); used = 0; }
            line.Children.Add(part); used += apps.Length;
        }
        return all;
    }

    /// What it is on the left, always in the same place. What to do on the right.
    Control PageOf(App a)
    {
        var left = new StackPanel { Width = 196, Spacing = 9, VerticalAlignment = VerticalAlignment.Top }; var p = new Page(this, left);
        TextBlock Text(string s, string color = "IbSoft") { var t = Words(s, 13, color, Look.Text); t.TextWrapping = TextWrapping.Wrap; return t; }
        left.Children.Add(new AppIcon(a.Name, 88) { HorizontalAlignment = HorizontalAlignment.Left });
        var name = Words(a.Name, Look.ProjectSize(23), "IbInk", Look.Project); name.TextWrapping = TextWrapping.Wrap; name.Margin = new Thickness(0, 5, 0, 0); left.Children.Add(name);
        if (a.Connected) { var flip = Switch(a.On, a.Name, () => Turn(a)); left.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(-5, 0, 0, 0), Children = { flip, Words(a.On ? "On" : "Off", 12.5, "IbSoft") } }); }
        else left.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Children = { Light(false), Words("Not connected yet", 12.5, "IbSoft") } });
        left.Children.Add(Text(a.Brings, "IbInk"));
        if (!a.Connected) { var need = Words("What it needs", 12, "IbSoft"); need.Margin = new Thickness(0, 6, 0, -6); left.Children.Add(need); left.Children.Add(Text(a.Needs, "IbInk")); }
        if (a.Connected && !a.On) { p.Head("Turned off"); p.Say("Its buttons are hidden, and it is not read. " + (AddIns.NeedsNoAccount(a.Name) ? "What it put on your board stays there." : "What it put on your board stays there, and so does the connection.")); p.Add(p.Main("Turn on", "Shows its buttons again", () => Turn(a))); }
        else a.Fill(p);
        var right = p.Right; right.Margin = new Thickness(30, 0, 0, 0);
        return new DockPanel { Margin = new Thickness(26, 10, 26, 26), MinHeight = 330, Children = { Docked(left, Dock.Left), right } };
    }

    /// The right side of an app's page, put together from a few kinds of parts.
    sealed class Page(MainWindow w, StackPanel left)
    {
        public readonly StackPanel Right = new() { Spacing = 10 }; int _step; TextBlock? _trouble;

        public void Head(string text) { var t = Words(text, 15, "IbInk", Look.Title); t.Margin = new Thickness(0, Right.Children.Count == 0 ? 2 : 12, 0, 0); Right.Children.Add(t); }
        public void Say(string text) => Right.Children.Add(Soft(text));
        static TextBlock Soft(string text) { var t = Words(text, 13, "IbSoft", Look.Text); t.TextWrapping = TextWrapping.Wrap; return t; }

        /// One step: its number, what to do, and the buttons and fields to do it with.
        public void Step(string title, string? text, params Control[] parts)
        {
            var body = new StackPanel { Spacing = 7, Margin = new Thickness(12, 0, 0, 0) }; var t = Words(title, 14, "IbInk", Look.Title); t.TextWrapping = TextWrapping.Wrap; t.MinHeight = 28; t.Padding = new Thickness(0, 5, 0, 0); body.Children.Add(t); if (text != null) body.Children.Add(Soft(text));
            if (parts.Length > 0) body.Children.Add(Together(parts));
            var number = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = (++_step).ToString(), FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }.Use(Border.BackgroundProperty, "IbGround");
            Right.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 5), Children = { Docked(number, Dock.Left), body } });
        }
        /// Buttons beside each other, everything else on a line of its own.
        static Control Together(Control[] parts)
        {
            var all = new StackPanel { Spacing = 7 }; WrapPanel? row = null;
            foreach (var c in parts) if (c is Button) { if (row == null) all.Children.Add(row = new WrapPanel()); c.Margin = new Thickness(0, 0, 7, 4); row.Children.Add(c); } else { row = null; all.Children.Add(c); }
            return all;
        }
        public void Add(params Control[] parts) => Right.Children.Add(Together(parts));

        /// A button with a ground of its own, so that it reads as one between the words.
        public Button Do(string text, string tip, Action act) { var b = Btn(text, tip, act); b.Padding = new Thickness(14, 8); b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); b.Focusable = true; b.Use(Button.BackgroundProperty, "IbGround"); return b; }
        public Button Web(string text, string address) { var b = Do(text + " ↗", "Opens in your browser", () => w.Start(address)); ToolTip.SetTip(b, null); return b; }
        public Button Main(string text, string tip, Action act) { var b = Strong(Do(text, tip, act)); b.IsEnabled = !w._connecting; return b; }

        public TextBox Box(string hint, bool secret = false, string? text = null) => new() { PlaceholderText = hint, PasswordChar = secret ? '•' : default, Text = text, FontSize = 14, Padding = new Thickness(12, 8), VerticalAlignment = VerticalAlignment.Center };
        public Control Alone(TextBox box) => new Border { [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Padding = new Thickness(2), Child = box }.Use(Border.BackgroundProperty, "IbGround");
        /// A field with its button. What act returns is what went wrong.
        public Control Field(TextBox box, string button, string busy, Func<Task<string?>> act)
        {
            bool at = false; var trouble = Trouble();
            async Task Go() { if (at) return; at = true; Tell(trouble, busy); try { Tell(trouble, await act()); } finally { at = false; } }
            var go = Strong(Btn(button, button, async () => await Go())); go.Focusable = true; go.IsEnabled = !w._connecting; ToolTip.SetTip(go, null);
            box.KeyDown += async (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; await Go(); } };
            return new StackPanel { Spacing = 7, Children = { new Border { [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Padding = new Thickness(2, 2, 5, 2), Child = new DockPanel { Children = { Docked(go, Dock.Right), box } } }.Use(Border.BackgroundProperty, "IbGround"), trouble } };
        }
        static TextBlock Trouble() { var t = Words("", 13, "IbAccent", Look.Text); t.TextWrapping = TextWrapping.Wrap; t.IsVisible = false; return t; }
        static void Tell(TextBlock t, string? text) { t.Text = text ?? ""; t.IsVisible = text != null; }
        /// Under the buttons: what a button is doing, or what went wrong.
        public void Told(string? text) { if (_trouble != null) Tell(_trouble, text); }
        public void Tells() => Right.Children.Add(_trouble = Trouble());

        /// A thing that is read already, with a way to take it off.
        public void Item(string title, string count, Action remove)
        {
            var name = Words(title, 14, "IbInk", Look.Title); name.TextTrimming = TextTrimming.CharacterEllipsis;
            Right.Children.Add(new Border { [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Padding = new Thickness(14, 3, 4, 3), Child = new DockPanel { Children = { Docked(Twice("Remove", "Sure? The cards stay", remove), Dock.Right), Docked(Words(count, 12, "IbSoft"), Dock.Right), name } } }.Use(Border.BackgroundProperty, "IbGround"));
        }
        public static Button Twice(string text, string again, Action act) { Button b = null!; bool sure = false; b = Btn(text, text, () => { if (sure) act(); else { sure = true; b.Content = again; } }); ToolTip.SetTip(b, null); b.Focusable = true; return b; }
        /// Always at the bottom of the left side.
        public void Leave(string text, string again, Action act)
        {
            var b = Twice(text, "Click again", () => { act(); w._toolsFor = null; w.Sync(); w.SaveSoon(); w.FillSettings(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(-10, 8, 0, 0); left.Children.Add(b);
            var what = Soft(again); what.FontSize = 12; what.Margin = new Thickness(0, -6, 0, 0); left.Children.Add(what);
        }
    }

    const string Stays = "Cards on the board stay.";
    /// Closes the hub and goes to where the app's things are.
    Button? OnBoard(Page p, string of) => _board.ShelfOf(of) is { } home ? p.Do("Show on the board", "Goes there", () => { ToggleSettings(); _board.FlyTo(home); }) : null;
    static Control[] Some(params Control?[] all) => all.OfType<Control>().ToArray();

    // ---------- films, series and books ----------

    void LetterboxdPage(Page p)
    {
        var lib = Films.Library; bool has = lib.Films.Count > 0; var name = p.Box("Letterboxd username", false, lib.LetterboxdName ?? "");
        var field = p.Field(name, lib.LetterboxdName == null ? "Connect" : "Update now", "Reading your diary…", async () => { await UpdateLetterboxd(name.Text ?? "", true); return null; });
        var get = p.Web("Get my export", "https://letterboxd.com/settings/data/"); var open = p.Do("Open the zip", "Pick the zip Letterboxd gave you", PickExport); open.IsEnabled = !_connecting;
        if (_connectNote != "") p.Say(_connectNote);
        if (!has)
        {
            p.Step("Type your username", $"Your {FilmLibrary.FullFeed} newest films come onto the board. That is all it takes to start.", field);
            p.Step("Add the rest, if you like", "Older films and your watchlist only come in Letterboxd's own export. Download it, then open the zip here or drop it on the board.", get, open);
            return;
        }
        p.Head("Your diary"); p.Say($"{lib.Watched.Count()} watched, {lib.Watchlist.Count()} to watch." + (lib.FeedReadAt == null ? "" : $" Read {When(lib.FeedReadAt)}. New entries come in by themselves.")); p.Add(field);
        p.Head("Watchlist and older films");
        if (_waiting != null) { p.Say("Waiting for the download. You need to be signed in to Letterboxd in your browser. It is read as soon as it arrives."); p.Add(p.Do("Stop waiting", "Nothing changes", () => _waiting?.Cancel()), open); }
        else if (lib.MissingHistory) { p.Say($"Letterboxd only shares your {FilmLibrary.FullFeed} newest diary entries. For the rest, download your export, then open the zip here or drop it on the board."); p.Add(Strong(get), open); }
        else { p.Say((lib.ExportReadAt != null ? $"Export read {When(lib.ExportReadAt)}. " : "") + "Update watchlist gets a new export in your browser and reads it by itself. Be signed in to Letterboxd there."); p.Add(p.Main("Update watchlist", "Gets a new export from Letterboxd", RenewExport), open); }
        if (lib.NotOnLetterboxdYet.Count() is > 0 and var n) { p.Head("Changes to make on Letterboxd"); p.Say("Films you put on or took off your watchlist here. Letterboxd does not let apps change it."); p.Add(p.Do("Show " + Count(n, "change"), "Each with a link", ShowMatches)); }
        p.Leave("Disconnect", Stays, Films.Forget);
    }

    void TmdbPage(Page p)
    {
        if (Films.HasKey) { p.Head("Everything is on"); p.Say("Search for a film with Add, Film, or in the search at the top. Posters come in by themselves."); p.Add(p.Do("Find a film", "Opens the search", () => { ToggleSettings(); ShowFilms(); })); p.Leave("Disconnect", "Removes the key.", Films.ForgetKey); }
        else
        {
            p.Step("Make a free account on TMDB", "Sign in, and ask for an API key in its settings. When it asks for an app address, any address will do, such as http://localhost.", p.Web("Open TMDB", "https://www.themoviedb.org/settings/api"));
            var key = p.Box("TMDB key", true); p.Step("Paste the key here", null, p.Field(key, "Connect", "Trying the key…", async () => { if (await Films.UseKey(key.Text ?? "") is { } problem) return problem; AskPostersAgain(); FillSettings(); return null; }));
            p.Say("You can leave this out. Letterboxd brings the posters of your newest films without it.");
        }
        var logo = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(TmdbLogo), Fill = new SolidColorBrush(Color.Parse("#01B4E4")), Stretch = Stretch.Uniform, Width = 54, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 14, 0) };
        var notice = Words(Tmdb.Notice, 12, "IbSoft", Look.Text); notice.TextWrapping = TextWrapping.Wrap; p.Right.Children.Add(new DockPanel { Margin = new Thickness(0, 14, 0, 0), Children = { Docked(logo, Dock.Left), notice } });
    }

    async Task<string?> ReadTrakt(string name, string? client)
    {
        string? wrong = null; bool one = false;
        foreach (var id in new[] { "watchlist", "watched" }) { var (set, trouble) = await Sets.ReadSeries(id, name, client); if (set == null) { if (!one) wrong = trouble; continue; } if (set.Things.Count == 0) { if (!one) wrong = "There are no series on this profile yet."; continue; } one = true; wrong = null; await TakeSet(set, true); }
        return wrong;
    }
    void TraktPage(Page p)
    {
        var series = Sets.From(Sets.Trakt).ToList();
        if (series.Count > 0)
        {
            p.Head("Your series"); p.Say(string.Join("\n", series.Select(s => $"{s.Title}: {s.Things.Count}")) + "\nNew ones come in by themselves.");
            p.Add(Some(p.Main("Update now", "Reads your profile again", async () => { p.Told("Reading your series…"); p.Told(await ReadTrakt(series[0].Url, null)); }), OnBoard(p, Sets.Mark + Sets.Trakt))); p.Tells();
            p.Leave("Disconnect", "Its albums go too.", () => { _board.RemoveSets(Sets.Trakt); Sets.Forget(Sets.Trakt); Secrets.Write("trakt", null); });
        }
        else
        {
            p.Step("Make an app on Trakt's developer page", "Any name will do. Trakt asks for a GitHub account there.", p.Web("Open Trakt", "https://developer.trakt.tv"));
            var client = p.Box("Client ID", true); p.Step("Paste its Client ID", null, p.Alone(client));
            var who = p.Box("Your profile address"); p.Step("Paste the address of your profile", "The profile has to be public.", p.Field(who, "Connect", "Reading your series…", () => ReadTrakt(who.Text ?? "", client.Text)));
        }
        if (Films.Tmdb == null) { p.Say("The posters come from TMDB, so connect that too."); p.Add(p.Do("Go to TMDB", "Opens its page", () => OpenApp("TMDB"))); }
        p.Say("Ideas board uses Trakt but is not endorsed or certified by Trakt.");
    }

    void GoodreadsPage(Page p)
    {
        var books = Books.Library; bool read = books.Books.Count > 0; var get = p.Web(read ? "Get a new export" : "Open Goodreads", "https://www.goodreads.com/review/import"); var file = p.Do("Open the file", "Pick the file Goodreads gave you", PickBooks); file.IsEnabled = !_connecting;
        if (read)
        {
            p.Head("Your books"); p.Say($"{books.On(BookShelf.Read).Count()} read, {books.On(BookShelf.Reading).Count()} reading now, {books.On(BookShelf.ToRead).Count()} to read.\nExport read {When(books.ExportReadAt)}. For newer books, get a new export and open it here."); p.Add(get, file); p.Leave("Disconnect", Stays, Books.Forget);
        }
        else { p.Step("Download your books", "On Goodreads press Export Library and wait for the link. It only shares your books as a file.", get); p.Step("Open the file here", "You can also drop it on the board.", file); }
        p.Say("Covers come from Open Library, one by one."); p.Add(p.Web("About Open Library", "https://openlibrary.org"));
    }

    void BooksPage(Page p)
    {
        p.Head("Ready"); p.Say("There is nothing to connect. Type a title or an author, and click the one you want."); p.Add(p.Main("Find a book", "Opens the search", () => { ToggleSettings(); ShowBooks(null); }), p.Web("About Open Library", "https://openlibrary.org"));
        p.Say("For all the books you have read, connect Goodreads.");
    }

    // ---------- games, videos and music ----------

    void SteamPage(Page p)
    {
        if (Sets.From(Sets.Steam).FirstOrDefault() is { } steam)
        {
            p.Head("Your games"); p.Say(Count(steam.Things.Count, "game") + $", {steam.Things.Sum(t => t.Info.Hours ?? 0):0} hours played.\nRead {When(steam.ReadAt)}. New games come in by themselves.");
            p.Add(Some(p.Main("Update now", "Reads your library again", async () => { p.Told("Reading your library…"); p.Told(await Bring(() => Sets.ReadSteam(steam.Url, null))); }), OnBoard(p, Sets.Mark + Sets.Steam))); p.Tells();
            p.Leave("Disconnect", Stays, () => { Sets.Forget(Sets.Steam); Secrets.Write("steam", null); }); return;
        }
        p.Step("Get your free key", "Where Steam asks for a domain name, type localhost.", p.Web("Open Steam's key page", "https://steamcommunity.com/dev/apikey"));
        var key = p.Box("Steam key", true); p.Step("Paste the key", "It is yours alone, and kept encrypted on this PC.", p.Alone(key));
        var who = p.Box("Address of your profile"); p.Step("Paste the address of your profile", "Open it with the button, and copy the address at the top of your browser.", p.Web("Open my profile", "https://steamcommunity.com/my/profile"), p.Field(who, "Connect", "Reading your library…", () => Bring(() => Sets.ReadSteam(who.Text ?? "", key.Text))));
    }

    void YouTubePage(Page p)
    {
        var lists = Sets.From(Sets.YouTube).ToList(); var address = p.Box("Playlist or channel address"); var add = p.Field(address, "Add", "Reading the videos…", () => Bring(() => Sets.ReadVideos(address.Text ?? "")));
        if (lists.Count == 0) { p.Step("Copy the address of a playlist or channel", "A playlist of yours has to be Public or Unlisted. Watch later and Liked videos cannot be read.", p.Web("Open YouTube", "https://www.youtube.com/feed/playlists")); p.Step("Paste it here", null, add); return; }
        p.Head("On your board"); foreach (var l in lists) p.Item(l.Title, Count(l.Things.Count, "video"), () => { Sets.Drop(l); SaveSoon(); FillSettings(); }); if (OnBoard(p, Sets.Mark + Sets.YouTube) is { } show) p.Add(show);
        p.Head("Add another"); p.Add(add);
        if (Sets.HasVideoKey) { p.Say("Your key is in use, so whole playlists come in, with the length of each video."); p.Leave("Remove the key", "Your albums stay.", () => Secrets.Write("youtube", null)); }
        else if (lists.Any(l => !l.Whole))
        {
            p.Head("Longer playlists"); p.Say("YouTube gives 15 videos of each. A free key makes that up to 500, with their lengths. In Google Cloud make a project, turn on “YouTube Data API v3”, then create an API key.");
            var key = p.Box("YouTube key (optional)", true); p.Add(p.Web("Make a key", "https://console.cloud.google.com/apis/library/youtube.googleapis.com"), p.Field(key, "Use", "Trying the key…", async () =>
            {
                if (await Sets.UseVideoKey(key.Text ?? "") is { } problem) return problem;
                foreach (var l in Sets.From(Sets.YouTube).ToList()) if (await Sets.ReadVideos(l.Url) is { Set: { } full }) await TakeSet(full, false); FillSettings(); SaveSoon(); return null;
            }));
        }
    }

    void SpotifyPage(Page p)
    {
        if (Sets.HasSpotify)
        {
            var sets = Sets.From(Sets.Spotify).ToList(); bool over = Sets.SpotifyEnds < DateTimeOffset.Now; p.Head(over ? "Your sign-in has ended" : "Your music");
            p.Say(over ? "Spotify asks for a new one twice a year." : (sets.Count == 0 ? "You are signed in." : string.Join("\n", sets.Select(s => $"{s.Title}: {s.Things.Count}"))) + "\nNew music comes in by itself.");
            p.Add(Some(p.Main("Update now", "Reads your library again", async () => { p.Told("Reading your library…"); await ReadLibrary(p.Told); }), OnBoard(p, Sets.Mark + Sets.Spotify))); p.Tells();
            if (!Sets.SpotifyPlays || Sets.SpotifyFree)
            {
                p.Head("Play whole songs here"); p.Say(Sets.SpotifyFree ? "Spotify says this account has no Premium, so songs play as previews." : "With Premium, whole songs play in the music panel at the right. Sign in once more to allow it. If Spotify refuses, tick Web Playback SDK on its page for your app.");
                p.Add(p.Main("Sign in again", "On Spotify's page in your browser", async () => { Sets.SpotifyFree = false; await SignInAgain(null); }), p.Web("Open Spotify's page", IdeasBoard.Spotify.RegisterPage));
            }
            if (!over) { p.Head("Songs of a playlist"); p.Say("Double-click a playlist or album on the board to see all of its songs, and play them. Music, at the top, has your whole library and what comes next."); }
            p.Leave("Disconnect", "Its albums go too.", () => { _board.RemoveSets(Sets.Spotify); Sets.SignOut(); }); return;
        }
        p.Step("Create an app on Spotify's page", "Press Create app. Any name will do, and tick Web API and Web Playback SDK. Spotify asks everyone to make their own.", p.Web("Open Spotify's page", IdeasBoard.Spotify.RegisterPage));
        Button copy = null!; copy = p.Do("Copy the address", IdeasBoard.Spotify.Redirect, async () => { if (Clipboard is { } c) { await Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(c, IdeasBoard.Spotify.Redirect); copy.Content = "Copied"; } });
        p.Step("Give it this address", "Paste it under Redirect URI, press Add, then Save.", copy);
        var stop = p.Do("Stop waiting", "Nothing changes", () => _signing?.Cancel()); stop.IsVisible = _signing != null;
        var client = p.Box("Client ID"); p.Step("Paste the app's Client ID here", "Then sign in to Spotify in your browser. The Client secret is not needed.", p.Field(client, "Connect", "Waiting for you to agree on Spotify's page in your browser. Then your library is read.", async () => { string? said = null; await ConnectSpotify(client.Text ?? "", t => { said = t; stop.IsVisible = _signing != null; }); return said; }), stop);
    }

    // ---------- files ----------

    void FoldersPage(Page p)
    {
        var folders = Sets.TopFolders(); if (folders.Count > 0) p.Head("On your board");
        foreach (var f in folders) p.Item(f.Title, Count(f.Things.Count, "item"), () => { Sets.Drop(f); SaveSoon(); FillSettings(); }); if (OnBoard(p, Sets.Mark + Sets.Folder) is { } show) p.Add(show);
        p.Head(folders.Count > 0 ? "Add another" : "Choose a folder"); p.Say("Pick one, and it becomes an album. It is read again every 5 minutes. Files that are only online are not downloaded.");
        var places = SyncedFolders.Find().Where(d => folders.All(f => f.Id != d.Path)).Select(d => (Control)p.Do(d.Name, d.Path, async () => p.Told(await Bring(() => Sets.ReadFolder(d.Path))))).ToList();
        places.Add(p.Main("Choose a folder", "Also one inside OneDrive or Google Drive", async () => p.Told(await ChooseFolder()))); p.Add(places.ToArray()); p.Tells();
    }

    // ---------- plans and work ----------

    void CalendarPage(Page p)
    {
        bool on = Calendars.Count > 0; var secret = p.Box(on ? "Secret address of another one" : "Secret address", true);
        var field = p.Field(secret, on ? "Add" : "Connect", "Reading the calendar…", async () => { if (await Calendars.Add(secret.Text ?? "") is { } problem) return problem; _board.RefreshUpcoming(); FillSettings(); return null; });
        if (on)
        {
            p.Head(Count(Calendars.Count, "calendar")); p.Say((Calendars.ReadAt == null ? "" : $"Read {When(Calendars.ReadAt)}, and again every 5 minutes. ") + "Your events are in Week, at the top right."); if (Calendars.Trouble is { } bad) p.Say("The last try did not work: " + bad);
            p.Add(p.Main("Put what is next on the board", "A card with your next events that keeps itself up to date", () => { ToggleSettings(); _board.AddUpcoming(null); }), p.Do("Read again", "It also happens by itself", async () => await UpdateCalendars(true)));
            p.Head("Add another"); p.Add(field); p.Leave("Disconnect", "Removes the addresses.", Calendars.Forget); return;
        }
        p.Step("Open your calendar's settings", "On the website, not in the phone app.", p.Web("Open Google Calendar", "https://calendar.google.com/calendar/r/settings"));
        p.Step("Click your calendar's name", "On the left, under “Settings for my calendars”.");
        p.Step("Copy the secret address", "Scroll to “Integrate calendar” and copy the “Secret address in iCal format”. Outlook and Apple calendars have such an address too.");
        p.Step("Paste it here", "Whoever has that address can read your calendar. It is kept encrypted on this PC.", field);
    }

    void TodoistPage(Page p)
    {
        if (Secrets.Read("todoist") != null)
        {
            p.Head("Your tasks"); p.Say("They are in Tasks on your board, and read again every 5 minutes. Everything but checking off is changed in Todoist." + (_tasksTrouble == null ? "" : "\nThe last try did not work: " + _tasksTrouble));
            p.Add(Some(p.Main("Update now", "It also happens by itself", async () => { p.Told("Reading your tasks…"); var wrong = await ReadTasks(null, true); p.Told(wrong); if (wrong == null) { ToggleSettings(); ShowTasks(); } }), OnBoard(p, BoardView.Todo))); p.Tells();
            p.Leave("Disconnect", "Its lists go too.", () => { _board.RemoveTasks(); Secrets.Write("todoist", null); }); return;
        }
        p.Step("Copy your API token", "In Todoist it is under Settings, Integrations, Developer.", p.Web("Open Todoist's settings", "https://app.todoist.com/app/settings/integrations/developer"));
        var token = p.Box("API token", true); p.Step("Paste it here", "The token opens your whole Todoist account. It is kept encrypted on this PC.", p.Field(token, "Connect", "Reading your tasks…", async () =>
        {
            if (string.IsNullOrWhiteSpace(token.Text)) return "Paste the token first."; if (await ReadTasks(token.Text, true) is { } wrong) return wrong;
            if (Secrets.Read("todoist") != null) { FillSettings(); if (_settings.IsVisible && _board.ShelfOf(BoardView.Todo) != null) { ToggleSettings(); ShowTasks(); } } return null;
        }));
    }

    void NotionPage(Page p)
    {
        if (Sets.From(Sets.Notion).FirstOrDefault() is { } pages)
        {
            p.Head("Your pages"); p.Say($"The {pages.Things.Count} pages you changed last, read {When(pages.ReadAt)}. Use Send to on a page to put it in one of your projects.");
            p.Add(Some(p.Main("Update now", "Reads your pages again", async () => { p.Told("Reading your pages…"); p.Told(await Bring(() => Sets.ReadPages(null))); }), OnBoard(p, Sets.Mark + Sets.Notion))); p.Tells();
            p.Leave("Disconnect", Stays, () => { Sets.Forget(Sets.Notion); Secrets.Write("notion", null); }); return;
        }
        p.Step("Make a token", "On Notion's page press New token, and tick Notion API.", p.Web("Open Notion", "https://www.notion.so/developers/tokens"));
        var token = p.Box("Access token", true); p.Step("Paste it here", "The app only reads titles, covers and icons. The token itself could do more, so it is kept encrypted on this PC.", p.Field(token, "Connect", "Reading your pages…", () => Bring(() => Sets.ReadPages(token.Text))));
    }

    void GitHubPage(Page p)
    {
        p.Head("Any public project"); p.Say("There is nothing to connect. Copy the address of a project on GitHub and press Ctrl+V on the board, or use Add, Link.");
        p.Head("Private projects"); if (Repos.HasToken) { p.Say("Your token is in use, so private projects work too."); p.Leave("Remove the token", "Public projects keep working.", Repos.ForgetToken); return; }
        p.Step("Make a token", "Let it read the projects you want to show.", p.Web("Open GitHub", "https://github.com/settings/personal-access-tokens/new"));
        var token = p.Box("Token", true); p.Step("Paste it here", "It is kept encrypted on this PC.", p.Field(token, "Use", "Trying the token…", async () => { if (await Repos.UseToken(token.Text ?? "") is { } problem) return problem; _repoPause = default; _ = RefreshRepos(); FillSettings(); return null; }));
    }

    void FigmaPage(Page p)
    {
        if (Secrets.Read("figma") != null) { p.Head("Ready"); p.Say("Copy the link of a Figma file and press Ctrl+V on the board, or use Add, Link. Its card shows the design."); p.Leave("Remove the token", Stays, () => Secrets.Write("figma", null)); return; }
        p.Step("Make a token", "In Figma's settings, under Security. It only needs file_metadata:read.", p.Web("Open Figma's settings", "https://www.figma.com/settings"));
        var token = p.Box("Token", true); p.Step("Paste it here", "It is kept encrypted on this PC.", p.Field(token, "Use", "Saving…", () => { if (string.IsNullOrWhiteSpace(token.Text)) return Task.FromResult<string?>("Paste the token first."); Secrets.Write("figma", token.Text.Trim()); FillSettings(); return Task.FromResult<string?>(null); }));
    }
}
