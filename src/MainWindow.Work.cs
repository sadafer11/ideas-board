using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// The task board: the steps of every checklist in a project, in three columns, to drag from one to the next. It lies over the board and shows the same lists.
public sealed partial class MainWindow
{
    Pane _work = null!; readonly Border _workVeil = new Border { IsHitTestVisible = false }.Use(Border.BackgroundProperty, "IbSolid"); readonly TextBlock _workName = Words("", 20, "IbInk", Look.Project), _workSum = Words("", 13, "IbSoft"); Button _workBtn = null!;
    readonly WorkColumn[] _columns = new WorkColumn[3]; string? _workOf; readonly Border _workLists = new() { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 0, 0, 10) }; string? _workOnly;
    bool WorkOpen => _workOf != null;

    /// One of the three columns: its name, its cards, and for the first two a line to add one.
    sealed class WorkColumn
    {
        public readonly Border Box; public readonly TextBlock Count = Words("", 13, "IbSoft"); public readonly StackPanel Cards = new() { Spacing = 7 }; public readonly TextBox Add = new() { FontSize = 13.5, Padding = new Thickness(12, 9), PlaceholderText = "Add a task", TextWrapping = TextWrapping.NoWrap }; public readonly ScrollViewer Scroll;
        public WorkColumn(string name, bool adds)
        {
            var title = Words(name, 14, "IbInk", Look.Title); Count.Margin = new Thickness(9, 0, 0, 0); var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(7, 2, 0, 9), Children = { title, Count } };
            Add[!TextBox.CornerRadiusProperty] = Rounds.Of(Rounds.Item); Add.Use(TextBox.BackgroundProperty, "IbGround"); Add.Margin = new Thickness(0, 9, 0, 0); Add.IsVisible = adds;
            Scroll = new ScrollViewer { Content = Cards, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
            Box = new Border { Padding = new Thickness(10), BorderThickness = new Thickness(1.5), BorderBrush = Brushes.Transparent, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Child = new DockPanel { Children = { Docked(head, Dock.Top), Docked(Add, Dock.Bottom), Scroll } } }.Use(Border.BackgroundProperty, "IbGround");
        }
        public void Aim(bool on) { if (on) Box.Use(Border.BorderBrushProperty, "IbAccent"); else Box.BorderBrush = Brushes.Transparent; }
    }

    void BuildWork()
    {
        string[] names = ["To do", "Doing", "Done"]; var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*,12,*") };
        for (int i = 0; i < 3; i++)
        {
            var c = _columns[i] = new WorkColumn(names[i], i < 2); var to = (Stage)i; Grid.SetColumn(c.Box, i * 2); grid.Children.Add(c.Box);
            c.Add.KeyDown += (_, e) => { if (e.Key != Key.Enter) return; e.Handled = true; var text = c.Add.Text ?? ""; if (text.Trim() == "") return; c.Add.Text = ""; _board.AddStep(WorkLists().FirstOrDefault(l => l.Id == _workOnly) ?? WorkLists().FirstOrDefault(l => l.Shelf == null), text, to); FillWork(); c.Scroll.ScrollToEnd(); c.Add.Focus(); };
        }
        _workName.TextTrimming = TextTrimming.CharacterEllipsis; _workSum.Margin = new Thickness(12, 3, 0, 0); var head = new DockPanel { Margin = new Thickness(4, 0, 0, 10), Children = { Docked(IconBtn("close", "Back to the board (Esc)", CloseWork), Dock.Right), Docked(_workName, Dock.Left), _workSum } };
        _work = Panel(new Border { ClipToBounds = true, [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel), Child = new Panel { Children = { _workVeil, new DockPanel { Margin = new Thickness(18, 14, 18, 18), Children = { Docked(head, Dock.Top), Docked(_workLists, Dock.Top), grid } } } } });
        _work.Padding = default; _work.IsVisible = false; _work.Focusable = true;
        // A click in it is not a click on the board behind it.
        _work.PointerPressed += (_, e) => e.Handled = true;
    }

    /// The project or checklist it shows, as it is now: undoing makes new notes.
    Note? WorkAt => _workOf is { } id ? id == _board.Root.Id ? _board.Root : _board.Root.Find(id) : null;
    List<Note> WorkLists() => WorkAt is { } at ? BoardView.ListsIn(at) : [];

    void ToggleWork() { if (WorkOpen) CloseWork(); else ShowWork(Here_); }
    void ShowWork(Note at)
    {
        FinishEdit(true); ClosePop(); CloseWork(); if (at.Album != null) return; if (at.HasSteps) { _workOnly = null; } else if (at != _board.Current) _board.FlyTo(at); _workOnly = null;
        _workOf = at.Id; _board.Select(null); _workVeil.Opacity = Math.Max(0.55, Glass.Veil); _work.IsVisible = true; _map.Away = true; _map.Refresh(); PlaceWork(); FillWork(); _work.Opacity = 0; _work.Transitions = [new Avalonia.Animation.DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(160) }]; Dispatcher.UIThread.Post(() => _work.Opacity = 1, DispatcherPriority.Background); _work.Focus(); Sync();
    }
    void CloseWork() { if (!WorkOpen) return; _workOf = null; _work.IsVisible = false; _map.Away = false; _map.Refresh(); _corner.Opacity = _drawerPill.Opacity = 1; DropCard(); foreach (var c in _columns) c.Cards.Children.Clear(); _board.Focus(); Sync(); }
    void PlaceWork()
    {
        if (!WorkOpen) return; if (WorkAt == null) { CloseWork(); return; }
        double right = MusicRoom + 14 + (Foot < 20 ? 0 : 0), wide = Math.Max(480, Math.Min(1180, Bounds.Width - right - 28)), from = 14 + Math.Max(0, (Bounds.Width - right - 14 - wide) / 2); var m = new Thickness(from, BarHeight, 0, 78); _work.HorizontalAlignment = HorizontalAlignment.Left; if (_work.Margin != m) _work.Margin = m; if (_work.Width != wide) _work.Width = wide;
        // In a narrow window the round buttons at the left would look out from under it.
        var box = new Rect(from, BarHeight, wide, Math.Max(0, Bounds.Height - BarHeight - 78)); foreach (var c in new Control[] { _corner, _drawerPill }) c.Opacity = c.Bounds.Intersects(box) ? 0 : 1;
    }

    void FillWork()
    {
        if (!WorkOpen || _card != null) return; if (WorkAt is not { } at) { CloseWork(); return; }
        var lists = WorkLists(); if (_workOnly != null && lists.All(l => l.Id != _workOnly)) _workOnly = null; var some = _workOnly == null ? lists : lists.Where(l => l.Id == _workOnly).ToList();
        _workName.Text = at.Parent == null ? Boards.Open.Name : Search.TitleOf(at); _workName.FontFamily = Look.Project; _workName.FontSize = Look.ProjectSize(21);
        var steps = some.SelectMany(l => l.Items!.Select(i => (List: l, Step: i))).ToLookup(s => BoardView.StageOf(s.Step)); int all = steps.Sum(g => g.Count()); _workSum.Text = all == 0 ? "" : steps[Stage.Done].Count() + " of " + all + " done";
        _workLists.IsVisible = lists.Count is > 1 and < 9; if (_workLists.IsVisible) _workLists.Child = Choice(["All lists", .. lists.Select(l => Search.TitleOf(l) is var t && t.Length > 22 ? t[..21].TrimEnd() + "…" : Search.TitleOf(l))], _workOnly == null ? 0 : 1 + lists.FindIndex(l => l.Id == _workOnly), i => { _workOnly = i == 0 ? null : lists[i - 1].Id; FillWork(); }, true);
        for (int k = 0; k < 3; k++)
        {
            var c = _columns[k]; var here = steps[(Stage)k].ToList(); const int most = 80; c.Count.Text = here.Count == 0 ? "" : here.Count.ToString(); var at_ = c.Scroll.Offset; c.Cards.Children.Clear();
            if (k == 0) here = here.OrderBy(s => s.Step.Due ?? DateOnly.MaxValue).ToList();   // what has a date first
            foreach (var (l, s) in here.Take(most)) c.Cards.Children.Add(WorkCard(l, s, lists.Count > 1 && _workOnly == null));
            string? say = here.Count > most ? "and " + (here.Count - most) + " more" : here.Count > 0 ? null : all == 0 && k == 0 ? "No tasks yet. Write the first one below." : k == 1 ? "Drag here what you are working on." : k == 2 && all > 0 ? "What is done lands here." : null;
            if (say != null) { var w = Words(say, 13, "IbSoft"); w.TextWrapping = TextWrapping.Wrap; w.Margin = new Thickness(8, 6); c.Cards.Children.Add(w); } c.Scroll.Offset = at_;
        }
    }

    Control WorkCard(Note list, CheckItem step, bool named)
    {
        var top = TopOf(list); var led = list.Color != 0 || list.CustomHue != null ? list : top; bool done = step.Done;
        var ring = Btn(new StageFace(BoardView.StageOf(step), led.Color == 0 && led.CustomHue == null ? Palette.Ink : Palette.Led(led)), done ? "Not done yet" : "Check it off", () => { _board.MoveStep(list, step, done ? Stage.ToDo : Stage.Done); FillWork(); }); ring.Padding = new Thickness(4); ring.Margin = new Thickness(-4, -3, 5, 0); ring.VerticalAlignment = VerticalAlignment.Top;
        var name = Words(step.Text, 13.5, done ? "IbSoft" : "IbInk"); name.TextWrapping = TextWrapping.Wrap; name.LineHeight = 18; if (done) name.TextDecorations = TextDecorations.Strikethrough; var words = new StackPanel { Spacing = 3, Children = { name } };
        var facts = new List<string>(); if (step.Due is { } on) facts.Add(Dues.Say(on, done, step.At, step.Again)); if (named) facts.Add(Search.TitleOf(list)); if (facts.Count > 0) { var f = Words(string.Join("  ·  ", facts), 12, step.Due is { } d && Dues.Presses(d, done) ? "IbAccent" : "IbSoft"); f.TextTrimming = TextTrimming.CharacterEllipsis; words.Children.Add(f); }
        var box = new Border { Padding = new Thickness(11, 10, 11, 10), Cursor = new Cursor(StandardCursorType.Hand), [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item), Child = new DockPanel { Children = { Docked(ring, Dock.Left), words } } }.Use(Border.BackgroundProperty, "IbPanel");
        Avalonia.Automation.AutomationProperties.SetName(box, step.Text);
        box.PointerPressed += (_, e) =>
        {
            var p = e.GetCurrentPoint(box).Properties; e.Handled = true; if (p.IsRightButtonPressed) { CardMenu(list, step, e.GetPosition(_frame)); return; } if (!p.IsLeftButtonPressed) return;
            if (e.ClickCount == 2) { RenameCard(box, list, step); return; } _card = new(box, list, step, e.GetPosition(_frame), e.GetPosition(box)); e.Pointer.Capture(box);
        };
        box.PointerMoved += (_, e) => { if (_card?.Box == box) MoveCard(e.GetPosition(_frame)); };
        box.PointerReleased += (_, e) => { if (_card is not { } c || c.Box != box) return; var to = c.Face == null ? null : ColumnAt(e.GetPosition(_frame)); DropCard(); e.Pointer.Capture(null); if (to is { } stage && stage != BoardView.StageOf(step)) _board.MoveStep(list, step, stage); FillWork(); };
        box.PointerCaptureLost += (_, _) => { if (_card?.Box == box) { DropCard(); FillWork(); } };
        return box;
    }

    // ---------- dragging a card ----------

    sealed class Carried(Border box, Note list, CheckItem step, Point from, Point grip) { public readonly Border Box = box; public readonly Note List = list; public readonly CheckItem Step = step; public readonly Point From = from, Grip = grip; public Pane? Face; }
    Carried? _card;
    Stage? ColumnAt(Point p) { for (int i = 0; i < 3; i++) if (_columns[i].Box is var b && b.TranslatePoint(default, _frame) is { } o && new Rect(o, b.Bounds.Size).Inflate(6).Contains(p)) return (Stage)i; return null; }
    void MoveCard(Point p)
    {
        if (_card is not { } c) return;
        if (c.Face == null)
        {
            if (Math.Abs(p.X - c.From.X) + Math.Abs(p.Y - c.From.Y) < 6) return; var name = Words(c.Step.Text, 13.5); name.TextWrapping = TextWrapping.Wrap; name.LineHeight = 18;
            c.Face = Panel(name); c.Face.Padding = new Thickness(13, 11); c.Face.Width = c.Box.Bounds.Width; c.Face.RenderTransform = new RotateTransform(1.6); c.Box.Opacity = 0.3; _ghosts.Children.Add(c.Face);
        }
        Canvas.SetLeft(c.Face, p.X - c.Grip.X); Canvas.SetTop(c.Face, p.Y - c.Grip.Y); var at = ColumnAt(p); for (int i = 0; i < 3; i++) _columns[i].Aim(at == (Stage)i);
    }
    void DropCard() { if (_card is not { } c) return; _card = null; if (c.Face != null) _ghosts.Children.Remove(c.Face); c.Box.Opacity = 1; foreach (var k in _columns) k.Aim(false); }

    void CardMenu(Note list, CheckItem step, Point p)
    {
        var menu = new StackPanel { MinWidth = 220 }; void Add(string text, string? keys, Action act) => menu.Children.Add(Row(text, keys, () => { ClosePop(); act(); })); var now = BoardView.StageOf(step);
        foreach (var (to, name) in new[] { (Stage.ToDo, "To do"), (Stage.Doing, "Doing"), (Stage.Done, "Done") }) Add(name, now == to ? "✓" : null, () => { _board.MoveStep(list, step, to); FillWork(); });
        Part(menu); bool own = list.Shelf == null; if (own) Add("Date…", step.Due is { } d ? Dues.Short(d) : null, () => AskDate([list], list.Items!.IndexOf(step), p, FillWork)); Add("Show it on the board", null, () => { CloseWork(); _board.Reveal(list); });
        if (own) Add("Remove", null, () => { _board.RemoveStep(list, step); FillWork(); }); Pop(menu, p + new Vector(4, 4));
    }
    void RenameCard(Border box, Note list, CheckItem step)
    {
        if (list.Shelf != null) return; var words = new TextBox { Text = step.Text, FontSize = 13.5, Padding = new Thickness(4, 2), AcceptsReturn = false, TextWrapping = TextWrapping.Wrap }; bool over = false; box.Child = words;
        void End(bool keep) { if (over) return; over = true; if (keep) _board.RenameStep(list, step, words.Text ?? ""); FillWork(); }
        words.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Escape) { e.Handled = true; End(e.Key == Key.Enter); _work.Focus(); } }; words.LostFocus += (_, _) => End(true); Dispatcher.UIThread.Post(() => { words.Focus(); words.SelectAll(); }, DispatcherPriority.Input);
    }

    /// The circle of a step: empty, half full while someone is at it, full when it is done.
    sealed class StageFace : Control
    {
        readonly Stage _at; readonly Color _ink; public StageFace(Stage at, Color ink) { _at = at; _ink = ink; Width = Height = 17; IsHitTestVisible = false; }
        public override void Render(DrawingContext g) => BoardView.DrawStage(g, _at, new Point(8.5, 8.5), 7, _ink);
    }

    /// Whether what is here has checklists, asked again only after a change.
    bool HasLists(Note n) { if (_listsAt == (n, Note.CountVersion)) return _listsHere; _listsAt = (n, Note.CountVersion); bool Any(Note k) => k.Kind == ElementKind.Checklist && AddIns.Locked(k) == null || k.Own.Any(Any); return _listsHere = Any(n); }
    (Note, int) _listsAt; bool _listsHere;
}
