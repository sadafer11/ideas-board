using System.Globalization;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// What a floating window can show: the page or file, its kind, and a good size for it.
public sealed record Playable(string Kind, Uri Page, double W, double H, bool IsPage)
{
    public const string Video = "video", Music = "music", Paper = "paper", Picture = "picture";
    /// The name YouTube asks an app to give itself.
    public const string Me = "https://com.ideasboard.app/";

    static readonly string[] Films = [".mp4", ".m4v", ".webm", ".mov", ".mkv", ".ogv"], Songs = [".mp3", ".m4a", ".aac", ".wav", ".flac", ".ogg", ".oga", ".opus"];

    public static bool IsSound(string name) => Songs.Contains(Path.GetExtension(name).ToLowerInvariant()); public static string[] Sounds_ => Songs;
    public static Playable? From(Note n) => n.Kind switch
    {
        ElementKind.Link when n.Url != null => FromUrl(n.Url),
        ElementKind.File when n.FilePath != null => FromFile(n.FilePath) is { } p ? p.Kind == Picture && n.MediaW > 0 && !BoardView.IsIcon(n) ? p with { W = Snug(n).Width, H = Snug(n).Height } : p.Kind == Video && n.MediaW > 0 && n.MediaH > 0 && !BoardView.IsIcon(n) ? p with { W = n.MediaW * Math.Min(640 / n.MediaW, 560 / n.MediaH), H = n.MediaH * Math.Min(640 / n.MediaW, 560 / n.MediaH) } : p : null,
        ElementKind.Image when n.Media != null && Path.Combine(Store.Media, n.Media) is var f => new(Picture, new Uri(f), Snug(n).Width, Snug(n).Height, false),
        _ => null,
    };

    /// A good size for a picture, in its own shape.
    static Avalonia.Size Snug(Note n) { if (n.MediaW <= 0 || n.MediaH <= 0) return new(560, 420); double f = Math.Min(680 / n.MediaW, 560 / n.MediaH); return new(n.MediaW * f, n.MediaH * f); }

    public static Playable? FromFile(string path)
    {
        if (!Path.IsPathFullyQualified(path)) return null; var type = Path.GetExtension(path).ToLowerInvariant();
        var kind = Films.Contains(type) ? Video : Songs.Contains(type) ? Music : type == ".pdf" ? Paper : Pictures.IsPicture(path) ? Picture : null; if (kind == null) return null;
        var (w, h) = kind switch { Video => (640, 400), Music => (420, 400), Paper => (620, 780), _ => (560, 420) };
        return new(kind, new Uri(path), w, h, false);
    }

    public static Playable? FromUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http")) return null;
        var host = u.Host.ToLowerInvariant(); if (host.StartsWith("www.")) host = host[4..]; var parts = u.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries); var ask = Asked(u.Query);
        Playable Page(string kind, string page, double w, double h) => new(kind, new Uri(page), w, h, true);
        switch (host)
        {
            case "youtube.com" or "m.youtube.com" or "music.youtube.com" or "youtu.be" or "youtube-nocookie.com":
                string? id = host == "youtu.be" ? parts.FirstOrDefault() : parts is ["watch"] ? ask.GetValueOrDefault("v") : parts is ["shorts" or "embed" or "live" or "v", var k, ..] ? k : null, list = ask.GetValueOrDefault("list");
                if (list != null && !Regex.IsMatch(list, "^[A-Za-z0-9_-]{10,64}$")) list = null;
                bool one = id != null && Regex.IsMatch(id, "^[A-Za-z0-9_-]{11}$"); if (!one && (list == null || parts is not ["playlist" or "watch"])) return null;
                var extra = (list != null ? "&list=" + list : "") + (one && Start(ask.GetValueOrDefault("t") ?? ask.GetValueOrDefault("start")) is > 0 and var s ? "&start=" + s : "");
                return parts is ["shorts", ..] ? Page(Video, "https://www.youtube-nocookie.com/embed/" + id + "?playsinline=1" + extra, 360, 680) : Page(Video, "https://www.youtube-nocookie.com/embed/" + (one ? id : "videoseries") + "?playsinline=1" + extra, 640, 400);
            case "vimeo.com" or "player.vimeo.com":
                var v = parts.FirstOrDefault(p => Regex.IsMatch(p, "^[0-9]{5,12}$")); if (v == null) return null;
                var hash = Array.IndexOf(parts, v) + 1 < parts.Length && Regex.IsMatch(parts[Array.IndexOf(parts, v) + 1], "^[0-9a-f]{8,12}$") ? parts[Array.IndexOf(parts, v) + 1] : null;
                return Page(Video, "https://player.vimeo.com/video/" + v + (hash != null ? "?h=" + hash : ""), 640, 400);
            case "open.spotify.com":
                if (parts.Length > 0 && parts[0].StartsWith("intl-")) parts = parts[1..]; if (parts is not [("track" or "album" or "playlist" or "artist" or "episode" or "show") and var sort, var key, ..] || !Regex.IsMatch(key, "^[A-Za-z0-9]{22}$")) return null;
                return Page(Music, $"https://open.spotify.com/embed/{sort}/{key}", 420, sort is "track" or "episode" ? 272 : 492);
            case "soundcloud.com":
                if (parts.Length < 2 || parts[0] is "search" or "discover" or "you" or "stream") return null;
                return Page(Music, "https://w.soundcloud.com/player/?visual=true&url=" + Uri.EscapeDataString("https://soundcloud.com/" + string.Join('/', parts)), 480, 420);
            default: return null;
        }
    }

    static Dictionary<string, string> Asked(string query)
    {
        var all = new Dictionary<string, string>(); foreach (var p in query.TrimStart('?').Split('&')) { int i = p.IndexOf('='); if (i > 0) all.TryAdd(p[..i], Uri.UnescapeDataString(p[(i + 1)..])); } return all;
    }

    /// 90, 90s or 1h2m3s, in seconds.
    static int? Start(string? t)
    {
        if (t == null || Regex.Match(t, "^(?:([0-9]{1,2})h)?(?:([0-9]{1,3})m)?(?:([0-9]{1,6})s?)?$") is not { Success: true } m) return null;
        int Of(int i) => m.Groups[i].Success ? int.Parse(m.Groups[i].Value) : 0; return Of(1) * 3600 + Of(2) * 60 + Of(3);
    }

    /// The page as it opens: a video starts by itself when nothing else is playing.
    public Uri Opens(bool plays, double from = 0)
    {
        if (!IsPage || Kind != Video) return Page; var page = Page.AbsoluteUri; int at = (int)from;
        if (at > 0 && Page.Host == "www.youtube-nocookie.com") page = Regex.Replace(page, "&start=[0-9]+", "") + "&start=" + at;
        if (plays) page += (page.Contains('?') ? "&" : "?") + "autoplay=1"; if (at > 0 && Page.Host == "player.vimeo.com") page += "#t=" + at + "s"; return new Uri(page);
    }

    /// Asks a page from elsewhere how far its video is, and how long. It says nothing during an advert.
    public const string HowFar = "(()=>{const v=document.querySelector('video');return v&&isFinite(v.duration)&&!document.querySelector('.ad-showing')?Math.round(v.currentTime)+' '+Math.round(v.duration):''})()";
    /// Only looks: 1 when there is no button, link, slider or menu of the page at this place.
    public static string Free(double x, double y) => FormattableString.Invariant($"(()=>{{const e=document.elementFromPoint({x:0},{y:0}),v=document.querySelector('video'),c=e&&e.closest('button,a[href],input,select,textarea,iframe,[role=button],[role=slider],[role=menu],[role=dialog],[role=link],[draggable=true],[class*=progress],[class*=volume],[class*=chrome-bottom],[class*=controls],[class*=settings],[class*=-ad-]');return c&&!(v&&c.contains(v))?'0':'1'}})()");
    public const string Running = "(()=>{const v=document.querySelector('video');return v&&!v.paused?'1':''})()";
    public static (double At, double Long)? Far(string? said)
    {
        var m = Regex.Match(said ?? "", "^\"?([0-9]{1,7}) ([0-9]{1,7})\"?$"); return m.Success ? (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) : null;
    }

    /// Keeps where one stopped, for a video or for something long to listen to. Hardly begun or as good as over starts anew.
    public static void Keep(Dictionary<string, double[]> stops, string key, string kind, double at, double length)
    {
        if (length < (kind == Music ? 600 : 60)) return; if (at < 15 || at > length - Math.Max(10, length * 0.04)) { stops.Remove(key); return; }
        stops[key] = [Math.Floor(at), DateTimeOffset.UtcNow.ToUnixTimeSeconds()]; while (stops.Count > 300) stops.Remove(stops.MinBy(s => s.Value is [_, var when, ..] ? when : 0).Key);
    }
    public static double From(Dictionary<string, double[]> stops, string key) => stops.GetValueOrDefault(key) is [> 0 and < 1e7 and var at, ..] ? at : 0;

    /// Pages that may take the window over. Everything else opens in the person's own browser.
    public bool Stays(Uri to) => to.Scheme == "about" || (IsPage ? to.Scheme == "https" && (to.Host == Page.Host || Page.Host == "open.spotify.com" && to.Host == "accounts.spotify.com") : to.IsFile);

    /// A small page of our own around a film or song from this PC. The buttons for it are the app's.
    public string Frame(string title, bool plays, double volume, double from = 0)
    {
        static string Safe(string s) => System.Net.WebUtility.HtmlEncode(s); var tag = Kind == Video ? "video" : "audio";
        return "<!doctype html><meta charset=utf-8><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; media-src file:; style-src 'unsafe-inline'; script-src 'unsafe-inline'\"><title>" + Safe(title) + "</title><style>html,body{height:100%;margin:0;background:#000;overflow:hidden}video{width:100%;height:100%;display:block}</style>"
            + "<" + tag + " id=m" + (plays ? " autoplay" : "") + " src=\"" + Safe(Page.AbsoluteUri) + "\"></" + tag + "><script>m.volume=" + Settings.Strength(volume).ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture) + ";const from=" + ((int)from).ToString(System.Globalization.CultureInfo.InvariantCulture) + """
            ;const say=t=>invokeCSharpAction(t),now=()=>say('at '+m.currentTime+' '+(isFinite(m.duration)?m.duration:0)+' '+(m.paused?1:0));
            m.onerror=()=>say('cannot');m.onended=()=>say('ended');m.onloadedmetadata=()=>{if(from>0&&from<m.duration)m.currentTime=from;say('size '+(m.videoWidth||0)+' '+(m.videoHeight||0));now()};for(const e of ['timeupdate','play','pause','ended','seeked'])m.addEventListener(e,now);
            // The keys for music on a keyboard reach the song before and the next one too.
            if(m.tagName==='AUDIO'&&navigator.mediaSession)try{navigator.mediaSession.setActionHandler('nexttrack',()=>say('next'));navigator.mediaSession.setActionHandler('previoustrack',()=>say('before'))}catch{}
            const flip=()=>{m.paused?m.play():m.pause()},go=t=>{m.currentTime=Math.max(0,Math.min(t,m.duration||0))};
            let x=0,y=0,down=0,gone=0,rest=0;m.onpointerdown=e=>{down=e.button===0;gone=0;x=e.clientX;y=e.clientY};m.onpointermove=e=>{if(down&&Math.abs(e.clientX-x)+Math.abs(e.clientY-y)>4){down=0;gone=1;say('drag')}};m.onpointerup=()=>{down=0};
            addEventListener('mousemove',()=>{document.body.style.cursor='';clearTimeout(rest);rest=setTimeout(()=>{document.body.style.cursor='none'},2200)});
            m.onclick=e=>{if(!gone&&e.detail===1)flip()};m.ondblclick=()=>{flip();say('grow')};
            addEventListener('keydown',e=>{const k=e.key;if(k===' '||k==='k')flip();else if(k==='ArrowLeft')go(m.currentTime-10);else if(k==='ArrowRight')go(m.currentTime+10);else if(k==='Escape')say('close');else return;e.preventDefault()});</script>
            """;
    }

    /// What the page says about itself: a word, and the numbers after it.
    public static (string Word, double[] Numbers)? Heard(string? body)
    {
        if (body == null || body.Length > 200) return null; var parts = body.Split(' '); var numbers = new double[parts.Length - 1];
        for (int i = 1; i < parts.Length; i++) if (!double.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out numbers[i - 1]) || !double.IsFinite(numbers[i - 1]) || numbers[i - 1] < 0) return null;
        return (parts[0], numbers) is var h && (h.Item1, numbers.Length) is ("at", 3) or ("size", 2) or ("cannot" or "grow" or "close" or "drag" or "ended" or "next" or "before", 0) ? h : null;
    }

    /// 75 as 1:15, and 3700 as 1:01:40.
    /// The speeds of a film, in the order the button goes through them.
    public static readonly double[] Speeds = [1, 1.25, 1.5, 2, 0.5, 0.75];
    public static double NextSpeed(double now) => Speeds[(Array.IndexOf(Speeds, now) + 1) % Speeds.Length];
    public static string SpeedWord(double v) => v.ToString("0.##", CultureInfo.InvariantCulture) + "×";
    public static string Clock(double seconds) { var t = TimeSpan.FromSeconds(Math.Clamp(seconds, 0, 359999)); return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}"; }
}
