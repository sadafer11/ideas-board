using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The calendar at the right of the board: what is due and what happens, by day, week, month or year.
public sealed partial class MainWindow
{
    Side _week = null!; readonly Grid _weekDays = new() { Margin = new Thickness(-6, 8, -6, 4) };
    readonly TextBlock _weekName = Words("", 18, "IbInk", Look.Project), _weekSum = Words("", 13, "IbSoft");
    readonly StackPanel _weekPage = new(); readonly Border _weekTabs = new() { Margin = new Thickness(0, 4, 0, 14) }; ScrollViewer _weekScroll = null!; Button _weekMore = null!;
    /// The first day that is shown, and the day of it that was clicked.
    DateOnly _calAt; DateOnly? _weekDay; List<Due> _dues = new(); bool _lateOpen, _laterOpen;
    static Reach By => Enum.IsDefined(Settings.Now.CalendarBy) ? Settings.Now.CalendarBy : Reach.Week;

    void BuildWeek()
    {
        var turn = new StackPanel { Orientation = Orientation.Horizontal, Children = { IconBtn("left", "Before (Left)", () => TurnWeek(-1)), IconBtn("right", "After (Right)", () => TurnWeek(1)) } };
        _weekName.TextTrimming = _weekSum.TextTrimming = TextTrimming.CharacterEllipsis;
        turn.Margin = new Thickness(0, -4, -8, -4); var day = new StackPanel { Spacing = 2, Children = { new DockPanel { Children = { Docked(turn, Dock.Right), _weekName } }, _weekSum } }; _weekScroll = Side.List(_weekPage); _weekScroll.Margin += new Thickness(0, 8, 0, 0); _weekPage.Margin = new Thickness(0, 0, 0, 10);
        _week = new("Calendar", "Put the calendar away (Esc)", new DockPanel { Children = { Docked(_weekTabs, Dock.Top), Docked(day, Dock.Top), Docked(_weekDays, Dock.Top), _weekScroll } }, CloseWeek);
        _week.Tools.Children.Insert(0, _weekMore = IconBtn("more", "More", () => From(_weekMore, ShowWeekMenu))); _week.Closed = () => { _weekPage.Children.Clear(); _dues = new(); };
    }

    void ToggleWeek() { if (_week.Open) CloseWeek(); else ShowWeek(); }
    void ShowWeek()
    {
        if (!_week.Open) { _weekDay = null; _lateOpen = _laterOpen = false; _calAt = Spans.Of(By, Dues.Today).From; } OpenSide(_week); PutSpans(); FillWeek(); _weekScroll.Offset = default; _ = FreshCalendars(1); if (Settings.Now.AllDays) LookAcross(FillWeek);
    }
    void CloseWeek() => CloseSide(_week);
    void PutSpans() => _weekTabs.Child = Choice(Enum.GetNames<Reach>(), (int)By, i => SpanBy((Reach)i));
    /// Another span around the same day: the one that was clicked, or today when that is in sight.
    void SpanBy(Reach by)
    {
        var (from, to) = Spans.Of(By, _calAt); var today = Dues.Today; var day = By == Reach.Day ? _calAt : _weekDay ?? (today >= from && today <= to ? today : from);
        bool chosen = (By == Reach.Day || _weekDay != null) && day != today; Settings.Now.CalendarBy = by; SaveSoon(); ShowSpan(day, chosen && by is Reach.Week or Reach.Month && chosen ? day : null); PutSpans();
    }
    void ShowSpan(DateOnly day, DateOnly? chosen = null) { _calAt = Spans.Of(By, day).From; _weekDay = chosen; FillWeek(); _weekScroll.Offset = default; }
    void TurnWeek(int by) => ShowSpan(Spans.Turn(By, _calAt, by));
    void WeekKey(KeyEventArgs e, bool ctrl)
    {
        if (e.Key == Key.Escape || ctrl && e.Key == Key.W) CloseWeek(); else if (e.Key == Key.Left) TurnWeek(-1); else if (e.Key == Key.Right) TurnWeek(1); else if (e.Key == Key.Home) ShowSpan(Dues.Today);
        else if (!ctrl && e.KeyModifiers == KeyModifiers.None && e.Key switch { Key.D => Reach.Day, Key.W => Reach.Week, Key.M => Reach.Month, Key.Y => Reach.Year, _ => (Reach?)null } is { } by) SpanBy(by); else return;
        e.Handled = true;
    }
    void ShowWeekMenu()
    {
        var menu = new StackPanel { MinWidth = 230 }; void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); }));
        Add("Go to today", "Home", () => ShowSpan(Dues.Today)); Part(menu);
        if (Boards.All.Count > 1) { Add("Only this board", Settings.Now.AllDays ? null : "✓", () => LookAtAll(false)); Add("All your boards", Settings.Now.AllDays ? "✓" : null, () => LookAtAll(true)); Part(menu); }
        if (AddIns.On(AddIns.Calendar) && Calendars.Count > 0) Add("Read the calendar again", null, async () => await UpdateCalendars(true)); Add(Calendars.Count > 0 ? "Your calendars" : "Connect a calendar", null, () => ShowConnections(AddIns.Calendar)); Add("Daily reminder", null, () => ShowSettings(InApp, "remind"));
        Pop(menu, default);
    }

    /// Whether the calendar and the Today page show this board or all of them.
    void LookAtAll(bool all) { Settings.Now.AllDays = all; SaveSoon(); RefillDays(); if (all) LookAcross(RefillDays); }

    void FillWeek()
    {
        if (!_week.Open) return; _dues = Dues.Sorted(DayRoots.SelectMany(Dues.All)); var today = Dues.Today; var by = By; var (from, to) = Spans.Of(by, _calAt); bool now = today >= from && today <= to;
        var events = new Dictionary<DateOnly, List<CalendarEntry>>(); int happens = 0;
        if (AddIns.On(AddIns.Calendar)) foreach (var e in Calendars.Events)
            {
                var d = DateOnly.FromDateTime(e.Start.LocalDateTime); if (d > to) continue; if (d < from) d = from; bool any = false;
                for (; d <= to && Calendars.IsOn(e, d); d = d.AddDays(1)) { if (!events.TryGetValue(d, out var l)) events[d] = l = []; l.Add(e); any = true; } if (any) happens++;
            }
        List<CalendarEntry> EventsOn(DateOnly d) => events.GetValueOrDefault(d) ?? []; var due = Dues.Sorted(_dues.Where(k => k.On >= from && k.On <= to).Concat(Dues.Coming(_dues, from, to))).ToLookup(k => k.On);

        // Its name, and what there is in it.
        var one = by == Reach.Day ? from : _weekDay; string Year(DateOnly d) => d.Year == today.Year ? "" : " " + d.Year;
        _weekName.Text = one is { } o ? (o.Year == today.Year ? o.DayOfWeek + " " + o.Day + " " + Months[o.Month - 1] : o.DayOfWeek.ToString()[..3] + " " + o.Day + " " + Months[o.Month - 1][..3] + Year(o)) : by switch { Reach.Week => Dues.Short(from) + " to " + Dues.Short(to), Reach.Month => Months[from.Month - 1] + " " + from.Year, _ => from.Year.ToString() };
        var counted = one is { } c ? due[c] : due.SelectMany(g => g); int open = counted.Count(k => !k.Done && !k.Ahead), done = counted.Count(k => k.Done), many = one is { } t ? EventsOn(t).Count : happens; var facts = new List<string> { Spans.Say(one != null ? Reach.Day : by, one ?? from, today) };
        if (open > 0) facts.Add(open + " to do"); if (done > 0) facts.Add(done + " done"); if (many > 0) facts.Add(many + (many == 1 ? " event" : " events")); _weekSum.Text = string.Join("  ·  ", facts); _weekName.FontFamily = Look.Project; _weekName.FontSize = Look.ProjectSize(19);

        _weekPage.Children.Clear(); _weekDays.Children.Clear(); _weekDays.ColumnDefinitions.Clear(); _weekDays.IsVisible = by == Reach.Week; Due? first = null; void Put(Due d, bool date) { first ??= d; _weekPage.Children.Add(DueLine(d, date, FillWeek)); }
        void Say(string text) { var s = Words(text, 13, "IbSoft"); s.TextWrapping = TextWrapping.Wrap; s.LineHeight = 19; s.Margin = new Thickness(8, 14); _weekPage.Children.Add(s); }
        string Tip(DateOnly d) { var on = due[d].ToList(); int n = EventsOn(d).Count; return LongDay(d.ToDateTime(default)) + (on.Count == 0 ? "" : ", " + on.Count(k => k.Done) + " of " + on.Count + " done") + (n == 0 ? "" : ", " + n + (n == 1 ? " event" : " events")); }
        void Choose(DateOnly d) { var at = _weekScroll.Offset; _weekDay = _weekDay == d ? null : d; FillWeek(); _weekScroll.Offset = by == Reach.Month ? at : default; }

        if (by == Reach.Week)
            for (int i = 0; i < 7; i++)
            {
                var d = from.AddDays(i); var on = due[d].ToList(); _weekDays.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
                var face = new DayRing { Number = d.Day, Main = d == (_weekDay ?? today), Past = d < today, Part = on.Count == 0 ? null : (double)on.Count(k => k.Done) / on.Count, HorizontalAlignment = HorizontalAlignment.Center };
                var word = Words(d.DayOfWeek.ToString()[..3], 11.5, d == today ? "IbInk" : "IbSoft"); word.HorizontalAlignment = HorizontalAlignment.Center;
                var b = Btn(new StackPanel { Spacing = 5, Children = { word, face } }, Tip(d), () => Choose(d));
                b.Padding = new Thickness(0, 4); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Center; Grid.SetColumn(b, i); _weekDays.Children.Add(b);
            }
        else if (by == Reach.Month)
        {
            var days = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 4, 4) }; foreach (var w in new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }) days.Children.Add(new Border { Height = 24, Child = Centered(Words(w, 11.5, "IbSoft")) });
            for (int i = 0; i < ((int)from.DayOfWeek + 6) % 7; i++) days.Children.Add(new Border());
            for (var d = from; d <= to; d = d.AddDays(1))
            {
                var day = d; var dots = due[d].Select(k => (Calm(TopOf(k.Note)), k.Done)).Concat(EventsOn(d).Select(_ => (Palette.SoftInk, false))).Take(3).ToList();
                var b = Btn(new MonthDay { Number = d.Day, Main = d == (_weekDay ?? today), Today = d == today, Past = d < today, Dots = dots, HorizontalAlignment = HorizontalAlignment.Center }, Tip(d), () => Choose(day)); b.Padding = new Thickness(0, 2); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Center;
                days.Children.Add(b);
            }
            _weekPage.Children.Add(days);
        }
        else if (by == Reach.Year)
        {
            var months = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 4, 6) };
            for (int m = 1; m <= 12; m++)
            {
                var start = new DateOnly(from.Year, m, 1); int length = DateTime.DaysInMonth(from.Year, m); var much = Enumerable.Range(0, length).Select(k => due[start.AddDays(k)].Count() + EventsOn(start.AddDays(k)).Count).ToArray(); int toDo = Enumerable.Range(0, length).Sum(k => due[start.AddDays(k)].Count(x => !x.Done)), busy = much.Count(x => x > 0);
                var b = Btn(new YearMonth { Start = start, Much = much, Name = Months[m - 1][..3], Today = today }, Months[m - 1] + (busy == 0 ? ": nothing yet" : ": " + busy + (busy == 1 ? " day" : " days") + " with something" + (toDo > 0 ? ", " + toDo + " to do" : "")), () => { Settings.Now.CalendarBy = Reach.Month; SaveSoon(); ShowSpan(start); PutSpans(); }); b.Padding = new Thickness(0, 6); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Center; months.Children.Add(b);
            }
            _weekPage.Children.Add(months);
        }

        var late = _dues.Where(d => !d.Done && d.On < today).ToList(); var later = _dues.Where(d => !d.Done && d.On > to).ToList(); bool around = now && (_weekDay == null || _weekDay == today);
        // What is late or comes after this is a click away.
        void Fold(string name, List<Due> some, bool open_, Action turn)
        {
            if (some.Count == 0) return; var arrow = new Icon("right", 11, true) { RenderTransform = open_ ? new RotateTransform(90) : null, Margin = new Thickness(0, 0, 4, 0) }; var n = Words(some.Count.ToString(), 13, "IbSoft"); n.Margin = new Thickness(9, 0); var title = Side.Name(name); title.VerticalAlignment = n.VerticalAlignment = VerticalAlignment.Center;
            var b = Btn(new DockPanel { Children = { Docked(arrow, Dock.Right), Docked(title, Dock.Left), n } }, open_ ? "Hide them" : "Show them", () => { turn(); var at = _weekScroll.Offset; FillWeek(); _weekScroll.Offset = at; }); b.Padding = new Thickness(8, 9); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; _weekPage.Children.Add(b); if (!open_) return;
            const int most = 60; foreach (var d in some.Take(most)) Put(d, true); if (some.Count > most) Say("and " + (some.Count - most) + " more");
        }
        if (around) Fold("Late", late, _lateOpen, () => _lateOpen = !_lateOpen);
        int listed = _weekPage.Children.Count;
        if (by == Reach.Day)
        {
            var on = due[from].ToList(); var all = EventsOn(from); var whole = all.Where(e => IsWhole(e, from)).ToList(); var timed = all.Except(whole).ToList();
            if (on.Count + whole.Count > 0) { foreach (var e in whole) _weekPage.Children.Add(EventLine(e, from)); foreach (var k in on) Put(k, false); }
            if (timed.Count > 0) { if (_weekPage.Children.Count > listed) _weekPage.Children.Add(new Border { Height = 10 }); _weekPage.Children.Add(HoursOf(timed, from)); }
        }
        else if (by != Reach.Year)
            // The days that are over are a click away.
            for (var d = _weekDay ?? (now ? today : from); d <= (_weekDay ?? to); d = d.AddDays(1))
            {
                var on = due[d].ToList(); var all = EventsOn(d); if (on.Count + all.Count == 0) continue;
                if (_weekDay == null) _weekPage.Children.Add(Side.Heading(d == today ? "Today" : d == today.AddDays(1) ? "Tomorrow" : d.DayOfWeek + " " + d.Day + " " + Months[d.Month - 1]));
                foreach (var e in all) _weekPage.Children.Add(EventLine(e, d)); foreach (var k in on) Put(k, false);
            }
        if (_weekPage.Children.Count == listed && by != Reach.Year) Say(_dues.Count == 0 && Calendars.Count == 0 ? "Nothing has a date yet. Right-click a note, or a single step of a checklist, and choose a date." : one != null ? "Nothing on this day." : now ? "Nothing more this " + by.ToString().ToLowerInvariant() + "." : "Nothing in this " + by.ToString().ToLowerInvariant() + ".");
        if (around) Fold("Later", later, _laterOpen, () => _laterOpen = !_laterOpen);
        if (Calendars.Count > 0 && (to < Calendars.From || from > Calendars.To)) Say("Events of your calendars are read from " + Calendars.From.Year + " to " + Calendars.To.Year + ".");
        _week.Tint(first is { } f && TopOf(f.Note) is var top && (top.Color != 0 || top.CustomHue != null) ? Palette.Led(top) : WallTint);
    }
    static Color Calm(Note top) => top.Color == 0 && top.CustomHue == null ? Palette.Ink : Palette.Led(top);
    static bool IsWhole(CalendarEntry e, DateOnly day) => e.AllDay || e.End - e.Start >= TimeSpan.FromHours(24);

    /// The hours of a day with what happens in them.
    Control HoursOf(List<CalendarEntry> events, DateOnly day)
    {
        var midnight = day.ToDateTime(default); var at = events.Select(e => (From: Math.Max(0, (e.Start.LocalDateTime - midnight).TotalHours), To: Math.Min(24, Math.Max((e.End.LocalDateTime - midnight).TotalHours, (e.Start.LocalDateTime - midnight).TotalHours + 0.5)))).ToList(); var beside = Spans.Beside(at);
        double? now = day == Dues.Today ? DateTime.Now.TimeOfDay.TotalHours : null; int last = (int)Math.Min(24, Math.Ceiling(at.Max(a => a.To)) + 1), first = (int)Math.Max(0, Math.Min(Math.Floor(at.Min(a => a.From)) - 1, last - 6)); var hours = new DayHours { First = first, Last = Math.Max(last, first + 6), Now = now };
        for (int i = 0; i < events.Count; i++)
        {
            var e = events[i]; Button b = null!; bool low = at[i].To - at[i].From < 0.9; var name = Side.Name(e.Title); name.TextTrimming = TextTrimming.CharacterEllipsis; name.FontSize = 13; var time = Words(Calendars.Time(e) + (e.Place == null ? "" : "  ·  " + e.Place), 12, "IbSoft"); time.TextTrimming = TextTrimming.CharacterEllipsis;
            b = Btn(low ? name : new StackPanel { Spacing = 1, Children = { name, time } }, EventTip(e), () => EventMenu(b, e, day)); b.Padding = new Thickness(10, low ? 2 : 6); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.VerticalAlignment = VerticalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = low ? VerticalAlignment.Center : VerticalAlignment.Top; b.Use(Button.BackgroundProperty, "IbGround"); b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb);
            hours.Put(b, at[i].From, at[i].To, beside[i]);
        }
        return hours;
    }

    /// The hours as lines, and what happens in them on top.
    sealed class DayHours : Panel
    {
        const double High = 46, Left = 44; public int First, Last; public double? Now; readonly List<(Control C, double From, double To, (int Column, int Of) At)> _all = []; readonly Lines _lines; public DayHours() => Children.Add(_lines = new(this));
        public void Put(Control c, double from, double to, (int, int) at) { _all.Add((c, from, to, at)); Children.Add(c); }
        Rect Place(double wide, (Control C, double From, double To, (int Column, int Of) At) k) { double w = (wide - Left - 6) / k.At.Of; return new Rect(Left + k.At.Column * w, 8 + (k.From - First) * High + 1, Math.Max(10, w - 3), Math.Max(20, (k.To - k.From) * High - 2)); }
        protected override Size MeasureOverride(Size room) { double w = double.IsFinite(room.Width) ? room.Width : 320; _lines.Measure(room); foreach (var k in _all) k.C.Measure(Place(w, k).Size); return new Size(w, (Last - First) * High + 18); }
        protected override Size ArrangeOverride(Size size) { _lines.Arrange(new Rect(size)); foreach (var k in _all) k.C.Arrange(Place(size.Width, k)); return size; }
        sealed class Lines(DayHours of) : Control
        {
            public override void Render(DrawingContext g)
            {
                var line = new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Palette.Ink, 0.09)), 1);
                for (int h = of.First; h <= of.Last; h++) { double y = Math.Round(8 + (h - of.First) * High) + 0.5; g.DrawLine(line, new Point(Left, y), new Point(Bounds.Width - 6, y)); using var t = new TextLayout((h % 24).ToString("00") + ":00", new Typeface(Look.Text), 11, new ImmutableSolidColorBrush(Palette.SoftInk)); t.Draw(g, new Point(6, y - t.Height / 2)); }
                if (of.Now is { } n && n >= of.First && n <= of.Last) { double y = 8 + (n - of.First) * High; var c = new ImmutableSolidColorBrush(Palette.Accent); g.DrawLine(new ImmutablePen(c, 1.5), new Point(Left, y), new Point(Bounds.Width - 6, y)); g.DrawEllipse(c, null, new Point(Left, y), 3.5, 3.5); }
            }
        }
    }
    /// A day of the month, with a dot for each thing on it, up to three.
    sealed class MonthDay : Control
    {
        public int Number; public bool Main, Today, Past; public List<(Color Color, bool Done)> Dots = [];
        public MonthDay() { Width = 38; Height = 38; IsHitTestVisible = false; }
        public override void Render(DrawingContext g)
        {
            static ImmutableSolidColorBrush B(Color c) => new(c); var mid = new Point(19, 15); if (Main) g.DrawEllipse(B(Palette.Ink), null, mid, 14, 14); else if (Today) g.DrawEllipse(null, new ImmutablePen(B(Palette.Fade(Palette.Ink, 0.4)), 1.5), mid, 13.5, 13.5);
            using var t = new TextLayout(Number.ToString(), new Typeface(Look.Project), Look.ProjectSize(14.5), B(Main ? Palette.Panel : Past ? Palette.SoftInk : Palette.Ink)); t.Draw(g, new Point(mid.X - t.WidthIncludingTrailingWhitespace / 2, mid.Y - t.Height / 2));
            for (int i = 0; i < Dots.Count; i++) g.DrawEllipse(B(Palette.Fade(Dots[i].Color, Dots[i].Done ? 0.4 : 1)), null, new Point(19 + (i - (Dots.Count - 1) / 2.0) * 6.5, 34.5), 2.1, 2.1);
        }
    }
    /// A month of the year as dots. The more there is on a day, the larger its dot.
    sealed class YearMonth : Control
    {
        public DateOnly Start, Today; public int[] Much = []; public new string Name = ""; const double Step = 12.5, Top = 24;
        public YearMonth() { Width = 7 * Step; Height = Top + 6 * Step; IsHitTestVisible = false; }
        public override void Render(DrawingContext g)
        {
            static ImmutableSolidColorBrush B(Color c) => new(c); bool now = Start.Year == Today.Year && Start.Month == Today.Month; using var t = new TextLayout(Name, new Typeface(Look.Title), 13.5, B(now ? Palette.Ink : Palette.SoftInk)); t.Draw(g, new Point(1, 0)); int lead = ((int)Start.DayOfWeek + 6) % 7;
            for (int i = 0; i < Much.Length; i++)
            {
                int k = i + lead, n = Much[i]; var p = new Point((k % 7 + 0.5) * Step, Top + (k / 7 + 0.5) * Step); var d = Start.AddDays(i); double r = n == 0 ? 1.5 : Math.Min(4.6, 2.9 + 0.7 * Math.Log2(n));
                g.DrawEllipse(B(n == 0 ? Palette.Fade(Palette.Ink, 0.16) : Palette.Fade(Palette.Accent, d < Today ? 0.5 : 1)), null, p, r, r); if (d == Today) g.DrawEllipse(null, new ImmutablePen(B(Palette.Ink), 1.3), p, 5.6, 5.6);
            }
        }
    }
}
