using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// A 3D model to turn around: drag turns it, the wheel comes closer, and the right button moves it aside.
public sealed class SolidReader : Reader
{
    readonly Image _image = new() { Stretch = Stretch.Fill }; readonly TextBlock _said = Words("", 12, "IbSoft"); SolidPicture? _picture; SolidFile? _file; SolidPicture.View _view = SolidPicture.Usual; WriteableBitmap? _shown; bool _drawing, _again, _gone, _fine; double _share = 1; Point _was; bool _turns, _moves;
    readonly DispatcherTimer _rest = new() { Interval = TimeSpan.FromMilliseconds(140) };

    public SolidReader(string path) : base(path)
    {
        Background = Brushes.Transparent; Focusable = true; FocusAdorner = null; Tools.Children.Add(Tool(IconBtn("turn", "Lay it on another side (R)", () => Set(_view with { Lie = _view.Lie + 1 })))); Tools.Children.Add(Tool(IconBtn("fit", "All of it, as it was (Space)", () => Set(SolidPicture.Usual with { Lie = _view.Lie }))));
        _said.VerticalAlignment = VerticalAlignment.Bottom; _said.HorizontalAlignment = HorizontalAlignment.Center; _said.Margin = new Thickness(0, 0, 0, 10); _said.IsHitTestVisible = false; Children.Add(_image); Children.Add(_said); _rest.Tick += (_, _) => { _rest.Stop(); if (!_fine) Draw(true); }; SizeChanged += (_, _) => Draw(false);
    }
    public override async Task Open()
    {
        var file = await Task.Run(() => SolidFile.Read(Path)); if (_gone) return; _file = file; _picture = new SolidPicture(file); var z = file.High - file.Low; string N(float v) => v.ToString(v >= 100 ? "0" : "0.##", System.Globalization.CultureInfo.InvariantCulture);
        // A model of this kind has its height as the third number, and the others as the second.
        _said.Text = (file.UpIsZ ? N(z.X) + " × " + N(z.Y) + " × " + N(z.Z) : N(z.X) + " × " + N(z.Z) + " × " + N(z.Y)) + "  ·  " + file.Triangles.ToString("#,##0", System.Globalization.CultureInfo.InvariantCulture) + " triangles"; Draw(true); Focus();
    }
    void Set(SolidPicture.View v) { _view = v with { Tilt = Math.Clamp(v.Tilt, -1.57f, 1.57f), Near = Math.Clamp(v.Near, 0.3f, 12), Aside = Vector2.Clamp(v.Aside, new(-6), new(6)) }; Draw(false); }

    /// While it turns the picture may be a little coarse, as far as this PC needs that. At rest it is made once more, with smooth edges.
    async void Draw(bool fine)
    {
        if (_picture is not { } p || Bounds.Width < 10 || Bounds.Height < 10) return; if (_drawing) { _again = true; return; } _drawing = true; _rest.Stop(); double k = Ui.Sharp(this); int w = Math.Max(8, (int)(Bounds.Width * k)), h = Math.Max(8, (int)(Bounds.Height * k)); double s = fine ? Math.Min(2, Math.Sqrt(9_000_000.0 / w / h)) : _share; int dw = Math.Max(8, (int)(w * s)), dh = Math.Max(8, (int)(h * s)); var v = _view;
        try
        {
            long from = Environment.TickCount64; var bits = await Task.Run(() => { var dots = p.Draw(dw, dh, v); var b = new WriteableBitmap(new PixelSize(dw, dh), new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul); using var at = b.Lock(); for (int y = 0; y < dh; y++) System.Runtime.InteropServices.Marshal.Copy(dots, y * dw, at.Address + y * at.RowBytes, dw); return b; }); long took = Environment.TickCount64 - from;
            if (_gone) { bits.Dispose(); return; } var old = _shown; RenderOptions.SetBitmapInterpolationMode(_image, fine ? BitmapInterpolationMode.HighQuality : BitmapInterpolationMode.LowQuality); _image.Source = _shown = bits; if (old != null) DispatcherTimer.RunOnce(old.Dispose, TimeSpan.FromMilliseconds(200)); _fine = fine; if (!fine) { if (took > 34) _share = Math.Max(0.3, _share * 0.8); else if (took < 12) _share = Math.Min(1, _share * 1.15); }
        }
        catch (Exception e) when (IsFileTrouble(e)) { ProblemLog.Add("3D model", e); } finally { _drawing = false; }
        if (_gone) return; if (_again) { _again = false; Draw(false); } else if (!fine) _rest.Start();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e); var p = e.GetCurrentPoint(this); if (e.ClickCount == 2) { Set(SolidPicture.Usual with { Lie = _view.Lie }); return; } Focus(); _was = p.Position; _turns = p.Properties.IsLeftButtonPressed && !e.KeyModifiers.HasFlag(KeyModifiers.Shift); _moves = !_turns; e.Pointer.Capture(this); e.Handled = true;
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e); if (!_turns && !_moves) return; var p = e.GetPosition(this); var d = p - _was; _was = p; float side = (float)Math.Min(Bounds.Width, Bounds.Height); if (_turns) Set(_view with { Turn = _view.Turn + (float)d.X * 0.0095f, Tilt = _view.Tilt + (float)d.Y * 0.0095f }); else Set(_view with { Aside = _view.Aside + new Vector2((float)d.X, (float)d.Y) / side });
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); _turns = _moves = false; e.Pointer.Capture(null); }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); _turns = _moves = false; }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {   // What is under the pointer stays there.
        base.OnPointerWheelChanged(e); e.Handled = true; float near = Math.Clamp(_view.Near * (float)Math.Exp(Math.Clamp(e.Delta.Y, -3, 3) * 0.16), 0.3f, 12), by = near / _view.Near, side = (float)Math.Min(Bounds.Width, Bounds.Height); var p = e.GetPosition(this); var at = new Vector2((float)(p.X - Bounds.Width / 2), (float)(p.Y - Bounds.Height / 2)) / side; Set(_view with { Near = near, Aside = at + (_view.Aside - at) * by });
    }
    public override bool Key(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Avalonia.Input.Key.Left: Set(_view with { Turn = _view.Turn - 0.2f }); return true; case Avalonia.Input.Key.Right: Set(_view with { Turn = _view.Turn + 0.2f }); return true; case Avalonia.Input.Key.Up: Set(_view with { Tilt = _view.Tilt - 0.2f }); return true; case Avalonia.Input.Key.Down: Set(_view with { Tilt = _view.Tilt + 0.2f }); return true;
            case Avalonia.Input.Key.OemPlus or Avalonia.Input.Key.Add: Set(_view with { Near = _view.Near * 1.25f }); return true; case Avalonia.Input.Key.OemMinus or Avalonia.Input.Key.Subtract: Set(_view with { Near = _view.Near / 1.25f }); return true; case Avalonia.Input.Key.Space or Avalonia.Input.Key.Home: Set(SolidPicture.Usual with { Lie = _view.Lie }); return true; case Avalonia.Input.Key.R: Set(_view with { Lie = _view.Lie + 1 }); return true; default: return false;
        }
    }
    public override void Gone() { _gone = true; _rest.Stop(); _image.Source = null; _picture = null; _file = null; _shown?.Dispose(); _shown = null; }
}
