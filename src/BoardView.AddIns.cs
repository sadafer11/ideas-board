using Avalonia;
using Avalonia.Media;

namespace IdeasBoard;

/// What an add-in put on the board, while that add-in is turned off: it stays where it is, grey and shut, and can still be moved, sent or deleted.
public sealed partial class BoardView
{
    /// Someone tried to use a thing whose add-in is off: the thing and the name of the add-in.
    public event Action<Note, string>? LockedUsed;
    public string? LockedBy(Note n) => Settings.Now.TurnedOff.Count == 0 ? null : AddIns.Locked(Real(n));
    /// True when it cannot be used now. The person is told why.
    public bool Blocks(Note n) { if (LockedBy(n) is not { } app) return false; LockedUsed?.Invoke(Real(n), app); return true; }
    /// The album on the way to this note that is shut, if there is one.
    Note? ShutOn(Note n) { if (Settings.Now.TurnedOff.Count == 0) return null; Note? shut = null; for (var p = n; p != null; p = p.Parent) if (p.Album != null && AddIns.Locked(p) != null) shut = p; return shut; }

    /// An add-in was turned on or off: what it needs opens or shuts, and is laid out again. Returns how many things on this board it is about.
    public int AddInTurned(string app)
    {
        while (_opens.Find(a => AddIns.Locked(a) != null) is { } open) CloseAlbum(open, false);
        int many = 0; if (Settings.Now.TurnedOff.Contains(app)) foreach (var n in Everything()) if (n.MirrorOf == null && AddIns.Locked(n) == app && (n.Parent?.Album == null || AddIns.Locked(n.Parent) == null)) many++;
        foreach (var n in Everything()) if (n.Text != null && !n.IsProject) Forget(n); Restyle(); ContentChanged?.Invoke(); Wake(); return many;
    }

    /// While a locked thing is drawn, every color is grey and everything is fainter.
    readonly struct Faded(bool was, DrawingContext.PushedState? push) : IDisposable { public void Dispose() { push?.Dispose(); Palette.Dull = was; } }
    Faded Fade(DrawingContext g, Note n)
    {
        bool was = Palette.Dull; if (was || LockedBy(n) == null) return new(was, null);
        Palette.Dull = true; return new(was, n.Album != null ? null : g.PushOpacity(0.5));   // a pile would show through itself
    }
}
