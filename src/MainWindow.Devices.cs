using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The button of the music panel that lists the person's Spotify devices, and moves the music to the one they choose.
public sealed partial class MainWindow
{
    readonly Icon _mOnIcon = new("devices", 16, true); readonly TextBlock _mOnName = Words("", 13, "IbAccent"); Button _mOn = null!; string? _mOnNow = ""; int _asked;
    static bool HasDevices => AddIns.On(AddIns.Spotify) && Sets.HasSpotify && Sets.SpotifyPlays && !Sets.SpotifyFree;

    Button DeviceButton()
    {
        _mOnName.TextTrimming = TextTrimming.CharacterEllipsis; _mOnName.TextWrapping = TextWrapping.NoWrap; _mOnName.MaxWidth = 128; _mOnName.VerticalAlignment = VerticalAlignment.Center;
        _mOn = IconBtn("devices", "", () => From(_mOn, ShowDevices)); _mOn.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, HorizontalAlignment = HorizontalAlignment.Center, Children = { _mOnIcon, _mOnName } };
        _music.Lost = (why, d) => Tell(why switch { "authentication" => "Spotify no longer lets the app use your other devices. Sign in again under Connections.", "account" => "Playing on other devices needs Spotify Premium.", _ => "“" + d.Name + "” no longer answers, so the music is back on this PC." }, false, ("Play it here", _music.Flip)); return _mOn;
    }
    // ---------- what plays on another device ----------

    readonly TextBlock _mElseName = Words("", 13.5, "IbInk", Look.Title), _mElseAt = Words("", 12.5, "IbSoft"); readonly Icon _mElseIcon = new("soundbox", 16, true), _mFarIcon = new("soundbox", 15, true); Border _mElse = null!; Button _mFar = null!; string? _mElseNow;
    /// The line above what plays: on which device it is, and the button that brings it here.
    Border ElseLine()
    {
        foreach (var t in new[] { _mElseName, _mElseAt }) { t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; }
        var here = Strong(Btn("Play here", "Bring the music to this PC", () => _ = PlayHere())); here.Padding = new Thickness(13, 7); here.Margin = new Thickness(10, 0, 0, 0); _mElseIcon.Margin = new Thickness(4, 0, 12, 0);
        _mElse = new Border { Height = 48, Padding = new Thickness(10, 0, 8, 0), Margin = new Thickness(0, 0, 0, 10), [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), IsVisible = false, Child = new DockPanel { Children = { Docked(_mElseIcon, Dock.Left), Docked(here, Dock.Right), new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { _mElseName, _mElseAt } } } } }.Use(Border.BackgroundProperty, "IbGround");
        _mElse.PointerPressed += (_, e) => { if (_music.Else is { Where.Locked: false } && e.GetCurrentPoint(_mElse).Properties.IsLeftButtonPressed) { e.Handled = true; _tab = 0; _music.FollowElse(); PutTabs(); } }; return _mElse;
    }
    /// The same on the small handle at the edge.
    Button FarButton() { _mFar = Btn(_mFarIcon, "", () => _ = PlayHere()); _mFar.Width = _mFar.Height = 36; _mFar.Padding = default; _mFar.HorizontalContentAlignment = HorizontalAlignment.Center; _mFar.VerticalContentAlignment = VerticalAlignment.Center; _mFar.HorizontalAlignment = HorizontalAlignment.Center; _mFar[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.All_); _mFar.Use(Button.ForegroundProperty, "IbAccent"); _mFar.IsVisible = false; return _mFar; }
    SpotifyDevice? PlaysOn => _music.Else?.Where ?? (_music.There ? _music.Where : null);
    void ElseChanged()
    {
        var on = PlaysOn; var song = _music.Else?.Song; var now = on == null ? null : on.Id + "\n" + on.Name + "\n" + on.Type + "\n" + (_music.Else == null ? _music.Still ? "still" : "" : song?.Title + "\n" + song?.By); if (now == _mElseNow) return; _mElseNow = now; _mElse.IsVisible = _mFar.IsVisible = on != null; if (on == null) return;
        foreach (var i in new[] { _mElseIcon, _mFarIcon }) { i.Name2 = DeviceIcon(on.Type); i.InvalidateVisual(); } bool other = _music.Else != null;
        _mElseName.Text = other ? song == null ? "Spotify is playing" : song.By == "" ? song.Title : song.Title + "  ·  " + song.By : on.Name; _mElseAt.Text = other ? "on " + on.Name : _music.Still ? "Paused there" : "Playing there"; bool can = other && !on.Locked;
        ToolTip.SetTip(_mElse, can ? "Show it here, and control it on " + on.Name : null); _mElse.Cursor = can ? new Cursor(StandardCursorType.Hand) : null; ToolTip.SetTip(_mFar, (other && song != null ? "“" + song.Title + "” plays on " : "Plays on ") + on.Name + ". Click to play it here"); ToolTip.SetPlacement(_mFar, PlacementMode.Left);
    }
    async Task PlayHere()
    {
        if (!FloatWindow.CanPlay) { Tell(NoPlayer); return; } if (await _music.PlayHere() is { } wrong) Tell(wrong == "authentication" ? "Spotify asks you to sign in again, under Connections." : "The music could not be brought here. Try it once more.");
    }
    /// How closely to look: while the panel is open at once, and not at all while nobody can see it.
    void WatchDevices()
    {
        if (!HasDevices) _music.Blind(); else _music.Watch(!IsVisible || WindowState == WindowState.Minimized ? 0 : !IsActive ? 30 : _musicOpen ? 5 : 15);
    }

    /// The button, and the volume of where it plays.
    void DeviceChanged()
    {
        ElseChanged();
        var w = _music.Where; _mOn.IsVisible = HasDevices; var now = w == null ? null : w.Id + "\n" + w.Name;
        if (now != _mOnNow)
        {
            _mOnNow = now; _mOnName.Text = w?.Name ?? ""; _mOnName.IsVisible = w != null; _mOnIcon.Name2 = w == null ? "devices" : DeviceIcon(w.Type); _mOnIcon.InvalidateVisual(); _mOn.Width = w == null ? 38 : double.NaN; _mOn.Padding = w == null ? default : new Thickness(11, 0); _mOn.Use(Button.ForegroundProperty, w == null ? "IbInk" : "IbAccent");
            if (w == null) _mOn.Background = Brushes.Transparent; else _mOn.Use(Button.BackgroundProperty, "IbChosen"); ToolTip.SetTip(_mOn, w == null ? "Play on another of your devices" : "Your Spotify songs play on " + w.Name);
        }
        bool there = _music.There && w != null, can = !there || w!.HasVolume; if (!_mVolume.Held) _mVolume.Value = there ? can ? w!.Volume / 100.0 : 1 : Settings.Now.Loud; _mVolume.IsEnabled = _mSound.Loud.IsEnabled = can; _mSound.Box.Opacity = can ? 1 : 0.35; ToolTip.SetTip(_mSound.Box, can ? null : "The volume of " + w!.Name + " can only be changed there");
    }
    static string DeviceIcon(string type) => type switch { "computer" => "pc", "smartphone" or "tablet" => "phone", "tv" or "stb" or "castvideo" or "gameconsole" or "game_console" => "tv", _ => "soundbox" };
    static string DeviceWord(string type) => type switch { "computer" => "Computer", "smartphone" => "Phone", "tablet" => "Tablet", "tv" or "stb" or "castvideo" => "TV", "gameconsole" or "game_console" => "Game console", "automobile" => "Car", "speaker" or "avr" or "audiodongle" or "castaudio" => "Speaker", _ => "Device" };

    void ShowDevices()
    {
        var list = new StackPanel(); var note = Words("", 12.5, "IbSoft"); note.TextWrapping = TextWrapping.Wrap; note.LineHeight = 17; note.Margin = new Thickness(13, 6, 13, 2); var head = Words("Play on", 12.5, "IbSoft"); head.Margin = new Thickness(13, 7, 13, 4);
        var all = new StackPanel { Width = 300, Children = { head, new ScrollViewer { MaxHeight = 320, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = list }, note } }; Button again = null!; again = Row("Look again", null, () => _ = Read()); all.Children.Add(again);
        void Line(string icon, string name, string detail, bool on, SpotifyDevice? to, bool locked = false)
        {
            var n = Side.Name(name); if (on) n.Use(TextBlock.ForegroundProperty, "IbAccent"); var b = Side.Line(Side.Tile(icon), n, detail, on ? Words("✓", 13, "IbAccent") : null, () => { ClosePop(); _ = MoveTo(to); }); b.Opacity = locked ? 0.45 : 1; b.IsHitTestVisible = b.Focusable = !locked; list.Children.Add(b);
        }
        void Fill(List<SpotifyDevice> some)
        {
            list.Children.Clear(); var w = _music.Where; Line("pc", "This PC", "PC files always play here", w == null && _music.Else == null, null); if ((w ?? _music.Else?.Where) is { } at && some.All(d => d.Id != at.Id)) some = [at, .. some];
            foreach (var d in some.Where(d => d.Id != _music.Own && d.Name != SpotifyPlayer.DeviceName)) Line(DeviceIcon(d.Type), d.Name, d.Locked ? "Other apps can't control it" : DeviceWord(d.Type), d.Id == (w ?? _music.Else?.Where)?.Id, d, d.Locked);
        }
        async Task Read()
        {
            int ask = ++_asked; note.Text = "Looking for your devices…"; again.IsEnabled = false; var (some, wrong) = await Sets.SpotifyDevices(); if (ask != _asked || _pop.Child != all) return; again.IsEnabled = true; if (some != null) Fill(some);
            note.Text = wrong switch { null => list.Children.Count > 1 ? "Is one missing? Open Spotify on it, then look again." : "No other device yet. Open Spotify on your phone or speaker, then look again.", "authentication" => "Spotify asks you to sign in again, under Connections.", "busy" => "Spotify is busy. Try again in a moment.", _ => "Spotify could not be reached. Check your internet connection." };
        }
        Fill([]); note.Text = "Looking for your devices…"; Pop(all, default); _ = Read();
    }
    async Task MoveTo(SpotifyDevice? to)
    {
        if (_music.Else is { } e) { if (to == null) { await PlayHere(); return; } _music.FollowElse(); if (e.Where.Id == to.Id) return; }
        if (await _music.Move(to) is not { } wrong) return;
        Tell(wrong switch { "authentication" => "Spotify asks you to sign in again, under Connections.", "account" => "Playing on other devices needs Spotify Premium.", "gone" => "“" + to?.Name + "” does not answer. Open Spotify on it, then choose it again.", _ => "The music could not be moved to “" + to?.Name + "”. Try it once more." });
    }
}
