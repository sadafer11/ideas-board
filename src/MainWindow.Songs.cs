using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// A playlist or album from Spotify as a page: its cover, large, and under it all of its songs.
/// The page itself is that of any open album on the board. Only what stands on it comes from here, and goes wherever that page goes.
public sealed partial class MainWindow
{
    readonly Canvas _songs = new() { IsVisible = false }; readonly Border _songsBox = new() { ClipToBounds = true, Background = Brushes.Transparent }; SongList? _songList; Note? _songsOf; readonly Dictionary<Note, SongList> _visits = new(); string _songOrder = ""; int _songAsk;
    readonly SongRows _songRows = new(); readonly CoverFace _cover = new() { Width = 176, Height = 176 }, _coverSmall = new() { Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _songWord = Words("", 13, "IbInk"), _songTitle = Words("", 40, "IbInk", Look.Project), _songSum = Words("", 13.5, "IbSoft"), _songSmall = Words("", 16, "IbInk", Look.Project), _songNote = Words("", 14, "IbSoft");
    readonly TextBox _songFind = new() { PlaceholderText = "Find a song", FontSize = 13, Padding = new Thickness(9, 7), VerticalAlignment = VerticalAlignment.Center };
    readonly Border _tint = new() { Height = 430, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false }, _songTop = new() { Height = 56, VerticalAlignment = VerticalAlignment.Top, Opacity = 0, IsHitTestVisible = false };
    readonly Icon _songPlay = new("play", 22, true), _songPlay2 = new("play", 15, true); readonly ScrollViewer _songScroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, BringIntoViewOnFocusChange = false }; Button _songSort = null!; Control _songMix = null!, _songSearch = null!;

    static Control SpotifyMark() { var m = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(Sets.SpotifyLogo), Width = 16, Height = 16, Stretch = Stretch.Uniform, Margin = new Thickness(9, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }.Use(Avalonia.Controls.Shapes.Shape.FillProperty, "IbInk"); DockPanel.SetDock(m, Dock.Left); return m; }
    void BuildSongs()
    {
        // The buttons are bubbles, like those of the player.
        Button In(object what, string tip, double side, Action act) { var b = Btn(what, tip, act); b.Width = b.Height = side; b.Padding = default; b.HorizontalContentAlignment = HorizontalAlignment.Center; b.VerticalContentAlignment = VerticalAlignment.Center; b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.All_); return b; }
        var play = new Bubble(In(_songPlay, "Play all, or pause", 54, () => PlayList(false)), 58) { VerticalAlignment = VerticalAlignment.Center }; var mix = new Bubble(In(new Icon("shuffle", 18, true), "Play in a mixed order", 40, () => PlayList(true)), 44) { VerticalAlignment = VerticalAlignment.Center };
        var more = new Bubble(In(new Icon("more", 18, true), "More", 40, () => ShowListMenu()), 44) { VerticalAlignment = VerticalAlignment.Center };
        _songSort = Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Children = { new Icon("sort", 15, true), new TextBlock { Text = "Sort" } } }, "The order of the songs", ShowSongOrders);
        _songTitle.TextWrapping = TextWrapping.Wrap; _songTitle.MaxLines = 2; _songTitle.TextTrimming = TextTrimming.CharacterEllipsis; _songWord.VerticalAlignment = VerticalAlignment.Center; _songSum.TextWrapping = TextWrapping.Wrap;
        var mark = SpotifyMark(); mark.Margin = new Thickness(0, 0, 7, 0);
        var words = new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(24, 0, 60, 2), Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { mark, _songWord } }, _songTitle, _songSum } };
        var head = new DockPanel { Margin = new Thickness(28, 30, 28, 20), Children = { Docked(_cover, Dock.Left), words } };
        var find = new Border { Width = 210, Height = 36, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Child = new DockPanel { Margin = new Thickness(12, 0, 2, 0), Children = { Docked(new Icon("search", 15, true), Dock.Left), _songFind } } }.Use(Border.BackgroundProperty, "IbGround");
        _songMix = mix; _songSearch = find; var tools = new DockPanel { Margin = new Thickness(28, 0, 22, 12), Children = { Docked(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { play, mix, more } }, Dock.Left), Docked(_songSort, Dock.Right), Docked(find, Dock.Right), new Panel() } };
        _songNote.Margin = new Thickness(40, 20, 40, 60); _songNote.TextWrapping = TextWrapping.Wrap; _songFind[!TextBox.CornerRadiusProperty] = Rounds.Of(Rounds.Field);
        _songScroll.Content = new Panel { Children = { _tint, new StackPanel { Children = { head, tools, _songRows, _songNote } } } };
        // Once the head is out of sight, a small one takes its place.
        var play2 = In(_songPlay2, "Play all, or pause", 36, () => PlayList(false)); _songSmall.TextTrimming = TextTrimming.CharacterEllipsis; _songSmall.Margin = new Thickness(12, 0);
        _songTop.Child = new DockPanel { Margin = new Thickness(18, 0, 64, 0), Children = { Docked(play2, Dock.Left), Docked(_coverSmall, Dock.Left), _songSmall } }; _coverSmall.Margin = new Thickness(10, 0, 0, 0);
        var close = IconBtn("close", "Close (Esc)", _board.ZoomOut); _songsClose = close; close.HorizontalAlignment = HorizontalAlignment.Right; close.VerticalAlignment = VerticalAlignment.Top; close.Margin = new Thickness(0, 12, 16, 0);
        _songsBox.Child = new Panel { Children = { _songScroll, _songTop, _songsShut } }; _songsShut.Children.Add(close); _songsBox.RenderTransformOrigin = RelativePoint.TopLeft; _songs.Children.Add(_songsBox);
        // Beside its songs and buttons it is the board that is pressed, and it zooms like the board.
        _songsBox.PointerPressed += (_, e) => { if (!e.Handled) { _board.Take(e); e.Handled = true; } };
        _songsBox.AddHandler(PointerWheelChangedEvent, (_, e) => { if (e.KeyModifiers.HasFlag(KeyModifiers.Control)) { _board.Take(e); e.Handled = true; } }, RoutingStrategies.Tunnel);
        _board.Stepped += PlaceSongs; _board.ContentChanged += SongsMoved;
        _songScroll.ScrollChanged += (_, _) => SeeSongs(); _songScroll.SizeChanged += (_, _) => SeeSongs(); _songFind.TextChanged += (_, _) => FillSongs();
        _songRows.Plays += PlaySong; _songRows.Ordered += by => { _songOrder = by == _songOrder ? "" : by; FillSongs(); }; _songRows.More += (i, p) => ShowSongMenu(i, _songRows.TranslatePoint(p, _frame) ?? default);
        Pictures.Loaded += () => { if (SongsOpen) PaintSongs(); };
    }
    readonly Panel _songsShut = new(); Button _songsClose = null!;
    void SeeSongs()
    {
        double top = _songRows.TranslatePoint(default, _songScroll)?.Y ?? 0; _songRows.See(Math.Max(0, -top), _songScroll.Viewport.Height); double on = Math.Clamp((_songScroll.Offset.Y - 150) / 60, 0, 1); _songTop.Opacity = on; _songTop.IsHitTestVisible = on > 0.9;
        // On glass the small head has no ground of its own: the songs end below it instead.
        _songTop.Background = Look.Glass ? null : new SolidColorBrush(Palette.Panel); _songScroll.Clip = Look.Glass && on > 0 ? new RectangleGeometry(new Rect(0, _songTop.Height * on, _songScroll.Bounds.Width, Math.Max(0, _songScroll.Bounds.Height - _songTop.Height * on))) : null;
    }

    /// A card of a playlist or album whose songs can be read.
    static bool HasSongs(Note n) => n.Kind == ElementKind.Link && Sets.HasSpotify && AddIns.On(AddIns.Spotify) && SpotifyPlayer.Uri_(n.Url)?.Split(':')[1] is "playlist" or "album";

    /// The songs of an album on the board.
    static SongList ListOf(Note n)
    {
        var id = n.Shelf?.Of.StartsWith(Sets.Mark + Sets.Spotify + ":", StringComparison.Ordinal) == true ? n.Shelf.Of.Split(':')[^1] : null; var set = Sets.ByShelf(n.Shelf?.Of); bool playlist = id is { Length: 22 };
        var l = new SongList { Word = id == Sets.Liked ? "Your library" : playlist ? "Playlist" : "Your album", Title = Search.TitleOf(n), Shelf = n, Uri = playlist ? "spotify:playlist:" + id : id == Sets.Liked && set?.Whole == false ? Sets.AllLiked : null, Songs = PiecesOf(n), Whole = set?.Whole ?? true };
        if (playlist && Sets.ByShelf(Sets.Mark + Sets.Spotify + ":" + Sets.Lists)?.Things.Find(t => t.Info.Id == id) is { } card) { l.By = card.Info.By; l.Cover = card.Pictures.FirstOrDefault(); }
        return l;
    }
    /// Opens the songs of a card. False when this is not something with songs in it.
    bool ShowSongs(Note n)
    {
        if (!AddIns.On(AddIns.Spotify) || !HasSongs(n)) return false;
        var uri = SpotifyPlayer.Uri_(n.Url)!; bool album = uri.Contains(":album:"); var known = Sets.Of(n);
        // The same playlist as an album on the board has the songs already.
        if (!album && _board.ShelfOf(Sets.Mark + Sets.Spotify + ":" + uri.Split(':')[2]) is { } there && BoardView.IsSongs(there)) { Visit(ListOf(there), n); return true; }
        Visit(new() { Word = album ? "Album" : "Playlist", Title = Search.TitleOf(n), By = n.Thing?.By, Card = n, Uri = uri, Cover = known?.Pictures.FirstOrDefault(), Reading = true }, n); return true;
    }
    /// Opens a page for songs that are no album on the board. from: the card it grows out of.
    void Visit(SongList l, Note? from)
    {
        FinishEdit(true); ClosePop(); if (_songsOf is { Guest: true } was && SongsOpen && _visits.TryGetValue(was, out var old) && old.Title == l.Title && old.Uri == l.Uri) return;
        // What was open before is kept for going back to it.
        foreach (var gone in _visits.Keys.Take(Math.Max(0, _visits.Count - 20)).ToList()) _visits.Remove(gone);
        _pending = l; try { _visits[_board.Visit(l.Title, from)] = l; } finally { _pending = null; } PlaceSongs();
    }
    SongList? _pending;

    /// The songs stand on the page of the open album: they come, move and go with it.
    void PlaceSongs()
    {
        if (_board.SongPage is not { } at || Bounds.Width < 10) { if (_songsOf != null) LeaveSongs(); return; }
        if (_songsOf != at.Of) { if (at.Of.Guest && !_visits.ContainsKey(at.Of)) { if (_pending == null) LeaveSongs(); return; } EnterSongs(at.Of); }
        double wide = _board.PageWidth, zoom = at.Page.Width / wide; if (zoom <= 0) return; double high = at.Page.Height / zoom; bool small = Bounds.Height < 640 || wide < 640;
        if (Math.Abs(_songsBox.Width - wide) > 0.4 || double.IsNaN(_songsBox.Width)) { _songsBox.Width = wide; _songSearch.Width = small && wide < 640 ? 150 : 210; } if (Math.Abs(_songsBox.Height - high) > 0.4 || double.IsNaN(_songsBox.Height)) _songsBox.Height = high; if (_cover.Width != (small ? 120 : 176)) _cover.Width = _cover.Height = small ? 120 : 176;
        // At its own size it stands on whole points, so that words stay sharp.
        bool still = Math.Abs(zoom - 1) < 0.002; double sharp = Ui.Sharp(this), x = at.Page.X, y = at.Page.Y; if (still) (x, y) = (Math.Round(x * sharp) / sharp, Math.Round(y * sharp) / sharp);
        _songsBox.RenderTransform = new MatrixTransform(still ? Matrix.CreateTranslation(x, y) : Matrix.CreateScale(zoom, zoom) * Matrix.CreateTranslation(x, y)); double round = BoardView.PageRound(zoom) / zoom; if (Math.Abs(_songsBox.CornerRadius.TopLeft - round) > 0.05) _songsBox.CornerRadius = new CornerRadius(round);
        double e = at.Shown, t = Math.Clamp((e - 0.25) / 0.75, 0, 1); _songsBox.Opacity = Math.Min(1, e * 3) * t * t * (3 - 2 * t); _songs.Clip = e > 0.999 ? null : new RectangleGeometry(at.Seen, round * zoom, round * zoom);
        bool open = at.Of.Album!.Open; _songs.IsVisible = true; _songsBox.IsHitTestVisible = open && e > 0.4;
        // A song that was searched for is shown in its list.
        if (open && e > 0.99 && _board.Selected is { } one && one.Parent == at.Of) { var uri = SpotifyPlayer.Uri_(one.Url); _board.Select(null); _songFind.Text = ""; if (_songRows.Choose(p => SpotifyPlayer.Uri_(p.Url) == uri) is { } row) Dispatcher.UIThread.Post(() => _songRows.BringIntoView(row.Inflate(new Thickness(0, 120, 0, 120))), DispatcherPriority.Loaded); }
    }
    void EnterSongs(Note a)
    {
        var l = _visits.GetValueOrDefault(a) ?? ListOf(a); _songsOf = a; _songsAt = Environment.TickCount64;
        _songList = l; _songOrder = ""; _songFind.Text = ""; _songScroll.Offset = default; bool within = a.Parent?.Album != null; var icon = new Icon(within ? "back" : "close", 16); _songsClose.Content = icon; ToolTip.SetTip(_songsClose, within ? "Back to what is around it (Esc)" : "Close (Esc)");
        _songTitle.FontFamily = _songSmall.FontFamily = Look.Project; _songTitle.FontSize = Look.ProjectSize(38); _songSmall.FontSize = Look.ProjectSize(17); _songRows.OneAlbum = l.Word == "Album"; FillSongs(); NowPlaying(); ReadSongs(l, ++_songAsk);
        Dispatcher.UIThread.Post(() => { if (SongsOpen && _side is not { Box.IsKeyboardFocusWithin: true } && !_popLayer.IsVisible && _editing == null) _songRows.Focus(); }, DispatcherPriority.Loaded);
    }
    void LeaveSongs() { bool had = _songsBox.IsKeyboardFocusWithin; _songsOf = null; _songList = null; _songAsk++; _songs.IsVisible = false; _songRows.All = []; if (had) _board.Focus(); }
    /// Songs were put into the album that is open, or taken out of it.
    void SongsMoved()
    {
        if (_songList is not { Shelf: { } shelf, Uri: not Sets.AllLiked } l || _songsOf != shelf || !BoardView.IsSongs(shelf) || shelf.Children.Count == l.Songs.Count) return; l.Songs = PiecesOf(shelf); FillSongs();
    }
    long _songsAt; bool SongsOpen => _songsOf is { Album.Open: true };
    static List<Piece> PiecesOf(Note a) => BoardView.InAlbum(a).Select(n => Sets.Of(n) ?? new Piece { Title = Search.TitleOf(n), Url = n.Url!, Info = n.Thing ?? new() { Of = Sets.Spotify, Id = n.Url! } }).ToList();

    async void ReadSongs(SongList l, int ask)
    {
        if (l.Cover is { } url) { await Get(url); if (ask == _songAsk) PaintSongs(); }
        else if (l.Card is { Media: null } && l.Card is { } bare) WantPicture(bare);
        else if (l.Songs.Count > 0) { foreach (var p in l.Songs.Select(p => p.Pictures.FirstOrDefault()).OfType<string>().Distinct().Take(4)) await Get(p); if (ask == _songAsk) PaintSongs(); }
        if (l.Shelf is { } shelf && !(l.Uri == Sets.AllLiked))
        {   // What is on the board can be from a while ago.
            if (!Sets.HasSpotify || Sets.ByShelf(shelf.Shelf?.Of) is not { } set || _connecting || set.ReadAt > DateTimeOffset.Now.AddMinutes(-10) && set.Things.Any(t => t.Info.Album != null)) return;
            var (now, _) = await ReadSet(set); if (now == null || !Sets.All.Contains(set)) return; await TakeSet(now, false); if (ask != _songAsk || !BoardView.IsSongs(shelf)) return; l.Songs = PiecesOf(shelf); l.Whole = now.Whole; FillSongs(); return;
        }
        if (l.Uri == null) { FillSongs(); return; }
        var (songs, whole, problem) = await Sets.ReadSongs(l.Uri!, n => Dispatcher.UIThread.Post(() => { if (ask == _songAsk && l.Reading) _songNote.Text = "Reading the songs… " + n; })); if (ask != _songAsk) return;
        l.Reading = false; if (l.Songs.Count > 0 && (songs == null || songs.Count < l.Songs.Count)) return; l.Problem = problem; l.Whole = whole;
        // The songs of an album come without what is the same for all of them.
        if (songs != null) { if (l.Uri!.Contains(":album:")) foreach (var s in songs) { s.Info.Album ??= l.Title; if (s.Pictures.Count == 0 && Sets.Of(l.Card!) is { } of) s.Pictures = of.Pictures; } l.Songs = songs; }
        FillSongs();
        static async Task Get(string url) { try { await Films.Poster(url); } catch (Exception e) when (e is System.Net.Http.HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException) { } }
    }

    void FillSongs()
    {
        if (_songList is not { } l) return; _songWord.Text = l.Word; _songTitle.Text = _songSmall.Text = l.Title; var by = string.IsNullOrEmpty(l.By) ? "" : l.By + "  ·  ";
        _songSum.Text = l.Songs.Count == 0 ? l.By ?? "" : by + SongList.Sum(l.Songs, l.Whole); _songRows.By = _songOrder; _songRows.All = SongList.Shown(l.Songs, _songOrder, _songFind.Text ?? "");
        _songNote.Text = l.Reading ? "Reading the songs…" : l.Problem ?? (_songRows.All.Count > 0 ? "" : l.Songs.Count == 0 ? "There are no songs in here." : "No song fits these words."); _songNote.IsVisible = _songNote.Text != ""; _songRows.IsVisible = _songRows.All.Count > 0; _songMix.IsVisible = _songSearch.IsVisible = _songSort.IsVisible = l.Songs.Count > 1; PaintSongs(); Dispatcher.UIThread.Post(SeeSongs, DispatcherPriority.Loaded);
    }
    /// The cover, and its colors behind the head.
    void PaintSongs()
    {
        if (_songList is not { } l) return; var files = l.Cover is { } url && Films.Kept(url) is { } own ? [own.File] : l.Card?.Media is { } m ? [m] : l.Songs.Select(p => p.Pictures.FirstOrDefault()).OfType<string>().Distinct().Take(4).Select(p => Films.Kept(p)?.File).OfType<string>().ToList();
        if (!_cover.Files.SequenceEqual(files)) _cover.Files = _coverSmall.Files = files; _tint.Background = files.Count > 0 && Pictures.Get(files[0], 90, out _) is { } art ? Pictures.Fading(Pictures.Tint(files[0], art)) : Pictures.Fading(Palette.Accent);
    }

    // ---------- playing ----------

    bool SoundsNow(Piece p) => _music.Now is { } now && SpotifyPlayer.Uri_(p.Url) is { } uri && uri == (_music.Inside?.Uri ?? now.Uri);
    void NowPlaying()
    {
        if (_songList is not { } l) return; var uri = _music.Inside?.Uri ?? _music.Now?.Uri; bool here = uri != null && l.Songs.Any(p => SpotifyPlayer.Uri_(p.Url) == uri); _songRows.Now(uri, _music.Still);
        foreach (var i in new[] { _songPlay, _songPlay2 }) { i.Name2 = here && !_music.Still ? "pause" : "play"; i.InvalidateVisual(); }
    }
    void PlaySong(int i)
    {
        if (i < 0 || i >= _songRows.All.Count) return; var p = _songRows.All[i]; if (SoundsNow(p)) { _music.Flip(); return; } if (!Play(_songRows.All.Select(Track.Of), i)) OutThere(p.Url);
    }
    void PlayList(bool mixed)
    {
        if (_songList is not { } l) return; if (!mixed && l.Songs.Any(SoundsNow)) { _music.Flip(); return; }
        if (l.Songs.Count == 0) { if (l.Card != null && !l.Reading && !PlayNote(l.Card)) OpenElsewhere(l.Card); return; }
        if (!mixed) { if (!Play(_songRows.All.Select(Track.Of), 0, false)) OutThere(_songRows.All[0].Url); } else if (!Play(l.Songs.Select(Track.Of), Random.Shared.Next(l.Songs.Count), true)) OutThere(l.Songs[0].Url);
    }

    // ---------- menus and keys ----------

    void ShowSongMenu(int i, Point p)
    {
        var song = _songRows.All[i]; var menu = new StackPanel { MinWidth = 200 }; void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); }));
        Add(SoundsNow(song) && !_music.Still ? "Pause" : "Play", "Enter", () => PlaySong(i)); Add("Play next", null, () => Queue([Track.Of(song)], true)); Add("Add to the queue", null, () => Queue([Track.Of(song)], false)); Add("Put on the board", null, () => OnBoard([song])); Add("Open in Spotify", null, () => OutThere(song.Url)); Pop(menu, p + new Vector(4, 4), closed: BackToSongs);
    }
    void ShowListMenu(Point? at = null)
    {
        if (_songList is not { } l) return; var menu = new StackPanel { MinWidth = 200 }; void Add(string text, Action act) => menu.Children.Add(Row(text, null, () => { ClosePop(); act(); }));
        if (l.Songs.Count > 0) { Add("Play next", () => Queue(l.Songs.Select(Track.Of), true)); Add("Add to the queue", () => Queue(l.Songs.Select(Track.Of), false)); Part(menu); }
        if (l.Shelf is { } shelf) { if (shelf == _songsOf) Add("Show as cards", () => _board.SetCards(shelf, true)); else Add("Go to it on the board", () => _board.FlyTo(shelf)); } if (l.Card is { } c && l.Uri!.Contains(":playlist:")) Add("Keep its songs on the board", () => BringSongs(l.Uri!.Split(':')[2]));
        if (l.Uri != null) Add("Open in Spotify", () => OutThere("https://open.spotify.com/" + l.Uri[8..].Replace(':', '/'))); if (menu.Children.Count == 0) return; var from = _cover.TranslatePoint(new Point(130, _cover.Bounds.Height + 76), _frame) ?? default; Pop(menu, at is { } p ? p + new Vector(4, 4) : from, closed: BackToSongs);
    }
    void ShowSongOrders()
    {
        var menu = new StackPanel { MinWidth = 170 }; foreach (var (key, name) in SongList.Orders) { if (key == "added" && _songList?.Songs.Any(s => s.Info.On != null) != true) continue; menu.Children.Add(Row(name, key == _songOrder ? "✓" : null, () => { ClosePop(); _songOrder = key; FillSongs(); })); }
        var at = _songSort.TranslatePoint(new Point(0, _songSort.Bounds.Height + 6), _frame) ?? default; Pop(menu, at, closed: BackToSongs);
    }
    void BackToSongs() => Dispatcher.UIThread.Post(() => { if (SongsOpen) _songRows.Focus(); });
    void OutThere(string url) => Start(OtherApps.Has("spotify") && SpotifyPlayer.Uri_(url) is { } uri ? uri : url);
    void OnBoard(IReadOnlyList<Piece> songs)
    {
        _board.AddElements(songs.Select(Sets.Card).ToList(), new Point(_board.Bounds.Width / 2, _board.Bounds.Height / 2), inside: false); SaveSoon(); Tell(songs[0].Title + " is on the board.", true);
    }
    /// True when it was for the songs. Everything else goes on as on any other page.
    bool SongKey(KeyEventArgs e, bool ctrl)
    {
        if (_musicBox.IsKeyboardFocusWithin || e.KeyModifiers.HasFlag(KeyModifiers.Alt)) return false; bool finding = _songFind.IsFocused;
        if (e.Key == Key.Escape && finding && !string.IsNullOrEmpty(_songFind.Text)) { _songFind.Text = ""; return true; }
        if (ctrl && e.Key == Key.F) { _songFind.Focus(); return true; } if (ctrl) { if (finding && e.Key is Key.A or Key.C or Key.V or Key.X or Key.Z or Key.Y) { e.Handled = false; return true; } return false; }
        if (e.Key is Key.Escape or Key.BrowserBack or Key.BrowserForward or (>= Key.F1 and <= Key.F12) or Key.MediaPlayPause or Key.MediaNextTrack or Key.MediaPreviousTrack) return false;
        if (finding && e.Key is not (Key.Down or Key.Enter) || e.Key == Key.Tab) { e.Handled = false; return true; }
        if (finding) _songRows.Focus(); if (e.Key == Key.Space) PlayList(false); else if (_songRows.Key(e.Key) is { } r) _songRows.BringIntoView(r.Inflate(new Thickness(0, 60, 0, 10))); return true;
    }

    /// Closes what lies over the board, the topmost first. False when nothing does.
    bool PutAway()
    {
        if (_popLayer.IsVisible) ClosePop(); else if (_settings.Open) StepOut(); else if (_side != null && _side != _musicSide) CloseSide(_side);
        else if (_photoOf != null) ClosePhoto(); else return false; return true;
    }
}
