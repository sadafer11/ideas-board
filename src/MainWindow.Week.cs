using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The week with what is due in it, choosing a date, and the menu of an arrow.
public sealed partial class MainWindow
{
    Side _week = null!; readonly Grid _weekDays = new() { Margin = new Thickness(-6, 6, -6, 14) };
    readonly TextBlock _weekName = Words("", 18, "IbInk", Look.Project), _weekSum = Words("", 13, "IbSoft");
    readonly StackPanel _weekPage = new(); readonly Border _weekTabs = new() { Margin = new Thickness(0, 12, 0, 0) }; ScrollViewer _weekScroll = null!; Button _weekMore = null!;
    DateOnly _monday; DateOnly? _weekDay; List<Due> _dues = new(); int _weekTab;

    static DateOnly MondayOf(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    void BuildWeek()
    {
        var turn = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, -8, 0), Children = { IconBtn("left", "Week before (Left)", () => TurnWeek(-7)), IconBtn("right", "Week after (Right)", () => TurnWeek(7)) } };
        _weekName.TextTrimming = _weekSum.TextTrimming = TextTrimming.CharacterEllipsis;
        turn.Margin = new Thickness(0, -4, -8, -4); var day = new StackPanel { Spacing = 2, Children = { new DockPanel { Children = { Docked(turn, Dock.Right), _weekName } }, _weekSum } }; _weekScroll = Side.List(_weekPage); _weekPage.Margin = new Thickness(0, 0, 0, 10);
        _week = new("Week", "Put the week away (Esc)", new DockPanel { Children = { Docked(_weekDays, Dock.Top), Docked(day, Dock.Top), Docked(_weekTabs, Dock.Top), _weekScroll } }, CloseWeek);
        _week.Tools.Children.Insert(0, _weekMore = IconBtn("more", "More", () => From(_weekMore, ShowWeekMenu))); _week.Closed = () => { _weekPage.Children.Clear(); _dues = new(); };
    }

    void ToggleWeek() { if (_week.Open) CloseWeek(); else ShowWeek(); }
    void ShowWeek()
    {
        if (!_week.Open) { _weekTab = 0; _weekDay = null; _monday = MondayOf(Dues.Today); } OpenSide(_week); FillWeek(); _ = FreshCalendars(1);
    }
    void CloseWeek() => CloseSide(_week);
    void TurnWeek(int days) { _monday = _monday.AddDays(days); _weekDay = null; _weekTab = 0; FillWeek(); _weekScroll.Offset = default; }
    void ThisWeek() { _monday = MondayOf(Dues.Today); TurnWeek(0); }
    void WeekKey(KeyEventArgs e, bool ctrl)
    {
        if (e.Key == Key.Escape || ctrl && e.Key == Key.W) CloseWeek(); else if (e.Key == Key.Left) TurnWeek(-7); else if (e.Key == Key.Right) TurnWeek(7); else if (e.Key == Key.Home) ThisWeek(); else return;
        e.Handled = true;
    }
    void ShowWeekMenu()
    {
        var menu = new StackPanel { MinWidth = 230 }; void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); }));
        Add("Go to this week", "Home", ThisWeek); Part(menu);
        if (AddIns.On(AddIns.Calendar) && Calendars.Count > 0) Add("Read the calendar again", null, async () => await UpdateCalendars(true)); Add(Calendars.Count > 0 ? "Your calendars" : "Connect a calendar", null, () => ShowConnections(AddIns.Calendar)); Add("Daily reminder", null, () => ShowSettings(InApp, "remind"));
        Pop(menu, default);
    }

    void FillWeek()
    {
        if (!_week.Open) return; _dues = Dues.All(_board.Root); var today = Dues.Today; var sunday = _monday.AddDays(6); bool now = _monday == MondayOf(today), calendar = AddIns.On(AddIns.Calendar);
        List<CalendarEntry> EventsOn(DateOnly d) => calendar ? Calendars.Events.Where(e => Calendars.IsOn(e, d)).ToList() : [];
        _weekDays.Children.Clear(); _weekDays.ColumnDefinitions.Clear();
        for (int i = 0; i < 7; i++)
        {
            var d = _monday.AddDays(i); var on = _dues.Where(k => k.On == d).ToList(); _weekDays.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            bool main = d == (_weekDay ?? (now ? today : null)); var face = new DayRing { Number = d.Day, Main = main, Past = d < today, Part = on.Count == 0 ? null : (double)on.Count(k => k.Done) / on.Count, HorizontalAlignment = HorizontalAlignment.Center };
            var word = Words(d.DayOfWeek.ToString()[..3], 11.5, d == today ? "IbInk" : "IbSoft"); word.HorizontalAlignment = HorizontalAlignment.Center;
            var b = Btn(new StackPanel { Spacing = 5, Children = { word, face } }, LongDay(d.ToDateTime(default)) + (on.Count == 0 ? "" : ", " + on.Count(k => k.Done) + " of " + on.Count + " done"), () => { _weekDay = _weekDay == d ? null : d; _weekTab = 0; FillWeek(); _weekScroll.Offset = default; });
            b.Padding = new Thickness(0, 4); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Center; Grid.SetColumn(b, i); _weekDays.Children.Add(b);
        }
        var late = _dues.Where(d => !d.Done && d.On < today).ToList(); var later = _dues.Where(d => !d.Done && d.On > sunday).ToList(); var here = _dues.Where(d => d.On >= _monday && d.On <= sunday).ToList();
        int off = (_monday.DayNumber - MondayOf(today).DayNumber) / 7; var facts = new List<string>(); string done = here.Count == 0 ? "" : here.Count(d => d.Done) + " of " + here.Count + (now ? " done this week" : " done");
        if (_weekDay is null && !now) { _weekName.Text = Dues.Short(_monday) + " to " + Dues.Short(sunday); facts.Add(off switch { 1 => "Next week", -1 => "Last week", > 0 => "In " + off + " weeks", _ => -off + " weeks ago" }); }
        else
        {
            var d = _weekDay ?? today; _weekName.Text = d.DayOfWeek + " " + d.Day + " " + Months[d.Month - 1]; int open = _dues.Count(k => k.On == d && !k.Done), events = EventsOn(d).Count;
            if (open > 0) facts.Add(open + " to do"); if (events > 0) facts.Add(events + (events == 1 ? " event" : " events")); if (facts.Count == 0) facts.Add(d == today ? "Nothing for today" : "Nothing to do");
        }
        if (done != "") facts.Add(done); _weekSum.Text = string.Join("  ·  ", facts); _weekName.FontFamily = Look.Project; _weekName.FontSize = Look.ProjectSize(19);
        static string With(string name, int n) => n == 0 ? name : name + "  " + n;
        _weekTabs.Child = Choice([off switch { 0 => "This week", 1 => "Next week", -1 => "Last week", _ => "The week" }, With("Late", late.Count), With("Later", later.Count)], _weekTab, i => { _weekTab = i; FillWeek(); _weekScroll.Offset = default; });

        _weekPage.Children.Clear(); Due? first = null; void Put(Due d, bool date) { first ??= d; _weekPage.Children.Add(DueLine(d, date)); }
        void Say(string text) { var t = Words(text, 13, "IbSoft"); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; t.Margin = new Thickness(8, 14); _weekPage.Children.Add(t); }
        if (_weekTab == 1) { foreach (var d in late) Put(d, true); if (late.Count == 0) Say("Nothing is late."); }
        else if (_weekTab == 2) { const int most = 60; foreach (var d in later.Take(most)) Put(d, true); if (later.Count > most) Say("and " + (later.Count - most) + " more"); if (later.Count == 0) Say("Nothing after this week."); }
        else
        {
            // The days that are over are a click on their circle away.
            for (var d = _weekDay ?? (now ? today : _monday); d <= (_weekDay ?? sunday); d = d.AddDays(1))
            {
                var on = _dues.Where(k => k.On == d).ToList(); var events = EventsOn(d); if (on.Count + events.Count == 0) continue;
                _weekPage.Children.Add(Side.Heading(d == today ? "Today" : d == today.AddDays(1) ? "Tomorrow" : d.DayOfWeek + " " + d.Day + " " + Months[d.Month - 1]));
                foreach (var e in events) _weekPage.Children.Add(EventLine(e, d)); foreach (var k in on) Put(k, false);
            }
            if (_weekPage.Children.Count == 0) Say(_dues.Count == 0 && Calendars.Count == 0 ? "Nothing has a date yet. Right-click a note, or a single step of a checklist, and choose a date." : _weekDay != null ? "Nothing on this day." : now ? "Nothing more this week." : "Nothing in this week.");
        }
        _week.Tint(first is { } f && TopOf(f.Note) is var top && (top.Color != 0 || top.CustomHue != null) ? Palette.Led(top) : WallTint);
    }
    static Note TopOf(Note n) { while (n.Parent?.Parent != null) n = n.Parent; return n; }

    /// A due thing: a square in the color of its project with the circle to check it off, its name, and where it is.
    Control DueLine(Due d, bool date)
    {
        var n = d.Note; var top = TopOf(n); bool byHand = d.Step != null || n.Progress.All == 0;   // a project or list is done when its steps are
        var facts = new List<string>(); if (date && Dues.Presses(d.On, d.Done)) facts.Add(d.On == Dues.Today.AddDays(-1) ? "Yesterday" : Dues.Short(d.On)); if (d.Step != null) facts.Add(Search.TitleOf(n)); if (top != n) facts.Add(Search.TitleOf(top)); if (facts.Count == 0) facts.Add(Boards.Open.Name);
        var name = Side.Name(d.Name); if (d.Done) { name.Use(TextBlock.ForegroundProperty, "IbSoft"); name.TextDecorations = TextDecorations.Strikethrough; }
        var end = date && !Dues.Presses(d.On, d.Done) ? Words(Dues.Short(d.On), 12.5, "IbSoft") : !byHand ? Words(n.Progress.Done + "/" + n.Progress.All, 12.5, "IbSoft") : null;
        var face = new Panel { Width = 38, Height = 38 };
        if (n is { Media: { } file } && d.Step == null && n.Kind != ElementKind.File) { var picture = new Image { Stretch = Stretch.UniformToFill, Width = 38, Height = 38 }; ShowSmallFile(picture, file); face.Children.Add(picture); face.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#66000000")) }); }
        face.Children.Add(new CheckFace(d.Done));
        var check = Btn(face, !byHand ? "Done when all its steps are" : d.Done ? "Not done yet" : "Check it off", () => { if (!byHand) return; _board.SetDone(d, !d.Done); FillWeek(); }); check.Padding = default; check.CornerRadius = default;
        bool plain = top.Color == 0 && top.CustomHue == null; var c = plain ? Palette.Mix(Palette.Root, Palette.SoftInk, 0.5) : Palette.Led(top); c = Palette.Mix(c, Colors.Black, Palette.Dark ? plain ? 0.1 : 0.34 : 0.06);
        var tile = Side.Tile(check, Look.Glass ? new ImmutableLinearGradientBrush([new ImmutableGradientStop(0, c), new ImmutableGradientStop(1, Palette.Mix(c, Colors.Black, 0.28))], 1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative)) : new ImmutableSolidColorBrush(c));
        var line = Side.Line(tile, name, string.Join("  ·  ", facts.Distinct()), end, () => { _board.Reveal(n); if (_board.Free == _board.Bounds.Width) CloseWeek(); }, "Click to go to it, right-click to change its date");
        line.PointerPressed += (_, e) => { if (!e.GetCurrentPoint(line).Properties.IsRightButtonPressed) return; e.Handled = true; AskDate([n], d.Step == null ? null : n.Items!.IndexOf(d.Step), e.GetPosition(this), FillWeek); };
        return line;
    }

    /// Something from the calendar.
    Control EventLine(CalendarEntry e, DateOnly day)
    {
        bool whole = e.AllDay || DateOnly.FromDateTime(e.Start.LocalDateTime) != day; Button line = null!;
        line = Side.Line(Side.Tile("week"), Side.Name(e.Title), e.Place ?? (e.Calendar is { Length: > 1 } c ? c : "Calendar"), Words(whole ? "All day" : e.Start.LocalDateTime.ToString("HH:mm"), 12.5, "IbSoft"), () =>
        {
            From(line, () => Pop(new StackPanel { MinWidth = 200, Children = { Row("Make a note of it", null, () =>
            {
                ClosePop(); if (_board.Current.IsAuto) _board.FlyTo(_board.Root);
                _board.AddElements([new Note { Title = e.Title, Body = string.Join("\n", new[] { e.AllDay ? null : Calendars.Time(e), e.Place }.OfType<string>()), Due = day }], _board.FreeSpot(), inside: false); FillWeek();
            }) } }, default));
        }, e.Title + "\n" + Calendars.Time(e) + (e.Place == null ? "" : "\n" + e.Place) + (e.Calendar == "" ? "" : "\nCalendar: " + e.Calendar));
        return line;
    }

    /// The circle that checks something off.
    sealed class CheckFace : Control
    {
        readonly bool _done; public CheckFace(bool done) { _done = done; IsHitTestVisible = false; }
        public override void Render(DrawingContext g)
        {
            var mid = new Point(Bounds.Width / 2, Bounds.Height / 2); var pen = new ImmutablePen(Brushes.White.ToImmutable(), 1.7, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round); g.DrawEllipse(_done ? Brushes.White : null, pen, mid, 8, 8);
            if (_done) { var tick = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#26292E")), 1.8, lineCap: PenLineCap.Round); g.DrawLine(tick, mid + new Vector(-3.4, 0.2), mid + new Vector(-1, 2.7)); g.DrawLine(tick, mid + new Vector(-1, 2.7), mid + new Vector(3.6, -2.5)); }
        }
    }
    /// A day of the week, with a ring around it for how much of it is done.
    sealed class DayRing : Control
    {
        public int Number; public bool Main, Past; public double? Part;
        public DayRing() { Width = Height = 38; IsHitTestVisible = false; }
        public override void Render(DrawingContext g)
        {
            const double r = 17; var mid = new Point(19, 19); static ImmutableSolidColorBrush B(Color c) => new(c); var ring = Palette.Accent; bool white = Settings.Now.AccentNow == Palette.White && Look.Glass; if (white) ring = Color.Parse(Palette.Dark ? "#7CC0EA" : "#2C7FB8");
            g.DrawEllipse(Main ? B(Palette.Ink) : null, new ImmutablePen(B(Palette.Fade(Palette.Ink, Part == null ? 0.10 : 0.24)), 2), mid, r, r);
            if (Part is > 0.999) g.DrawEllipse(null, new ImmutablePen(B(ring), 2), mid, r, r);
            else if (Part is > 0 and var part) { double a = part * 2 * Math.PI - Math.PI / 2; var arc = new StreamGeometry(); using (var c = arc.Open()) { c.BeginFigure(new Point(19, 19 - r), false); c.ArcTo(new Point(19 + r * Math.Cos(a), 19 + r * Math.Sin(a)), new Size(r, r), 0, part > 0.5, SweepDirection.Clockwise); c.EndFigure(false); } g.DrawGeometry(null, new ImmutablePen(B(ring), 2, lineCap: PenLineCap.Round), arc); }
            using var t = new Avalonia.Media.TextFormatting.TextLayout(Number.ToString(), new Typeface(Look.Project), Look.ProjectSize(15.5), B(Main ? Palette.Panel : Past ? Palette.SoftInk : Palette.Ink)); t.Draw(g, new Point(19 - t.WidthIncludingTrailingWhitespace / 2, 19 - t.Height / 2));
        }
    }

    // ---------- choosing a date ----------

    void AskDate(List<Note> list, int? step, Point at, Action? after = null)
    {
        FinishEdit(true); if (list.Count == 0) return; var today = Dues.Today;
        var now = step is { } s ? list[0].Items![s].Due : list[0].Due; var month = new DateOnly((now ?? today).Year, (now ?? today).Month, 1);
        void Set(DateOnly? d) { ClosePop(); _board.SetDue(list, step, d); after?.Invoke(); }
        var page = new StackPanel { Width = 282, Margin = new Thickness(4) };
        void Fill()
        {
            page.Children.Clear();
            var quick = new UniformGrid { Columns = 3 }; var monday = MondayOf(today).AddDays(7);
            foreach (var (name, d) in new[] { ("Today", today), ("Tomorrow", today.AddDays(1)), ("Monday", monday) })
            { var b = Btn(name, d.DayOfWeek + " " + Dues.Short(d), () => Set(d)); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(2); b.Use(Button.BackgroundProperty, "IbGround"); quick.Children.Add(b); }
            page.Children.Add(quick);
            var title = Words(Months[month.Month - 1] + " " + month.Year, 14); title.HorizontalAlignment = HorizontalAlignment.Center;
            page.Children.Add(new DockPanel { Margin = new Thickness(0, 7, 0, 0), Children = { Docked(Btn("‹", "Month before", () => { month = month.AddMonths(-1); Fill(); }), Dock.Left), Docked(Btn("›", "Month after", () => { month = month.AddMonths(1); Fill(); }), Dock.Right), title } });
            var days = new UniformGrid { Columns = 7 };
            foreach (var d in new[] { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" }) days.Children.Add(new Border { Height = 24, Child = Centered(Words(d, 11.5, "IbSoft")) });
            for (int i = 0; i < ((int)month.DayOfWeek + 6) % 7; i++) days.Children.Add(new Border());
            for (int k = 0; k < DateTime.DaysInMonth(month.Year, month.Month); k++)
            {
                var d = month.AddDays(k); var text = new TextBlock { Text = d.Day.ToString(), FontSize = 12.5 };
                var b = Btn(text, d.DayOfWeek + " " + Dues.Short(d), () => Set(d));
                b.Width = 38; b.Height = 32; b.Padding = new Thickness(0); b.HorizontalContentAlignment = HorizontalAlignment.Center; b.VerticalContentAlignment = VerticalAlignment.Center; b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item);
                if (d == now) Strong(b); else if (d == today) text.Use(TextBlock.ForegroundProperty, "IbAccent"); else if (d < today) b.Opacity = 0.55;
                days.Children.Add(b);
            }
            page.Children.Add(days);
            if (now != null) { var none = Btn("No date", "Take the date away", () => Set(null)); Soft(none); none.HorizontalAlignment = HorizontalAlignment.Center; none.Margin = new Thickness(0, 6, 0, 0); page.Children.Add(none); }
        }
        Fill(); Pop(page, at);
    }

    // ---------- an arrow's own menu ----------

    void ShowArrowMenu(Note from, Arrow a, Point p)
    {
        FinishEdit(true);
        var words = new TextBox { Text = a.Text ?? "", PlaceholderText = "Words on the arrow", FontSize = 14, FontFamily = Look.Text, Padding = new Thickness(11, 8), MinWidth = 210, MaxLength = 60 };
        bool gone = false; void Keep() { if (!gone) _board.SetArrowText(from, a, words.Text ?? ""); }
        words.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; ClosePop(); } };
        var menu = new StackPanel { MinWidth = 220, Children = { words, Row("Turn it around", null, () => { Keep(); gone = true; ClosePop(); _board.TurnArrow(from, a); }), Row("Remove the arrow", "Del", () => { gone = true; ClosePop(); _board.RemoveArrow(from, a); }) } };
        Pop(menu, p + new Vector(6, 6), closed: Keep);
        Dispatcher.UIThread.Post(() => { words.Focus(); words.SelectAll(); }, DispatcherPriority.Input);
    }
}
