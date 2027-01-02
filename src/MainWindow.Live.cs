using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Making and changing live cards, and telling them what is new.
public sealed partial class MainWindow
{
    static string LiveIcon(LiveInfo l) => l.Of switch { LiveInfo.Count => "clock", LiveInfo.Part => "part", _ => "music" };
    readonly DispatcherTimer _liveTick = new() { Interval = TimeSpan.FromSeconds(10) };
    void StartLive() { _liveTick.Tick += (_, _) => { if (_board.HasLive(LiveInfo.Count)) _board.InvalidateVisual(); }; _liveTick.Start(); }

    void OpenLive(Note n)
    {
        switch (n.Live!.Of) { case LiveInfo.Part when n.Live.Target(n) is { } to: GoTo(to); break; case LiveInfo.Song: OpenMusic(true); break; default: EditLive(n); break; }
    }
    void EditLive(Note n)
    {
        switch (n.Live!.Of) { case LiveInfo.Count when n.Live.On != null: NameCountdown(n); break; case LiveInfo.Count: DateCountdown(n); break; case LiveInfo.Part: ChooseProgress(n, null); break; default: OpenMusic(true); break; }
    }
    List<(string Name, string Tip, Action Act)> LiveActions(Note n, LiveInfo live) => live.Of switch
    {
        LiveInfo.Count => [("Date", "The day it counts to", () => DateCountdown(n)), ("Name", "What you are counting to (F2)", () => NameCountdown(n))],
        LiveInfo.Part => live.Target(n) is { } to ? [("Go to it", "Opens “" + Search.TitleOf(to) + "” (Enter)", () => GoTo(to)), ("Choose another", "Follow another project or list (F2)", () => ChooseProgress(n, null))] : [("Choose a project", "What it follows is gone (Enter)", () => ChooseProgress(n, null))],
        _ => [("Open the music", "Your queue, Spotify and the songs of this PC (Enter)", () => OpenMusic(true))],
    };

    // ---------- a countdown ----------

    Point Beside() { var r = _board.PickedRect(); return new(r.Right + 18, r.Y); }
    void NewCountdown(Point? at)
    {
        var where = at ?? _board.FreeSpot(); bool made = false;
        AskDate([new Note { Live = new LiveInfo { Of = LiveInfo.Count } }], null, where, null, (on, time, every) =>
        {
            if (on is not { } day || made) return; made = true; _board.AddLive(new LiveInfo { Of = LiveInfo.Count, On = day, At = time, Again = every is { } by ? new Repeat { By = by, Day = day.Day } : null }, "", at, 5); SaveSoon();
            Dispatcher.UIThread.Post(() => { if (_board.Selected is { Live.Of: LiveInfo.Count } n) NameCountdown(n); }, DispatcherPriority.Background);
        });
    }
    void DateCountdown(Note n) => AskDate([new Note { Due = n.Live!.Day(Dues.Today), DueAt = n.Live.At, Again = n.Live.Again }], null, Beside(), null, (on, time, every) => _board.SetLive(n, n.Title, l => (l.On, l.At, l.Again) = (on, on == null ? null : time, on is { } day && every is { } by ? new Repeat { By = by, Day = day.Day } : null)));
    void NameCountdown(Note n)
    {
        var name = new TextBox { Text = n.Title, PlaceholderText = "What are you counting to?", FontSize = 14, Padding = new Thickness(11, 9), Width = 250, MaxLength = 120, [!TextBox.CornerRadiusProperty] = Rounds.Of(Rounds.Field) }.Use(TextBox.BackgroundProperty, "IbGround");
        name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; ClosePop(); } };
        Pop(new StackPanel { Margin = new Thickness(4), Children = { name } }, Beside(), closed: () => { var t = (name.Text ?? "").Trim(); if (t != n.Title && _board.Root.Find(n.Id) is { } there) _board.SetLive(there, t, _ => { }); });
        Dispatcher.UIThread.Post(() => { name.Focus(); name.SelectAll(); }, DispatcherPriority.Input);
    }

    // ---------- the progress of a project ----------

    /// card: one that gets something else to follow; without it a new one is made.
    void ChooseProgress(Note? card, Point? at)
    {
        var all = new List<Note>(); void Walk(Note n) { foreach (var c in n.Own) { if (c.Shelf == null && c.Live == null && c.Album == null && (c.IsProject || c.HasSteps)) all.Add(c); if (c.Album == null) Walk(c); } } Walk(_board.Root); var here = _board.Current; while (here.Album != null && here.Parent != null) here = here.Parent;
        void Take(Note to) { CloseSearch(); if (card != null) _board.SetLive(card, "", l => l.To = to.Id); else _board.AddLive(new LiveInfo { Of = LiveInfo.Part, To = to.Id }, "", at); SaveSoon(); }
        ShowList("Progress", "Follow the progress of…", query =>
        {
            var words = Search.Words(query); var fits = all.Where(n => Search.Has(Search.TitleOf(n), words)).ToList();
            void Some(string name, IEnumerable<Note> some) { var list = some.Take(30).ToList(); if (list.Count == 0) return; Heading(name); foreach (var n in list) AddRow(IconOf(n), Marked(Search.TitleOf(n), words, 15), null, Search.PathOf(n.Parent), n.Progress is { All: > 0 } p ? p.Done + "/" + p.All : "", () => Take(n)); }
            Some("Projects", fits.Where(n => n.IsProject).OrderByDescending(n => n == here).ThenByDescending(n => n.Progress.All > 0).ThenByDescending(n => n.Modified)); Some("Lists", fits.Where(n => !n.IsProject).OrderByDescending(n => n.Modified));
            if (fits.Count == 0) Heading(all.Count == 0 ? "There is no project or checklist on this board yet" : "Nothing found");
        });
    }

    // ---------- the song that is playing ----------

    void AddSongCard(Point? at) { TellSong(); _board.AddLive(new LiveInfo { Of = LiveInfo.Song }, "", at); SaveSoon(); }
    void PressSong(int button)
    {
        if (_music.Now == null) { OpenMusic(true); return; }
        if (button == 1) MusicFlip(); else if (button == 0) _music.Back(); else if (_music.CanNext) _music.Next();
    }
    int _songSecond = -1;
    /// changed: more than only the time is new.
    void TellSong(bool changed = false)
    {
        var now = _music.Now; var inside = _music.Inside; SongNow.Any = now != null; SongNow.Title = inside?.Title ?? now?.Title ?? ""; SongNow.By = inside?.By ?? (now == null ? "" : now.By.Length > 0 ? now.By : now.Album);
        SongNow.Cover = now == null ? null : _mFiles.FirstOrDefault(); SongNow.At = _music.At; SongNow.Long = _music.Long; SongNow.Still = _music.Still; SongNow.CanNext = _music.CanNext;
        int second = (int)_music.At; if (!changed && second == _songSecond) return; _songSecond = second; if (_board.HasLive(LiveInfo.Song)) _board.InvalidateVisual();
    }
}
