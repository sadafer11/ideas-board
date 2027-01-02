using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IdeasBoard;

/// Plays whole songs with the person's own Spotify Premium. Spotify only allows that through a script of its own in a web page,
/// so a page that nobody sees runs it, and the window, the cover and all the buttons are the app's.
public static class SpotifyPlayer
{
    /// A Spotify address as the app of Spotify itself knows it, such as spotify:track:…
    public static string? Uri_(string? url)
    {
        var m = Regex.Match(url ?? "", "^https?://open\\.spotify\\.com/(?:intl-[a-zA-Z-]+/)?(track|album|playlist|artist|episode|show)/([A-Za-z0-9]{22})(?:[/?#].*)?$"); return m.Success ? "spotify:" + m.Groups[1].Value + ":" + m.Groups[2].Value : null;
    }

    // ---------- the page ----------

    static TcpListener? _ear; static readonly string Secret = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
    /// The page comes from this PC and only this app knows its address. There is nothing secret in it.
    public static Uri Open()
    {
        if (_ear == null) { var ear = new TcpListener(IPAddress.Loopback, 0); ear.Start(); _ear = ear; _ = Task.Run(() => Serve(ear)); }
        return new Uri($"http://127.0.0.1:{((IPEndPoint)_ear.LocalEndpoint).Port}/{Secret}");
    }
    public static bool IsOwn(Uri to) => to.Scheme == "http" && to.Host == "127.0.0.1" && to.AbsolutePath == "/" + Secret;

    static async Task Serve(TcpListener ear)
    {
        while (true)
        {
            TcpClient caller; try { caller = await ear.AcceptTcpClientAsync(); } catch (Exception e) when (e is SocketException or ObjectDisposedException) { if (_ear == ear) _ear = null; return; }
            _ = Answer(caller, ((IPEndPoint)ear.LocalEndpoint).Port);
        }
    }
    static async Task Answer(TcpClient caller, int port)
    {
        using var c = caller; using var slow = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try
        {
            var line = c.GetStream(); var heard = new StringBuilder(); var bit = new byte[2048];
            while (heard.Length < 16384 && !heard.ToString().Contains("\r\n\r\n")) { int n = await line.ReadAsync(bit, slow.Token); if (n == 0) return; heard.Append(Encoding.ASCII.GetString(bit, 0, n)); }
            var said = heard.ToString().Split("\r\n"); bool ours = said[0].StartsWith("GET /" + Secret + " ", StringComparison.Ordinal) && said.Any(l => l.Equals("Host: 127.0.0.1:" + port, StringComparison.OrdinalIgnoreCase));
            var page = Encoding.UTF8.GetBytes(ours ? Page : "Nothing to see here.");
            await line.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(ours ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {page.Length}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n"), slow.Token); await line.WriteAsync(page, slow.Token);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or SocketException) { }
    }

#if FAKE
    static string Script => Environment.GetEnvironmentVariable("IDEASBOARD_SDK") ?? "https://sdk.scdn.co/spotify-player.js";
#else
    const string Script = "https://sdk.scdn.co/spotify-player.js";
#endif
    /// What this app is called in the list of devices, here and in Spotify itself.
    public const string DeviceName = "Ideas Board";
    /// m, flip and go are named as on the page for the person's own films, so that the same buttons work with both.
    static string Page => """
        <!doctype html><meta charset=utf-8><title>Ideas Board</title><body><script>
        const say=t=>invokeCSharpAction(t),s={at:0,long:0,paused:true,when:0,id:''},far=t=>({title:String(t.name||'').slice(0,160),by:(t.artists||[]).map(a=>a.name).join(', ').slice(0,160)}),wait=[];let p=null,loud=.1,end=false;
        const pos=()=>s.paused?s.at:Math.min(s.long,s.at+Date.now()-s.when),now=()=>{if(s.id)say('at '+pos()/1000+' '+s.long/1000+' '+(s.paused?1:0))};
        // last: what Spotify would play next is not what comes next, so it stops here and the app goes on.
        const last=v=>{end=v},over=()=>{end=false;say('ended')};setInterval(()=>{if(end&&!s.paused&&s.long>0&&s.long-pos()<300){if(p)p.pause();over()}},80);
        const give=t=>{for(const back of wait.splice(0))back(t)};
        const m={get currentTime(){return pos()/1000},get paused(){return s.paused},set volume(v){loud=v;if(p)p.setVolume(v)},play:()=>p&&p.resume(),pause:()=>p&&p.pause()};
        const flip=()=>{if(p)p.togglePlay()},next=()=>{if(p)p.nextTrack()},back=()=>{if(p){if(pos()>4000)go(0);else p.previousTrack()}},bye=()=>{if(p)p.disconnect()};
        const go=t=>{if(!p)return;s.at=Math.max(0,Math.min(t*1000,s.long));s.when=Date.now();p.seek(Math.round(s.at));now()};
        const hear=st=>{
          if(!st){if(!s.paused){s.at=pos();s.paused=true;now()}say('away');return}
          const done=st.paused&&st.position===0&&!s.paused&&s.long>0&&s.long-pos()<2500&&!(st.track_window&&st.track_window.next_tracks.length);if(st.shuffle||st.repeat_mode)say('odd');
          s.at=st.position;s.long=st.duration;s.paused=st.paused;s.when=Date.now();const t=st.track_window&&st.track_window.current_track;if(!t)return;
          const id=t.uri+' '+st.track_window.next_tracks.length;if(id!==s.id){s.id=id;p.setVolume(loud);const art=((t.album&&t.album.images)||[]).slice().sort((a,b)=>(b.width||0)-(a.width||0))[0];
            say('song '+JSON.stringify({uri:String((t.linked_from&&t.linked_from.uri)||t.uri||''),title:String(t.name||'').slice(0,300),by:(t.artists||[]).map(a=>a.name).join(', ').slice(0,300),art:art?art.url:'',next:st.track_window.next_tracks.length>0,later:st.track_window.next_tracks.slice(0,2).map(far)}))}
          now();if(done)over()};
        setInterval(now,500);
        window.onSpotifyWebPlaybackSDKReady=()=>{
          p=new Spotify.Player({name:'Ideas Board',volume:loud,getOAuthToken:back=>{wait.push(back);say('token')}});
          p.addListener('ready',e=>say('ready '+e.device_id));p.addListener('player_state_changed',hear);p.addListener('autoplay_failed',()=>say('bad click'));
          for(const k of ['initialization','authentication','account','playback'])p.addListener(k+'_error',()=>say('bad '+k));
          p.connect().then(ok=>{if(!ok)say('bad start')},()=>say('bad start'))};
        </script><script src="
        """.TrimEnd() + Script + "\" onerror=\"say('bad load')\"></script>";

    public sealed record Song(string Title, string By, string Art, bool Next, string Uri, List<Track> Later);
    /// What the page says that the page of a film does not.
    public static (string Word, string More)? Heard(string? body)
    {
        if (body == null || body.Length > 4000) return null; int i = body.IndexOf(' '); var (word, rest) = i < 0 ? (body, "") : (body[..i], body[(i + 1)..]);
        return word switch { "token" or "odd" or "ended" or "away" when rest == "" => (word, rest), "ready" when Regex.IsMatch(rest, "^[A-Za-z0-9]{10,80}$") => (word, rest), "bad" when Regex.IsMatch(rest, "^[a-z]{3,20}$") => (word, rest), "song" => (word, rest), _ => null };
    }
    public static Song? Read(string json)
    {
        try
        {
            using var d = JsonDocument.Parse(json); var r = d.RootElement; string T(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            var art = T("art"); return new(T("title"), T("by"), Films.IsSpotify(art) ? art : "", r.TryGetProperty("next", out var x) && x.ValueKind == JsonValueKind.True, T("uri") is var u && Regex.IsMatch(u, "^spotify:(track|episode):[A-Za-z0-9]{22}$") ? u : "",
                r.TryGetProperty("later", out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray().Take(2).Where(k => k.ValueKind == JsonValueKind.Object).Select(k => new Track { Title = k.TryGetProperty("title", out var a) ? a.ToString() : "", By = k.TryGetProperty("by", out var b) ? b.ToString() : "" }).ToList() : []);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return null; }
    }

    /// What went wrong, for the person. Free: this account cannot play here at all.
    public static (string Text, bool Free) Words(string wrong) => wrong switch
    {
        "account" => ("Spotify only plays whole songs in other apps with Premium, so this is the preview.", true),
        "authentication" => ("Spotify did not accept the sign-in for playing. Sign in again.", false),
        "initialization" => ("Spotify could not start its player. Windows may lack the Media Feature Pack.", false),
        "load" => ("Spotify's player could not be reached. Check your internet connection.", false),
        "slow" or "start" => ("Spotify's player did not start. On Spotify's page for your app, check that Web Playback SDK is ticked, and try again.", false),
        "gone" => ("Spotify lost the connection to this player. Try again.", false),
        _ => ("Spotify could not play this.", false),
    };
}

/// Other programs on this PC that open addresses of their own kind, such as steam: or spotify:.
public static class OtherApps
{
    public static bool Has(string scheme)
    {
#if FAKE
        if (Environment.GetEnvironmentVariable("IDEASBOARD_APPS") is { } there) return there.Split(',').Contains(scheme);
#endif
        if (!OperatingSystem.IsWindows()) return false;
        try { using var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(scheme + "\\shell\\open\\command"); return k?.GetValue("") is string { Length: > 0 }; }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return false; }
    }

    /// The address that opens a page of Steam in the Steam app: a game of one's own in the library, anything else in its store.
    public static string? InSteam(Note n)
    {
        if (n.Thing is { Of: Sets.Steam } game && int.TryParse(game.Id, out int app)) return "steam://nav/games/details/" + app;
        return Uri.TryCreate(n.Url, UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host is "store.steampowered.com" or "steamcommunity.com" ? "steam://openurl/" + u.AbsoluteUri : null;
    }
}
