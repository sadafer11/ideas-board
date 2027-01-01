using System.IO.Pipes;
using System.Text;

namespace IdeasBoard;

/// A page someone sent from their browser: its address, its name, and the words that were marked on it.
public sealed record SentPage(string Url, string Title, string Text);

/// The button in the browser. It is a bookmark that opens an ideasboard: address, and Windows gives that to the app.
/// Any website could open such an address too, so it is only ever shown in quick capture, where the person keeps it or not.
public static class FromBrowser
{
    const string Scheme = "ideasboard", Place = @"Software\Classes\" + Scheme; const int Most = 16000;

    /// The page in a start argument, or null when it is something else.
    public static SentPage? Read(string? arg)
    {
        if (arg == null || arg.Length > Most || !arg.StartsWith(Scheme + ":", StringComparison.OrdinalIgnoreCase)) return null;
        int q = arg.IndexOf('?'); if (q < 0 || arg[(Scheme.Length + 1)..q].Trim('/') != "add") return null; var all = new Dictionary<string, string>();
        foreach (var part in arg[(q + 1)..].Split('&')) { int i = part.IndexOf('='); if (i > 0) all.TryAdd(part[..i], Uri.UnescapeDataString(part[(i + 1)..])); }
        if (Web.Address(all.GetValueOrDefault("url") ?? "") is not { } url || !url.Contains("://")) return null;
        static string Clean(string? s, int most, bool lines) { var t = new string((s ?? "").Replace("\r\n", "\n").Where(c => !char.IsControl(c) || lines && c == '\n').ToArray()).Trim(); return t.Length > most ? t[..(char.IsHighSurrogate(t[most - 1]) ? most - 1 : most)].TrimEnd() + "…" : t; }
        return new(url, Clean(all.GetValueOrDefault("title"), 200, false), Clean(all.GetValueOrDefault("text"), 1500, true));
    }

    /// What the bookmark does.
    public const string Bookmark = "javascript:(()=>{const e=encodeURIComponent;location.href='ideasboard:add?url='+e(location.href)+'&title='+e(document.title.slice(0,200))+'&text='+e(String(getSelection()).slice(0,1200))})()";

    /// A page with the button on it, to drag to the bookmarks bar.
    public static string Page()
    {
        var link = System.Net.WebUtility.HtmlEncode(Bookmark);
        return """
            <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Ideas Board button</title>
            <style>:root{color-scheme:light dark}body{margin:0;min-height:100vh;display:grid;place-items:center;font:17px/1.55 'Segoe UI Variable','Segoe UI',system-ui,sans-serif;background:light-dark(#eef3f9,#14171d);color:light-dark(#17181c,#eceef2)}
            main{max-width:560px;margin:32px;padding:36px 40px;border-radius:26px;background:light-dark(#fff,#1f232b);box-shadow:0 18px 50px -26px #0008}h1{margin:0 0 22px;font-size:28px;line-height:1.2}ol{padding-left:22px;margin:0 0 26px}li{margin:0 0 10px}
            a{display:inline-block;padding:11px 22px;border-radius:22px;background:#6a45dc;color:#fff;font-weight:600;text-decoration:none;cursor:grab}kbd{font:inherit;font-weight:600}p{margin:26px 0 0;opacity:.75;font-size:15px}</style>
            <main><h1>Send pages to your board</h1><ol><li>Press <kbd>Ctrl+Shift+B</kbd> if you don't see your bookmarks bar.</li><li>Drag this button onto that bar.</li><li>On any page, click it there. The first time, your browser asks if it may open Ideas Board: allow it.</li></ol>
            <a href="
            """.TrimEnd() + link + """
            ">To Ideas Board</a><p>Words you select on a page first come along too. The button only does something when you click it, and it reads nothing but the name, the address and the selected words of that page.</p></main>
            <script>document.querySelector('a').addEventListener('click',e=>{e.preventDefault();e.target.nextElementSibling.textContent='Drag the button to your bookmarks bar, then click it there.'})</script></html>
            """;
    }

    /// Tells Windows that this app opens ideasboard: addresses.
    public static bool Set(bool on)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            if (!on) { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(Place, false); return true; }
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Place); k.SetValue("", "URL:Ideas Board"); k.SetValue("URL Protocol", "");
            using var icon = k.CreateSubKey("DefaultIcon"); icon.SetValue("", "\"" + Environment.ProcessPath + "\",0");
            using var open = k.CreateSubKey(@"shell\open\command"); open.SetValue("", "\"" + Environment.ProcessPath + "\" \"%1\""); return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return false; }
    }

    /// Gives the page to the copy of the app that is open.
    public static bool Hand(string pipe, string arg)
    {
        try { using var to = new NamedPipeClientStream(".", pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly); to.Connect(3000); var b = Encoding.UTF8.GetBytes(arg); to.Write(b, 0, b.Length); to.Flush(); return true; }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException) { return false; }
    }

    /// Waits for pages from later starts of the app.
    public static void Listen(string pipe, Action<SentPage> got) => new Thread(() =>
    {
        int bad = 0;
        while (bad < 5) try
        {
            using var from = new NamedPipeServerStream(pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly); from.WaitForConnection();
            var all = new MemoryStream(); var some = new byte[4096]; int n; while (all.Length <= Most * 4 && (n = from.Read(some)) > 0) all.Write(some, 0, n);
            if (Read(Encoding.UTF8.GetString(all.ToArray())) is { } page) got(page); bad = 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { bad++; Thread.Sleep(200); }
    }) { IsBackground = true }.Start();
}
