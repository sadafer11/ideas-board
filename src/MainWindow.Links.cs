using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Linking anything to anything: type a name, choose it, and both things know about each other.
public sealed partial class MainWindow
{
    void ShowLinks(Note n, Point? at = null)
    {
        FinishEdit(true); n = _board.Real(n); var find = new TextBox { PlaceholderText = "Type a name to link to it", FontSize = 13.5, Padding = new Thickness(11, 8), [!TextBox.CornerRadiusProperty] = Rounds.Of(Rounds.Field) }.Use(TextBox.BackgroundProperty, "IbGround"); var list = new StackPanel(); var index = new Search(_board.Root); Action? first = null;
        var page = new StackPanel { Width = 316, Margin = new Thickness(4), Children = { find, list } };
        Note Here() => _board.Root.Find(n.Id) ?? n;   // undoing makes new notes
        Button Line(Note to, Control? end, Action act) { var line = Side.Line(PictureOf(to), Side.Name(Search.TitleOf(to)), Search.PathOf(to.Parent), end, act); line.MinHeight = 46; return line; }
        void Fill()
        {
            list.Children.Clear(); first = null; var (to, from) = _board.LinksOf(Here()); var words = Search.Words(find.Text ?? "");
            if (words.Length > 0)
            {
                var hits = index.Find(find.Text!).Select(h => _board.Real(h.Note)).Where(h => h.Id != n.Id && !to.Any(t => t.Id == h.Id) && _board.Root.Find(h.Id) != null).DistinctBy(h => h.Id).OrderByDescending(h => Search.Has(Search.TitleOf(h), words)).Take(6).ToList();
                foreach (var h in hits) { void Add() { _board.Link(Here(), _board.Root.Find(h.Id)!); find.Text = ""; Fill(); find.Focus(); } first ??= Add; var line = Line(h, new Icon("plus", 12, true) { Opacity = 0.7 }, Add); if (list.Children.Count == 0) line.Use(Button.BackgroundProperty, "IbChosen"); list.Children.Add(line); }
                if (hits.Count == 0) list.Children.Add(Side.Heading("Nothing with that name"));
            }
            else
            {
                void Part(string name, IReadOnlyList<Note> some) { if (some.Count == 0) return; list.Children.Add(Side.Heading(name)); foreach (var k in some) { var off = IconBtn("close", "Take this link away", () => { _board.Unlink(Here(), _board.Root.Find(k.Id) ?? k); Fill(); }); off.Width = 30; off.Height = 30; list.Children.Add(Line(k, off, () => { ClosePop(); CloseWork(); GoTo(k); })); } }
                Part("Links to", to); Part("Linked from", from); if (to.Count + from.Count == 0) { var say = Words("Notes, files, pictures, folders, films: anything on this board. The link shows at both ends.", 12.5, "IbSoft"); say.TextWrapping = TextWrapping.Wrap; say.LineHeight = 17; say.Margin = new Thickness(8, 9, 8, 5); list.Children.Add(say); }
            }
            Refit();
        }
        find.TextChanged += (_, _) => Fill(); find.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; first?.Invoke(); } };
        var r = _board.PickedRect(); Pop(page, at ?? new Point(r.Right + 18, r.Y)); Fill(); Dispatcher.UIThread.Post(() => find.Focus(), DispatcherPriority.Input);
    }
    /// What is open and grew is moved so far that all of it is in the window.
    void Refit() { if (!_popLayer.IsVisible) return; _pop.Measure(Size.Infinity); Canvas.SetTop(_pop, Clamp(Canvas.GetTop(_pop), 10, Math.Max(10, Bounds.Height - _pop.DesiredSize.Height - 10))); }
    /// Its picture, or the icon of what it is, for the start of a line.
    Control PictureOf(Note n)
    {
        if (n is not { Media: { } file } || n.Kind == ElementKind.File) return n.IsProject && n.Album == null ? WhiteTile("board", n) : Side.Tile(IconOf(n)); var picture = new Image { Stretch = Stretch.UniformToFill, Width = 38, Height = 38 }; ShowSmallFile(picture, file); return Side.Tile(picture);
    }
}
