using Avalonia.Threading;

namespace IdeasBoard;

/// Notices when Spotify plays on another device without this app having asked for it. With nothing of its own to show, the panel
/// then shows that and has its buttons for it. Otherwise it only says so, and what the person had in the queue stays.
public sealed partial class MusicPlayer
{
    /// What Spotify plays elsewhere while the panel holds something else.
    public SpotifyPlaying? Else { get; private set; }
    /// The device was noticed and not chosen, so what is started from the board still plays on this PC.
    bool _noticed;

    readonly DispatcherTimer _eye = new() { Interval = TimeSpan.FromSeconds(1) }; double _every, _see, _seen = -99, _notBefore; bool _eyes, _seeing; int _blind;
    bool Calm => _every is 0 or >= 30;
    /// How often to look, in seconds. 0: not at all.
    public void Watch(double every)
    {
        if (every == _every) return; bool sooner = every > 0 && (_every == 0 || every < _every); _every = every; if (every == 0) { _eye.Stop(); return; }
        if (sooner) { _see = Math.Min(_see, _seen + 3); if (_way == Way.Far) _look = Math.Min(_look, Math.Max(_quiet, Clock)); } if (!_eyes) { _eyes = true; _eye.Tick += (_, _) => Eye(); } _eye.Start(); if (sooner) Eye();
    }
    /// Connected no longer, or turned off.
    public void Blind() { Watch(0); if (Else != null) { Else = null; Told(); } }
    /// Spotify says itself when it plays here, and another device that is followed is looked at anyway.
    bool Sees => _every > 0 && _way != Way.Far && !(_way == Way.Spotify && !Still) && !Waiting;
    void Soon() => _see = Math.Min(_see, Clock + 0.7);

    async void Eye()
    {
        if (!Sees) { if (Else != null && _way is Way.Far or Way.Spotify && !Still) { Else = null; Told(); } return; } if (_seeing || Clock < _see || Clock < _quiet || Clock < _notBefore) return;
        _seeing = true; int ask = _ask, turn = _turn; var way = _way; var (now, wrong) = await Sets.SpotifyNow(); _seeing = false; _seen = Clock; _see = Clock + Math.Max(1, _every);
        if (wrong != null) { _notBefore = Clock + (wrong == "busy" ? 30 : Math.Min(300, 10 << Math.Min(5, _blind++))); return; } _blind = 0; if (!Sees || ask != _ask || turn != _turn || way != _way || Clock < _quiet) return; Notice(now);
    }
    /// What Spotify says plays now, while this app plays nothing of it.
    internal void Notice(SpotifyPlaying? now)
    {
        if (now is not { On: true } || now.Where.Id.Length > 0 && now.Where.Id == _device) { if (Else != null) { Else = null; Told(); } return; }
        if (!now.Where.Locked && Still)
        {
            if (Now == null || Now.Live) { Take(now); return; }
            // The person moved what played here to another device, in Spotify itself. The queue goes along.
            if (_way == Way.Spotify && _begun && now.Song is { } song && (Inside?.Uri == song.Uri || Inside == null && _sent.Contains(song.Uri))) { Else = null; Where = now.Where; _noticed = false; _way = Way.Far; Still = false; Follow(); Look(); See(now); return; }
        }
        bool same = Else is { } was && was.Where == now.Where && was.Song?.Uri == now.Song?.Uri; Else = now; if (!same) Told();
    }
    /// The panel now belongs to what plays there.
    internal void Take(SpotifyPlaying now)
    {
        KeepStop(); if (_way is Way.File or Way.Page) Silence(Way.Far); _ask++; _way = Way.None; Else = null; _noticed = Where?.Id != now.Where.Id; Where = now.Where; var song = now.Song ?? new("Spotify", "", "", true, "", []); Inside = song;
        Queue.Play([Track.Of(song, now)], 0); (_sent, _place, _heard, _begun, _right, _failed) = ([], 0, song.Uri, true, true, 0); _way = Way.Far; Waiting = false; Still = !now.On; (At, Long) = (now.At, now.Long); Follow(); _look = Clock + 3; Told();
    }
    /// Shows what plays there and can be used for it, without moving it.
    public void FollowElse() { if (Else is { Where.Locked: false } e) Take(e); }
    /// Brings what plays on another device to this PC, and goes on there where it was.
    public Task<string?> PlayHere() { if (Else is { } e) Take(e); return Move(null, true); }

    /// It is no longer there. What was last heard stays, and can go on here.
    void LetGo() { _way = Way.None; Where = null; _noticed = false; Still = true; Waiting = false; if (Now is { } t) t.Spot = At; Inside = null; _begun = false; Told(); }
    /// The person starts something of their own on the board.
    void Leave(Track next)
    {
        if (!_noticed) return; if (!Whole(next) && _way == Way.Far && !Still) Order(HttpMethod.Put, "/pause"); _noticed = false; Where = null; _way = Way.None; Inside = null; _begun = false;
    }
}
