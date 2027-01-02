using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// What you did, day by day: half a year of dots, and under it what was done.
public sealed partial class MainWindow
{
    Side _log = null!; readonly StackPanel _pages = new() { Margin = new Thickness(0, 0, 0, 10) }; readonly DayDots _dots = new();
    readonly TextBlock _logName = Words("", 18, "IbInk", Look.Project), _logSum = Words("", 13, "IbSoft"); readonly Border _logTabs = new() { Margin = new Thickness(0, 12, 0, 0) };
    ScrollViewer _logScroll = null!; List<Deed> _did = new(); int _logDays, _logTab; readonly HashSet<DateTime> _logWhole = new();
    const int DaysAtOnce = 10, DeedsAtOnce = 12;

    void BuildLog()
    {
        _logScroll = Side.List(_pages); var words = new StackPanel { Spacing = 2, Margin = new Thickness(0, 8, 0, 0), Children = { _logName, _logSum } };
        _log = new("Activity", "Put this away (Esc)", new DockPanel { Children = { Docked(_dots, Dock.Top), Docked(words, Dock.Top), Docked(_logTabs, Dock.Top), _logScroll } }, CloseLog) { Closed = () => { _pages.Children.Clear(); _did = new(); _logWhole.Clear(); } };
        _dots.Picked += d => { _dots.Day = _dots.Day == d ? null : d; _logDays = DaysAtOnce; FillLog(); };
    }

    void ToggleLog() { if (_log.Open) CloseLog(); else ShowLog(); }
    void ShowLog()
    {
        OpenSide(_log); var today = DateTime.Today; _did = Activity.Between(DayDots.First(today), today, _board.Root);
        _dots.Day = null; _dots.Set(today, _did.GroupBy(d => d.At.LocalDateTime.Date).ToDictionary(g => g.Key, g => g.Count())); _logDays = DaysAtOnce; _logTab = 0; FillLog();
    }
    void CloseLog() => CloseSide(_log);

    void FillLog()
    {
        double was = _logScroll.Offset.Y; bool more = _logDays > DaysAtOnce || _logWhole.Count > 0; _pages.Children.Clear(); _log.Tint(WallTint);
        var notes = new Dictionary<string, Note>(); void Walk(Note n) { foreach (var c in n.Own) { notes[c.Id] = c; Walk(c); } } Walk(_board.Root);
        var some = _did.Where(d => _dots.Day == null || d.At.LocalDateTime.Date == _dots.Day).ToList(); var days = some.Where(d => _logTab == 0 || d.What == (_logTab == 1 ? "checked" : "created")).GroupBy(d => d.At.LocalDateTime.Date).ToList();
        _logName.Text = _dots.Day is { } one ? LongDay(one) : "The last six months"; _logName.FontFamily = Look.Project; _logName.FontSize = Look.ProjectSize(19);
        int done = some.Count(d => d.What == "checked"); _logSum.Text = string.Join("  ·  ", new[] { _dots.Day != null ? null : Count(_did.Select(d => d.At.LocalDateTime.Date).Distinct().Count(), "active day"), Count(some.Count, "action"), done > 0 ? done + " checked off" : null }.OfType<string>());
        _logTabs.Child = Choice(["Everything", "Checked off", "Added"], _logTab, i => { _logTab = i; _logDays = DaysAtOnce; _logWhole.Clear(); FillLog(); });
        foreach (var day in days.Take(_logDays)) DayPage(day.Key, day.ToList(), notes);
        void Under(Button b) { b = Soft(b); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(8, 12, 0, 0); _pages.Children.Add(b); }
        if (days.Count == 0) { var none = Words(_dots.Day is not null ? "Nothing on this day." : _logTab > 0 ? "Nothing of this yet." : "What you add, check off and change will show up here.", 13, "IbSoft"); none.TextWrapping = TextWrapping.Wrap; none.Margin = new Thickness(8, 14); _pages.Children.Add(none); }
        if (days.Count > _logDays) Under(Btn("Show earlier days", "Ten more", () => { _logDays += DaysAtOnce; FillLog(); }));
        if (_dots.Day != null) Under(Btn("Show all days", "Click the dot again for the same", () => { _dots.Day = null; FillLog(); }));
        _logScroll.Offset = more ? new Vector(0, was) : default;
    }

    static string DidWord(string what) => what switch { "created" => "Added", "checked" => "Checked off", "edited" => "Changed", "moved" => "Moved", "restored" => "Put back", "deleted" => "Deleted", _ => what };

    /// One day, the newest first. The same thing twice on one day is told once.
    void DayPage(DateTime day, List<Deed> deeds, Dictionary<string, Note> notes)
    {
        _pages.Children.Add(Side.Heading(LongDay(day))); var list = deeds.DistinctBy(d => (d.What, d.Id, d.Item)).ToList(); bool whole = _logWhole.Contains(day) || list.Count <= DeedsAtOnce + 2;
        foreach (var d in whole ? list : list.Take(DeedsAtOnce)) _pages.Children.Add(DeedLine(d, notes.GetValueOrDefault(d.Id), ProjectOf(d, notes)));
        if (!whole) { var b = Btn("Show " + (list.Count - DeedsAtOnce) + " more", "Everything of this day", () => { _logWhole.Add(day); FillLog(); }); b.Margin = new Thickness(-2, 2, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left; b.Use(Button.ForegroundProperty, "IbSoft"); _pages.Children.Add(b); }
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

    /// A thing with its picture, what was done with it, and when. A click goes to it.
    Control DeedLine(Deed d, Note? n, (string? Id, string Name) project)
    {
        Border tile;
        if (n is { Media: { } file } && n.Kind != ElementKind.File) { var picture = new Image { Stretch = Stretch.UniformToFill, Width = 38, Height = 38 }; ShowSmallFile(picture, file); tile = Side.Tile(picture); }
        else tile = Side.Tile(d.What == "checked" ? "check" : n == null ? "trash" : n.IsProject && n.Album == null ? "board" : IconOf(n));
        var name = Side.Name(d.What == "checked" ? d.Item ?? "" : n == null ? d.Title : Search.TitleOf(n)); string where = d.What == "checked" && n != null && project.Id != n.Id ? Search.TitleOf(n) : project.Name; if (n != null && project.Id == n.Id) where = Boards.Open.Name;
        var line = Side.Line(tile, name, DidWord(d.What) + "  ·  " + where, Words(Hour(d.At), 12.5, "IbSoft"), () => { if (n == null) return; _board.Reveal(n); if (_board.Free == _board.Bounds.Width) CloseLog(); }, n == null ? "No longer on the board" : null);
        line.IsEnabled = n != null; if (n == null) line.Opacity = 0.65; return line;
    }
}

/// Half a year as dots, a column for each week. The more was done on a day, the larger its dot.
public sealed class DayDots : Control
{
    const int Weeks = 27; const double Left = 32, Top = 20, StepY = 13;
    DateTime _today, _first; Dictionary<DateTime, int> _much = new(); DateTime? _over, _day;
    public event Action<DateTime>? Picked;
    public DateTime? Day { get => _day; set { _day = value; InvalidateVisual(); } }
    public static DateTime First(DateTime today) => today.AddDays(-(((int)today.DayOfWeek + 6) % 7) - 7 * (Weeks - 1));

    public DayDots() { Height = Top + 7 * StepY + 8; Margin = new Thickness(0, 2, -4, 0); ToolTip.SetShowDelay(this, 150); }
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
            int n = _much.GetValueOrDefault(day); var p = At(i); double r = n == 0 ? 1.3 : Math.Min(4.8, 2.4 + 0.7 * Math.Log2(n));
            bool dim = _day != null && _day != day;
            var c = n == 0 ? Palette.Mix(Palette.Panel, Palette.SoftInk, 0.42) : Palette.Fade(Palette.Accent, dim ? 0.4 : 1);
            if (day == _over) r += n == 0 ? 1 : 0.6;
            if (Look.Glass) { double q = n == 0 ? 2.6 : Math.Min(4.5, 2.6 + 0.6 * Math.Log2(n)); g.DrawRectangle(B(n == 0 ? Palette.Fade(Palette.Ink, 0.08) : c), null, new RoundedRect(new Rect(p.X - q, p.Y - q, 2 * q, 2 * q), 2.2)); }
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
