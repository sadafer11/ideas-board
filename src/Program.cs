using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace IdeasBoard;

public sealed class App : Application
{
    public static MainWindow? Window { get; private set; }
    public override void Initialize() => Styles.Add(new FluentTheme());
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d) { 
            App.Window = new MainWindow();
            if (d.Args?.Contains("--quiet") == true) { d.ShutdownMode = Avalonia.Controls.ShutdownMode.OnExplicitShutdown; App.Window.StartQuiet(); }
            else { d.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose; d.MainWindow = App.Window; }
        }
        base.OnFrameworkInitializationCompleted();
    }
}

static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // First of all: the installer starts the app for a moment to finish its own steps, and that ends here.
        Velopack.VelopackApp.Build().OnBeforeUninstallFastCallback(_ => { WithWindows.Set(false); BrowserButton.Remove(); try { Directory.Delete(FloatWindow.Keeps, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }).Run();
        ProblemLog.Listen();
        // Two copies open at once would overwrite each other's saves.
        var mine = "IdeasBoard-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Store.Folder.ToLowerInvariant())))[..16];
        using var one = new Mutex(true, mine, out bool first);
        var name = "IdeasBoard-show-" + Environment.UserName;
        if (!first)
        {   // Another start brings the window that is open to the front.
            if (OperatingSystem.IsWindows() && EventWaitHandle.TryOpenExisting(name, out var bell)) { Front.AllowSetForegroundWindow(-1); bell.Set(); bell.Dispose(); }
            return;
        }
        if (OperatingSystem.IsWindows())
        {
            var ring = new EventWaitHandle(false, EventResetMode.AutoReset, name);
            new Thread(() => { while (ring.WaitOne()) Dispatcher.UIThread.Post(() => App.Window?.Come()); }) { IsBackground = true }.Start();
        }
        var app = AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont()
            .With(new X11PlatformOptions { OverlayPopups = true, RenderingMode = Environment.GetEnvironmentVariable("IDEASBOARD_GL") == "1" ? [X11RenderingMode.Egl] : [X11RenderingMode.Software] }).With(new Win32PlatformOptions { OverlayPopups = true })
            // What the graphics card may keep. The usual 29 MB is less than two photos, which were then sent to it again for every frame.
            .With(new SkiaOptions { MaxGpuResourceSizeBytes = 256_000_000 });
        // Fallback for a PC whose graphics driver shows an empty window: IdeasBoard.exe --software
        if (args.Contains("--software"))
            app = app.With(new Win32PlatformOptions { OverlayPopups = true, RenderingMode = [Win32RenderingMode.Software], CompositionMode = [Win32CompositionMode.RedirectionSurface] });
        app.StartWithClassicDesktopLifetime(args);
    }
}
