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
    readonly Panel _week = new() { IsVisible = false };
    readonly TextBlock _weekName = Words("This week", 22, "IbInk", Look.Project), _weekSum = Words("", 12.5, "IbSoft");
    readonly StackPanel _weekPage = new() { Spacing = 12 };
    Pane _weekBox = null!; DateOnly _monday; List<Due> _dues = new();

    static DateOnly MondayOf(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    void BuildWeek()
    {
        var back = new Border { Background = Brushes.Transparent }; back.PointerPressed += (_, _) => CloseWeek();
        _weekName.Margin = new Thickness(0, 0, 14, 0);
        var turn = new StackPanel { Orientation = Orientation.Horizontal, Children = { Btn("‹", "Week before (Left)", () => TurnWeek(-7)), Btn("Today", "Back to this week (Home)", () => { _monday = MondayOf(Dues.Today); FillWeek(); }), Btn("›", "Week after (Right)", () => TurnWeek(7)), IconBtn("close", "Close (Esc)", CloseWeek) } };
        var head = new DockPanel { Margin = new Thickness(6, 2, 0, 10), Children = { Docked(turn, Dock.Right), Docked(_weekName, Dock.Left), _weekSum } };
        _weekBox = Panel(new DockPanel { Children = { Docked(head, Dock.Top), new ScrollViewer { Content = _weekPage, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled } } }, 26);
        _weekBox.Padding = new Thickness(16, 12, 14, 14); _weekBox.HorizontalAlignment = HorizontalAlignment.Center; _weekBox.VerticalAlignment = VerticalAlignment.Top; _weekBox.Margin = new Thickness(10);
        _week.Children.Add(back); _week.Children.Add(_weekBox);
    }

    void ShowWeek()
    {
        FinishEdit(true); ClosePop(); if (_search.IsVisible) CloseSearch(); if (_settings.IsVisible) ToggleSettings();
        _weekBox.Width = Math.Min(1180, Bounds.Width - 30); _weekBox.MaxHeight = Math.Max(300, Bounds.Height - 40);
        _weekName.FontFamily = Look.Project; _weekName.FontSize = Look.ProjectSize(24);
        _monday = MondayOf(Dues.Today); _week.IsVisible = true; FillWeek(); _ = FreshCalendars(1);
    }
    void CloseWeek() { _week.IsVisible = false; _weekPage.Children.Clear(); _dues = new(); _board.Focus(); }
    void TurnWeek(int days) { _monday = _monday.AddDays(days); FillWeek(); }
    void WeekKey(KeyEventArgs e, bool ctrl)
    {
        if (e.Key == Key.Escape || ctrl && e.Key == Key.W) CloseWeek(); else if (e.Key == Key.Left) TurnWeek(-7); else if (e.Key == Key.Right) TurnWeek(7); else if (e.Key == Key.Home) { _monday = MondayOf(Dues.Today); FillWeek(); }
        e.Handled = e.Key != Key.Tab;
    }

    void FillWeek()
    {
        _dues = Dues.All(_board.Root); var today = Dues.Today; var sunday = _monday.AddDays(6); bool now = _monday == MondayOf(today);
        _weekPage.Children.Clear();
        int off = (_monday.DayNumber - MondayOf(today).DayNumber) / 7;
        _weekName.Text = off switch { 0 => "This week", 1 => "Next week", -1 => "Last week", _ => Dues.Short(_monday) + " to " + Dues.Short(sunday) };
        var here = _dues.Where(d => d.On >= _monday && d.On <= sunday).ToList();
        _weekSum.Text = here.Count == 0 ? "" : here.Count(d => d.Done) + " of " + here.Count + " done";

        var late = now ? _dues.Where(d => !d.Done && d.On < _monday).ToList() : [];
        if (late.Count > 0) _weekPage.Children.Add(Strip("Late", late, true));

        var days = new UniformGrid { Columns = 7 };
        for (int i = 0; i < 7; i++)
        {
            var day = _monday.AddDays(i); bool isToday = day == today;
            var name = Words(day.DayOfWeek.ToString()[..3], 12.5, isToday ? "IbAccent" : "IbSoft"); var number = Words(day.Day.ToString(), 22, isToday ? "IbAccent" : "IbInk", Look.Project); number.FontSize = Look.ProjectSize(24);
            var list = new StackPanel { Spacing = 5, Margin = new Thickness(0, 7, 0, 0) };
            if (AddIns.On(AddIns.Calendar)) foreach (var ev in Calendars.Events.Where(ev => Calendars.IsOn(ev, day)).Take(12)) list.Children.Add(EventCard(ev, day));
            foreach (var d in _dues.Where(d => d.On == day)) list.Children.Add(DueCard(d));
            var column = new Border { [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Padding = new Thickness(8, 9, 8, 10), Margin = new Thickness(i == 0 ? 0 : 3, 0, i == 6 ? 0 : 3, 0), MinHeight = 250, BorderThickness = new Thickness(1.5),
                Child = new StackPanel { Children = { new DockPanel { Margin = new Thickness(4, 0), Children = { Docked(name, Dock.Right), number } }, list } } }.Use(Border.BackgroundProperty, "IbGround");
            if (isToday) column.Use(Border.BorderBrushProperty, "IbAccent"); else column.BorderBrush = Brushes.Transparent;
            if (day < today) column.Opacity = 0.8;
            days.Children.Add(column);
        }
        _weekPage.Children.Add(days);
        var later = _dues.Where(d => !d.Done && d.On > sunday).ToList();
        if (later.Count > 0) _weekPage.Children.Add(Strip("After this", later.Take(12).ToList(), true, later.Count - 12));
        if (_dues.Count == 0 && Calendars.Count == 0) { var tip = Words("Nothing has a date yet. Right-click a note, or a single step of a checklist, and choose a date.", 13.5, "IbSoft"); tip.TextWrapping = TextWrapping.Wrap; tip.Margin = new Thickness(8, 2); _weekPage.Children.Add(tip); }
    }

    Control Strip(string title, List<Due> list, bool dates, int more = 0)
    {
        var row = new WrapPanel(); foreach (var d in list) { var c = DueCard(d, dates); c.Width = 210; c.Margin = new Thickness(0, 0, 6, 6); row.Children.Add(c); }
        if (more > 0) row.Children.Add(Words("and " + more + " more", 12.5, "IbSoft"));
        var head = Words(title, 14, title == "Late" ? "IbAccent" : "IbInk", Look.Title); head.Margin = new Thickness(6, 0, 0, 6);
        return new StackPanel { Children = { head, row } };
    }

    /// A due thing: its circle to check off, its name, the project it is in, and its picture when it has one.
    Border DueCard(Due d, bool date = false)
    {
        var n = d.Note; var top = n; while (top.Parent?.Parent != null) top = top.Parent;
        var light = Palette.Led(top); bool press = Dues.Presses(d.On, d.Done);
        var ring = new Avalonia.Controls.Shapes.Ellipse { Width = 13, Height = 13, StrokeThickness = 1.6, Stroke = new SolidColorBrush(d.Done ? light : Palette.SoftInk), Fill = d.Done ? new SolidColorBrush(light) : Brushes.Transparent };
        // A project or list is done when its steps are.
        bool byHand = d.Step != null || n.Progress.All == 0;
        var check = Btn(ring, !byHand ? "Done when all its steps are" : d.Done ? "Not done yet" : "Check it off", () => { if (!byHand) return; _board.SetDone(d, !d.Done); FillWeek(); });
        check.Padding = new Thickness(6); check.VerticalAlignment = VerticalAlignment.Top; check.Margin = new Thickness(-2, -1, 2, 0);
        var name = Words(d.Name, 13.5, d.Done ? "IbSoft" : "IbInk", Look.Text); name.TextWrapping = TextWrapping.Wrap; name.MaxLines = 3; name.TextTrimming = TextTrimming.CharacterEllipsis; name.LineHeight = 17; if (d.Done) name.TextDecorations = TextDecorations.Strikethrough;
        var facts = new List<string>(); if (date) facts.Add(Dues.Short(d.On)); if (d.Step != null) facts.Add(Search.TitleOf(n)); if (top != n || d.Step == null && n.IsProject) { if (top != n) facts.Add(Search.TitleOf(top)); } if (!byHand) facts.Add(n.Progress.Done + "/" + n.Progress.All);
        var words = new StackPanel { Spacing = 1, Margin = new Thickness(0, 3, 2, 0), Children = { name } };
        if (facts.Count > 0) { var f = Words(string.Join(" · ", facts.Distinct()), 11.5, press && date ? "IbAccent" : "IbSoft"); f.TextTrimming = TextTrimming.CharacterEllipsis; words.Children.Add(f); }
        var all = new StackPanel { Spacing = 5 };
        if (n is { Media: { } file } && d.Step == null && n.Kind != ElementKind.File)
        {
            var picture = new Image { Stretch = Stretch.UniformToFill, Height = 74 }; ShowSmallFile(picture, file);
            all.Children.Add(new Border { Height = 74, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Thumb), ClipToBounds = true, Child = picture }.Use(Border.BackgroundProperty, "IbEdge"));
        }
        all.Children.Add(new DockPanel { Children = { Docked(check, Dock.Left), words } });
        var card = new Border { Child = all, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item), Padding = new Thickness(5, 5, 6, 7), Cursor = new Cursor(StandardCursorType.Hand) }.Use(Border.BackgroundProperty, "IbPanel");
        if (date) card.Use(Border.BackgroundProperty, "IbGround");
        ToolTip.SetTip(card, "Click to go to it, right-click to change its date");
        card.PointerPressed += (_, e) =>
        {
            if (e.Source is Visual v && (v == check || v == ring)) return;
            e.Handled = true;
            if (e.GetCurrentPoint(card).Properties.IsRightButtonPressed) AskDate([n], d.Step == null ? null : n.Items!.IndexOf(d.Step), e.GetPosition(this), FillWeek);
            else { CloseWeek(); _board.Reveal(n); }
        };
        return card;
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
            if (now != null) { var none = Btn("No date", "Take the date away", () => Set(null)); none.HorizontalAlignment = HorizontalAlignment.Center; none.Margin = new Thickness(0, 6, 0, 0); page.Children.Add(none); }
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
