using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// What you did, day by day: half a year of dots, and under it a short diary.
public sealed partial class MainWindow
{
    readonly Panel _log = new() { IsVisible = false };
    readonly StackPanel _pages = new() { Spacing = 10 };
    readonly DayDots _dots = new();
    readonly TextBlock _logTitle = Words("What you did", 22, "IbInk", Look.Project), _logSum = Words("", 12.5, "IbSoft");
    readonly ScrollViewer _logScroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    Pane _logBox = null!; List<Deed> _did = new(); int _logDays;
    const int DaysAtOnce = 10;

    void BuildLog()
    {
        var back = new Border { Background = Brushes.Transparent }; back.PointerPressed += (_, _) => CloseLog();
        _logScroll.Content = _pages; _pages.Margin = new Thickness(0, 4, 12, 8);
        _logTitle.Margin = new Thickness(0, 0, 12, 0); _logSum.VerticalAlignment = VerticalAlignment.Center;
        var head = new DockPanel { Margin = new Thickness(6, 2, 0, 8), Children = { Docked(IconBtn("close", "Close (Esc)", CloseLog), Dock.Right), Docked(_logTitle, Dock.Left), _logSum } };
        _logBox = Panel(new DockPanel { Children = { Docked(head, Dock.Top), Docked(_dots, Dock.Top), _logScroll } }, 26);
        _logBox.Width = 720; _logBox.Padding = new Thickness(16, 12, 10, 12); _logBox.HorizontalAlignment = HorizontalAlignment.Center; _logBox.VerticalAlignment = VerticalAlignment.Top; _logBox.Margin = new Thickness(10);
        _log.Children.Add(back); _log.Children.Add(_logBox);
        _dots.Picked += d => { _dots.Day = _dots.Day == d ? null : d; _logDays = DaysAtOnce; FillLog(); };
    }

    void ShowLog()
    {
        FinishEdit(true); ClosePop(); if (_search.IsVisible) CloseSearch(); if (_settings.IsVisible) ToggleSettings();
        var today = DateTime.Today; _did = Activity.Between(DayDots.First(today), today, _board.Root);
        _dots.Day = null; _dots.Set(today, _did.GroupBy(d => d.At.LocalDateTime.Date).ToDictionary(g => g.Key, g => g.Count()));
        _logTitle.FontFamily = Look.Project; _logTitle.FontSize = Look.ProjectSize(24);
        _logBox.Height = Math.Max(300, Bounds.Height - 40); _logDays = DaysAtOnce; _log.IsVisible = true; FillLog();
    }

    void CloseLog() { _log.IsVisible = false; _pages.Children.Clear(); _did = new(); _board.Focus(); }

    void FillLog()
    {
        double was = _logScroll.Offset.Y; bool more = _logDays > DaysAtOnce;
        _pages.Children.Clear();
        var notes = new Dictionary<string, Note>(); void Walk(Note n) { foreach (var c in n.Own) { notes[c.Id] = c; Walk(c); } } Walk(_board.Root);
        var days = _did.Where(d => _dots.Day == null || d.At.LocalDateTime.Date == _dots.Day).GroupBy(d => d.At.LocalDateTime.Date).ToList();
        _logSum.Text = _did.Count == 0 ? "" : "The last six months, " + Count(_did.Select(d => d.At.LocalDateTime.Date).Distinct().Count(), "active day");
        foreach (var day in days.Take(_logDays)) _pages.Children.Add(DayPage(day.Key, day.ToList(), notes));
        if (days.Count == 0) { var none = Words(_dots.Day is { } d ? "Nothing on " + LongDay(d).Replace("Today", "this day yet").Replace("Yesterday", "that day") : "What you add, check off and change will show up here.", 14, "IbSoft"); none.Margin = new Thickness(6, 14); _pages.Children.Add(none); }
        if (days.Count > _logDays) { var b = Btn("Show earlier days", "Ten more", () => { _logDays += DaysAtOnce; FillLog(); }); b.HorizontalAlignment = HorizontalAlignment.Center; _pages.Children.Add(b); }
        if (_dots.Day != null) { var b = Btn("Show all days", "Click the dot again for the same", () => { _dots.Day = null; FillLog(); }); b.HorizontalAlignment = HorizontalAlignment.Center; _pages.Children.Add(b); }
        _logScroll.Offset = more ? new Vector(0, was) : default;
    }

    static readonly (string What, string Name)[] Kinds = [("created", "Added"), ("checked", "Checked off"), ("edited", "Changed"), ("moved", "Moved"), ("restored", "Put back"), ("deleted", "Deleted")];

    /// One day: what was done in each project, together.
    Control DayPage(DateTime day, List<Deed> deeds, Dictionary<string, Note> notes)
    {
        var page = new StackPanel { Spacing = 7 };
        int done = deeds.Count(d => d.What == "checked"); var head = Words(LongDay(day), 16, "IbInk", Look.Title);
        var times = deeds.Min(d => d.At); var last = deeds.Max(d => d.Until > d.At ? d.Until : d.At);
        var when = Words((last - times > TimeSpan.FromMinutes(1) ? Hour(times) + " to " + Hour(last) : Hour(times)) + (done > 0 ? ", " + done + " checked off" : ""), 12, "IbSoft");
        page.Children.Add(new DockPanel { Margin = new Thickness(2, 0, 2, 2), Children = { Docked(when, Dock.Right), head } });

        foreach (var g in deeds.GroupBy(d => ProjectOf(d, notes)).OrderByDescending(g => g.Count()))
        {
            var project = g.Key.Id is { } id ? notes.GetValueOrDefault(id) : null;
            var dot = new Avalonia.Controls.Shapes.Ellipse { Width = 9, Height = 9, Margin = new Thickness(0, 1, 9, 0), VerticalAlignment = VerticalAlignment.Center, Fill = new SolidColorBrush(project == null ? Palette.SoftInk : Palette.Led(project)) };
            var name = Words(g.Key.Name, 13.5, "IbInk", Look.Title); name.TextTrimming = TextTrimming.CharacterEllipsis;
            page.Children.Add(new DockPanel { Margin = new Thickness(2, 3, 0, -3), Children = { Docked(dot, Dock.Left), name } });
            foreach (var (what, title) in Kinds)
            {
                // The same thing twice on one day is told once.
                var list = g.Where(d => d.What == what).DistinctBy(d => (d.Id, d.Item)).ToList(); if (list.Count == 0) continue;
                var label = Words(title, 12.5, "IbSoft"); label.Width = 98; label.VerticalAlignment = VerticalAlignment.Top; label.Margin = new Thickness(20, 7, 0, 0);
                var row = new WrapPanel(); const int most = 14;
                foreach (var d in list.Take(most)) row.Children.Add(Thing(d, notes.GetValueOrDefault(d.Id)));
                if (list.Count > most) { var rest = Words("and " + (list.Count - most) + " more", 12.5, "IbSoft"); rest.Margin = new Thickness(6, 0); row.Children.Add(rest); }
                page.Children.Add(new DockPanel { Children = { Docked(label, Dock.Left), row } });
            }
        }
        return new Border { Child = page, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Padding = new Thickness(14, 11, 12, 13) }.Use(Border.BackgroundProperty, "IbGround");
    }

    static (string? Id, string Name) ProjectOf(Deed d, Dictionary<string, Note> notes)
    {
        if (notes.TryGetValue(d.Id, out var n))
        {
            while (n.Parent?.Parent != null) n = n.Parent;
            return n.IsProject ? (n.Id, Search.TitleOf(n)) : (null, Boards.Open.Name);
        }
        var path = d.Where.Split(" › "); if (path.Length < 2) return (null, Boards.Open.Name);
        return (notes.Values.FirstOrDefault(k => k.OnMain && k.IsProject && Search.TitleOf(k) == path[1])?.Id, path[1]);
    }

    /// The name of a note, with its picture when it has one. A click goes to it.
    Control Thing(Deed d, Note? n)
    {
        var text = new TextBlock { Text = d.What == "checked" ? d.Item ?? "" : n == null ? d.Title : Search.TitleOf(n), MaxWidth = 250, FontSize = 13.5, FontFamily = Look.Text, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        Control inside = text; string tip = n == null ? "No longer on the board" : "Go to it on the board";
        if (n is { Media: { } file } && n.Kind != ElementKind.File)
        {
            var picture = new Image { Stretch = Stretch.UniformToFill, Width = n.IsCard ? 40 : 60, Height = n.IsCard ? 60 : 44 }; ShowSmallFile(picture, file);
            var frame = new Border { Width = picture.Width, Height = picture.Height, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb), ClipToBounds = true, Child = picture }.Use(Border.BackgroundProperty, "IbEdge");
            text.MaxWidth = 170; inside = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, Children = { frame, text } };
        }
        else if (d.What != "checked" && n != null && !n.IsProject && n.Kind != ElementKind.Text) inside = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new Icon(IconOf(n), 13), text } };
        var b = Btn(inside, tip, () => { if (n == null) return; CloseLog(); _board.Reveal(n); });
        b.Padding = new Thickness(inside == text ? 9 : 7, 5); b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); b.Margin = new Thickness(0, 0, 3, 3); b.IsEnabled = n != null; b.Use(Button.BackgroundProperty, "IbPanel");
        if (n == null) b.Opacity = 0.65;
        return b;
    }
}

/// Half a year as dots, a column for each week. The more was done on a day, the larger its dot.
public sealed class DayDots : Control
{
    const int Weeks = 27; const double Left = 34, Top = 22, StepY = 16;
    DateTime _today, _first; Dictionary<DateTime, int> _much = new(); DateTime? _over, _day;
    public event Action<DateTime>? Picked;
    public DateTime? Day { get => _day; set { _day = value; InvalidateVisual(); } }
    public static DateTime First(DateTime today) => today.AddDays(-(((int)today.DayOfWeek + 6) % 7) - 7 * (Weeks - 1));

    public DayDots() { Height = Top + 7 * StepY + 8; Margin = new Thickness(2, 0, 6, 8); ToolTip.SetShowDelay(this, 150); }
    public void Set(DateTime today, Dictionary<DateTime, int> much) { _today = today; _first = First(today); _much = much; InvalidateVisual(); }

    double StepX => (Bounds.Width - Left - 8) / Weeks;
    Point At(int i) => new(Left + (i / 7 + 0.5) * StepX, Top + (i % 7 + 0.5) * StepY);
    DateTime? DayAt(Point p)
    {
        int w = (int)Math.Floor((p.X - Left) / StepX), d = (int)Math.Floor((p.Y - Top) / StepY);
        if (w < 0 || w >= Weeks || d < 0 || d > 6) return null;
        var day = _first.AddDays(w * 7 + d); return day > _today ? null : day;
    }

    public override void Render(DrawingContext g)
    {
        g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        static IBrush B(Color c) => new ImmutableSolidColorBrush(c);
        void Word(string s, double x, double y) { using var t = new Avalonia.Media.TextFormatting.TextLayout(s, new Typeface(Look.Text), 11, B(Palette.SoftInk)); t.Draw(g, new Point(x, y - t.Height / 2)); }
        Word("Mon", 2, At(0).Y); Word("Thu", 2, At(3).Y); Word("Sun", 2, At(6).Y);
        for (int w = 0; w < Weeks; w++)
        {   // A month is named above the week with its first day.
            var first = Enumerable.Range(0, 7).Select(k => _first.AddDays(w * 7 + k)).FirstOrDefault(d => d.Day == 1);
            if (first != default && w < Weeks - 1) Word(first.ToString("MMM", System.Globalization.CultureInfo.InvariantCulture), At(w * 7).X - 4, 9);
        }
        for (int i = 0; i < Weeks * 7; i++)
        {
            var day = _first.AddDays(i); if (day > _today) break;
            int n = _much.GetValueOrDefault(day); var p = At(i); double r = n == 0 ? 1.6 : Math.Min(7, 3 + 1.1 * Math.Log2(n));
            bool dim = _day != null && _day != day;
            var c = n == 0 ? Palette.Mix(Palette.Panel, Palette.SoftInk, 0.42) : Palette.Fade(Palette.Accent, dim ? 0.4 : 1);
            if (day == _over) r += n == 0 ? 1.2 : 0.8;
            if (Look.Glass) { double q = n == 0 ? 4 : Math.Min(6.5, 4 + Math.Log2(n)); g.DrawRectangle(B(n == 0 ? Palette.Fade(Palette.Ink, 0.08) : c), null, new RoundedRect(new Rect(p.X - q, p.Y - q, 2 * q, 2 * q), 3)); }
            else g.DrawEllipse(B(c), null, p, r, r);
            if (day == _day) g.DrawEllipse(null, new ImmutablePen(new ImmutableSolidColorBrush(Palette.Ink), 1.3), p, r + 1.6, r + 1.6);
        }
    }

    void Over(DateTime? d)
    {
        if (d == _over) return; _over = d; InvalidateVisual(); Cursor = d == null ? Cursor.Default : new Cursor(StandardCursorType.Hand);
        if (d is { } day) { int n = _much.GetValueOrDefault(day); ToolTip.SetTip(this, day.ToString("dddd d MMMM", System.Globalization.CultureInfo.InvariantCulture) + (n == 0 ? ": nothing" : ": " + n + (n == 1 ? " action" : " actions"))); } else ToolTip.SetTip(this, null);
    }
    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); Over(DayAt(e.GetPosition(this))); }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); Over(null); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); if (DayAt(e.GetPosition(this)) is { } d) Picked?.Invoke(d); e.Handled = true; }
}
