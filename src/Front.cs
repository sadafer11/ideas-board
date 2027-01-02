using System.Runtime.InteropServices;

namespace IdeasBoard;

/// Bringing the window that is open to the front, when the app is started a second time.
public static class Front
{
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint window);
}

/// Up to the version before 0.32 a button in the browser could send pages to the app. What Windows was told about it goes away again.
public static class BrowserButton
{
    public static void Remove()
    {
        try { if (OperatingSystem.IsWindows()) Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\ideasboard", false); File.Delete(Path.Combine(Store.Folder, "browser button.html")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
    }
}
