using System.Runtime.InteropServices;

namespace IdeasBoard;

/// What to say about the things that are due, once a day.
public static class Reminders
{
    public static readonly int[] Hours = [8, 9, 12, 18];

    /// Null when there is nothing to say now. since: the last day something was said.
    public static (string Title, string Text)? Say(IEnumerable<(string Name, DateOnly On)> open, DateOnly today, DateOnly? since)
    {
        var from = since is { } s && s < today ? s : since == today ? today : today.AddDays(-30);
        var all = open.Where(d => d.On <= today).OrderBy(d => d.On).ToList(); var now = all.Where(d => d.On == today).ToList(); var late = all.Where(d => d.On < today).ToList();
        // Something late is only named again together with something new.
        if (since == today || now.Count == 0 && !late.Any(d => d.On > from)) return null;
        string title = now.Count switch { 0 => late.Count == 1 ? "1 thing is late" : late.Count + " things are late", 1 => "Due today", _ => now.Count + " things are due today" };
        var named = now.Count > 0 ? now : late; const int most = 4;
        var text = string.Join("\n", named.Take(most).Select(d => Cut(d.Name))); if (named.Count > most) text += "\nand " + (named.Count - most) + " more";
        if (now.Count > 0 && late.Count > 0) text += "\n" + (late.Count == 1 ? "1 more is late" : late.Count + " more are late");
        return (title, text);
    }
    static string Cut(string s) { s = s.ReplaceLineEndings(" ").Trim(); return s.Length > 50 ? s[..49] + "…" : s; }

    /// Everything still to do on every board, with its date, and the time when it has one.
    public static List<(string Name, DateOnly On, TimeOnly? At)> Everything(Note root)
    {
        var list = Dues.All(root).Where(d => !d.Done).Select(d => (d.Name, d.On, d.At)).ToList(); list.AddRange(Across.Due().Select(d => (d.Due.Name + " (" + d.Board.Name + ")", d.Due.On, d.Due.At))); return list;
    }
    public static List<(string Name, DateOnly On)> Open(Note root) => Everything(root).Select(d => (d.Name, d.On)).ToList();

    /// What to say about the things whose time came after one moment and up to another.
    public static (string Title, string Text)? SayNow(IEnumerable<(string Name, DateOnly On, TimeOnly? At)> open, DateTime after, DateTime now)
    {
        var all = open.Where(d => d.At != null).Select(d => (Name: Cut(d.Name), At: d.On.ToDateTime(d.At!.Value))).Where(d => d.At > after && d.At <= now).OrderBy(d => d.At).ToList(); if (all.Count == 0) return null;
        string Time(DateTime t) => Dues.Clock(TimeOnly.FromDateTime(t)); bool late(DateTime t) => now - t > TimeSpan.FromMinutes(3);
        if (all.Count == 1) return (all[0].Name, (late(all[0].At) ? "Was due at " : "Now, at ") + Time(all[0].At)); const int most = 4;
        return (all.Count + " things are due", string.Join("\n", all.Take(most).Select(d => Time(d.At) + "  " + d.Name)) + (all.Count > most ? "\nand " + (all.Count - most) + " more" : ""));
    }
}

/// A message from Windows itself, seen over other apps and kept in its notification center for a while.
public static class Toast
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Data
    {
        public int Size; public nint Window; public uint Id, Flags, Callback; public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip; public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info; public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle; public uint InfoFlags; public Guid Item; public nint BalloonIcon;
    }
    [StructLayout(LayoutKind.Sequential)] struct Msg { public nint Window; public uint Id; public nint W, L; public uint Time; public int X, Y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Kind { public uint Style; public nint Proc; public int A, B; public nint App, Icon, Cursor, Brush; public string? Menu; public string Name; }
    delegate nint Proc(nint window, uint id, nint w, nint l);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(uint what, ref Data d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref Kind k);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateWindowExW(uint ex, string kind, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint app, nint data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] static extern nint DefWindowProcW(nint window, uint id, nint w, nint l);
    [DllImport("user32.dll")] static extern int GetMessageW(out Msg m, nint window, uint from, uint to);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Msg m);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] static extern bool PostMessageW(nint window, uint id, nint w, nint l);
    [DllImport("user32.dll")] static extern nint LoadIconW(nint app, nint name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint GetModuleHandleW(string? name);
    const uint Back = 0x8001, Close = 0x0010; static readonly Proc Answer = Answered; static Action? _clicked; static nint _window; static bool _known; static readonly Lock One = new();

    static nint Answered(nint window, uint id, nint w, nint l)
    {
        if (id == Back)
        {
            uint what = (uint)(l & 0xFFFF);   // 0x405 the message was clicked, 0x202 its icon, 0x404 its time was up
            if (what is 0x405 or 0x202) { Front.AllowSetForegroundWindow(-1); _clicked?.Invoke(); }
            if (what is 0x405 or 0x202 or 0x404) PostMessageW(window, Close, 0, 0);
            return 0;
        }
        if (id == 0x0002) { PostQuitMessage(0); return 0; }
        return DefWindowProcW(window, id, w, l);
    }

    static Data Of(nint window) => new() { Size = Marshal.SizeOf<Data>(), Window = window, Id = 7, Tip = "", Info = "", InfoTitle = "" };

    /// False when it cannot be shown; then the app says it in its own window.
    public static bool Show(string title, string text, Action clicked)
    {
        if (!OperatingSystem.IsWindows()) return false;
        Away(); _clicked = clicked; bool ok = false; using var ready = new ManualResetEventSlim();
        new Thread(() =>
        {
            nint window = 0;
            try
            {
                var app = GetModuleHandleW(null);
                if (!_known) { var k = new Kind { Proc = Marshal.GetFunctionPointerForDelegate(Answer), App = app, Name = "IdeasBoardToast" }; _known = RegisterClassW(ref k) != 0; }
                window = CreateWindowExW(0, "IdeasBoardToast", "", 0, 0, 0, 0, 0, 0, 0, app, 0); if (window == 0) return;
                var icon = LoadIconW(app, 32512); if (icon == 0) icon = LoadIconW(0, 32512);
                var d = Of(window); d.Flags = 1 | 2 | 4 | 0x10; d.Callback = Back; d.Icon = icon; d.Tip = "Ideas Board: " + Cut(title, 100); d.InfoTitle = Cut(title, 63); d.Info = Cut(text, 255); d.InfoFlags = 4 | 0x20; d.BalloonIcon = icon;
                ok = Shell_NotifyIconW(0, ref d);
                if (!ok) { DestroyWindow(window); return; }
                lock (One) _window = window; ready.Set();
                while (GetMessageW(out var m, 0, 0, 0) > 0) { if (m.Id == Close && m.Window == window) DestroyWindow(window); else DispatchMessageW(ref m); }
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { ok = false; }
            finally { if (window != 0) { var d = Of(window); Shell_NotifyIconW(2, ref d); } lock (One) if (_window == window) _window = 0; try { ready.Set(); } catch (ObjectDisposedException) { } }
        }) { IsBackground = true, Name = "Toast" }.Start();
        return ready.Wait(3000) && ok;
    }
    /// Takes the message and its icon away.
    public static void Away() { nint w; lock (One) w = _window; if (w != 0) PostMessageW(w, Close, 0, 0); }
    static string Cut(string s, int most) => s.Length <= most ? s : s[..(most - 1)] + "…";
}

/// Starting together with Windows, out of sight.
public static class WithWindows
{
    const string Place = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "IdeasBoard";
    static string Command => "\"" + Environment.ProcessPath + "\" --quiet";
    public static bool On
    {
        get { if (!OperatingSystem.IsWindows()) return false; try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Place); return k?.GetValue(Name) is string; } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return false; } }
    }
    public static bool Set(bool on)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try { using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Place); if (on) k.SetValue(Name, Command); else k.DeleteValue(Name, false); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return false; }
    }
    /// The app may lie somewhere else than when this was turned on.
    public static void Refresh() { if (On) Set(true); }
}
