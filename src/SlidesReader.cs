using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Shows the slides of a presentation below each other.
public sealed class SlidesReader : Reader
{
    readonly ScrollViewer _scroll; readonly ItemsControl _all; readonly TextBlock _count = Words("", 12.5, "IbSoft"); SlidesFile? _file; const double Gap = 14;

    public SlidesReader(string path) : base(path)
    {
        _count.Margin = new Thickness(0, 0, 8, 0); Tools.Children.Add(_count); AddEdit("PowerPoint");
        _all = new ItemsControl { ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()), ItemTemplate = new FuncDataTemplate<object>((i, _) => i is int n && _file != null ? new Face(_file, n, this) : null, false) };
        _scroll = new ScrollViewer { Content = _all, Focusable = true, FocusAdorner = null, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto }; Children.Add(_scroll); _scroll.ScrollChanged += (_, _) => Count(); _scroll.SizeChanged += (_, _) => Fit(); WheelZooms(this);
    }
    /// One slide fills the window, with a little room around it.
    double Wide => _file == null ? 100 : Math.Max(120, Math.Min(_scroll.Bounds.Width - 2 * Gap, Math.Max(300, (_scroll.Bounds.Height - 2 * Gap) * _file.Wide / _file.High * 1.15)) * Zoom);
    double Step => _file == null ? 1 : Wide * _file.High / _file.Wide + Gap;
    double _was; void Fit() { if (_file == null || _scroll.Bounds.Width < 10) return; double at = _was > 0 ? _scroll.Offset.Y / _was : 0; if (Math.Abs(Step - _was) < 0.5) return; foreach (var f in Faces()) f.InvalidateMeasure(); _was = Step; _all.InvalidateMeasure(); Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (_file != null) _scroll.Offset = _scroll.Offset.WithY(at * Step); Count(); }, Avalonia.Threading.DispatcherPriority.Loaded); }
    IEnumerable<Face> Faces() => _all.GetRealizedContainers().Select(c => (c as Avalonia.Controls.Presenters.ContentPresenter)?.Child).OfType<Face>();
    int Now => _file == null ? 0 : Math.Clamp((int)Math.Floor((_scroll.Offset.Y + _scroll.Bounds.Height * 0.4) / Step), 0, _file.Count - 1);
    void Count() => _count.Text = _file == null ? "" : Now + 1 + " of " + _file.Count;

    public override async Task Open()
    {
        var file = await Task.Run(() => { var p = new OfficePack(Path); try { return new SlidesFile(p); } catch { p.Dispose(); throw; } }); var old = _file; var at = _scroll.Offset; _all.ItemsSource = null; _file = file; old?.Dispose(); _all.ItemsSource = Enumerable.Range(0, file.Count).Select(i => (object)i).ToList(); _was = Step; if (old != null) _scroll.Offset = at; else _scroll.Focus(); Count();
    }
    protected override void Zoomed() => Fit();
    public override bool Key(KeyEventArgs e)
    {
        if (ZoomKey(e)) return true; int by = e.Key switch { Avalonia.Input.Key.Right or Avalonia.Input.Key.PageDown or Avalonia.Input.Key.Space => 1, Avalonia.Input.Key.Left or Avalonia.Input.Key.PageUp => -1, _ => 0 }; if (by == 0 || _file == null) return false; _scroll.Offset = _scroll.Offset.WithY(Math.Clamp((int)Math.Round(_scroll.Offset.Y / Step) + by, 0, _file.Count - 1) * Step); return true;
    }
    public override void Gone() { _all.ItemsSource = null; _file?.Dispose(); _file = null; }

    sealed class Face(SlidesFile file, int no, SlidesReader of) : Control
    {
        protected override Size MeasureOverride(Size z) => new(of.Wide + 2 * Gap, of.Step + (no == file.Count - 1 ? Gap : 0));
        public override void Render(DrawingContext g)
        {
            if (of._file != file) return; double w = of.Wide, k = w / file.Wide; var box = new Rect(Math.Max(Gap, (Bounds.Width - w) / 2), Gap, w, file.High * k); g.DrawRectangle(new SolidColorBrush(Paper.Sheet), null, new RoundedRect(box, 3), BoxShadows.Parse("0 3 12 -3 #60000000"));
            using (g.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(box.X, box.Y))) try { file.Draw(g, no); } catch (Exception e) when (IsFileTrouble(e)) { ProblemLog.Add("slide", e); }
        }
    }
}
