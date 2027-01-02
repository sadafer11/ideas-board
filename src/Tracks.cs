using System.Text.Json;

namespace IdeasBoard;

/// One thing to listen to: a song from Spotify, a sound file of this PC, or a page that plays by itself. Or a whole playlist whose songs are not known.
public sealed class Track
{
    public string Title = "", By = "", Album = ""; public string? Url, File; public double Length;
    /// Cover: a picture on this PC. Pictures: addresses of one, the largest first.
    public string? Cover; public List<string> Pictures = [];
    /// Where it was before the songs were mixed.
    internal double Seq;
    string? _uri; bool _looked; public string? Uri { get { if (!_looked) { _looked = true; _uri = SpotifyPlayer.Uri_(Url); } return _uri; } }
    public bool IsSong => !Live && Uri is { } u && u.Split(':')[1] is "track" or "episode"; public bool IsWhole => Live || Uri != null && !IsSong;
    /// Something Spotify was already playing on another device. It is the song of the moment, and Spotify knows what comes next. From: the playlist or album it comes from. Spot: where it was left.
    public bool Live; public string? From; public double Spot;
    public static Track Of(SpotifyPlayer.Song song, SpotifyPlaying now) { var t = new Track { Live = true, From = now.From, Length = now.Long }; t.Become(song); return t; }
    /// The next song of it.
    public void Become(SpotifyPlayer.Song song) { (Title, By, Pictures, Spot) = (song.Title, song.By, song.Art == "" ? [] : [song.Art], 0); Url = song.Uri.Split(':') is [_, var sort, var id] ? "https://open.spotify.com/" + sort + "/" + id : "https://open.spotify.com"; _looked = false; }
    /// What it is known by: the same song twice is the same thing.
    public string Key => File != null ? new Uri(File).AbsoluteUri : Uri ?? Url ?? "";
    public Track Copy() => (Track)MemberwiseClone();

    public static Track Of(Piece p) => new() { Title = p.Title, By = p.Info.By ?? "", Album = p.Info.Album ?? "", Url = p.Url, Pictures = p.Pictures, Length = SongList.LengthOf(p).TotalSeconds };
    /// Null when it is nothing to listen to.
    public static Track? Of(Note n)
    {
        if (Playable.From(n)?.Kind != Playable.Music) return null; var cover = n.Media is { } m && !BoardView.IsIcon(n) ? m : null;
        if (n.Kind == ElementKind.File) { var s = Sounds.Of(n.FilePath!); if (n.Title.Length > 0 && n.Title != Path.GetFileName(n.FilePath) && n.Title != Path.GetFileNameWithoutExtension(n.FilePath)) s.Title = n.Title; s.Cover ??= cover; return s; }
        var t = Sets.Of(n) is { } p ? Of(p) : new Track { Title = Search.TitleOf(n), By = n.Thing?.By ?? "", Album = n.Thing?.Album ?? "", Url = n.Url }; if (n.Title.Length > 0) t.Title = n.Title; t.Cover = cover; return t;
    }
    /// What is beside it in the same album on the board, in the order in which it shows them, and its place there.
    public static (List<Track> All, int At) With(Note n)
    {
        if (Of(n) is not { } own) return ([], 0); if (n.Parent?.Album == null) return ([own], 0);
        var all = n.Parent.Children.Where(c => c == n || c.Id == n.Id || c.Kind is ElementKind.File or ElementKind.Link).OrderBy(c => Math.Round(c.Y / 20)).ThenBy(c => c.X).Select(c => (Note: c, Track: Of(c))).Where(c => c.Track is { IsWhole: false }).ToList();
        int at = all.FindIndex(c => c.Note == n || c.Note.Id == n.Id); return at < 0 ? ([own], 0) : (all.Select(c => c.Track!).ToList(), at);
    }
    public Note Card() => File != null ? new Note { Kind = ElementKind.File, FilePath = File, FileName = Path.GetFileName(File), Title = Title, W = 220 } : Sets.Card(new Piece { Title = Title, Url = Url ?? "", Pictures = Pictures, Info = new() { Of = Sets.Spotify, Id = Uri?.Split(':')[^1] ?? "", By = By, Album = Album == "" ? null : Album, Fact = Length > 0 ? Playable.Clock(Length) : null } });
}

/// What plays, what comes after it, and in which order.
public sealed class MusicQueue
{
    public List<Track> Songs { get; private set; } = []; public int At { get; private set; } = -1;
    public Track? Now => At >= 0 && At < Songs.Count ? Songs[At] : null; public bool Mixed { get; private set; }
    public enum Repeat { Off, All, One } public Repeat Again;
    public event Action? Changed; void Told() => Changed?.Invoke();
    public int Left => Math.Max(0, Songs.Count - At - 1);

    /// Starts anew with these. The one chosen comes first when the order is mixed.
    public void Play(IEnumerable<Track> all, int at, bool? mixed = null)
    {
        Songs = all.Select(t => t.Copy()).ToList(); for (int i = 0; i < Songs.Count; i++) Songs[i].Seq = i; At = Songs.Count == 0 ? -1 : Math.Clamp(at, 0, Songs.Count - 1); Mixed = mixed ?? Mixed; if (Mixed) Shuffle(); Told();
    }
    void Shuffle() { if (Now is not { } now) return; var rest = Songs.Where(s => s != now).ToArray(); Random.Shared.Shuffle(rest); Songs = [now, .. rest]; At = 0; }
    /// Mixes the songs, or puts them back in the order they had. What plays goes on.
    public void Mix(bool on)
    {
        if (on == Mixed) return; Mixed = on; var now = Now; if (on) Shuffle(); else { Songs = Songs.OrderBy(s => s.Seq).ToList(); if (now != null) At = Songs.IndexOf(now); } Told();
    }

    /// What would come now. byItself: the song is over, so a song that repeats comes again.
    public int Next(bool byItself) => Songs.Count == 0 || At < 0 ? -1 : byItself && Again == Repeat.One ? At : At + 1 < Songs.Count ? At + 1 : Again == Repeat.All || Again == Repeat.One && Songs.Count > 1 && !byItself ? 0 : -1;
    public int Before => At > 0 ? At - 1 : Again == Repeat.All && Songs.Count > 1 ? Songs.Count - 1 : -1;
    public void Go(int i) { if (i < 0 || i >= Songs.Count || i == At) return; At = i; Told(); }

    /// next: right after what plays now, otherwise at the end.
    public void Add(IEnumerable<Track> some, bool next)
    {
        var all = some.Select(t => t.Copy()).ToList(); if (all.Count == 0) return; int into = next && At >= 0 ? At + 1 : Songs.Count; double from = next && Now is { } n ? n.Seq : Songs.Count == 0 ? 0 : Songs.Max(s => s.Seq) + 1;
        for (int i = 0; i < all.Count; i++) all[i].Seq = next && At >= 0 ? from + (i + 1) / (all.Count + 1.0) * 0.5 : from + i; Songs.InsertRange(into, all); if (At < 0) At = 0; Count(); Told();
    }
    public void Move(int from, int to)
    {
        if (from < 0 || from >= Songs.Count) return; to = Math.Clamp(to, 0, Songs.Count - 1); if (from == to) return; var now = Now; var s = Songs[from]; Songs.RemoveAt(from); Songs.Insert(to, s); At = Songs.IndexOf(now!); Count(); Told();
    }
    /// True when it was the one that plays. Then the next one has its place, if there is one.
    public bool Remove(int i)
    {
        if (i < 0 || i >= Songs.Count) return false; bool was = i == At; Songs.RemoveAt(i); if (i < At) At--; else if (was && At >= Songs.Count) At = -1; Count(); Told(); return was;
    }
    /// Takes out all that comes after what plays now.
    public void Clear() { if (At + 1 < Songs.Count) { Songs.RemoveRange(At + 1, Songs.Count - At - 1); Told(); } }
    public void Empty() { Songs = []; At = -1; Told(); }
    void Count() { if (!Mixed) for (int i = 0; i < Songs.Count; i++) Songs[i].Seq = i; }

    /// What Spotify gets to play: this song, with those of its own around it, so that one goes over into the next without a pause. Its words, the songs in them, and the place of this one.
    public (string Words, List<string> Songs, int At) Order()
    {
        var now = Now!;
        if (now.Live)
        {
            // An artist has no order that one could start in the middle of.
            var at = now.Spot > 1 ? ",\"position_ms\":" + (long)(now.Spot * 1000) : ""; return (now.From is { } from && !from.StartsWith("spotify:artist:") ? "{\"context_uri\":\"" + from + "\",\"offset\":{\"uri\":\"" + now.Uri + "\"}" + at + "}" : "{\"uris\":[\"" + now.Uri + "\"]" + at + "}", [], 0);
        }
        if (now.IsWhole) return ("{\"context_uri\":\"" + now.Uri + "\"}", [], 0); int a = At, b = At; while (a > 0 && At - a < 20 && Songs[a - 1].File == null && Songs[a - 1].IsSong) a--; while (b + 1 < Songs.Count && b - At < 79 && Songs[b + 1].File == null && Songs[b + 1].IsSong) b++;
        var uris = Songs[a..(b + 1)].Select(s => s.Uri!).ToList(); return ("{\"uris\":[" + string.Join(",", uris.Select(u => "\"" + u + "\"")) + "],\"offset\":{\"position\":" + (At - a) + "}}", uris, At - a);
    }
}
