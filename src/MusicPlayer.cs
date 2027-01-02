using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

namespace IdeasBoard;

/// Plays what is in the queue, one after the other, and goes on whatever the person does on the board.
/// Nobody sees the two pages that play songs. A page that only plays by itself, such as SoundCloud's, lies over the place for the cover.
public sealed partial class MusicPlayer : Canvas
{
    enum Way { None, File, Spotify, Page, Far }
    public readonly MusicQueue Queue = new(); public Track? Now => Queue.Now; Way _way;
    /// Still: nothing sounds. Waiting: it was asked to play and is on its way.
    public bool Still { get; private set; } = true; public bool Waiting { get; private set; } public double At { get; private set; } public double Long { get; private set; }
    /// The song of a playlist whose songs only Spotify knows, and the two after it.
    public SpotifyPlayer.Song? Inside { get; private set; }
    /// A page with buttons of its own.
    public bool IsPage => _way == Way.Page && Now != null;
    /// Another song, or it stopped or went on; only the time; and it began to sound.
    public event Action? Changed, Moved, Started;
    /// It could not be played, and the word says why.
    public Action<string, Track>? Wrong, Skipped; public Action<string>? OpenPage; public Action? Close;
    static double Clock => Environment.TickCount64 / 1000.0; double _acted; int _failed;

    public MusicPlayer() { Queue.Changed += Look; }
    void Told() => Changed?.Invoke();

    // ---------- what the buttons do ----------

    public void Play(IEnumerable<Track> all, int at, bool? mixed = null) { var list = all.ToList(); if (at >= 0 && at < list.Count) Leave(list[at]); Else = null; Queue.Play(list, at, mixed); _failed = 0; Begin(); }
    public void PlayAt(int i) { if (i == Queue.At) { Flip(); return; } Queue.Go(i); _failed = 0; Begin(); }
    public void Flip()
    {
        if (Now == null) return; if (_way == Way.None) { Begin(); return; } if (_way == Way.Page) return; bool go = Still; Still = !go; Told(); if (_way == Way.Far) Order(HttpMethod.Put, go ? "/play" : "/pause"); else Run(Web, go ? "m.play()" : "m.pause()"); if (go) Started?.Invoke();
    }
    public void Pause()
    {
        if (_way == Way.Page) Run(_page, "document.querySelectorAll('video,audio').forEach(v=>v.pause())"); else if (!Still || Waiting) { if (_way == Way.Far) Order(HttpMethod.Put, "/pause"); else Run(Web, "m.pause()"); Still = true; Waiting = false; Told(); }
    }
    public bool CanNext => Queue.Next(false) >= 0 || Inside?.Next == true; public bool CanBack => Now != null;
    public void Next()
    {
        if (Now == null) return; if (Inside is { Next: true }) { Skip(true); return; } int to = Queue.Next(false); if (to < 0) return; bool ready = _way is Way.Spotify or Way.Far && _begun && to == Queue.At + 1 && _place + 1 < _sent.Count && Queue.Songs[to].Uri == _sent[_place + 1]; Queue.Go(to); _failed = 0;
        if (!ready) { Begin(); return; } _place++; Expect(); Skip(true);
    }
    /// In the middle of a song it goes to its start first.
    public void Back()
    {
        if (Now == null) return; if (Inside != null) { Skip(false); return; } int to = Queue.Before; if (At > 4 || to < 0) { Seek(0); if (Still) Flip(); return; } Queue.Go(to); _failed = 0; Begin();
    }
    public void Seek(double to) { if (_way is Way.None or Way.Page) return; At = to; if (_way == Way.Far) { SeekThere(to); Moved?.Invoke(); return; } Run(Web, "go(" + to.ToString("0.##", CultureInfo.InvariantCulture) + ")"); Moved?.Invoke(); }
    public void Sound(double v) { foreach (var w in new[] { _file, _spot }) Run(w, "m.volume=" + Settings.Strength(v).ToString("0.#####", CultureInfo.InvariantCulture)); }
    public void Remove(int i) { if (!Queue.Remove(i)) return; if (Now == null) Halt(); else if (Still) { Silence(Way.None); _way = Way.None; At = 0; Long = Now.Length; Told(); } else Begin(); }
    public void Empty() { Queue.Empty(); Halt(); }
    void Halt() { KeepStop(); Silence(Way.None); if (_noticed) { _noticed = false; Where = null; } _way = Way.None; Still = true; Waiting = false; Inside = null; At = Long = 0; Told(); }

    // ---------- playing ----------

    NativeWebView? _file, _spot, _page; NativeWebView? Web => _way switch { Way.File => _file, Way.Spotify => _spot, Way.Page => _page, _ => null }; string? _frame; bool _here, _go;
    /// Whether a song of Spotify plays whole here. Otherwise Spotify's own small page plays a part of it.
    static bool Whole(Track t) => t.Uri != null && Sets.HasSpotify && Sets.SpotifyPlays && !Sets.SpotifyFree;

    void Begin()
    {
        if (Now is not { } t) { Halt(); return; } KeepStop(); var way = t.File != null ? Way.File : Whole(t) ? Where != null ? Way.Far : Way.Spotify : Way.Page; if (way != _way) Silence(way); _way = way; Still = false; Waiting = true; Inside = null; At = 0; Long = t.Length; Told(); Started?.Invoke();
        try
        {
            if (way == Way.File)
            {
                if (!File.Exists(t.File)) { Dispatcher.UIThread.Post(() => Fail("gone")); return; } _here = false; _go = true; var what = Playable.FromFile(t.File)!; var old = _frame; var folder = Path.Combine(Path.GetTempPath(), "IdeasBoardPlayer"); Directory.CreateDirectory(folder); var frame = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".html");
                File.WriteAllText(frame, what.Frame(t.Title, true, Settings.Now.Loud, Playable.From(Settings.Now.Stops, t.Key))); _frame = frame; (_file ??= Make(Way.File)).Navigate(new Uri(frame)); if (old != null) Drop(old);
            }
            else if (way == Way.Far) { Follow(); Order(); }
            else if (way == Way.Spotify) { if (_spot == null) { (_spot = Make(Way.Spotify)).Navigate(SpotifyPlayer.Open()); var made = _spot; DispatcherTimer.RunOnce(() => { if (_device == null && _spot == made) Bad("slow"); }, TimeSpan.FromSeconds(30)); } else if (_device != null) Order(); }
            else { if (Playable.FromUrl(t.Url ?? "") is not { } p) { Dispatcher.UIThread.Post(() => Fail("gone")); return; } Waiting = false; (_page ??= Make(Way.Page)).Navigate(p.Page); Told(); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or PlatformNotSupportedException or COMException or DllNotFoundException) { ProblemLog.Add("music", e); Halt(); Wrong?.Invoke("cannot", t); }
    }
    /// Only one of them may sound.
    void Silence(Way but)
    {
        if (but is not (Way.Far or Way.Spotify) && _way == Way.Far) Order(HttpMethod.Put, "/pause");
        if (but != Way.File) Run(_file, "m.pause()"); if (but != Way.Spotify) Run(_spot, "last(false);m.pause()"); if (but != Way.Page && _page is { } p) { Children.Remove(p); _page = null; }
    }
    /// The song is over.
    void Over()
    {
        if (Clock - _acted < 0.7) return; _acted = Clock; int to = Queue.Next(true); if (Now is { Live: true } && to <= Queue.At) to = -1; if (to < 0) { Still = true; Waiting = false; At = 0; _way = Way.None; Told(); return; } Queue.Go(to); Begin();
    }
    /// This one cannot be played. The next one may, unless none of them can.
    void Fail(string why)
    {
        if (Now is not { } t) return; if (++_failed < Queue.Songs.Count && Queue.Next(false) is >= 0 and var to) { Queue.Go(to); Begin(); Skipped?.Invoke(why, t); return; } Halt(); Wrong?.Invoke(why, t);
    }

    NativeWebView Make(Way way)
    {
        var web = new NativeWebView { Background = new SolidColorBrush(Palette.Root), Width = 1, Height = 1 };
        web.EnvironmentRequested += (_, e) => { if (e is WindowsWebView2EnvironmentRequestedEventArgs w) { w.UserDataFolder = FloatWindow.Keeps; w.AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required"; w.EnableDevTools = false; } };
        bool Stays(Uri to) => to.Scheme == "about" || way switch { Way.Spotify => SpotifyPlayer.IsOwn(to) || to.Host == "sdk.scdn.co", Way.File => to.IsFile, _ => Playable.FromUrl(Now?.Url ?? "")?.Stays(to) == true };
        web.NavigationStarted += (_, e) => { if (e.Request is { } to && !Stays(to)) { e.Cancel = true; if (to.Scheme is "https" or "http") OpenPage?.Invoke(to.AbsoluteUri); } };
        web.NewWindowRequested += (_, e) => { e.Handled = true; if (e.Request is { Scheme: "https" or "http" } to) { if (to.Host == "accounts.spotify.com" && Stays(to)) web.Navigate(to); else OpenPage?.Invoke(to.AbsoluteUri); } };
        web.WebMessageReceived += (_, e) => { if (way == Way.Spotify && SpotifyPlayer.Heard(e.Body) is { } s) Dispatcher.UIThread.Post(() => HearSpotify(s.Word, s.More)); else if (way != Way.Page && Playable.Heard(e.Body) is { } h) Dispatcher.UIThread.Post(() => Hear(way, h.Word, h.Numbers)); };
        web.NavigationCompleted += (_, _) => Cut(web); web.SizeChanged += (_, _) => Cut(web); SetLeft(web, 0); SetTop(web, 0); Children.Add(web); return web;
    }
    public void SignInHere() { if (_page != null && Now?.Url is { } url && Playable.FromUrl(url) is { } p) _page.Navigate(new Uri("https://accounts.spotify.com/login?continue=" + Uri.EscapeDataString(p.Page.AbsoluteUri))); }

    void Hear(Way way, string word, double[] n)
    {
        if (way != _way) return; if (way == Way.File) { if (word == "size") _here = true; else if (!_here && word is "at" or "ended" && !_here) return; } else if (!_begun) return;
        switch (word)
        {
            case "cannot": Fail("cannot"); break;
            case "ended": Over(); break;
            case "next": Next(); break; case "before": Back(); break;
            case "at":
                bool still = n[2] > 0; if (_go && way == Way.File && n[1] > 0) { _go = false; if (still) { Run(_file, "m.play()"); still = false; } }
                // At the very end a file stands still for a moment before it says that it is over.
                if (still && way == Way.File && n[1] > 0 && n[0] >= n[1] - 0.05) still = Still; if (!still && !_go) _failed = 0;
                bool other = still != Still || Waiting; if (other && !still && Still && way != Way.Far) Started?.Invoke(); (At, Long) = (n[0], n[1]); if (other && !(still && Waiting && n[0] == 0)) { Still = still; Waiting = false; Told(); } Moved?.Invoke(); break;
        }
    }
    /// Something long goes on where one stopped the last time.
    void KeepStop() { if (_way == Way.File && _last is { File: not null } t && Long > 0) Playable.Keep(Settings.Now.Stops, t.Key, Playable.Music, At, Long); _last = Now; }
    Track? _last;
    /// The part that plays takes seconds to start the first time. Once someone looks at a film it starts already, where nobody sees it, and the film comes at once.
    public void Warm() { if (_file != null || _spot != null || !FloatWindow.CanPlay) return; try { (_file = Make(Way.File)).Navigate(new Uri("about:blank")); } catch (Exception e) when (e is InvalidOperationException or PlatformNotSupportedException or System.Runtime.InteropServices.COMException or DllNotFoundException) { _file = null; } }
    int _unused;
    /// Called every minute. What was made ready but plays nothing takes a lot of memory, so after a while it goes. True when it went: looking at something that plays gets it ready again.
    public bool Rest()
    {
        if (_file == null || _way == Way.File || FloatWindow.Any) { _unused = 0; return false; } if (++_unused < 10) return false; _unused = 0;
        Children.Remove(_file); _file = null; if (_frame is { } old) { Drop(old); _frame = null; } return true;
    }
    /// Another device plays on when the app closes, just as with Spotify itself.
    public void Leave() { KeepStop(); if (_way != Way.Far) Pause(); }

    // ---------- Spotify ----------

    string? _device; List<string> _sent = []; int _place, _ask; bool _begun, _right = true; double _since; string? _was;
    async void Order()
    {
        var (words, songs, at) = Queue.Order(); (_sent, _place) = (songs, at); Expect(); int ask = ++_ask; var (way, there) = (_way, Where); var wrong = await Sets.SpotifyBegin(way == Way.Far ? there!.Id : _device!, words); if (ask != _ask || _way != way) return; if (way == Way.Far) { if (wrong != null) Lose(wrong, true); else Hush(0.5); } else if (wrong != null) Bad(wrong);
    }
    /// From now on only what the page says of the new song counts.
    void Expect() { _begun = false; _since = Clock; _was = Now?.Live == true ? null : Inside?.Uri ?? _heard; if (_was == null && _way == Way.Spotify) Run(_spot, "s.id=''"); Inside = null; At = 0; Long = Now?.Length ?? 0; Waiting = true; Still = false; _right = true; Told(); }
    string? _heard;
    /// Spotify was given some songs at once. When another one comes next than it has, it has to stop after this one.
    void Look()
    {
        if (_way is Way.Spotify or Way.Far && _begun && Now is { IsWhole: false }) { int to = Queue.Next(true); bool right = _place + 1 >= _sent.Count || to >= 0 && Queue.Songs[to].Uri == _sent[_place + 1] && to != Queue.At; if (right != _right) { _right = right; if (_way == Way.Spotify) Run(_spot, right ? "last(false)" : "last(true)"); } } Told();
    }
    public void Repeat(MusicQueue.Repeat again) { Queue.Again = again; Look(); }

    async void HearSpotify(string word, string rest)
    {
        switch (word)
        {
            case "token": if (await Sets.SpotifyPass() is { } pass && System.Text.RegularExpressions.Regex.IsMatch(pass, @"^[\w.~+/=-]+$")) Run(_spot, "give('" + pass + "')"); else Bad("authentication"); break;
            case "ready": bool first = _device == null; _device = rest; Sound(Settings.Now.Loud); if (first && _way == Way.Spotify) { if (_back is { } plays) { _back = null; Here(plays); } else Order(); } break;
            case "odd": if (Now?.Live != true && _device != null && Clock - _odd > 20) { _odd = Clock; await Sets.SpotifyPlain(_device); } break;
            case "away": Soon(); break;
            case "ended": if (_way == Way.Spotify && _begun) Over(); break;
            case "bad": if (rest == "click") Run(_spot, "m.play()"); else if (rest == "playback") { if (_way == Way.Spotify) Fail("playback"); } else if (_way == Way.Spotify || rest is "account" or "initialization" or "authentication") Bad(rest); break;
            case "song" when SpotifyPlayer.Read(rest) is { } song: _heard = song.Uri; Heard(song); break;
        }
    }
    double _odd;
    void Heard(SpotifyPlayer.Song song)
    {
        if (_way is not (Way.Spotify or Way.Far) || Now is not { } t) return;
        if (t.IsWhole) { if (!_begun && song.Uri == _was && Clock - _since < 2.5) return; _begun = true; Inside = song; if (t.Live) t.Become(song); Told(); return; }
        if (_place < _sent.Count && song.Uri == _sent[_place]) { bool began = _begun; _begun = true; if (t.By == "") t.By = song.By; if (t.Pictures.Count == 0 && song.Art != "") t.Pictures = [song.Art]; if (Inside != null) { Inside = null; Told(); } if (!began) { _right = true; Look(); } return; }
        // Spotify went on by itself to the next song it has.
        if (!_begun) { if (Clock - _since > (_way == Way.Far ? 3 : 8)) _begun = true; return; } int i = _sent.IndexOf(song.Uri, Math.Min(_place + 1, _sent.Count)); if (i < 0) { if (_way == Way.Far) { Inside = song; Told(); } return; } Inside = null; if (!_right) { Over(); return; }
        Queue.Go(Queue.At + i - _place); _place = i; At = 0; Long = Now?.Length ?? 0; _begun = true; if (Now is { Pictures.Count: 0 } n && song.Art != "") n.Pictures = [song.Art]; Look();
    }
    void Bad(string why) { if (Now is not { } t) return; if (why is not ("playback" or "load" or "gone")) Forget(); Halt(); Wrong?.Invoke(why, t); }
    /// The next song starts Spotify's player anew, for instance after signing in again.
    public void Forget() { if (_spot is { } s) { Run(s, "bye()"); Children.Remove(s); } _spot = null; _device = null; _begun = false; _sent = []; if (_way == Way.Spotify) { _way = Way.None; Still = true; Waiting = false; Inside = null; Told(); } }

    // ---------- pages ----------

    static void Drop(string file) { try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    static async void Run(NativeWebView? web, string script) { if (web is { } w) try { await w.InvokeScript(script + ";0"); } catch (Exception) { /* A page that is still on its way takes no orders; it is told what it needs when it is there. */ } }

    /// Where a page that has to be seen lies now, or null when it cannot be seen. It plays on either way.
    public void Put(Rect? at)
    {
        if (_page is not { } p) return; var r = at ?? new Rect(0, 0, 1, 1); if (Math.Abs(GetLeft(p) - r.X) < 0.5 && Math.Abs(GetTop(p) - r.Y) < 0.5 && Math.Abs(p.Width - r.Width) < 0.5 && Math.Abs(p.Height - r.Height) < 0.5) return; SetLeft(p, r.X); SetTop(p, r.Y); p.Width = r.Width; p.Height = r.Height;
    }
    [DllImport("user32.dll")] static extern int SetWindowRgn(nint window, nint shape, bool draw);
    [DllImport("gdi32.dll")] static extern nint CreateRectRgn(int x, int y, int right, int bottom);
    [DllImport("gdi32.dll")] static extern nint CreateRoundRectRgn(int x, int y, int right, int bottom, int w, int h);
    /// A page that only plays has nothing to show, and one that is seen has soft corners.
    void Cut(NativeWebView web)
    {
        if (!OperatingSystem.IsWindows() || web.TryGetPlatformHandle() is not { Handle: not 0 } h) return; double s = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1; int w = (int)Math.Round(web.Bounds.Width * s), t = (int)Math.Round(web.Bounds.Height * s), d = (int)Math.Round(16 * s);
        SetWindowRgn(h.Handle, w < 50 || t < 50 ? CreateRectRgn(0, 0, 0, 0) : CreateRoundRectRgn(0, 0, w + 1, t + 1, d, d), true);
    }
}
