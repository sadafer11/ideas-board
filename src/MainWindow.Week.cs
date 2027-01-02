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

/// The lines of the calendar, choosing a date, and the menu of an arrow.
public sealed partial class MainWindow
{
    static Note TopOf(Note n) { while (n.Parent?.Parent != null) n = n.Parent; return n; }

    /// A due thing: a square in the color of its project with the circle to check it off, its name, and where it is. again: fills the panel anew after a change.
    Control DueLine(Due d, bool date, Action again)
    {
        var n = d.Note; var top = TopOf(n); bool byHand = (d.Step != null || n.Progress.All == 0) && !d.Ahead; var far = Across.BoardOf(n);   // a project or list is done when its steps are
        var facts = new List<string>(); if (date && Dues.Presses(d.On, d.Done)) facts.Add(d.On == Dues.Today.AddDays(-1) ? "Yesterday" : Dues.Short(d.On)); if (d.Step != null) facts.Add(Search.TitleOf(n)); if (top != n && top.Parent != null) facts.Add(Search.TitleOf(top)); if (far != null) facts.Add(far.Name); if (facts.Count == 0) facts.Add(Boards.Open.Name); if (d.Again is { } r) facts.Add(Dues.Say(r));
        var name = Side.Name(d.Name); if (d.Done) { name.Use(TextBlock.ForegroundProperty, "IbSoft"); name.TextDecorations = TextDecorations.Strikethrough; }
        var when = new List<string>(); if (date && !Dues.Presses(d.On, d.Done)) when.Add(Dues.Short(d.On)); if (d.At is { } t) when.Add(Dues.Clock(t)); if (when.Count == 0 && d.Step == null && n.Progress is { All: > 0 } p) when.Add(p.Done + "/" + p.All);
        var end = when.Count > 0 ? Words(string.Join(", ", when), 12.5, "IbSoft") : null;
        var face = new Panel { Width = 38, Height = 38 };
        if (n is { Media: { } file } && d.Step == null && n.Kind != ElementKind.File) { var picture = new Image { Stretch = Stretch.UniformToFill, Width = 38, Height = 38 }; ShowSmallFile(picture, file); face.Children.Add(picture); face.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#66000000")) }); }
        face.Children.Add(d.Ahead ? new Icon("repeat", 15, true) { Opacity = 0.9 } : new CheckFace(d.Done));
        var check = Btn(face, d.Ahead ? "Its turn comes once the one before is done" : !byHand ? "Done when all its steps are" : d.Done ? "Not done yet" : "Check it off", () => { if (byHand) CheckOff(d, !d.Done, again); }); check.Padding = default; check.CornerRadius = default; check.Foreground = Brushes.White;
        var tile = Side.Tile(check, InColor(top));
        var line = Side.Line(tile, name, string.Join("  ·  ", facts.Distinct()), end, () => { bool narrow = _board.Free == _board.Bounds.Width; GoTo(n); if (narrow && _side is { } s) CloseSide(s); }, "Click to go to it, right-click to change its date"); if (d.Ahead) line.Opacity = 0.62;
        line.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(line).Properties.IsRightButtonPressed) return; e.Handled = true; int? step = d.Step == null ? null : n.Items!.IndexOf(d.Step);
            AskDate([n], step, e.GetPosition(_frame), again, far == null ? null : (on, at, every) => { Across.Change(far, n.Id, k => Dues.Set(k, step, on, at, every)); LookAcross(again); });
        };
        return line;
    }

    /// Something from the calendar.
    Control EventLine(CalendarEntry e, DateOnly day)
    {
        bool whole = e.AllDay || DateOnly.FromDateTime(e.Start.LocalDateTime) != day; Button line = null!;
        return line = Side.Line(Side.Tile("week"), Side.Name(e.Title), e.Place ?? (e.Calendar is { Length: > 1 } c ? c : "Calendar"), Words(whole ? "All day" : e.Start.LocalDateTime.ToString("HH:mm"), 12.5, "IbSoft"), () => EventMenu(line, e, day), EventTip(e));
    }
    static string EventTip(CalendarEntry e) => e.Title + "\n" + Calendars.Time(e) + (e.Place == null ? "" : "\n" + e.Place) + (e.Calendar == "" ? "" : "\nCalendar: " + e.Calendar);
    void EventMenu(Control line, CalendarEntry e, DateOnly day) => From(line, () => Pop(new StackPanel { MinWidth = 200, Children = { Row("Make a note of it", null, () =>
    {
        ClosePop(); if (_board.Current.IsAuto) _board.FlyTo(_board.Root);
        _board.AddElements([new Note { Title = e.Title, Body = string.Join("\n", new[] { e.AllDay ? null : Calendars.Time(e), e.Place }.OfType<string>()), Due = day }], _board.FreeSpot(), inside: false); RefillDays();
    }) } }, default));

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

    /// A day with one click, and below the days a time and how often it comes back. set: where the answer goes when it is not for this board.
    void AskDate(List<Note> list, int? step, Point at, Action? after = null, Action<DateOnly?, TimeOnly?, Every?>? set = null)
    {
        FinishEdit(true); if (list.Count == 0) return; var today = Dues.Today; var item = step is { } s ? list[0].Items![s] : null;
        var now = item != null ? item.Due : list[0].Due; var clock = item != null ? item.At : list[0].DueAt; var every = (item != null ? item.Again : list[0].Again)?.By; var month = new DateOnly((now ?? today).Year, (now ?? today).Month, 1);
        bool repeats = list.All(n => Dues.CanRepeat(n, step)), changed = false;
        void Keep(DateOnly? d) { changed = false; if (set != null) set(d, clock, every); else _board.SetDue(list, step, d, clock, every); after?.Invoke(); }
        void Set(DateOnly? d) { Read(); changed = false; ClosePop(); Keep(d); }
        var time = new TextBox { Text = clock is { } c ? Dues.Clock(c) : "", PlaceholderText = "Any time", FontSize = 13.5, Padding = new Thickness(10, 7), Width = 104, MaxLength = 8, HorizontalContentAlignment = HorizontalAlignment.Center, [!TextBox.CornerRadiusProperty] = Rounds.Of(Rounds.Item) }.Use(TextBox.BackgroundProperty, "IbGround");
        void Read() { var t = Dues.ReadClock(time.Text); if (t == clock) return; clock = t; changed = true; }
        time.LostFocus += (_, _) => { Read(); time.Text = clock is { } t ? Dues.Clock(t) : ""; }; time.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; ClosePop(); } };
        // A time or a rhythm without a day starts today, or tomorrow when that time is over.
        DateOnly First() { var d = clock is { } t && t < TimeOnly.FromDateTime(DateTime.Now) ? today.AddDays(1) : today; while (every == Every.Workday && d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(1); return d; }
        var page = new StackPanel { Width = 282, Margin = new Thickness(4) };
        void Fill()
        {
            page.Children.Clear();
            var quick = new UniformGrid { Columns = 3 }; var monday = Spans.MondayOf(today).AddDays(7);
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
            page.Children.Add(days); page.Children.Add(Gap());
            Control Line(string icon, string name, Control end) => new DockPanel { MinHeight = 38, Margin = new Thickness(8, 2, 2, 2), Children = { Docked(new Icon(icon, 15, true) { Margin = new Thickness(0, 0, 11, 0) }, Dock.Left), Docked(end, Dock.Right), Words(name, 13) } };
            (time.Parent as Panel)?.Children.Remove(time); page.Children.Add(Line("clock", "Time", time));
            if (repeats)
            {
                string Named(Every? by) => by is not { } e ? "Never" : char.ToUpperInvariant(Dues.Say(new Repeat { By = e })[0]) + Dues.Say(new Repeat { By = e })[1..]; var open = Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = Named(every) }, new Icon("right", 10, true) { RenderTransform = new RotateTransform(_askOpen ? -90 : 90), Opacity = 0.7 } } }, "How often it comes back after it was done", () => { _askOpen = !_askOpen; Read(); Fill(); }); open.Padding = new Thickness(12, 7); open.MinWidth = 104; open.HorizontalContentAlignment = HorizontalAlignment.Center; open.Use(Button.BackgroundProperty, "IbGround");
                page.Children.Add(Line("repeat", "Repeat", open));
                if (_askOpen) { var pick = Choice(Dues.Repeats.Select(r => r.Name).ToArray(), Array.FindIndex(Dues.Repeats, r => r.By == every), i => { Read(); every = Dues.Repeats[i].By; changed = true; _askOpen = false; Fill(); }, true, (_, b) => b.Padding = new Thickness(9, 6)); pick.Margin = new Thickness(2, 4, 2, 2); page.Children.Add(pick); }
            }
            if (now != null) { var none = Btn("No date", "Take the date away", () => Set(null)); Soft(none); var done = Strong(Btn("Done", "Keep it (Enter)", ClosePop)); done.Padding = new Thickness(16, 8); page.Children.Add(new DockPanel { Margin = new Thickness(2, 8, 2, 0), Children = { Docked(none, Dock.Left), Docked(done, Dock.Right), new Panel() } }); }
            else { var done = Strong(Btn("Done", "Keep it (Enter)", ClosePop)); done.Padding = new Thickness(16, 8); done.HorizontalAlignment = HorizontalAlignment.Right; done.Margin = new Thickness(2, 8, 2, 0); page.Children.Add(done); }
        }
        _askOpen = false; Fill(); Pop(page, at, closed: () => { Read(); if (changed) Keep(now ?? First()); });
    }
    bool _askOpen;   // the choice of how often is showing

    // ---------- checking off, on this board or another ----------

    /// Checks something off, and says so when it comes back by itself.
    void CheckOff(Due d, bool on, Action again)
    {
        if (Across.BoardOf(d.Note) is not { } far) { _board.SetDone(d, on); again(); return; }
        int? step = d.Step == null ? null : d.Note.Items!.IndexOf(d.Step); DateOnly? next = null;
        var back = Across.Change(far, d.Note.Id, n => next = Dues.Check(n, step is { } i ? n.Items![i] : null, on, Dues.Today), on ? "checked" : "edited", d.Name); if (back == null) { Tell("The board “" + far.Name + "” could not be changed just now."); return; }
        LookAcross(again); if (next is { } day) TellBack(d.Name, day, () => { back(); LookAcross(again); });
    }
    void TellBack(string name, DateOnly day, Action undo) => Tell("Done. “" + (name.Length > 40 ? name[..39].TrimEnd() + "…" : name) + "” is due again " + Dues.Say(day, false).Replace("Tomorrow", "tomorrow") + ".", true, ("Undo", undo));
    void CameBack(string name, DateOnly day) { int then = Note.CountVersion; TellBack(name, day, () => { if (Note.CountVersion == then) _board.Undo(); RefillDays(); }); }

    /// Shows a thing where it lies, also when that is another board.
    void GoTo(Note n)
    {
        if (Across.BoardOf(n) is { } far) { var side = _side; OpenBoard(far, true); if (_board.Root.Find(n.Id) is not { } there) return; n = there; }
        if (n.Parent == null) _board.FlyTo(n); else if (n is { IsProject: true, Album: null } && n.Children.Count > 0) _board.FlyTo(n); else _board.Reveal(n);
    }
    /// Reads the other boards again when something in them changed, without holding anything up.
    async void LookAcross(Action then) { if (await Across.Read()) then(); }
    /// The boards that the calendar and the Today page look at.
    List<Note> DayRoots => Settings.Now.AllDays ? [_board.Root, .. Across.Roots()] : [_board.Root];
    /// What shows days is filled again after something changed.
    void RefillDays() { if (_week.Open) FillWeek(); if (_day.Open) FillDay(); }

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
