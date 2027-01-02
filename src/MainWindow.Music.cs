using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The music menu at the right of the board: what plays, what comes next, and where more of it is.
public sealed partial class MainWindow
{
    const double MusicWide = Side.Wide; readonly MusicPlayer _music = new(); Side _musicSide = null!; Pane _musicBox => _musicSide.Box; Pane _handle = null!; PlayerFace _face = null!; bool _musicOpen => _musicSide.Open; bool _musicLeft; int _tab;
    readonly CoverFace _mCover = new(), _mSmall = new() { Width = 40, Height = 40 }; readonly TextBlock _mTitle = Words("", 17, "IbInk", Look.Project), _mBy = Words("", 13, "IbSoft"), _mAt = Words("0:00", 12, "IbSoft"), _mOf = Words("0:00", 12, "IbSoft"), _mSum = Words("", 12.5, "IbSoft"), _mNote = Words("", 13, "IbSoft");
    readonly DotSlider _mTime = new(0, 1, 0), _mVolume = new(0, 1, Settings.Now.Loud); double _mBefore = 1; DateTime _mMoved;
    readonly Icon _mPlay = new("play", 24, true), _mPlay2 = new("play", 15, true), _mLoud = new("speaker", 16, true), _mAgain = new("repeat", 18, true); Button _mMix = null!, _mRepeat = null!, _mNext = null!, _mNext2 = null!, _mMore = null!, _mClear = null!, _mSort = null!, _mFolders = null!, _mAdd = null!, _mAll = null!, _mAny = null!, _mLink = null!;
    readonly TrackRows _mRows = new(); readonly ScrollViewer _mScroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, BringIntoViewOnFocusChange = false }; readonly Border _mTabs = new(); Border _mFindBox = null!;
    readonly TextBox _mFind = new() { FontSize = 13, Padding = new Thickness(9, 6), VerticalAlignment = VerticalAlignment.Center }; bool _spotTab;
    /// The playlist or album that was started as a whole, so that its line shows it.
    string? _mFrom; List<string> _mFiles = []; string? _mArt;
    /// What the music and the page of songs leave free below them, so that the bar at the bottom stays in sight. A low window has no room for that.
    double Foot => Bounds.Height < 600 ? 14 : 30 + Math.Max(44, (Drawing ? _pens : _dock).Bounds.Height);

    void BuildMusic()
    {
        Button Big(object what, string tip, double side, Action act) { var b = Btn(what, tip, act); b.Width = b.Height = side; b.Padding = default; b.HorizontalContentAlignment = HorizontalAlignment.Center; b.VerticalContentAlignment = VerticalAlignment.Center; b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.All_); return b; }
        foreach (var t in new[] { _mTitle, _mBy }) { t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; }
        _mAt.MinWidth = _mOf.MinWidth = 34; _mOf.TextAlignment = TextAlignment.Right; var time = new DockPanel { Children = { Docked(_mAt, Dock.Left), Docked(_mOf, Dock.Right), _mTime } }; _mTime.Step = 5;
        _mTime.Changed += v => { _mMoved = DateTime.UtcNow; _mAt.Text = Playable.Clock(v); _music.Seek(v); };
        _mMix = Big(new Icon("shuffle", 18, true), "", 38, () => { _music.Queue.Mix(!_music.Queue.Mixed); }); _mRepeat = Big(_mAgain, "", 38, () => _music.Repeat((MusicQueue.Repeat)(((int)_music.Queue.Again + 1) % 3)));
        _mNext = Big(new Icon("next", 20, true), "The next song", 42, _music.Next); var back = Big(new Icon("before", 20, true), "The song before, or the start of this one", 42, _music.Back);
        var play = new Bubble(Playing(Big(_mPlay, "Play or pause", 54, MusicFlip)), 58) { Main = true, VerticalAlignment = VerticalAlignment.Center };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, Children = { _mMix, back, play, _mNext, _mRepeat } };
        var loud = Big(_mLoud, "Sound on or off", 32, () => { if (_mVolume.Value > 0) { _mBefore = _mVolume.Value; MusicLoud(0); } else MusicLoud(_mBefore > 0 ? _mBefore : 1); }); _mVolume.Changed += MusicLoud; var sound = new DockPanel { Children = { loud, _mVolume } }; _mSound = (sound, loud);
        var words = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center, Children = { _mTitle, _mBy } }; _face = new PlayerFace(_mCover, words, time, buttons, sound);

        _mMore = IconBtn("more", "More", () => From(_mMore, ShowMusicMenu));
        _mFindBox = new Border { Height = 34, VerticalAlignment = VerticalAlignment.Center, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Child = new DockPanel { Margin = new Thickness(11, 0, 2, 0), Children = { Docked(new Icon("search", 14, true), Dock.Left), _mFind } } }.Use(Border.BackgroundProperty, "IbGround"); _mFind[!TextBox.CornerRadiusProperty] = Rounds.Of(Rounds.Field);
        _mAdd = IconBtn("plus", "Add sound files from this PC to the queue", () => _ = ChooseSounds()); _mClear = Btn("Clear", "Take out all that comes next", _music.Queue.Clear); _mClear.FontSize = 12.5;
        _mAny = IconBtn("shuffle", "Play all of these in a mixed order", () => PlaySounds(-1)); _mSort = IconBtn("sort", "The order of the songs", () => From(_mSort, ShowSoundOrders)); _mFolders = IconBtn("folder", "The folders the songs come from", () => From(_mFolders, ShowSoundFolders));
        foreach (var b in new[] { _mAdd, _mAny, _mSort, _mFolders }) b.Width = 32; _mSum.Margin = new Thickness(2, 0, 0, 0); _mSum.TextTrimming = TextTrimming.CharacterEllipsis;
        var line = new DockPanel { Height = 40, Margin = new Thickness(0, 6, -4, 2), Children = { Docked(new StackPanel { Orientation = Orientation.Horizontal, Children = { _mClear, _mAdd, _mAny, _mSort, _mFolders } }, Dock.Right), new Panel { Children = { _mSum, _mFindBox } } } };
        _mNote.TextWrapping = TextWrapping.Wrap; _mNote.Margin = new Thickness(4, 14, 4, 12); _mNote.LineHeight = 19; _mAll = Btn("", "", () => _mAct?.Invoke()); _mLink = Btn("", "", () => _mAct2?.Invoke()); foreach (var b in new[] { _mAll, _mLink }) { b.Padding = new Thickness(14, 8); b.HorizontalAlignment = HorizontalAlignment.Left; b.Use(Button.BackgroundProperty, "IbGround"); }
        var empty = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Top, Children = { _mNote, _mAll, _mLink } }; _mEmpty = empty; _mRows.VerticalAlignment = VerticalAlignment.Top; _mScroll.Content = _mRows; _mScroll.Margin = new Thickness(-8, 0, -12, 0); _mScroll.Padding = new Thickness(0, 0, 4, 0);
        var body = new DockPanel { Children = { Docked(ElseLine(), Dock.Top), Docked(_face, Dock.Top), Docked(_mTabs, Dock.Top), Docked(line, Dock.Top), new Panel { Children = { _mScroll, empty } } } }; _mTabs.Margin = new Thickness(0, 10, 0, 0);
        _musicSide = new("Music", "Put the music away. It plays on (Ctrl+J)", body, () => OpenMusic(false)); _musicSide.Tools.Children.Insert(0, _mMore); _musicSide.Tools.Children.Insert(0, DeviceButton()); _musicSide.Closed = () => _musicLeft = _music.Now != null;

        // While the panel is away, a small handle at the edge has the two buttons one needs most.
        var show = Big(_mSmall, "Open the music", 44, () => OpenMusic(true)); show.Width = show.Height = 44; var flip = Big(_mPlay2, "Play or pause", 36, MusicFlip); _mNext2 = Big(new Icon("next", 14, true), "The next song", 36, _music.Next);
        _handle = Panel(new StackPanel { Spacing = 2, Children = { show, FarButton(), flip, _mNext2 } }); _handle.HorizontalAlignment = HorizontalAlignment.Right; _handle.VerticalAlignment = VerticalAlignment.Center; _handle.Margin = new Thickness(0, 0, 12, 0); _handle.IsVisible = false; foreach (var b in new[] { flip, _mNext2 }) b.HorizontalAlignment = HorizontalAlignment.Center;
        foreach (var b in new[] { show, flip, _mNext2 }) ToolTip.SetPlacement(b, PlacementMode.Left);

        _mScroll.ScrollChanged += (_, _) => SeeRows(); _mScroll.SizeChanged += (_, _) => SeeRows(); _mFind.TextChanged += (_, _) => { LookOnSpotify(); FillRows(); }; _mFind.KeyDown += (_, e) => { if (e.Key is Key.Down or Key.Enter) { _mRows.Focus(); e.Handled = true; } };
        _mRows.Plays += i => RowPlays(i); _mRows.Opens += RowOpens; _mRows.Extras += RowExtra; _mRows.More += (i, p) => ShowRowMenu(i, _mRows.TranslatePoint(p, _frame) ?? default); _mRows.Moves += (from, to) => { int first = RowAt(0); if (first >= 0) _music.Queue.Move(first + from, first + to); };
        _music.Changed += MusicChanged; _music.Moved += MusicMoved; _music.Started += () => { foreach (var f in _floats) f.Pause(); }; _music.Wrong = NotPlayed; _music.Skipped = (why, t) => Tell(why == "gone" ? "“" + t.Title + "” is no longer where it was, so the next song plays." : "“" + t.Title + "” could not be played here, so the next song plays.", true); _music.OpenPage = Start; _music.HorizontalAlignment = HorizontalAlignment.Stretch; Pictures.Loaded += () => { if (_musicOpen) PaintMusic(); };
        foreach (var v in new Control[] { _popLayer, _tour }) v.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) PlacePage(); };
        MusicLook(); MusicChanged();
    }
    (DockPanel Box, Button Loud) _mSound; StackPanel _mEmpty = null!; Action? _mAct, _mAct2;

    // ---------- opening and closing ----------

    void ToggleMusic() => OpenMusic(!_musicOpen);
    void OpenMusic(bool open)
    {
        if (open == _musicOpen) return; if (!open) { CloseSide(_musicSide); return; }
        _musicLeft = false; if (_tab == 0 && _music.Now == null) _tab = HasLibrary ? 1 : 2; OpenSide(_musicSide, false); SizeMusic(); PutTabs(); PaintMusic();
    }
    void ShowHandle() { _handle.IsVisible = _side == null && _music.Now != null; WatchDevices(); }
    bool HasLibrary => AddIns.On(AddIns.Spotify) && Sets.From(Sets.Spotify).Any();

    void SizeMusic()
    {
        double high = Bounds.Height - BarHeight - Foot - (_mElse.IsVisible ? 58 : 0); bool page = _music.IsPage, large = _tab == 0 && high >= 590; _face.Look = page ? PlayerFace.Kind.Page : large ? PlayerFace.Kind.Large : PlayerFace.Kind.Small; _face.Side = page ? high >= 620 ? 352 : 232 : Math.Clamp(Math.Round(high * 0.27), 150, 262); _face.IsVisible = _music.Now != null;
        bool up = _face.Look == PlayerFace.Kind.Large; if (_mVolume.Upright == up && _mSound.Box.Tag != null) return; _mSound.Box.Tag = up; _mVolume.Upright = up; (_mVolume.Width, _mVolume.Height) = up ? (30.0, double.NaN) : (double.NaN, 30.0); _mVolume.HorizontalAlignment = up ? HorizontalAlignment.Center : HorizontalAlignment.Stretch; DockPanel.SetDock(_mSound.Loud, up ? Dock.Bottom : Dock.Left); _mVolume.InvalidateVisual();
    }
    /// The map and the bar at the bottom make room for the panel where there is some.
    void PlaceMusic()
    {
        PlaceDrawer(); double side = MusicRoom, wide = Bounds.Width; _board.Side = side; bool low = Foot < 20; var fit = new Thickness(0, BarHeight, 12, Foot); if (_musicBox.Margin != fit) { foreach (var s in Sides) s.Box.Margin = fit; SizeMusic(); }
        // Where the map does not fit beside the bar, it goes over it.
        bool beside = side == 0 || wide - side - (wide / 2 + _dock.Bounds.Width / 2) > MiniMap.SmallW + 30, room = beside || !low && _board.Free < wide; var k = new Thickness(0, 0, 16 + side, beside ? 18 : Foot); if (_map.Margin != k) _map.Margin = k; if (!room) _map.IsVisible = false; PlaceBars();
    }
    /// The bar at the bottom glides to the left when the map grows over it, or a panel does in a low window, and back again.
    void PlaceBars()
    {
        double wide = Bounds.Width, room = wide - 14 - (Foot < 20 ? MusicRoom : 0);
        if (_map.IsVisible && _map.Margin.Bottom < 20) room = Math.Min(room, wide - _map.Margin.Right - _map.Width - 10);
        foreach (var bar in new[] { _dock, _pens }) { double over = Math.Max(0, wide / 2 + bar.Bounds.Width / 2 - room); var m = new Thickness(14, 14, 14 + Math.Min(2 * over, Math.Max(0, wide - bar.Bounds.Width - 28)), 18); if (bar.Margin != m) bar.Margin = m; }
        PlaceCorner();
    }
    /// After a change of style.
    void MusicLook() { _mTitle.FontFamily = Look.Project; _mTitle.FontSize = Look.ProjectSize(18); foreach (var s in Sides) s.Restyle(); DrawerLook(); if (_musicOpen) PaintMusic(); }
    /// A page that shows itself lies over everything else of the window, so it goes out of the way.
    void PlacePage()
    {
        if (!_music.IsPage) return; bool seen = _musicOpen && _musicBox.IsVisible && !_popLayer.IsVisible && !_tour.IsVisible && _photoOf == null; var at = _face.TranslatePoint(default, _music); _music.Put(seen && at is { } p && _face.Bounds.Width > 50 ? new Rect((Bounds.Width - 12 - MusicWide + 18) * _unit, p.Y, _face.Bounds.Width * _unit, _face.Side * _unit) : null);
    }

    // ---------- what plays ----------

    void MusicFlip() { if (_music.Now != null) _music.Flip(); }
    void MusicLoud(double v) { _mVolume.Value = v; _mLoud.Name2 = v > 0 ? "speaker" : "mute"; _mLoud.InvalidateVisual(); if (_music.There) { _music.SoundThere(v); return; } Settings.Now.Loud = v; _music.Sound(v); SaveSoon(); }
    void MusicChanged()
    {
        TellSong(true); var now = _music.Now; var q = _music.Queue; var inside = _music.Inside; _mTitle.Text = inside?.Title ?? now?.Title ?? ""; _mBy.Text = _music.Waiting && now?.IsWhole == true && inside == null ? "Starting…" : inside?.By ?? (now == null ? "" : now.By.Length > 0 ? now.By : now.Album); ToolTip.SetTip(_mTitle, _mTitle.Text == "" ? null : _mTitle.Text);
        foreach (var i in new[] { _mPlay, _mPlay2 }) { i.Name2 = _music.Still ? "play" : "pause"; i.InvalidateVisual(); } DeviceChanged(); _mLoud.Name2 = _mVolume.Value > 0 ? "speaker" : "mute";
        void Mark(Button b, bool on, string tip) { if (on) { b.Use(Button.ForegroundProperty, "IbAccent"); b.Use(Button.BackgroundProperty, "IbChosen"); } else { b.Use(Button.ForegroundProperty, "IbInk"); b.Background = Brushes.Transparent; } ToolTip.SetTip(b, tip); }
        Mark(_mMix, q.Mixed, q.Mixed ? "Back to the usual order" : "Mix the songs"); _mAgain.Name2 = q.Again == MusicQueue.Repeat.One ? "repeat1" : "repeat"; Mark(_mRepeat, q.Again != MusicQueue.Repeat.Off, q.Again switch { MusicQueue.Repeat.Off => "Repeat all of them", MusicQueue.Repeat.All => "Repeat this song", _ => "Stop repeating" });
        // Spotify mixes and repeats what it was given elsewhere, as it was set there.
        bool live = now?.Live == true; foreach (var b in new[] { _mMix, _mRepeat }) { b.IsHitTestVisible = !live; b.Opacity = live ? 0.35 : 1; } if (live) _mFrom = null;
        foreach (var b in new[] { _mNext, _mNext2 }) { b.IsHitTestVisible = _music.CanNext; b.Opacity = _music.CanNext ? 1 : 0.35; }
        var key = now?.Key + "\n" + inside?.Uri; if (key != _mArt) { _mArt = key; _ = MusicArt(key, now, inside); } ShowHandle(); if (_musicOpen) { SizeMusic(); FillRows(); } MusicMoved(); NowPlaying(); Dispatcher.UIThread.Post(PlacePage, DispatcherPriority.Loaded);
    }
    void MusicMoved()
    {
        TellSong();
        double l = _music.Long; _mOf.Text = Playable.Clock(l); _mTime.High = Math.Max(1, l); if (_mTime.Held || DateTime.UtcNow - _mMoved < TimeSpan.FromMilliseconds(600)) return; _mTime.Value = _music.At; _mAt.Text = Playable.Clock(_music.At);
    }
    async Task MusicArt(string key, Track? t, SpotifyPlayer.Song? inside)
    {
        string? file = inside == null ? t?.Cover : null; var url = inside != null ? inside.Art : t?.Pictures.FirstOrDefault(); if (file == null && !string.IsNullOrEmpty(url)) file = Films.Kept(url)?.File; if (file != null || string.IsNullOrEmpty(url)) Show(file); else try { var got = await Films.Poster(url); if (key == _mArt) Show(got?.File); } catch (Exception e) when (e is System.Net.Http.HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException) { if (key == _mArt) Show(null); }
        void Show(string? f) { _mFiles = f == null ? [] : [f]; _mCover.Files = _mSmall.Files = _mFiles; PaintMusic(); TellSong(true); }
    }
    void PaintMusic() => _musicSide.Tint(_mFiles.Count > 0 && Pictures.Get(_mFiles[0], 90, out _) is { } art ? Pictures.Tint(_mFiles[0], art) : (Color?)null);

    /// False when it has to open elsewhere. from: the playlist or album it is, when it is all of it.
    bool Play(IEnumerable<Track> all, int at, bool? mixed = null, string? from = null)
    {
        var list = all.ToList(); if (at < 0 || at >= list.Count) return false; if (!FloatWindow.CanPlay) { Tell(NoPlayer); return false; }
        if (list[at].Uri != null && Sets.HasSpotify && !Sets.SpotifyFree && !Sets.SpotifyPlays) { Tell("Whole songs can play right here. Spotify asks you to sign in once more for that.", false, ("Sign in again", () => _ = SignInAgain(() => Play(list, at, mixed, from)))); return true; }
        bool first = _music.Now == null; _mFrom = from; _music.Play(list, at, mixed); if (!_musicLeft || first) { _tab = first && !_musicOpen ? 0 : _tab; OpenMusic(true); } return true;
    }
    /// A song, a playlist or a sound file on the board. What lies beside it in an album comes after it.
    bool PlayNote(Note n)
    {
        if (!Settings.Now.PlayInside || Track.Of(n) is not { } t || t.File != null && !File.Exists(t.File)) return false; if (_music.Now is { } now && (now.Key == t.Key || now.From != null && now.From == t.Uri || _mFrom != null && _mFrom == t.Uri)) { if (_music.Still) _music.Flip(); OpenMusic(true); return true; }
        if (t.IsWhole) { _ = PlayWhole(t); return true; } var (all, at) = Track.With(n); return Play(all, at);
    }
    /// A playlist or album plays as its songs, when Spotify tells which they are, and otherwise as one thing.
    async Task PlayWhole(Track t, bool? mixed = null) { var all = await SongsIn(t); if (all.Count == 0) return; Play(all, mixed == true ? Random.Shared.Next(all.Count) : 0, mixed, t.Uri); }
    async Task<List<Track>> SongsIn(Track t)
    {
        if (!t.IsWhole) return [t]; var (_, sort, id) = t.Uri!.Split(':') is [var a, var b, var c] ? (a, b, c) : ("", "", ""); if (!Sets.HasSpotify || sort is not ("album" or "playlist")) return [t];
        if (sort == "playlist" && Sets.From(Sets.Spotify).FirstOrDefault(s => s.Id == id) is { Whole: true, Things.Count: > 0 } kept) return kept.Things.Select(Track.Of).ToList();
        var (songs, _, _) = await Sets.ReadSongs(t.Uri, _ => { }); if (songs is not { Count: > 0 }) return [t]; return songs.Select(p => { var k = Track.Of(p); if (k.Pictures.Count == 0) k.Pictures = t.Pictures; if (k.Album == "" && sort == "album") k.Album = t.Title; return k; }).ToList();
    }
    /// Puts songs in the queue. Nothing plays yet: then the first of them starts.
    void Queue(IEnumerable<Track> some, bool next)
    {
        var all = some.ToList(); if (all.Count == 0) return; if (_music.Now == null) { Play(all, 0); return; } _mFrom = null; _music.Queue.Add(all, next); var what = all.Count == 1 ? "“" + all[0].Title + "”" : all.Count + " songs"; if (!_musicOpen || _tab != 0) Tell(what + (next ? all.Count == 1 ? " plays next." : " play next." : all.Count == 1 ? " is in the queue." : " are in the queue."), true);
    }
    /// The board keeps the newest 500. The others follow at the end of the queue as soon as they are read.
    async void PlayLiked(ThingSet s)
    {
        Play(s.Things.Select(Track.Of), 0, null, LikedKey); if (s.Whole || !Sets.HasSpotify) return; var first = _music.Queue.Now; var had = s.Things.Select(t => t.Url).ToHashSet(); var (songs, _, _) = await Sets.ReadSongs(Sets.AllLiked, _ => { });
        if (songs != null && _mFrom == LikedKey && first != null && _music.Queue.Songs.Contains(first)) _music.Queue.Add(songs.Where(p => !had.Contains(p.Url)).Select(Track.Of), false);
    }
    async void QueueWhole(Track t, bool next) => Queue(await SongsIn(t), next);
    /// The songs on these notes, and in albums among them.
    static List<Track> TracksOn(IEnumerable<Note> some) => some.Where(n => AddIns.Locked(n) == null).SelectMany(n => n.Album != null ? BoardView.InAlbum(n).Where(c => c.Album == null && AddIns.Locked(c) == null).Select(Track.Of) : [Track.Of(n)]).OfType<Track>().Where(t => !t.IsWhole && (t.File == null || File.Exists(t.File))).ToList();

    void NotPlayed(string why, Track t)
    {
        if (t.File is { } f) { if (why == "gone") { if (_board.CardOf(f) is { } lost) TellLost(lost); else Tell("This file is no longer where it was: " + f); } else Tell("“" + t.Title + "” could not be played here.", false, ("Open it in its own program", () => Start(f))); return; }
        if (why == "cannot" || t.Uri == null) { Tell("“" + t.Title + "” could not be played here.", false, ("Open in your browser", () => Start(t.Url!))); return; }
        var (text, free) = SpotifyPlayer.Words(why); ProblemLog.Add("spotify player", new InvalidOperationException(why)); void Once() { _music.Forget(); _music.Flip(); }
        if (free) { Sets.SpotifyFree = true; Once(); Tell(text); } else if (why == "authentication") Tell(text, false, ("Sign in again", () => _ = SignInAgain(Once))); else if (why is "slow" or "start") Tell(text, false, ("Spotify's page", () => Start(Spotify.RegisterPage))); else Tell(text, false, ("Open in Spotify", () => OutThere(t.Url!)));
    }

    // ---------- the lists ----------

    void PutTabs()
    {
        _spotTab = AddIns.On(AddIns.Spotify); if (!_spotTab && _tab == 1) _tab = 2; var names = _spotTab ? new[] { "Queue", "Spotify", "This PC" } : ["Queue", "This PC"];
        _mTabs.Child = Choice(names, _spotTab ? _tab : _tab == 2 ? 1 : 0, i => { _tab = _spotTab || i == 0 ? i : 2; _mFind.Text = ""; _mScroll.Offset = default; SizeMusic(); FillRows(); if (_tab == 2 && !Sounds.Reading) ReadSounds(); }); FillRows(); if (_tab == 2 && !Sounds.Read_ && !Sounds.Reading) ReadSounds();
    }
    void ReadSounds() => _ = Sounds.Read(() => Dispatcher.UIThread.Post(() => { if (_musicOpen && _tab == 2) FillRows(); }));
    /// The place in the queue of the first line that is a song of it.
    int RowAt(int i) { int k = i; while (k < _mRows.All.Count && _mRows.All[k].Of is not Track) k++; return k < _mRows.All.Count ? _music.Queue.Songs.IndexOf((Track)_mRows.All[k].Of!) : -1; }

    void FillRows()
    {
        if (!_musicOpen) return; if (_spotTab != AddIns.On(AddIns.Spotify)) { PutTabs(); return; } var find = _mFind.Text ?? ""; var now = _music.Now; string note = "", act = "", act2 = ""; _mAct = _mAct2 = null; _mFindBox.IsVisible = _tab > 0; _mSum.IsVisible = _mClear.IsVisible = _mAdd.IsVisible = _tab == 0; _mAny.IsVisible = _mSort.IsVisible = _mFolders.IsVisible = _tab == 2; _mFind.PlaceholderText = _tab == 1 ? "Search Spotify" : "Find a song"; List<TrackLine> all = [];
        _mRows.Extra = _tab == 0 ? "close" : "plus"; _mRows.CanMove = _tab == 0 && _music.Inside == null; _mRows.OpensAtOnce = _tab == 1; _mRows.Still = _music.Still; _mRows.Playing = _tab == 1 ? _mFrom ?? (now?.Live == true ? now.From : now?.Uri) : _tab == 2 ? now?.Key : null;
        TrackLine Line(Track t) => new(t.Title, t.By.Length > 0 ? t.By : t.Album, t.Length > 0 ? Playable.Clock(t.Length) : "", t.Cover, t.Pictures, t, Key: t.Key);
        if (_tab == 0)
        {
            var next = _music.Queue.Songs.Skip(_music.Queue.At + 1).ToList(); if (_music.Inside is { Later.Count: > 0 } inside) { all.Add(new(now!.Live ? "Next" : "Next from “" + now.Title + "”", Head: true)); all.AddRange(inside.Later.Select(t => new TrackLine(t.Title, t.By))); if (next.Count > 0) all.Add(new("After that", Head: true)); } all.AddRange(next.Select(Line));
            double left = next.Sum(t => t.Length); _mSum.Text = next.Count == 0 ? "Nothing comes next" : "Next: " + next.Count + (next.Count == 1 ? " song" : " songs") + (left >= 60 ? "  ·  " + (left >= 3600 ? (int)left / 3600 + " h " : "") + (int)left % 3600 / 60 + " min" : ""); _mClear.IsVisible = next.Count > 0;
            if (now == null) { note = "Nothing is playing. Choose something from " + (_spotTab ? "Spotify or from " : "") + "this PC, or press Play on any song on your board."; _mSum.Text = "Your queue is empty"; } else if (now.Live && next.Count == 0) { _mSum.Text = _music.Inside?.Later.Count > 0 ? "" : "What comes next is up to Spotify"; if (all.Count == 0) note = "This was started in Spotify. Play anything from your library or your board to start a queue of your own."; } else if (all.Count == 0) note = "Put songs in here with the plus beside them, or with “Add to the queue” in their menu.";
        }
        else if (_tab == 1)
        {
            var sets = Sets.From(Sets.Spotify).ToList(); var words = Search.Fold(find).Split(' ', StringSplitOptions.RemoveEmptyEntries); bool Fits(string t) => words.Length == 0 || Search.Fold(t) is var f && words.All(f.Contains);
            if (sets.Find(s => s.Id == Sets.Liked) is { Things.Count: > 0 } liked && Fits("Liked songs")) all.Add(new("Liked songs", SongList.Sum(liked.Things, liked.Whole), Pictures: liked.Things.Select(t => t.Pictures).FirstOrDefault(p => p.Count > 0), Of: liked, Key: LikedKey));
            foreach (var (id, head) in new[] { (Sets.Lists, "Your playlists"), (Sets.Albums, "Your albums") }) { var some = (sets.Find(s => s.Id == id)?.Things ?? []).Where(p => Fits(p.Title + " " + p.Info.By)).ToList(); if (some.Count == 0) continue; all.Add(new(head, Head: true)); all.AddRange(some.Select(p => new TrackLine(p.Title, string.Join("  ·  ", new[] { p.Info.By, id == Sets.Lists ? p.Info.Fact : null }.Where(s => !string.IsNullOrEmpty(s))), Pictures: p.Pictures, Of: p, Key: SpotifyPlayer.Uri_(p.Url) ?? ""))); }
            if (words.Length > 0 && Sets.HasSpotify) { bool mine = all.Count > 0; FoundRows(all, mine); if (all.Count == 0) note = _foundNote; }
            else if (all.Count == 0) { note = find != "" && sets.Count > 0 ? "Nothing in your library fits these words." : Sets.HasSpotify ? "Your playlists, albums and liked songs are not on this PC yet." : "Connect Spotify to play your playlists, albums and liked songs here. It needs Premium."; if (sets.Count == 0) { act = Sets.HasSpotify ? "Get my music" : "Connect Spotify"; _mAct = () => { if (Sets.HasSpotify) ShowThings(Sets.Spotify); else { ShowConnections(); OpenApp(AddIns.Spotify); } }; } }
        }
        else
        {
            var shown = Sounds.Shown(Sounds.All, Settings.Now.SoundsBy, find); all.AddRange(shown.Select(s => Line(Sounds.Of(s)))); _mAny.IsVisible = all.Count > 1; _mSort.IsVisible = Sounds.All.Count > 1;
            if (all.Count == 0) { note = Sounds.Reading ? "Looking for songs on this PC…" : Sounds.All.Count > 0 ? "No song fits these words." : Sounds.Folders.Count == 0 ? "Choose a folder with songs or other sound files." : "There are no sound files in " + string.Join(" or ", Sounds.Folders.Select(f => "“" + System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(f)) + "”")) + ". Choose the folder your songs are in."; if (!Sounds.Reading && Sounds.All.Count == 0) { act = "Choose a folder"; _mAct = () => _ = AddSoundFolder(); act2 = "Play single files"; _mAct2 = () => _ = ChooseSounds(); } }
        }
        _mRows.All = all; _mNote.Text = note; _mEmpty.IsVisible = note != ""; _mAll.IsVisible = act != ""; _mAll.Content = act; _mLink.IsVisible = act2 != ""; _mLink.Content = act2; _mScroll.IsVisible = all.Count > 0; Dispatcher.UIThread.Post(SeeRows, DispatcherPriority.Loaded);
    }
    const string LikedKey = "liked"; void SeeRows() => _mRows.See(_mScroll.Offset.Y, Math.Max(100, _mScroll.Viewport.Height));
    List<Track> Shown_ => _mRows.All.Select(l => l.Of).OfType<Track>().ToList();

    bool RowPlays(int i)
    {
        var l = _mRows.All[i]; if (_tab > 0 && l.Key != "" && l.Key == _mRows.Playing) { _music.Flip(); return true; }
        switch (l.Of)
        {
            case Track t when _tab == 0: _music.PlayAt(_music.Queue.Songs.IndexOf(t)); _mScroll.Offset = default; break; case Track t when _tab == 1: Play([t], 0); break; case Track: PlaySounds(i); break; case MoreSongs: _ = FindMore(); break;
            case ThingSet s: PlayLiked(s); break; case Piece p: _ = PlayWhole(Track.Of(p)); break;
        }
        return true;
    }
    void RowOpens(int i)
    {
        switch (_mRows.All[i].Of)
        {
            case ThingSet s: Visit(new() { Word = "Your library", Title = "Liked songs", Songs = s.Things, Whole = s.Whole, Uri = s.Whole ? null : Sets.AllLiked }, null); break;
            case Piece p: bool album = p.Url.Contains("/album/"); var card = Sets.Card(p); Visit(new() { Word = album ? "Album" : "Playlist", Title = p.Title, By = p.Info.By, Card = card, Uri = SpotifyPlayer.Uri_(p.Url), Cover = p.Pictures.FirstOrDefault(), Reading = true }, null); break; default: RowPlays(i); break;
        }
    }
    void RowExtra(int i) { switch (_mRows.All[i].Of) { case Track t when _tab == 0: _music.Remove(_music.Queue.Songs.IndexOf(t)); break; case Track t: Queue([t], false); break; case ThingSet s: Queue(s.Things.Select(Track.Of), false); break; case Piece p: QueueWhole(Track.Of(p), false); break; } }
    /// -1: all of them, mixed.
    void PlaySounds(int i) { var all = Shown_; if (all.Count > 0) Play(all, i < 0 ? Random.Shared.Next(all.Count) : i, i < 0 ? true : null); }

    // ---------- menus ----------

    void ShowRowMenu(int i, Point at)
    {
        var l = _mRows.All[i]; var menu = new StackPanel { MinWidth = 210 }; void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); })); bool playing = _tab > 0 && l.Key != "" && l.Key == _mRows.Playing && !_music.Still;
        if (l.Of is not (Track or Piece or ThingSet)) return; Add(playing ? "Pause" : "Play", null, () => RowPlays(i));
        if (l.Of is Track t && _tab == 0)
        {
            int q = _music.Queue.Songs.IndexOf(t), first = _music.Queue.At + 1, last = _music.Queue.Songs.Count - 1; if (q > first) { Add("Play next", null, () => _music.Queue.Move(q, first)); Add("Move up", "Alt+Up", () => _music.Queue.Move(q, q - 1)); } if (q < last) Add("Move down", "Alt+Down", () => _music.Queue.Move(q, q + 1)); Add("Take out of the queue", "Del", () => _music.Remove(_music.Queue.Songs.IndexOf(t)));
        }
        else { void Put(bool next) { switch (l.Of) { case Track k: Queue([k], next); break; case ThingSet s: Queue(s.Things.Select(Track.Of), next); break; case Piece p: QueueWhole(Track.Of(p), next); break; } } Add("Play next", null, () => Put(true)); Add("Add to the queue", null, () => Put(false)); if (_tab == 1 && l.Of is not Track) Add("Show its songs", "Enter", () => RowOpens(i)); }
        Part(menu); if (l.Of is Track one) AboutTrack(one, Add); else if (l.Of is Piece of) { Add("Put on the board", null, () => { _board.AddElements([Sets.Card(of)], new Point((_board.Bounds.Width - MusicRoom) / 2, _board.Bounds.Height / 2), inside: false); SaveSoon(); Tell(of.Title + " is on the board.", true); }); Add("Open in Spotify", null, () => OutThere(of.Url)); } Pop(menu, at + new Vector(4, 4));
    }
    void AboutTrack(Track t, Action<string, string?, Action> add)
    {
        add("Put on the board", null, () => { var n = t.Card(); if (t.Cover != null && System.IO.Path.IsPathRooted(t.Cover) && Pictures.Import(t.Cover) is { } c) (n.Media, n.MediaW, n.MediaH) = c; _board.AddElements([n], new Point((_board.Bounds.Width - MusicRoom) / 2, _board.Bounds.Height / 2), inside: false); SaveSoon(); Tell(t.Title + " is on the board.", true); });
        if (t.File is { } f) { add("Show in its folder", null, () => ShowInFolder(f)); add("Open in its own program", null, () => Start(f)); } else if (t.Uri != null) add("Open in Spotify", null, () => OutThere(t.Url!)); else if (t.Url != null) add("Open in your browser", null, () => Start(t.Url));
    }
    void ShowMusicMenu()
    {
        var menu = new StackPanel { MinWidth = 230 }; void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); })); Add("Add sound files…", null, () => _ = ChooseSounds()); Add("Add a folder with songs…", null, () => _ = AddSoundFolder());
        if (_music.Now is { } now) { if (_music.Queue.Left > 0) Add("Take out all that comes next", null, _music.Queue.Clear); Add("Stop, and empty the queue", null, _music.Empty); Part(menu); if (_music.IsPage && now.Uri != null) Add("Sign in to Spotify in here", null, _music.SignInHere); AboutTrack(now, Add); }
        Pop(menu, default);
    }
    void ShowSoundOrders()
    {
        var menu = new StackPanel { MinWidth = 170 }; foreach (var (key, name) in Sounds.Orders) menu.Children.Add(Row(name, key == Settings.Now.SoundsBy ? "✓" : null, () => { ClosePop(); Settings.Now.SoundsBy = key; SaveSoon(); _mScroll.Offset = default; FillRows(); })); Pop(menu, default);
    }
    void ShowSoundFolders()
    {
        var menu = new StackPanel { Width = 300 }; var head = Words("Songs come from these folders", 12.5, "IbSoft"); head.Margin = new Thickness(13, 6, 0, 6); menu.Children.Add(head);
        foreach (var f in Sounds.Folders.ToList())
        {
            var name = new TextBlock { Text = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(f)) is { Length: > 0 } s ? s : f, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; ToolTip.SetTip(name, f); var gone = IconBtn("close", "Leave this folder out. Nothing is deleted", () => { ClosePop(); Settings.Now.SoundFolders = Sounds.Folders.Where(k => k != f).ToList(); SaveSoon(); ReadSounds(); });
            menu.Children.Add(new DockPanel { Margin = new Thickness(13, 1, 4, 1), Children = { Docked(gone, Dock.Right), name } });
        }
        Part(menu); menu.Children.Add(Gap()); menu.Children.Add(Row("Add a folder…", null, () => { ClosePop(); _ = AddSoundFolder(); })); menu.Children.Add(Row("Look again for new songs", null, () => { ClosePop(); ReadSounds(); })); Pop(menu, default);
    }
    async Task AddSoundFolder()
    {
        var got = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose a folder with songs" }); if (got.Count == 0 || got[0].TryGetLocalPath() is not { } path) return; var all = Sounds.Folders.ToList(); if (!all.Contains(path, StringComparer.OrdinalIgnoreCase)) all.Add(path); Settings.Now.SoundFolders = all; SaveSoon(); _tab = 2; if (!_musicOpen) OpenMusic(true); else { SizeMusic(); PutTabs(); } ReadSounds();
    }
    async Task ChooseSounds()
    {
        var got = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose songs or other sound files", AllowMultiple = true, FileTypeFilter = [new FilePickerFileType("Sound files") { Patterns = Playable.Sounds_.Select(t => "*" + t).ToArray() }] }); var files = got.Select(f => f.TryGetLocalPath()).OfType<string>().Where(Playable.IsSound).ToList(); if (files.Count == 0) return;
        var found = await Task.Run(() => files.Select(f => { var s = Sounds.Named(f); Sounds.Look(s); return Sounds.Of(s); }).ToList()); Queue(found, false);
    }
}
