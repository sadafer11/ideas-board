using System.Globalization;
using Avalonia.Threading;

namespace IdeasBoard;

/// The same queue on another device of the person's: a phone, a loudspeaker, another PC. Spotify plays there by itself,
/// so the app tells it what to do and looks every few seconds how far it is. Files of this PC always play here.
public sealed partial class MusicPlayer
{
    /// Where songs of Spotify play. Null: on this PC. There: one of them is what plays now.
    public SpotifyDevice? Where { get; private set; } public bool There => _way == Way.Far;
    /// The other device no longer answers. The word says why.
    public Action<string, SpotifyDevice>? Lost;
    /// The player of this app, as Spotify knows it.
    public string? Own => _device; bool? _back;

    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) }; readonly SemaphoreSlim _one = new(1); bool _ticks, _looking; int _turn, _missed; double _look, _quiet, _from, _fromAt, _seekTo = -1, _seekAt, _loudTo = -1, _loudAt;
    void Follow() { _turn++; _missed = 0; _look = Clock + 0.8; (_from, _fromAt) = (At, Clock); if (!_ticks) { _ticks = true; _tick.Tick += (_, _) => Tick(); } _tick.Start(); }
    /// What Spotify tells right after an order may still be from before it.
    void Hush(double seconds) { _quiet = Clock + seconds; _look = _quiet + 0.05; _turn++; }

    /// One order after the other, so that they arrive in the order in which they were given.
    async void Order(HttpMethod how, string what, string? body = null)
    {
        if (Where is not { } there) return; (_from, _fromAt) = (At, Clock); Hush(1.2); await _one.WaitAsync(); string? wrong; try { wrong = await Sets.SpotifyTell(how, what + (what.Contains('?') ? "&" : "?") + "device_id=" + Uri.EscapeDataString(there.Id), body); } finally { _one.Release(); }
        // Pausing what is paused already is refused too; the next look shows how it is.
        if (wrong is "gone" or "authentication" or "account" && _way == Way.Far && Where?.Id == there.Id) Lose(wrong, true);
    }
    void Skip(bool on)
    {
        if (_way != Way.Far) { Run(_spot, on ? "next()" : "back()"); return; } if (!on && At > 4) { Seek(0); return; } Order(HttpMethod.Post, on ? "/next" : "/previous");
    }
    void SeekThere(double to) { (_from, _fromAt) = (to, Clock); (_seekTo, _seekAt) = (to, Clock + 0.25); Hush(1.5); }
    /// How loud the other device is, from 0 to 1. Its own volume, not the one of this PC.
    public void SoundThere(double v) { if (Where is not { HasVolume: true } d) return; int percent = (int)Math.Round(Math.Clamp(v, 0, 1) * 100); Where = d with { Volume = percent }; (_loudTo, _loudAt) = (percent, Clock + 0.25); Hush(1.5); }

    void Tick()
    {
        if (_way != Way.Far) { _tick.Stop(); return; }
        // While a slider moves, only the place where it comes to rest is sent.
        if (_seekTo >= 0 && Clock >= _seekAt) { var ms = (long)(_seekTo * 1000); _seekTo = -1; Order(HttpMethod.Put, "/seek?position_ms=" + ms.ToString(CultureInfo.InvariantCulture)); }
        if (_loudTo >= 0 && Clock >= _loudAt) { var p = (int)_loudTo; _loudTo = -1; Order(HttpMethod.Put, "/volume?volume_percent=" + p.ToString(CultureInfo.InvariantCulture)); }
        if (!Still && !Waiting && _seekTo < 0)
        {
            At = _from + Clock - _fromAt; if (Long > 0) At = Math.Min(At, Long); Moved?.Invoke();
            // Something else comes next than Spotify has, so it has to stop here. An order takes a moment to arrive.
            if (_begun && !_right && Long > 2 && Long - At < 0.8) { Order(HttpMethod.Put, "/pause"); Over(); return; }
            if (Long > 0 && At >= Long && _look > Clock + 0.6) _look = Clock + 0.5;
        }
        if (Waiting && Clock - _since > 15) { Lose("gone", true); return; } if (Clock >= _look && !_looking) LookThere();
    }
    async void LookThere()
    {
        _looking = true; int turn = _turn; var (now, wrong) = await Sets.SpotifyNow(); _looking = false; _look = Clock + (Waiting ? 0.8 : Now?.Live == true && Calm ? 20 : Still ? 8 : 3); if (_way != Way.Far || turn != _turn || Clock < _quiet) return;
        if (wrong == "busy") { _look = Clock + 10; return; } if (wrong != null) { if (++_missed >= 4) Lose(wrong); return; } _missed = 0; See(now);
    }
    /// What Spotify says plays now.
    internal void See(SpotifyPlaying? now)
    {
        // What only was noticed there is let go when it is gone. Between two songs there may be nothing for a moment.
        if (now is { Where.Id: "" }) now = null; if (now == null && Now is { Live: true }) { if (Waiting) return; if (++_empty < 2) { _look = Clock + 2; return; } _empty = 0; LetGo(); return; } _empty = 0; if (now != null && Now is { Live: true } live) live.From = now.From;
        // At the end of what it was given it stands still at the start, or has nothing at all.
        bool over = _begun && !Still && Long > 0 && Long - At < 5; if (now == null) { if (over) Over(); else if (!Waiting && !Still) { Still = true; Told(); } return; }
        if (now.Where.Id != Where!.Id)
        {   // Somebody chose another device, for instance on the phone. Right after an order the old one may still be there.
            if (Waiting) return; if (now.Where.Id == _device) { Where = null; _way = Way.Spotify; _right = true; Told(); return; } Where = now.Where; Told();
        }
        else if (_loudTo < 0) { bool other = Where.Volume != now.Where.Volume; Where = now.Where; if (other) Told(); }
        if (over && !now.On && (now.At < 1 || now.At >= Long - 1)) { Over(); return; }
        if (now.Odd && Now?.Live != true && Clock - _odd > 20) { _odd = Clock; _ = Sets.SpotifyPlain(Where.Id); }
        if (now.Song is { } song && (song.Uri != _heard || !_begun || Inside != null && !(Now?.IsWhole ?? false) && _place < _sent.Count && _sent[_place] == song.Uri)) { Heard(song); _heard = song.Uri; }
        if (!_begun || _way != Way.Far) return; (_from, _fromAt) = (now.At, Clock); Hear(Way.Far, "at", [now.At, now.Long, now.On ? 0 : 1]);
    }
    int _empty;
    /// asked: the person just pressed something.
    void Lose(string why, bool asked = false)
    {
        if (Where is not { } d) return; if (_noticed && Now?.Live == true) { LetGo(); if (asked) Lost?.Invoke(why, d); return; } _way = Way.None; Where = null; _tick.Stop(); Still = true; Waiting = false; Inside = null; _begun = false; Told(); Lost?.Invoke(why, d);
    }

    /// Plays on somewhere else, at the same place of the same song. Null: on this PC. Says what went wrong, and then all stays as it was.
    public async Task<string?> Move(SpotifyDevice? to, bool play = false)
    {
        if (to?.Id == Where?.Id) { _noticed = false; return null; } _noticed = false; bool plays = !Still || play, ours = _way is Way.Spotify or Way.Far;
        // Nothing of Spotify plays now, so only the next song goes there. One that is only just starting starts there instead.
        if (!ours) { Where = to; Told(); return null; } if (!_begun) { Silence(Way.None); Where = to; if (plays) Begin(); else { _way = Way.None; Told(); } return null; }
        if (to != null)
        {
            int ask = ++_ask; var wrong = await Sets.SpotifyTell(HttpMethod.Put, "", "{\"device_ids\":[\"" + to.Id + "\"],\"play\":" + (plays ? "true" : "false") + "}"); if (ask != _ask) return null;
            if (wrong != null) { if (plays || wrong != "gone") return wrong; Silence(Way.None); Where = to; _way = Way.None; Told(); return null; }
            Where = to; _way = Way.Far; Follow(); Hush(1.5); Told(); return null;
        }
        if (Now is { Live: true } live) live.Spot = At; _tick.Stop(); Where = null; _way = Way.Spotify;
        if (_device != null) Here(plays);
        else { _back = plays; Waiting = plays; (_spot = Make(Way.Spotify)).Navigate(SpotifyPlayer.Open()); var made = _spot; DispatcherTimer.RunOnce(() => { if (_device == null && _spot == made) Bad("slow"); }, TimeSpan.FromSeconds(30)); }
        Told(); return null;
    }
    /// Spotify hands what plays back to the player of this app.
    async void Here(bool plays)
    {
        int ask = ++_ask; _right = true; Run(_spot, "last(false)"); var wrong = await Sets.SpotifyTell(HttpMethod.Put, "", "{\"device_ids\":[\"" + _device + "\"],\"play\":" + (plays ? "true" : "false") + "}"); if (ask != _ask || _way != Way.Spotify) return; Waiting = false;
        if (wrong != null) { if (plays) Begin(); else { _way = Way.None; Told(); } } else Look();
    }
}
