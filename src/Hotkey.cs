using System.Runtime.InteropServices;

namespace IdeasBoard;

/// A key that works in every app while the board is running. Windows only.
public static class Hotkey
{
    public static readonly (string Name, uint Mods, uint Key)[] Keys = [("Off", 0, 0), ("Ctrl+Shift+Space", 6, 0x20), ("Alt+Shift+N", 5, 0x4E), ("Ctrl+Shift+F12", 6, 0x7B)];

    [StructLayout(LayoutKind.Sequential)] struct Msg { public nint Window; public uint Id; public nint W, L; public uint Time; public int X, Y; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(nint window, int id, uint mods, uint key);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateWindowExW(uint ex, string kind, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint app, nint data);
    [DllImport("user32.dll")] static extern int GetMessageW(out Msg m, nint window, uint from, uint to);
    [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint thread, uint id, nint w, nint l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint window);
    static uint _thread; static nint _window;   // a window that is never seen; it only receives the key
     static Thread? _waits;

    /// Listens for another key, or for none. False when Windows or another app already uses it.
    public static bool Listen(int which, Action pressed)
    {
        if (!OperatingSystem.IsWindows()) return true;
        if (_waits != null) { PostThreadMessageW(_thread, 0x0012, 0, 0); _waits.Join(500); _waits = null; }   // the key is given back when its thread ends
        if (which <= 0 || which >= Keys.Length) return true;
        bool ok = false; using var ready = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            _thread = GetCurrentThreadId(); _window = CreateWindowExW(0, "Static", "", 0, 0, 0, 0, 0, -3, 0, 0, 0); ok = RegisterHotKey(_window, 1, Keys[which].Mods | 0x4000, Keys[which].Key); ready.Set();   // 0x4000: once, however long it is held
            if (ok) while (GetMessageW(out var m, 0, 0, 0) > 0) if (m.Id == 0x0312) pressed();
        }) { IsBackground = true, Name = "Hotkey" };
        t.Start(); ready.Wait(2000); if (ok) _waits = t; return ok;
    }
}
