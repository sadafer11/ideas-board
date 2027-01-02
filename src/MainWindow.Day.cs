using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// A project that was worked in, the thing in it that was changed last, and when.
public sealed record Touched(Note Project, Note Last, DateTimeOffset At)
{
    /// The projects that were changed last. What fills itself, like the shelves of a connection, does not count.
    public static List<Touched> In(IEnumerable<Note> roots, int most)
    {
        var all = new Dictionary<Note, Touched>();
        void Walk(Note n, Note? home)
        {
            foreach (var c in n.Own)
            {
                if (c.Shelf != null || c.Guest) continue; var on = c.IsProject && c.Album == null ? c : home;
                if (on != null && (!all.TryGetValue(on, out var was) || c.Modified > was.At)) all[on] = new(on, c, c.Modified); Walk(c, on);
            }
        }
        foreach (var r in roots) Walk(r, null); return all.Values.OrderByDescending(t => t.At).Take(most).ToList();
    }
    public static string Ago(DateTimeOffset at, DateTimeOffset now)
    {
        var by = now - at; int days = DateOnly.FromDateTime(now.LocalDateTime).DayNumber - DateOnly.FromDateTime(at.LocalDateTime).DayNumber;
        return by.TotalMinutes < 2 ? "just now" : by.TotalMinutes < 60 ? (int)by.TotalMinutes + " min ago" : days == 0 ? (int)by.TotalHours + " h ago" : days == 1 ? "yesterday" : days < 7 ? days + " days ago" : Dues.Short(DateOnly.FromDateTime(at.LocalDateTime));
    }
}

/// The Today page at the right of the board: what happens today, what is due or late, and the projects that were worked on last.
public sealed partial class MainWindow
{
    Side _day = null!; readonly StackPanel _dayPage = new() { Margin = new Thickness(0, 0, 0, 10) }; ScrollViewer _dayScroll = null!; Button _dayMore = null!, _dayBtn = null!; DateOnly _dayOf; bool _dayLate;
    readonly TextBlock _dayName = Words("", 26, "IbInk", Look.Project), _dayDate = Words("", 14, "IbSoft"), _daySum = Words("", 13, "IbSoft");
    readonly DispatcherTimer _dayAgain = new() { Interval = TimeSpan.FromMilliseconds(250) };

    void BuildDay()
    {
        _dayScroll = Side.List(_dayPage); _dayScroll.Margin += new Thickness(0, 8, 0, 0); _dayDate.Margin = new Thickness(10, 0, 0, 3); _dayDate.VerticalAlignment = VerticalAlignment.Bottom; _daySum.TextWrapping = TextWrapping.Wrap;
        var head = new StackPanel { Spacing = 2, Margin = new Thickness(0, 2, 0, 0), Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { _dayName, _dayDate } }, _daySum } };
        _day = new("Today", "Put this away (Esc)", new DockPanel { Children = { Docked(head, Dock.Top), _dayScroll } }, CloseDay) { Closed = () => _dayPage.Children.Clear() };
        _day.Tools.Children.Insert(0, _dayMore = IconBtn("more", "More", () => From(_dayMore, ShowDayMenu)));
        _dayAgain.Tick += (_, _) => { if (_board.Busy || _editing != null) return; _dayAgain.Stop(); var at = _weekScroll.Offset; RefillDays(); _weekScroll.Offset = at; };
    }
    void ToggleDay() { if (_day.Open) CloseDay(); else ShowDay(); }
    void ShowDay() { if (!_day.Open) _dayLate = false; OpenSide(_day); FillDay(); _dayScroll.Offset = default; _ = FreshCalendars(1); if (Settings.Now.AllDays) LookAcross(FillDay); }
    void CloseDay() => CloseSide(_day);
    /// Something on the board changed while its dates are showing.
    void DayChanged() { if (!_day.Open && !_week.Open) return; _dayAgain.Stop(); _dayAgain.Start(); }

    void ShowDayMenu()
    {
        var menu = new StackPanel { MinWidth = 230 }; void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); }));
        if (Boards.All.Count > 1) { Add("Only this board", Settings.Now.AllDays ? null : "✓", () => LookAtAll(false)); Add("All your boards", Settings.Now.AllDays ? "✓" : null, () => LookAtAll(true)); Part(menu); }
        Add("Calendar", "Ctrl+W", ShowWeek); Add("Reminders", null, () => ShowSettings(InApp, "remind")); Add(Calendars.Count > 0 ? "Your calendars" : "Connect a calendar", null, () => ShowConnections(AddIns.Calendar)); Pop(menu, default);
    }

    /// A square in the color of a project.
    static IBrush InColor(Note top)
    {
        bool plain = top.Color == 0 && top.CustomHue == null; var c = plain ? Palette.Mix(Palette.Root, Palette.SoftInk, 0.5) : Palette.Led(top); c = Palette.Mix(c, Colors.Black, Palette.Dark ? plain ? 0.1 : 0.34 : 0.06);
        return Look.Liquid ? new ImmutableLinearGradientBrush([new ImmutableGradientStop(0, c), new ImmutableGradientStop(1, Palette.Mix(c, Colors.Black, 0.28))], 1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative)) : new ImmutableSolidColorBrush(c);
    }

    void FillDay()
    {
        if (!_day.Open) return; var today = _dayOf = Dues.Today; var at = _dayScroll.Offset; var roots = DayRoots; var all = Dues.Sorted(roots.SelectMany(Dues.All));
        var late = all.Where(d => !d.Done && d.On < today).ToList(); var due = all.Where(d => d.On == today).ToList(); int open = due.Count(d => !d.Done), done = due.Count - open;
        var events = AddIns.On(AddIns.Calendar) ? Calendars.Events.Where(e => Calendars.IsOn(e, today)).ToList() : [];
        _dayName.Text = today.DayOfWeek.ToString(); _dayName.FontFamily = Look.Project; _dayName.FontSize = Look.ProjectSize(25); _dayDate.Text = today.Day + " " + Months[today.Month - 1];
        var facts = new List<string>(); if (late.Count > 0) facts.Add(late.Count + " late"); if (open > 0) facts.Add(open + " to do"); if (done > 0) facts.Add(done + " done"); if (events.Count > 0) facts.Add(Count(events.Count, "event")); if (Settings.Now.AllDays && Boards.All.Count > 1) facts.Add("all your boards"); _daySum.Text = string.Join("  ·  ", facts); _daySum.IsVisible = facts.Count > 0;

        _dayPage.Children.Clear(); void Head(string text) => _dayPage.Children.Add(Side.Heading(text));
        void Say(string text) { var s = Words(text, 13, "IbSoft"); s.TextWrapping = TextWrapping.Wrap; s.LineHeight = 19; s.Margin = new Thickness(8, 10); _dayPage.Children.Add(s); }
        if (late.Count > 0)
        {   // A long tail of late things must not push today out of sight.
            Head("Late"); const int few = 3; foreach (var d in _dayLate || late.Count <= few + 1 ? late : late.Take(few)) _dayPage.Children.Add(DueLine(d, true, FillDay));
            if (!_dayLate && late.Count > few + 1) { var b = Btn("Show " + (late.Count - few) + " more", "Everything that is late", () => { _dayLate = true; FillDay(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(-2, 2, 0, 0); b.Use(Button.ForegroundProperty, "IbSoft"); _dayPage.Children.Add(b); }
        }
        if (events.Count + due.Count > 0)
        {   // By the clock, events and things to do together. What has no time comes first.
            Head("Today"); var lines = events.Select(e => (At: IsWhole(e, today) || DateOnly.FromDateTime(e.Start.LocalDateTime) != today ? TimeOnly.MinValue : TimeOnly.FromDateTime(e.Start.LocalDateTime), Done: false, Line: (Func<Control>)(() => EventLine(e, today)))).Concat(due.Select(d => (At: d.At ?? TimeOnly.MinValue, d.Done, Line: (Func<Control>)(() => DueLine(d, false, FillDay))))).OrderBy(l => l.Done).ThenBy(l => l.At);
            foreach (var l in lines) _dayPage.Children.Add(l.Line());
        }
        else
        {
            var next = all.FirstOrDefault(d => !d.Done && d.On > today); Say(next == null ? late.Count > 0 ? "Nothing else is due today." : "Nothing is due today. Right-click a note, or a step of a checklist, to give it a date." : "Nothing" + (late.Count > 0 ? " else" : "") + " is due today. Next comes:"); if (next != null) _dayPage.Children.Add(DueLine(next, true, FillDay));
        }
        var last = Touched.In(roots, 4); if (last.Count > 0) { Head("Go on with"); _dayPage.Children.Add(GoOnCard(last[0])); foreach (var t in last.Skip(1)) _dayPage.Children.Add(GoOnLine(t)); }
        var first = late.Concat(due).FirstOrDefault(d => !d.Done)?.Note ?? last.FirstOrDefault()?.Project; _day.Tint(first != null && TopOf(first) is var top && (top.Color != 0 || top.CustomHue != null) ? Palette.Led(top) : WallTint);
        _dayScroll.Offset = at;
    }

    static string WhereOf(Touched t) { var far = Across.BoardOf(t.Project); var top = TopOf(t.Project); return string.Join("  ·  ", new[] { top != t.Project && top.Parent != null ? Search.TitleOf(top) : null, far?.Name, Touched.Ago(t.At, DateTimeOffset.Now) }.OfType<string>()); }
    /// Into the project, with what was changed last chosen.
    void GoOn(Touched t) { bool narrow = _board.Free == _board.Bounds.Width; GoTo(t.Project); if (t.Last != t.Project && _board.Root.Find(t.Last.Id) is { } n && n.Parent?.Album == null) _board.Select(n); if (narrow) CloseDay(); }
    static Border WhiteTile(string icon, Note top) { var t = Side.Tile(new Icon(icon, 16, true), InColor(top)); Avalonia.Controls.Documents.TextElement.SetForeground(t, Brushes.White); return t; }
    Control GoOnLine(Touched t) => Side.Line(WhiteTile("board", TopOf(t.Project)), Side.Name(Search.TitleOf(t.Project)), WhereOf(t), t.Project.Progress is { All: > 0 } p ? Words(p.Done + "/" + p.All, 12.5, "IbSoft") : null, () => GoOn(t), "Go on with it");
    /// The project that was worked on last, larger than the rest.
    Control GoOnCard(Touched t)
    {
        static TextBlock White(string text, double size, double strength = 1, FontFamily? font = null) => new() { Text = text, FontSize = size, Foreground = new ImmutableSolidColorBrush(Palette.Fade(Colors.White, strength)), FontFamily = font ?? Look.Buttons, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var words = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center, Children = { White(Search.TitleOf(t.Project), Look.ProjectSize(19), 1, Look.Project), White((t.Last != t.Project ? "Last: " + Search.TitleOf(t.Last) + "  ·  " : "") + WhereOf(t), 12.5, 0.8) } };
        var go = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = new ImmutableSolidColorBrush(Palette.Fade(Colors.White, 0.2)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Child = new Border { Child = new Icon("right", 13, true) } }; Avalonia.Controls.Documents.TextElement.SetForeground(go, Brushes.White);
        var all = new DockPanel { Children = { Docked(go, Dock.Right), words } }; if (t.Project.Progress is { All: > 0 } p) words.Children.Add(new PartBar((double)p.Done / p.All) { Margin = new Thickness(0, 6, 0, 0) });
        var b = Btn(new Border { Child = all, Padding = new Thickness(15, 13), Background = InColor(TopOf(t.Project)), [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item) }, "Continue: " + Search.TitleOf(t.Project), () => GoOn(t)); ToolTip.SetTip(b, "Go on with it"); b.Padding = default; b.Margin = new Thickness(6, 3, 6, 6); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; return b;
    }
    /// How much is done, as a thin line.
    sealed class PartBar(double part) : Control
    {
        protected override Size MeasureOverride(Size room) => new(0, 3);
        public override void Render(DrawingContext g) { var all = new Rect(Bounds.Size); g.DrawRectangle(new ImmutableSolidColorBrush(Palette.Fade(Colors.White, 0.25)), null, new RoundedRect(all, 1.5)); if (part > 0) g.DrawRectangle(Brushes.White, null, new RoundedRect(all.WithWidth(Math.Max(3, all.Width * part)), 1.5)); }
    }
}
