using static IdeasBoard.Ui;

namespace IdeasBoard;

/// What an add-in put on the board, while it is turned off.
public sealed partial class MainWindow
{
    void TellOff(string app) => Tell("The " + app + " add-in is not enabled right now, so this cannot be used.", false, ("Turn it on", () => TurnOn(app)));
    void TurnOn(string app) { if (Apps().SelectMany(g => g.Apps).FirstOrDefault(a => a.Name == app) is not { } a) return; if (!a.On) Turn(a); if (!a.Connected) ShowConnections(app); }

    /// Everything that has to follow when an add-in was turned on or off.
    void AddInTurned(App a)
    {
        int many = _board.AddInTurned(a.Name); Across.Again(); _toolsFor = null;
        if (!a.On && a.Name is AddIns.Spotify or AddIns.YouTube) DropSongs(a.Name); if (!a.On) foreach (var f in _floats.Where(f => AddIns.Site(f.Key) == a.Name).ToList()) f.Close();
        if (_musicOpen) PutTabs(); DayChanged(); if (_week.Open) FillWeek();
        if (a.Connected && !a.On && many > 0) Tell(a.Name + " is turned off. " + (many == 1 ? "One thing" : many + " things") + " on this board " + (many == 1 ? "needs" : "need") + " it, so " + (many == 1 ? "it stays" : "they stay") + " grey until you turn it on again.", true, ("Undo", () => TurnOn(a.Name)));
    }
    /// Takes the songs of an add-in that was turned off out of the queue. Nothing else starts to play by itself.
    void DropSongs(string app)
    {
        bool Its(Track t) => t.Uri != null ? app == AddIns.Spotify : AddIns.Site(t.Url) == app; if (!_music.Queue.Songs.Any(Its)) return;
        if (_music.Now is { } now && Its(now)) { if (_music.Queue.Songs.All(Its) || _music.IsPage) { _music.Empty(); return; } _music.Pause(); }
        for (int i = _music.Queue.Songs.Count - 1; i >= 0; i--) if (Its(_music.Queue.Songs[i])) _music.Remove(i);
    }
}
