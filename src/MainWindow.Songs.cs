using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// A playlist or album from Spotify as a page: its cover, large, and under it all of its songs.
public sealed partial class MainWindow
{
    readonly Panel _songs = new() { IsVisible = false }; readonly Border _songsBack = new() { Background = Brushes.Transparent }; Pane _songsBox = null!; SongList? _songList; string _songOrder = ""; int _songAsk;
    readonly SongRows _songRows = new(); readonly CoverFace _cover = new() { Width = 176, Height = 176 }, _coverSmall = new() { Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _songWord = Words("", 13, "IbInk"), _songTitle = Words("", 40, "IbInk", Look.Project), _songSum = Words("", 13.5, "IbSoft"), _songSmall = Words("", 16, "IbInk", Look.Project), _songNote = Words("", 14, "IbSoft");
    readonly TextBox _songFind = new() { PlaceholderText = "Find a song", FontSize = 13, Padding = new Thickness(9, 7), VerticalAlignment = VerticalAlignment.Center };
    readonly Border _tint = new() { Height = 430, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false }, _songTop = new() { Height = 56, VerticalAlignment = VerticalAlignment.Top, Opacity = 0, IsHitTestVisible = false };
    /// Many words stand on this page, so it lets less of the board through than a small panel.
    readonly Border _songVeil = new Border { IsHitTestVisible = false }.Use(Border.BackgroundProperty, "IbSolid");
    readonly Icon _songPlay = new("play", 22, true), _songPlay2 = new("play", 15, true); readonly ScrollViewer _songScroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, BringIntoViewOnFocusChange = false }; Button _songSort = null!; Control _songMix = null!, _songSearch = null!;

    static Control SpotifyMark() { var m = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(Sets.SpotifyLogo), Width = 16, Height = 16, Stretch = Stretch.Uniform, Margin = new Thickness(9, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }.Use(Avalonia.Controls.Shapes.Shape.FillProperty, "IbInk"); DockPanel.SetDock(m, Dock.Left); return m; }
    void BuildSongs()
    {
        var back = _songsBack; back.PointerPressed += (_, _) => CloseSongs();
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
        var close = IconBtn("close", "Close (Esc)", CloseSongs); close.HorizontalAlignment = HorizontalAlignment.Right; close.VerticalAlignment = VerticalAlignment.Top; close.Margin = new Thickness(0, 12, 16, 0);
        _songsBox = Panel(new Border { ClipToBounds = true, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel), Child = new Panel { Children = { _songVeil, _songScroll, _songTop, close } } }); _songsBox.Padding = default; _songsBox.HorizontalAlignment = HorizontalAlignment.Center; _songsBox.Margin = new Thickness(14);
        _songs.Children.Add(back); _songs.Children.Add(_songsBox);
        _songScroll.ScrollChanged += (_, _) => SeeSongs(); _songScroll.SizeChanged += (_, _) => SeeSongs(); _songFind.TextChanged += (_, _) => FillSongs();
        _songRows.Plays += PlaySong; _songRows.Ordered += by => { _songOrder = by == _songOrder ? "" : by; FillSongs(); }; _songRows.More += (i, p) => ShowSongMenu(i, _songRows.TranslatePoint(p, this) ?? default);
        Pictures.Loaded += () => { if (SongsOpen) PaintSongs(); };
    }
    void KeepBars()
    {
        // The bars stay in reach. What they open takes the place of the page, except for the music beside it.
        foreach (var bar in new Control[] { _dock, _corner, _pens, _map, _find, _more }) bar.AddHandler(PointerPressedEvent, (_, e) => { if (SongsOpen && !(e.Source is Visual v && (v.GetSelfAndVisualAncestors().Any(a => a == _musicBtn || a == _weekBtn || a == _weekBtn || a == _logBtn || a == _menuBtn || a == _find)))) CloseSongs(); }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }
    void SeeSongs()
    {
        double top = _songRows.TranslatePoint(default, _songScroll)?.Y ?? 0; _songRows.See(Math.Max(0, -top), _songScroll.Viewport.Height); double on = Math.Clamp((_songScroll.Offset.Y - 150) / 60, 0, 1); _songTop.Opacity = on; _songTop.IsHitTestVisible = on > 0.9;
        // On glass the small head has no ground of its own: the songs end below it instead.
        _songTop.Background = Look.Glass ? null : new SolidColorBrush(Palette.Panel); _songScroll.Clip = Look.Glass && on > 0 ? new RectangleGeometry(new Rect(0, _songTop.Height * on, _songScroll.Bounds.Width, Math.Max(0, _songScroll.Bounds.Height - _songTop.Height * on))) : null;
    }

    /// A card of a playlist or album whose songs can be read.
    static bool HasSongs(Note n) => n.Kind == ElementKind.Link && Sets.HasSpotify && AddIns.On(AddIns.Spotify) && SpotifyPlayer.Uri_(n.Url)?.Split(':')[1] is "playlist" or "album";

    /// False when this is not something with songs in it.
    bool ShowSongs(Note n)
    {
        if (!AddIns.On(AddIns.Spotify)) return false; SongList l;
        if (BoardView.IsSongs(n))
        {
            var id = n.Shelf?.Of.StartsWith(Sets.Mark + Sets.Spotify + ":", StringComparison.Ordinal) == true ? n.Shelf.Of.Split(':')[^1] : null; var set = Sets.ByShelf(n.Shelf?.Of); bool playlist = id is { Length: 22 };
            l = new() { Word = id == Sets.Liked ? "Your library" : playlist ? "Playlist" : "Your album", Title = Search.TitleOf(n), Shelf = n, Uri = playlist ? "spotify:playlist:" + id : id == Sets.Liked && set?.Whole == false ? Sets.AllLiked : null, Songs = PiecesOf(n), Whole = set?.Whole ?? true };
            if (playlist && Sets.ByShelf(Sets.Mark + Sets.Spotify + ":" + Sets.Lists)?.Things.Find(t => t.Info.Id == id) is { } card) { l.By = card.Info.By; l.Cover = card.Pictures.FirstOrDefault(); }
        }
        else if (HasSongs(n))
        {
            var uri = SpotifyPlayer.Uri_(n.Url)!; bool album = uri.Contains(":album:"); var known = Sets.Of(n);
            // The same playlist as an album on the board has the songs already.
            if (!album && _board.ShelfOf(Sets.Mark + Sets.Spotify + ":" + uri.Split(':')[2]) is { } there && BoardView.IsSongs(there)) return ShowSongs(there);
            l = new() { Word = album ? "Album" : "Playlist", Title = Search.TitleOf(n), By = n.Thing?.By, Card = n, Uri = uri, Cover = known?.Pictures.FirstOrDefault(), Reading = true };
        }
        else return false;
        ShowList(l); return true;
    }
    void ShowList(SongList l)
    {
        FinishEdit(true); ClosePop(); CloseSearch();
        _songList = l; _songOrder = ""; _songFind.Text = ""; _songScroll.Offset = default; SizeSongs();
        _songTitle.FontFamily = _songSmall.FontFamily = Look.Project; _songTitle.FontSize = Look.ProjectSize(38); _songSmall.FontSize = Look.ProjectSize(17); _songVeil.Opacity = Glass.Veil; _songRows.OneAlbum = l.Word == "Album"; bool fresh = !SongsOpen; _songsGo = false; _songs.IsVisible = _songs.IsHitTestVisible = true; if (fresh) { _songsAt = Environment.TickCount64; RiseSongs(false, false); RequestAnimationFrame(_ => RequestAnimationFrame(_ => { if (!_songsGo) RiseSongs(true, true); })); } FillSongs(); NowPlaying(); _songRows.Focus(); ReadSongs(l, ++_songAsk);
    }
    void SizeSongs() { double side = MusicRoom, left = DrawerRoom, w = Math.Min(1040, Bounds.Width - side - left - 28); _songsBox.Width = w; var m = new Thickness(14 + left, BarHeight, 14 + side, Foot); if (_songsBox.Margin != m) { _songsBox.Margin = m; _songsBack.Margin = new Thickness(0, BarHeight, 0, Foot < 20 ? 0 : Foot); } _cover.Width = _cover.Height = Bounds.Height < 640 || w < 640 ? 120 : 176; _songSearch.Width = w < 640 ? 150 : 210; }
    /// It rises into its place from a little below and a little smaller, and goes back the same way.
    void RiseSongs(bool up, bool smooth)
    {
        var long_ = TimeSpan.FromMilliseconds(up ? 300 : 160); Easing ease = up ? new CubicEaseOut() : new CubicEaseIn();
        _songsBox.Transitions = smooth ? [new TransformOperationsTransition { Property = RenderTransformProperty, Duration = long_, Easing = ease }, new DoubleTransition { Property = OpacityProperty, Duration = long_ * 0.8, Easing = ease }] : null;
        _songsBox.RenderTransformOrigin = RelativePoint.Center; _songsBox.RenderTransform = TransformOperations.Parse(up ? "translateY(0px) scale(1)" : "translateY(40px) scale(0.94)"); _songsBox.Opacity = up ? 1 : 0;
    }
    long _songsAt; bool _songsGo; bool SongsOpen => _songs.IsVisible && !_songsGo;
    void CloseSongs()
    {
        if (!SongsOpen) return; _songsGo = true; RiseSongs(false, true); _songs.IsHitTestVisible = false; _songList = null; _songAsk++; _board.Focus(); Sync();
        DispatcherTimer.RunOnce(() => { if (!_songsGo) return; _songsGo = false; _songs.IsVisible = false; _songRows.All = []; }, TimeSpan.FromMilliseconds(165));
    }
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
    void ShowListMenu()
    {
        if (_songList is not { } l) return; var menu = new StackPanel { MinWidth = 200 }; void Add(string text, Action act) => menu.Children.Add(Row(text, null, () => { ClosePop(); act(); }));
        if (l.Songs.Count > 0) { Add("Play next", () => Queue(l.Songs.Select(Track.Of), true)); Add("Add to the queue", () => Queue(l.Songs.Select(Track.Of), false)); Part(menu); }
        if (l.Shelf is { } shelf) Add("Show as cards on the board", () => { CloseSongs(); _board.FlyTo(shelf); }); if (l.Card is { } c && l.Uri!.Contains(":playlist:")) Add("Keep its songs on the board", () => { CloseSongs(); BringSongs(l.Uri!.Split(':')[2]); });
        if (l.Uri != null) Add("Open in Spotify", () => OutThere("https://open.spotify.com/" + l.Uri[8..].Replace(':', '/'))); if (menu.Children.Count == 0) return; var from = _cover.TranslatePoint(new Point(130, _cover.Bounds.Height + 76), this) ?? default; Pop(menu, from, closed: BackToSongs);
    }
    void ShowSongOrders()
    {
        var menu = new StackPanel { MinWidth = 170 }; foreach (var (key, name) in SongList.Orders) { if (key == "added" && _songList?.Songs.Any(s => s.Info.On != null) != true) continue; menu.Children.Add(Row(name, key == _songOrder ? "✓" : null, () => { ClosePop(); _songOrder = key; FillSongs(); })); }
        var at = _songSort.TranslatePoint(new Point(0, _songSort.Bounds.Height + 6), this) ?? default; Pop(menu, at, closed: BackToSongs);
    }
    void BackToSongs() => Dispatcher.UIThread.Post(() => { if (SongsOpen) _songRows.Focus(); });
    void OutThere(string url) => Start(OtherApps.Has("spotify") && SpotifyPlayer.Uri_(url) is { } uri ? uri : url);
    void OnBoard(IReadOnlyList<Piece> songs)
    {
        _board.AddElements(songs.Select(Sets.Card).ToList(), new Point(_board.Bounds.Width / 2, _board.Bounds.Height / 2), inside: false); SaveSoon(); Tell(songs[0].Title + " is on the board.", true);
    }
    void SongKey(KeyEventArgs e, bool ctrl)
    {
        if (_popLayer.IsVisible) { if (e.Key == Key.Escape) { ClosePop(); e.Handled = true; } return; } if (_musicBox.IsKeyboardFocusWithin && e.Key != Key.Escape) return;
        if (ctrl && e.Key == Key.J) { ToggleMusic(); e.Handled = true; return; }
        if (e.Key is Key.Escape or Key.BrowserBack || ctrl && e.Key == Key.W) { if (e.Key == Key.Escape && _songFind.IsFocused && !string.IsNullOrEmpty(_songFind.Text)) _songFind.Text = ""; else CloseSongs(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.F) { _songFind.Focus(); e.Handled = true; return; } if (_songFind.IsFocused && e.Key is not (Key.Down or Key.Enter)) return; if (e.Key == Key.Tab) return;
        if (_songFind.IsFocused) _songRows.Focus(); if (e.Key == Key.Space) PlayList(false); else if (_songRows.Key(e.Key) is { } r) _songRows.BringIntoView(r.Inflate(new Thickness(0, 60, 0, 10))); e.Handled = true;
    }

    /// Closes what lies over the board, the topmost first. False when nothing does.
    bool PutAway()
    {
        if (_popLayer.IsVisible) ClosePop(); else if (_settings.Open) StepOut(); else if (_side != null && _side != _musicSide) CloseSide(_side);
        else if (SongsOpen) CloseSongs(); else if (_photoOf != null) ClosePhoto(); else return false; return true;
    }
}
