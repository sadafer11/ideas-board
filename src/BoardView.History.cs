using Avalonia.Input;

namespace IdeasBoard;

/// The places one was in, like the pages of a browser. The side buttons of the mouse go through them.
public sealed partial class BoardView
{
    readonly List<string> _past = new(), _ahead = new(); string? _place;
    public bool CanGoBack => _past.Count > 0 || Current.Parent != null; public bool CanGoForward => _ahead.Count > 0;

    /// Once the view has come to rest: a place counts when one stays there, not when one flies through it.
    void Been()
    {
        if (_fly != null || _lift != null || !_placed) return; var here = Current.Id; if (here == _place) return;
        if (_place != null) { _past.Add(_place); if (_past.Count > 100) _past.RemoveAt(0); _ahead.Clear(); } _place = here;
    }

    string? _seen; double _seenAt;
    /// The mouse may never rest, so a place also counts after a moment in it.
    void Stayed(double now) { if (_fly != null || _zoomLeft != 0) return; if (Current.Id != _seen) { _seen = Current.Id; _seenAt = now; } else if (now - _seenAt > 0.35) Been(); }
    /// Something in a folder was opened while that folder was still coming closer: it was there on purpose too.
    void Passed(Note to) { _place ??= Current.Id; if (to.Id == _place || _fly == null || _goal is not { Album: not null } g || g == to || g.Id == _place || !Within(to, g)) return; if (_place != null) { _past.Add(_place); _ahead.Clear(); } _place = g.Id; }

    /// On the way to a place one has opened, one counts as being there already: going back leads to where one came from, not a step before it.
    void Bound()
    {
        if (_fly == null) { Been(); return; } if (_goal is not { } g || g.Id == _place || Root.Find(g.Id) != g) return;
        _past.Add(_place ?? Root.Id); if (_past.Count > 100) _past.RemoveAt(0); _ahead.Clear(); _place = g.Id;
    }

    public void GoBack()
    {
        if (_lift != null) return; Bound();
        // A folder that is open beside the place one is at closes first.
        if (_fly == null && _opens.Count > 0 && _opens[^1] is var o && Current == o.Parent) { _ahead.Add(o.Id); CloseAlbum(o, true); return; }
        if (Next(_past) is { } n) { if (_place != null) _ahead.Add(_place); _place = n.Id; FlyTo(n); } else if (Current.Parent != null) { _ahead.Add(Current.Id); _place = Current.Parent.Id; FlyTo(Current.Parent); }
    }
    public void GoForward() { if (_lift != null) return; Bound(); if (Next(_ahead) is { } n) { if (_place != null) _past.Add(_place); _place = n.Id; FlyTo(n); } }
    /// The last place in a list that is still there. Others are forgotten.
    Note? Next(List<string> from) { while (from.Count > 0) { var id = from[^1]; from.RemoveAt(from.Count - 1); if (id != _place && Root.Find(id) is { } n) return n; } return null; }

    /// Whether a press was one of the side buttons.
    public bool SideButton(PointerPointProperties p)
    {
        if (p.PointerUpdateKind == PointerUpdateKind.XButton1Pressed) { GoBack(); return true; } if (p.PointerUpdateKind == PointerUpdateKind.XButton2Pressed) { GoForward(); return true; } return false;
    }
}
