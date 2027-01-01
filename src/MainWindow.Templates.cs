using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Choosing a template by its picture, and keeping your own.
public sealed partial class MainWindow
{
    void ShowTemplates(Point? at)
    {
        FinishEdit(true); string sure = "";
        var page = new StackPanel { Margin = new Thickness(5) };
        void Fill()
        {
            page.Children.Clear();
            void Head(string text) { var t = Words(text, 14, "IbInk", Look.Title); t.Margin = new Thickness(9, 7, 0, 5); page.Children.Add(t); }
            void Tiles(IEnumerable<Template> all)
            {
                var grid = new UniformGrid { Columns = 5 };
                foreach (var t in all)
                {
                    var name = Words(t.Name, 13.5); name.HorizontalAlignment = HorizontalAlignment.Center; name.TextTrimming = TextTrimming.CharacterEllipsis;
                    var b = Btn(new StackPanel { Spacing = 7, Children = { new TemplatePicture(t.Make()), name } }, t.About, () => { ClosePop(); _board.AddTemplate(t.Make(), at); });
                    b.Width = 132; b.Height = 142; b.Padding = new Thickness(6); b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); b.HorizontalContentAlignment = HorizontalAlignment.Center; b.VerticalContentAlignment = VerticalAlignment.Center;
                    var cell = new Panel { Margin = new Thickness(2), Children = { b } };
                    if (t.Yours)
                    {
                        var drop = sure == t.Name ? Strong(Btn("Delete?", "Click again to delete this template for good", () => { Templates.Remove(t.Name); sure = ""; SaveSoon(); Fill(); }))
                            : IconBtn("close", "Delete this template", () => { sure = t.Name; Fill(); });
                        drop.HorizontalAlignment = HorizontalAlignment.Right; drop.VerticalAlignment = VerticalAlignment.Top; if (sure != t.Name) { drop.Width = drop.Height = 28; drop.Opacity = 0.7; }
                        cell.Children.Add(drop);
                    }
                    grid.Children.Add(cell);
                }
                page.Children.Add(grid);
            }
            Head("Start from a template"); Tiles(Templates.Starters);
            var yours = Templates.Yours.ToList();
            if (yours.Count > 0) { Head("Your own"); Tiles(yours); }
            else { var tip = Words("Right-click any project and choose “Save as template” to add your own here.", 12.5, "IbSoft"); tip.Margin = new Thickness(9, 9, 0, 5); page.Children.Add(tip); }
        }
        Fill();
        var scroll = new ScrollViewer { Content = page, MaxHeight = Math.Max(300, Bounds.Height - 90), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Pop(scroll, new Point(Bounds.Width / 2, 0), center: true);
        Canvas.SetTop(_pop, Clamp((Bounds.Height - _pop.DesiredSize.Height) / 2, 10, Bounds.Height));
    }

    void KeepTemplate(Note n)
    {
        FinishEdit(true); var name = Templates.Keep(n); SaveSoon();
        Tell("“" + name + "” is now a template. You find it under Template when you add something.", true);
    }
}

/// A small drawing of what is in a template, in the board's own shapes.
public sealed class TemplatePicture : Control
{
    readonly Note _n;
    public TemplatePicture(Note n) { _n = n; Width = Height = 92; IsHitTestVisible = false; }

    public override void Render(DrawingContext g)
    {
        static IBrush B(Color c) => new ImmutableSolidColorBrush(c);
        double r = Width / 2; var mid = new Point(r, r); var led = Palette.Led(_n);
        g.DrawEllipse(B(Palette.Mix(Palette.Panel, Palette.Card(_n), _n.Color == 0 && _n.CustomHue == null ? 0.55 : 0.6)), null, mid, r, r);
        if (_n.ContentBounds() is not { } b) return;
        double w = b.x1 - b.x0, h = b.y1 - b.y0, sx = 64 / Math.Max(300, w), sy = Math.Min(52 / Math.Max(1, h), sx * 3);   // stretched, so that short notes stay apart
        foreach (var c in _n.Children.Take(60))
        {
            var box = new Rect(mid.X + (c.X - b.x0 - w / 2) * sx, mid.Y + (c.Y - b.y0 - h / 2) * sy, c.W * sx, c.H * sy);
            if (c.IsProject)
            {
                g.DrawRectangle(B(Palette.Fade(Palette.Panel, 0.75)), null, box, Math.Min(5, box.Height / 3), Math.Min(5, box.Height / 3));
                int many = Math.Min(4, c.Children.Count); for (int i = 0; i < many; i++) g.DrawEllipse(B(led), null, new Point(box.Center.X + (i - (many - 1) / 2.0) * 7, box.Center.Y), 2, 2);
            }
            else if (c.Kind is ElementKind.Image || c.Media != null) g.DrawRectangle(B(Palette.Fade(led, 0.6)), null, box, 2.5, 2.5);
            else
            {   // A line for the title and, for lists, a dot for each step.
                g.DrawRectangle(B(Palette.Mix(Palette.Card(_n), Palette.Ink, 0.75)), null, new Rect(box.X, box.Y + 1, Math.Max(5, box.Width * 0.6), 2.4), 1.2, 1.2);
                if (c.HasSteps) for (int i = 0; i < Math.Clamp(c.Items!.Count, 3, 5); i++) g.DrawEllipse(B(i == 0 && c.Kind == ElementKind.Roadmap ? Palette.Accent : led), null, new Point(box.X + 1.6 + i * 4.4, box.Y + 7.5), 1.5, 1.5);
                else g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.28)), null, new Rect(box.X, box.Y + 6, Math.Max(5, box.Width * 0.92), 1.6), 0.8, 0.8);
            }
        }
    }
}
