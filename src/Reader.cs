using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// What shows a file in a floating window without the browser part of Windows: text, Office files, zip files, code and 3D models.
public abstract class Reader : Panel
{
    /// Nothing of a viewer stays in memory once its window is closed.
    public static Reader For(string kind, string path) => kind switch
    {
        Playable.Text or Playable.Code => new WriteReader(path, kind == Playable.Code), Playable.Word => new WordReader(path), Playable.Sheet => new SheetReader(path), Playable.Slides => new SlidesReader(path), Playable.Zip => new ZipReader(path), _ => new SolidReader(path),
    };

    protected Reader(string path) { Path = path; ClipToBounds = true; }
    public string Path { get; }
    /// Buttons of its own, which stand in the bar of the window.
    public StackPanel Tools { get; } = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    public Action<string>? OpenPage, Say; public Func<string, bool>? OpenFile; public Action? Outside, Carry;
    /// What goes wrong here is told as plain words, and then the file opens in its own program.
    public sealed class Cannot(string why) : Exception(why);

    /// Reads the file and shows it. Also when it has changed.
    public abstract Task Open();
    /// Something was written here that is not in the file yet.
    public virtual bool Unsaved => false;
    /// Asks what to do with it, and goes on when it is settled.
    public virtual void Settle(Action then) => then();
    /// The window goes without a question, so what was written is put aside.
    public virtual void PutAside() { }
    public virtual bool Key(KeyEventArgs e) => false;
    public virtual void Restyle() { }
    public virtual void Gone() { }

    (long, long) _stamp; bool _looking;
    static (long, long) Stamp(string path) { var f = new FileInfo(path); return f.Exists ? (f.LastWriteTimeUtc.Ticks, f.Length) : default; }
    public async Task Start() { _stamp = Stamp(Path); await Open(); }
    protected void Seen() => _stamp = Stamp(Path); protected bool ChangedOutside => Stamp(Path) is var now && now != default && now != _stamp;
    /// Another program may have saved the file in the meantime.
    public async void LookAgain()
    {
        if (_looking || Unsaved || _stamp == default) return; _looking = true;
        try { if (await Task.Run(() => Stamp(Path)) is var now && now != default && now != _stamp && !Unsaved) { _stamp = now; await Open(); } }
        // It may be in the middle of being saved, and the old view is still good.
        catch (Exception e) when (IsFileTrouble(e)) { _stamp = (1, 1); } finally { _looking = false; }
    }
    /// A broken or strange file may fail in any way that its reader did not think of. That is never a reason for the app to close.
    public static bool IsFileTrouble(Exception e) => e is not (StackOverflowException or AccessViolationException or SEHException);

    protected static FileStream Shared(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    protected static Button Tool(Button b) { b.Height = 28; b.MinWidth = 32; b.VerticalContentAlignment = VerticalAlignment.Center; b.HorizontalContentAlignment = HorizontalAlignment.Center; if (b.Content is string) { b.FontSize = 12.5; b.Padding = new Thickness(10, 0); } else { b.Width = 32; b.Padding = default; } return b; }
    /// Edits are made in the program the file belongs to.
    protected void AddEdit(string program) => Tools.Children.Add(Tool(Btn("Edit in " + program, "Opens it in " + program + ". What you save there shows here.", () => Outside?.Invoke())));

    /// Larger or smaller with Ctrl and the wheel, or Ctrl with plus, minus and 0.
    double _zoom = 1; protected double Zoom => _zoom; protected virtual void Zoomed() { }
    void SetZoom(double v) { v = Math.Clamp(Math.Round(v, 2), 0.4, 4); if (v != _zoom) { _zoom = v; Zoomed(); } }
    protected void WheelZooms(Control over) => over.AddHandler(PointerWheelChangedEvent, (_, e) => { if (!e.KeyModifiers.HasFlag(KeyModifiers.Control)) return; e.Handled = true; SetZoom(_zoom * Math.Exp(Math.Clamp(e.Delta.Y, -3, 3) * 0.1)); }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    protected bool ZoomKey(KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control)) return false;
        switch (e.Key) { case Avalonia.Input.Key.OemPlus or Avalonia.Input.Key.Add: SetZoom(_zoom * 1.15); return true; case Avalonia.Input.Key.OemMinus or Avalonia.Input.Key.Subtract: SetZoom(_zoom / 1.15); return true; case Avalonia.Input.Key.D0 or Avalonia.Input.Key.NumPad0: SetZoom(1); return true; default: return false; }
    }
}

/// Paper that Office files lie on. Their own colors were chosen for it, so it is light in both modes.
static class Paper
{
    public static readonly Color Sheet = Color.Parse("#F8F7F4"), Ink = Color.Parse("#232325"), Soft = Color.Parse("#66666B"), Line = Color.Parse("#D5D4CF"), Strip = Color.Parse("#ECEBE6"), Link = Color.Parse("#1F5FB8");
    /// A color that the file names as plain black or white is the one of the words or of the paper here.
    public static Color Calm(Color c) => c == Colors.Black ? Ink : c == Colors.White ? Sheet : c;
}
