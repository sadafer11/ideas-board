using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;

namespace IdeasBoard;

/// Staying around after the window is closed, as an icon next to the clock, so that the daily reminder comes.
public sealed partial class MainWindow
{
    TrayIcon? _tray; bool _quit;

    /// Another start of the app, or the icon next to the clock, asks for the window.
    public void Come()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: null } d) { d.MainWindow = this; d.ShutdownMode = ShutdownMode.OnMainWindowClose; }
        if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate(); if (OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } h) Front.SetForegroundWindow(h.Handle);
    }

    void ShowTray()
    {
        bool on = Settings.Now.StayAround || _quiet && !_opened; if (!on) { if (_tray != null) _tray.IsVisible = false; return; }
        if (_tray == null)
        {
            using var icon = AssetLoader.Open(new Uri("avares://IdeasBoard/Fonts/icon.ico")); var menu = new NativeMenu();
            void Add(string name, Action act) { var i = new NativeMenuItem(name); i.Click += (_, _) => act(); menu.Items.Add(i); }
            Add("Open Ideas Board", Come); Add("Quit", () => { _quit = true; if (_opened) Close(); else { SaveNow(); _tray!.IsVisible = false; Toast.Away(); (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(); } });
            _tray = new TrayIcon { Icon = new WindowIcon(icon), ToolTipText = "Ideas Board", Menu = menu }; _tray.Clicked += (_, _) => Come();
            TrayIcon.SetIcons(Application.Current!, [_tray]);
        }
        _tray.IsVisible = true;
    }

    /// True when the window only goes out of sight, and the app stays next to the clock.
    bool StepBack(WindowClosingEventArgs e)
    {
        if (_quit || !Settings.Now.StayAround || e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown) return false;
        e.Cancel = true; Hide(); return true;
    }
}
