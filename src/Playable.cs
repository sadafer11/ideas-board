using System.Globalization;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// What a floating window can show: the page or file, its kind, and a good size for it.
public sealed record Playable(string Kind, Uri Page, double W, double H, bool IsPage)
{
    public const string Video = "video", Music = "music", Paper = "paper", Picture = "picture";
    /// What the app reads by itself, without the browser part of Windows.
    public const string Text = "text", Code = "code", Word = "word", Sheet = "sheet", Slides = "slides", Zip = "zip", Solid = "solid";
    static readonly Dictionary<string, string[]> Readers = new()
    {
        [Text] = [".txt", ".text", ".md", ".markdown", ".log"], [Word] = [".docx", ".docm", ".dotx"], [Sheet] = [".xlsx", ".xlsm", ".csv", ".tsv"], [Slides] = [".pptx", ".pptm", ".ppsx"], [Zip] = [".zip"], [Solid] = [".stl", ".glb", ".obj"], [Code] = Tongue.Types,
    };
    public static string? OfType(string type) { type = type.ToLowerInvariant(); foreach (var (kind, all) in Readers) if (all.Contains(type)) return kind; return null; }
    public bool Reads => Readers.ContainsKey(Kind);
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
        var kind = Films.Contains(type) ? Video : Songs.Contains(type) ? Music : type == ".pdf" ? Paper : Pictures.IsPicture(path) ? Picture : OfType(type); if (kind == null) return null;
        var (w, h) = kind switch { Video => (640, 400), Music => (420, 400), Paper or Word => (620, 780), Text => (600, 700), Code or Sheet => (820, 640), Slides => (760, 640), Zip => (520, 560), Solid => (640, 560), _ => (560, 420) };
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
    /// What takes more than half of the page is no button: some players lay their controls in a layer over all of it.
    /// Only looks: 1 when there is no button, link, slider or menu of the page at this place.
    public static string Free(double x, double y) => FormattableString.Invariant($"(()=>{{const e=document.elementFromPoint({x:0},{y:0}),v=document.querySelector('video'),c=e&&e.closest('button,a[href],input,select,textarea,iframe,[role=button],[role=slider],[role=menu],[role=dialog],[role=link],[draggable=true],[class*=progress],[class*=volume],[class*=chrome-bottom],[class*=controls],[class*=settings],[class*=-ad-]');const r=c&&c.getBoundingClientRect();return c&&!(v&&c.contains(v))&&r.width*r.height<innerWidth*innerHeight/2?'0':'1'}})()");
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
        return "<!doctype html><meta charset=utf-8><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; media-src file:; style-src 'unsafe-inline'; script-src 'unsafe-inline'\"><title>" + Safe(title) + "</title><style>html,body{height:100%;margin:0;background:#000;overflow:hidden}video{width:100%;height:100%;display:block}#g i{position:absolute;pointer-events:none;opacity:0;transition:opacity .24s ease-in-out}#g.on i{opacity:1;transition-duration:.18s}</style>"
            + "<" + tag + " id=m" + (plays ? " autoplay" : "") + " src=\"" + Safe(Page.AbsoluteUri) + "\"></" + tag + "><div id=g></div><script>m.volume=" + Settings.Strength(volume).ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture) + ";const from=" + ((int)from).ToString(System.Globalization.CultureInfo.InvariantCulture) + """
            ;const say=t=>invokeCSharpAction(t),now=()=>say('at '+m.currentTime+' '+(isFinite(m.duration)?m.duration:0)+' '+(m.paused?1:0));
            m.onerror=()=>say('cannot');m.onended=()=>say('ended');m.onloadedmetadata=()=>{if(from>0&&from<m.duration)m.currentTime=from;say('size '+(m.videoWidth||0)+' '+(m.videoHeight||0));now()};for(const e of ['timeupdate','play','pause','ended','seeked'])m.addEventListener(e,now);
            // The keys for music on a keyboard reach the song before and the next one too.
            if(m.tagName==='AUDIO'&&navigator.mediaSession)try{navigator.mediaSession.setActionHandler('nexttrack',()=>say('next'));navigator.mediaSession.setActionHandler('previoustrack',()=>say('before'))}catch{}
            const flip=()=>{m.paused?m.play():m.pause()},go=t=>{m.currentTime=Math.max(0,Math.min(t,m.duration||0))};
            // Out of focus behind the app's buttons: places in hundredths of the page and how round they are, whether they show, how far out of focus, and for dark glass or light.
            const glass=(all,on,far,dark)=>{const look='blur('+far+'px) '+(dark?'brightness(.58) saturate(1.25)':'contrast(.7) brightness(1.25)');while(g.children.length>all.length)g.lastChild.remove();all.forEach((a,i)=>{const e=g.children[i]||g.appendChild(document.createElement('i')),s=e.style;s.left=a[0]+'%';s.top=a[1]+'%';s.width=a[2]+'%';s.height=a[3]+'%';s.borderRadius=a[4]+'px';s.webkitBackdropFilter=s.backdropFilter=look});g.className=on?'on':''};
            let x=0,y=0,down=0,gone=0,rest=0;m.onpointerdown=e=>{down=e.button===0;gone=0;x=e.clientX;y=e.clientY};m.onpointermove=e=>{if(down&&Math.abs(e.clientX-x)+Math.abs(e.clientY-y)>4){down=0;gone=1;say('drag')}};m.onpointerup=()=>{down=0};
            addEventListener('mousemove',()=>{document.body.style.cursor='';clearTimeout(rest);rest=setTimeout(()=>{document.body.style.cursor='none'},2200)});
            m.onclick=e=>{if(!gone&&e.detail===1)flip()};m.ondblclick=()=>{flip();say('grow')};
            addEventListener('keydown',e=>{const k=e.key;if(k===' '||k==='k')flip();else if(k==='ArrowLeft')go(m.currentTime-10);else if(k==='ArrowRight')go(m.currentTime+10);else if(k==='Escape')say('close');else return;e.preventDefault()});</script>
            """;
    }

    /// A video of YouTube, which plays below the app's own buttons. Nothing lies on its picture.
    public bool Tube => IsPage && Page.Host == "www.youtube-nocookie.com";
    public bool Many => Tube && Page.Query.Contains("list=");
    /// A small page of our own with YouTube's player in it, without YouTube's buttons. It is told what to do the way YouTube describes for apps.
    /// For the app it is used just like the page around a film from this PC.
    public string TubeFrame(string title, bool plays, double volume, bool words, double from = 0, int sharp = 0)
    {
        static string S(string s) => System.Text.Json.JsonSerializer.Serialize(s); var ask = Asked(Page.Query); var id = Page.AbsolutePath.Split('/').Last(); string? list = ask.GetValueOrDefault("list");
        double shape = H <= W ? 16 / 9.0 : W / (double)H; static string F(double v) => v.ToString("0.####", CultureInfo.InvariantCulture); int start = from > 0 ? (int)from : int.TryParse(ask.GetValueOrDefault("start"), out int t) ? t : 0;
        return "<!doctype html><meta charset=utf-8><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline' https://www.youtube.com; frame-src https://www.youtube-nocookie.com\"><title>" + System.Net.WebUtility.HtmlEncode(title)
            + "</title><style>html,body{height:100%;margin:0;background:#000;overflow:hidden}iframe{position:fixed;left:50%;top:50%;transform:translate(-50%,-50%);width:min(100vw," + F(shape * 100) + "vh);height:min(100vh," + F(100 / shape) + "vw);border:0}#w{position:fixed;inset:0;pointer-events:none;display:none;backdrop-filter:blur(75px) brightness(1.3) saturate(1.15)}#w.lit{display:block}</style><div id=p></div><div id=w></div><script>const wish={" + (id == "videoseries" ? "" : "videoId:" + S(id) + ",") + "playerVars:{controls:0,playsinline:1,fs:0" + (plays ? ",autoplay:1" : "") + (words ? ",cc_load_policy:1" : "") + (start > 0 ? ",start:" + start.ToString(CultureInfo.InvariantCulture) : "") + (list != null ? ",listType:'playlist',list:" + S(list) : "") + "}},shape=" + F(shape) + ",wanted=" + sharp + ",loud=" + Loudness(volume).ToString(CultureInfo.InvariantCulture) + """
            ;const say=t=>invokeCSharpAction(t);let y=null,state=-1,last='',again=false,rate=1,sound=loud,turn=0,quality='';
            const m={get currentTime(){return y&&y.getCurrentTime()||0},get duration(){return y&&y.getDuration()||0},get paused(){return state!==1&&state!==3},play(){y&&y.playVideo()},pause(){y&&y.pauseVideo()},
              set volume(v){sound=v>0?Math.max(1,Math.round(v*100)):0;if(y){y.setVolume(sound);if(sound)y.unMute()}},set playbackRate(v){rate=v;y&&y.setPlaybackRate(v)},set loop(v){again=v;y&&y.setLoop(v)}};
            const now=()=>{const t='at '+m.currentTime+' '+m.duration+' '+(m.paused?1:0);if(y&&t!==last)say(last=t)},flip=()=>{m.paused?m.play():m.pause()},go=t=>{y&&y.seekTo(Math.max(0,Math.min(t,m.duration||0)),true);now()},before=()=>y&&y.previousVideo(),after=()=>y&&y.nextVideo();
            // The player starts again at the same place, for what it takes only then.
            const anew=()=>{const v=wish.playerVars,at=Math.floor(m.currentTime),n=v.list?y.getPlaylistIndex():0;v.autoplay=m.paused?0:1;if(cc)v.cc_load_policy=1;else delete v.cc_load_policy;v.start=at;y.destroy();y=null;state=-1;told='';turn=n>0?{list:v.list,listType:'playlist',index:n,startSeconds:at}:0;onYouTubeIframeAPIReady()};
            // YouTube remembers by itself whether subtitles were on, so leaving the wish out does not turn them off: the player has to be told. mine: the language to come back to.
            let cc=!!wish.playerVars.cc_load_policy,told='',tried='',mine=null;
            const one=()=>{const d=y&&y.getVideoData&&y.getVideoData();return d&&d.video_id||'?'},opt=k=>y&&y.getOption&&y.getOption('captions',k),all=()=>opt('tracklist')||[],cur=()=>{const t=opt('track');return t&&t.languageCode?t:null};
            const put=()=>{if(!cc){y.setOption('captions','track',{});return true}const l=all(),me=(navigator.language||'').split('-')[0];mine=mine||l.find(t=>t.languageCode.split('-')[0]===me)||l[0];if(!mine)return false;y.setOption('captions','track',mine);return true};
            const words=on=>{cc=on;if(!y||put())return;if(tried===one())say('subs 0');else{tried=one();anew()}};
            const heard=()=>{if(!y||told===one())return;if(!all().length&&!cur())return;told=one();mine=cur();say('subs 1');put()};
            // No app may choose how sharp the film is: YouTube goes by how large its player is. So the player is laid out as large as that takes, and drawn in the size of the window. 0: as large as it looks.
            const sharper=q=>{if(q===sharp)return;sharp=q;place();if(y)anew()},names={highres:4320,hd2160:2160,hd1440:1440,hd1080:1080,hd720:720,large:480,medium:360,small:240,tiny:144};
            const seen=()=>{if(!y||!y.getPlaybackQuality)return;const all=(y.getAvailableQualityLevels()||[]).map(n=>names[n]||0),t='sharp '+(state===1||state===2?names[y.getPlaybackQuality()]||0:0)+' '+Math.max(0,...all);if(t!==quality)say(quality=t)};
            // The picture gets smaller to leave these parts of the page free, and large again a moment after the buttons began to go. It is only scaled, so the player lays nothing out anew.
            let free=[0,0,0,0],sharp=wanted,came=false,whole=0,dark=0,weak=false;const place=()=>room(...free,0),room=(l,t,r,b,slow,all=whole)=>{free=[l,t,r,b];whole=all;const f=document.getElementById('p');if(!f)return;const short=sharp/devicePixelRatio,laid=sharp?short*Math.max(1,shape):0,calm=!slow||matchMedia('(prefers-reduced-motion:reduce)').matches,wide=Math.min(innerWidth,innerHeight*shape),k=Math.min(1,(1-l-r)*innerWidth/wide,(1-t-b)*innerHeight*shape/wide);
              if(laid){f.style.width=laid+'px';f.style.height=laid/shape+'px'}else f.style.width=f.style.height='';
              f.style.transition='transform '+(calm?'0s':'.36s')+' cubic-bezier(.25,.7,.2,1) '+(calm||l+t+r+b>0?'0s':'.12s');f.style.transform='translate(-50%,-50%) translate('+(l-r)*50+'vw,'+(t-b)*50+'vh) scale('+k*(laid?wide/laid:1)+')';const on=whole&&!weak&&(k<.999||innerWidth-wide>2||innerHeight-wide/shape>2),x0=50+(l-r)*50-k*wide/innerWidth*50,x1=x0+k*wide/innerWidth*100,y0=50+(t-b)*50-k*wide/shape/innerHeight*50,y1=y0+k*wide/shape/innerHeight*100;
              // On the whole screen the room around the film takes its colors: what is there, far out of focus. Where the film is there is a hole, so nothing lies on it. The graphics card does that, and only while there is any room.
              clearTimeout(dark);if(on&&!w.className){w.style.transition='none';w.style.clipPath=hole(50-wide/innerWidth*50,50-wide/shape/innerHeight*50,50+wide/innerWidth*50,50+wide/shape/innerHeight*50);w.className='lit';w.offsetWidth;easy()}
              w.style.transition=f.style.transition.replace('transform','clip-path');w.style.clipPath=hole(x0,y0,x1,y1);if(!on)dark=setTimeout(()=>{w.className=''},calm?0:600)},
              // A PC that gets slow with it goes without: half of these frames took longer than a film has time for.
              easy=()=>{const all=[];let was=0;const next=t=>{if(w.className!=='lit')return;if(was)all.push(t-was);was=t;if(all.length<50)requestAnimationFrame(next);else if(all.sort((a,b)=>a-b)[25]>45){weak=true;place()}};requestAnimationFrame(next)},
              hole=(a,b,c,d)=>'polygon(evenodd,0 0,100% 0,100% 100%,0 100%,0 0,'+[[a,b],[c,b],[c,d],[a,d],[a,b]].map(q=>q.map(v=>v.toFixed(3)+'%').join(' ')).join(',')+')';
            addEventListener('resize',place);
            setInterval(()=>{now();seen()},250);
            function onYouTubeIframeAPIReady(){new YT.Player('p',Object.assign({host:'https://www.youtube-nocookie.com',width:'100%',height:'100%',events:{
              onReady:e=>{y=e.target;came=true;y.setVolume(sound);if(again)y.setLoop(true);if(turn){const t=turn;turn=0;wish.playerVars.autoplay?y.loadPlaylist(t):y.cuePlaylist(t)}place();say('size 0 0');now()},
              onStateChange:e=>{state=e.data;if(state===1&&y&&y.getPlaybackRate()!==rate)y.setPlaybackRate(rate);if(state===0&&again&&!wish.playerVars.list){y.seekTo(0,true);y.playVideo()}now()},
              onApiChange:heard,
              onError:e=>{if(e.data===153)say('plain')}}},wish));place()}
            setTimeout(()=>{if(!came)say('plain')},12000);</script><script src="https://www.youtube.com/iframe_api" onerror="say('plain')"></script>
            """;
    }
    /// YouTube takes whole numbers up to 100, and hears nothing below 1.
    public static int Loudness(double slider) => slider <= 0 ? 0 : Math.Max(1, (int)Math.Round(Settings.Strength(slider) * 100));

    /// What the page says about itself: a word, and the numbers after it.
    public static (string Word, double[] Numbers)? Heard(string? body)
    {
        if (body == null || body.Length > 200) return null; var parts = body.Split(' '); var numbers = new double[parts.Length - 1];
        for (int i = 1; i < parts.Length; i++) if (!double.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out numbers[i - 1]) || !double.IsFinite(numbers[i - 1]) || numbers[i - 1] < 0) return null;
        return (parts[0], numbers) is var h && (h.Item1, numbers.Length) is ("at", 3) or ("size" or "sharp", 2) or ("subs", 1) or ("cannot" or "plain" or "grow" or "close" or "drag" or "ended" or "next" or "before", 0) ? h : null;
    }

    /// 75 as 1:15, and 3700 as 1:01:40.
    /// The speeds of a film, in the order the button goes through them.
    public static readonly double[] Speeds = [1, 1.25, 1.5, 2, 0.5, 0.75];
    public static double NextSpeed(double now) => Speeds[(Array.IndexOf(Speeds, now) + 1) % Speeds.Length];
    /// How sharp a film of YouTube should be, in lines of its picture, in the order the button goes through them. 0: YouTube chooses.
    public static readonly int[] Sharps = [0, 1080, 1440, 2160, 480, 720];
    /// most: what this film has, or 0 when that is not known yet.
    public static int NextSharp(int now, int most) { int i = Array.IndexOf(Sharps, now); do i = (i + 1) % Sharps.Length; while (most > 0 && Sharps[i] > most); return Sharps[i]; }
    public static string SharpWord(int lines) => lines == 0 ? "Auto" : lines == 2160 ? "4K" : lines.ToString(CultureInfo.InvariantCulture);
    public static string SharpTip(int wish, int now, int most) { string P(int v) => v == 2160 ? "4K" : v + "p"; return (wish == 0 ? "Quality: YouTube chooses" : most > 0 && wish > most ? "Quality: this video goes up to " + P(most) : "Quality: " + P(wish)) + (now > 0 ? ", now " + P(now) : ""); }
    public static string SpeedWord(double v) => v.ToString("0.##", CultureInfo.InvariantCulture) + "×";
    public static string Clock(double seconds) { var t = TimeSpan.FromSeconds(Math.Clamp(seconds, 0, 359999)); return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}"; }
}
