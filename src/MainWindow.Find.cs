using Avalonia.Threading;

namespace IdeasBoard;

/// Looking for any song, album or playlist on Spotify, from the same box that finds things in the person's own library.
public sealed partial class MainWindow
{
    /// The line that brings more songs.
    sealed class MoreSongs;
    static readonly MoreSongs More_ = new();
    readonly DispatcherTimer _askSoon = new() { Interval = TimeSpan.FromMilliseconds(350) }; bool _askReady; CancellationTokenSource? _asking;
    string _foundFor = "", _foundNote = ""; Sets.Found? _heard; bool _hunting;

    /// Typing goes on for a moment, so Spotify is asked once it stops.
    void LookOnSpotify()
    {
        if (!_askReady) { _askReady = true; _askSoon.Tick += (_, _) => { _askSoon.Stop(); _ = AskSpotify(); }; }
        _askSoon.Stop(); var words = (_mFind.Text ?? "").Trim(); if (words == _foundFor) return; _asking?.Cancel(); _asking = null; _foundFor = words; _foundNote = ""; _hunting = false;
        if (_tab != 1 || words.Length < 2 || !AddIns.On(AddIns.Spotify)) { _heard = null; return; } _hunting = true; _askSoon.Start();
    }
    async Task AskSpotify(int from = 0)
    {
        var words = _foundFor; var mine = _asking = new CancellationTokenSource(); Sets.Found? got = null; string? problem = null; _hunting = true;
        try { (got, problem) = await Sets.FindMusic(words, from, mine.Token); } catch (OperationCanceledException) { return; }
        if (_asking != mine || words != _foundFor) return; _asking = null; _hunting = false;
        _heard = got == null ? from > 0 && _heard != null ? _heard with { More = false } : null : from > 0 && _heard is { } had ? had with { Songs = had.Songs.Concat(got.Songs).DistinctBy(s => s.Info.Id).ToList(), More = got.More, Next = got.Next } : got;
        _foundNote = problem ?? ""; if (_tab == 1) FillRows();
    }
    async Task FindMore() { if (_hunting || _heard is not { More: true } f) return; await AskSpotify(f.Next); }

    /// Adds what was found to the list. mine: there are lines of the person's own library over them.
    void FoundRows(List<TrackLine> all, bool mine)
    {
        TrackLine Of(Piece p, string sub) => new(p.Title, sub, Pictures: p.Pictures, Of: p, Key: SpotifyPlayer.Uri_(p.Url) ?? ""); var f = _heard;
        if (f != null)
        {
            if (f.Songs.Count > 0) { all.Add(new("Songs on Spotify", Head: true)); foreach (var s in f.Songs) { var t = Track.Of(s); all.Add(new(t.Title, string.Join("  ·  ", new[] { t.By, t.Album }.Where(w => w.Length > 0)), t.Length > 0 ? Playable.Clock(t.Length) : "", Pictures: t.Pictures, Of: t, Key: t.Key)); } if (f.More) all.Add(new("More songs", Of: More_, Icon: "plus")); }
            if (f.Albums.Count > 0) { all.Add(new("Albums on Spotify", Head: true)); all.AddRange(f.Albums.Select(p => Of(p, p.Info.By ?? ""))); }
            if (f.Lists.Count > 0) { all.Add(new("Playlists on Spotify", Head: true)); all.AddRange(f.Lists.Select(p => Of(p, string.Join("  ·  ", new[] { p.Info.By, p.Info.Fact }.Where(w => !string.IsNullOrEmpty(w)))))); }
        }
        if (_hunting && f == null) { if (mine) all.Add(new("Looking on Spotify…", Head: true)); else _foundNote = "Looking on Spotify…"; }
        else if (_foundNote == "" && f is { Songs.Count: 0, Albums.Count: 0, Lists.Count: 0 }) { if (mine) all.Add(new("Nothing else on Spotify fits these words", Head: true)); else _foundNote = "Nothing on Spotify fits these words."; }
        else if (_foundNote != "" && all.Count > 0) all.Add(new(_foundNote, Head: true)); else if (_foundFor.Length < 2 && !mine) _foundNote = "Type a little more to search all of Spotify.";
    }
}
