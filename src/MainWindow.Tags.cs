using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Tags, and the albums that fill themselves with what has them.
public sealed partial class MainWindow
{
    static Button Chip(string tag, bool on, string tip, Action act, int count = 0)
    {
        var name = new TextBlock { Text = "#" + tag, Foreground = new SolidColorBrush(Tags.ColorOf(tag)), FontSize = 13.5 }; Control inside = name;
        if (count > 0) inside = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { name, Words(count.ToString(), 12, "IbSoft") } };
        var b = Btn(inside, tip, act); b.Padding = new Thickness(10, 5); b.Margin = new Thickness(2); b.Focusable = true; b.BorderThickness = new Thickness(1.5); b.Use(Button.BackgroundProperty, on ? "IbChosen" : "IbGround"); b.BorderBrush = on ? new SolidColorBrush(Tags.ColorOf(tag)) : Brushes.Transparent; return b;
    }
    static TextBlock Small(string t) { var l = Words(t, 12.5, "IbSoft"); l.Margin = new Thickness(8, 8, 0, 0); l.TextWrapping = TextWrapping.Wrap; return l; }
    static Border Field(TextBox box, Control? after = null)
    {
        box.Background = Brushes.Transparent; box.BorderThickness = new Thickness(0); box.FontSize = 14; box.Padding = new Thickness(12, 8); box.VerticalContentAlignment = VerticalAlignment.Center; box.FontFamily = Look.Text;
        return new Border { [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Child = after == null ? box : new DockPanel { Children = { Docked(after, Dock.Right), box } } }.Use(Border.BackgroundProperty, "IbGround");
    }

    /// Which tags these have, with a box for a new one.
    void ShowTags(IReadOnlyList<Note> several, Point? at = null)
    {
        var ids = several.Select(n => _board.Real(n).Id).ToList(); if (ids.Count == 0) return; List<Note> Now() => ids.Select(_board.Root.Find).OfType<Note>().ToList();
        var chips = new WrapPanel(); var box = new TextBox { PlaceholderText = "New tag", MaxLength = Tags.Most }; var help = Small("");
        void Fill()
        {
            var list = Now(); chips.Children.Clear(); bool Has(Note n, string t) => n.Tags?.Contains(t, StringComparer.OrdinalIgnoreCase) == true; var typed = Tags.Clean(box.Text ?? "");
            var all = Tags.All(_board.Root).Select(t => t.Tag).Where(t => typed == null || t.Contains(typed, StringComparison.CurrentCultureIgnoreCase)).OrderByDescending(t => list.Any(n => Has(n, t))).Take(40).ToList();
            foreach (var t in all) { bool on = list.All(n => Has(n, t)); chips.Children.Add(Chip(t, on, on ? "Take this tag away" : "Give it this tag", () => { _board.SetTag(Now(), t, !on); box.Text = ""; Fill(); })); }
            help.Text = all.Count == 0 && typed == null ? "Type a word and press Add. The same tag on several things keeps them together, wherever they are." : typed != null && all.Count == 0 ? "Press Add to make this tag." : "Click a tag to give it or take it away.";
        }
        void Take() { if (Tags.Clean(box.Text ?? "") is { } t) { _board.SetTag(Now(), t, true); box.Text = ""; Fill(); box.Focus(); } }
        var add = Strong(Btn("Add", "Give it this tag (Enter)", Take)); add.Margin = new Thickness(4);
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Take(); e.Handled = true; } }; box.TextChanged += (_, _) => Fill(); Fill();
        var head = Small("Tags"); var r = _board.PickedRect();
        var smart = Row("Smart album of these tags…", null, () => { var has = Now().SelectMany(n => n.Tags ?? []).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); ClosePop(); ShowRule(null, null, has); }); var every = Row("All tags…", null, () => { ClosePop(); ShowAllTags(); });
        Pop(new StackPanel { Width = 300, Spacing = 6, Children = { head, Field(box, add), new ScrollViewer { Content = chips, MaxHeight = 190, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }, help, new StackPanel { Children = { Gap(), smart, every } } } }, at is { } p ? p + new Vector(4, 4) : new Point(r.Right + 18, r.Y), closed: () => _toolsFor = null);
        Dispatcher.UIThread.Post(() => box.Focus(), DispatcherPriority.Input);
    }

    /// Every tag there is: look for one, call it something else, or do away with it.
    void ShowAllTags()
    {
        FinishEdit(true); var rows = new StackPanel { Spacing = 2 }; string? naming = null, sure = null;
        void Fill()
        {
            rows.Children.Clear(); var all = Tags.All(_board.Root); if (all.Count == 0) { rows.Children.Add(Small("There are no tags yet. Click a note and press Tags to give it one.")); return; }
            foreach (var (t, count) in all)
            {
                if (naming == t)
                {
                    var box = new TextBox { Text = t, MaxLength = Tags.Most }; void Done() { naming = null; _board.RenameTag(t, box.Text ?? ""); Fill(); } var ok = Strong(Btn("Rename", "Everywhere it is used (Enter)", Done)); ok.Margin = new Thickness(4);
                    box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Done(); e.Handled = true; } }; rows.Children.Add(Field(box, ok)); Dispatcher.UIThread.Post(() => { box.Focus(); box.SelectAll(); }, DispatcherPriority.Input); continue;
                }
                var name = Chip(t, false, "Find everything with this tag", () => { ClosePop(); SearchTag(t); }, count); name.HorizontalAlignment = HorizontalAlignment.Left;
                var side = new StackPanel { Orientation = Orientation.Horizontal, Children = { IconBtn("smart", "Make a smart album of it", () => { ClosePop(); ShowRule(null, null, [t]); }), IconBtn("text", "Call it something else, everywhere", () => { naming = t; sure = null; Fill(); }), sure == t ? Btn("Sure?", "Takes this tag off everything. The things themselves stay", () => { sure = null; _board.RenameTag(t, null); Fill(); }) : IconBtn("trash", "Take this tag off everything", () => { sure = t; Fill(); }) } };
                rows.Children.Add(new DockPanel { Children = { Docked(side, Dock.Right), name } });
            }
        }
        Fill(); var head = Words("Tags", 17, "IbInk", Look.Title); head.Margin = new Thickness(10, 8, 0, 6);
        Pop(new StackPanel { Width = 340, Children = { head, new ScrollViewer { Content = rows, MaxHeight = Math.Max(200, Bounds.Height - 260), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled } } }, new Point(Bounds.Width / 2 - 170, BarHeight + 20));
    }

    readonly WrapPanel _tagRow = new() { Margin = new Thickness(4, 2), MaxHeight = 70, ClipToBounds = true };
    void FillTagRow()
    {
        _tagRow.Children.Clear(); var all = Tags.All(_inside ?? _board.Root); _tagRow.IsVisible = all.Count > 0;
        foreach (var (t, count) in all.Take(14)) _tagRow.Children.Add(Chip(t, false, "Everything with this tag", () => { _query.Text = "#" + t; _query.CaretIndex = t.Length + 1; _query.Focus(); }, count));
    }
    void SearchTag(string tag) { SearchIn(null); _query.Text = "#" + tag; _query.CaretIndex = tag.Length + 1; }

    // ---------- smart albums ----------

    /// What a smart album looks for. Without an album it makes a new one.
    void ShowRule(Note? album, Point? at, List<string>? tags = null)
    {
        FinishEdit(true); var was = album?.Rule; var rule = new SmartRule { Tags = was?.Tags.ToList() ?? tags ?? [], Kind = was?.Kind ?? "", When = was?.When ?? "", Words = was?.Words ?? "", In = was?.In }; string? id = album?.Id;
        var name = new TextBox { Text = album?.Title ?? "", PlaceholderText = "Name of the album" }; var words = new TextBox { Text = rule.Words, PlaceholderText = "Any words" }; var chips = new WrapPanel(); var found = Words("", 13); found.TextWrapping = TextWrapping.Wrap; found.VerticalAlignment = VerticalAlignment.Center;
        Button go = null!;
        void Count()
        {
            int n = _board.Matches(rule).Count; found.Text = rule.Empty ? "Choose at least one of these." : n == 0 ? "Nothing fits yet." : n == BoardView.MostSmart ? "The newest " + n + " things fit." : n + (n == 1 ? " thing fits." : " things fit."); go.IsEnabled = !rule.Empty; go.Opacity = rule.Empty ? 0.45 : 1;
        }
        void Fill()
        {
            chips.Children.Clear(); var all = Tags.All(_board.Root).Select(t => t.Tag).Union(rule.Tags, StringComparer.OrdinalIgnoreCase).Take(30).ToList();
            foreach (var t in all) { bool on = rule.Tags.Contains(t, StringComparer.OrdinalIgnoreCase); chips.Children.Add(Chip(t, on, on ? "Leave this one out" : "Show what has this tag", () => { if (on) rule.Tags.RemoveAll(k => k.Equals(t, StringComparison.OrdinalIgnoreCase)); else rule.Tags.Add(t); Fill(); Count(); })); }
            if (all.Count == 0) chips.Children.Add(Small("No tags yet. You can still choose by kind, date or words."));
        }
        void Done()
        {
            if (rule.Empty) return; rule.Words = (words.Text ?? "").Trim(); var title = (name.Text ?? "").Trim(); if (title == "") title = Suggest(rule); ClosePop();
            if (id != null) { if (_board.Root.Find(id) is not { } a) return; _board.SetRule(a, rule, title); } else _board.MakeSmart(title, rule, at);
        }
        go = Strong(Btn(album == null ? "Make the album" : "Done", album == null ? "It fills itself from now on" : "Fills it with this", Done)); words.TextChanged += (_, _) => { rule.Words = words.Text ?? ""; Count(); };
        name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Done(); e.Handled = true; } }; words.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Done(); e.Handled = true; } };
        var kinds = SmartRule.Kinds.Where(k => k.Key is not ("film" or "book" or "thing") || rule.Kind == k.Key || Uses(k.Key)).ToArray();
        var all_ = new StackPanel { Width = 400, Spacing = 5, Children = { Small(album == null ? "Smart album: it fills itself with everything on your boards that fits" : "What this album shows"), Field(name), Small("With one of these tags"), chips, Small("Kind"), Choice(kinds.Select(k => k.Name).ToArray(), Math.Max(0, Array.FindIndex(kinds, k => k.Key == rule.Kind)), i => { rule.Kind = kinds[i].Key; Count(); }, true),
            Small("Date"), Choice(SmartRule.Whens.Select(k => k.Name).ToArray(), Math.Max(0, Array.FindIndex(SmartRule.Whens, k => k.Key == rule.When)), i => { rule.When = SmartRule.Whens[i].Key; Count(); }, true), Small("With the words"), Field(words) } };
        var near = rule.In != null ? _board.Root.Find(rule.In) : null; if (near == null) { rule.In = null; near = _board.Current; while (near is { Album: not null }) near = near.Parent; if (near?.Parent == null) near = null; }
        if (near != null) { all_.Children.Add(Small("Where")); all_.Children.Add(Choice(["Everywhere", "Only in " + Short(Search.TitleOf(near))], rule.In != null ? 1 : 0, i => { rule.In = i == 1 ? near.Id : null; Count(); })); }
        all_.Children.Add(new DockPanel { Margin = new Thickness(8, 10, 0, 0), Children = { Docked(go, Dock.Right), found } }); Fill(); Count();
        Pop(new ScrollViewer { Content = all_, MaxHeight = Math.Max(240, Bounds.Height - 60), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }, at is { } p ? p + new Vector(4, 4) : new Point(Bounds.Width / 2 - 210, BarHeight + 10), closed: () => _toolsFor = null);
        bool Uses(string kind) => _board.Matches(new SmartRule { Kind = kind }).Count > 0;
        static string Suggest(SmartRule r) { var s = r.Tags.Count > 0 ? string.Join(" and ", r.Tags.Take(3)) : r.When != "" ? SmartRule.Whens.First(k => k.Key == r.When).Name : r.Words != "" ? r.Words : SmartRule.Kinds.First(k => k.Key == r.Kind).Name; return char.ToUpper(s[0]) + s[1..]; }
    }

    /// The buttons of a card in a smart album. What they do happens to the thing itself.
    void MirrorTools(List<Note> several)
    {
        var n = several[0]; if (several.Count > 1) { var count = Words(several.Count + " things", 13, "IbSoft"); count.Margin = new Thickness(12, 0, 6, 0); _toolRow.Children.Add(count); }
        else { _toolRow.Children.Add(Btn("Go to it", "Shows it where it lies", () => _board.Reveal(_board.Real(n)))); if (n.Kind is ElementKind.Link or ElementKind.File or ElementKind.Image) _toolRow.Children.Add(Btn("Open", "Opens it, like a double-click", () => _board.Open(n))); if (n.Kind == ElementKind.Image) _toolRow.Children.Add(Btn("In a window", "Keep it in view while you look at other things", () => Float(n))); }
        if (several.Any(k => k.Kind != ElementKind.Image)) _toolRow.Children.Add(Btn("Color", "Change the color", () => ShowColors(several))); _toolRow.Children.Add(Btn("Tags", "Change its tags", () => ShowTags(several)));
        _toolRow.Children.Add(Btn("Date", "When it is due", () => AskDate(several, null, new Point(_board.PickedRect().Right + 18, _board.PickedRect().Y)))); _toolRow.Children.Add(Btn("Send to", "Move the thing itself to another project (Ctrl+M)", () => ShowSend(several)));
    }
    void MirrorMenu(IReadOnlyList<Note> several, Point p, Action<string, string?, Action> add, Action line)
    {
        var n = several[0]; if (several.Count == 1) { add("Go to it", null, () => _board.Reveal(_board.Real(n))); if (n.Kind is ElementKind.Link or ElementKind.File or ElementKind.Image) add("Open", "Enter", () => _board.Open(n)); if (n.Kind == ElementKind.Image) add("Keep in a window", null, () => Float(n)); line(); }
        add("Color", null, () => ShowColors(several.ToList())); add("Tags…", null, () => ShowTags(several, p)); add("Due date", null, () => AskDate(several.ToList(), null, p)); add("Send to…", "Ctrl+M", () => ShowSend(several.ToList())); line(); add("Copy", "Ctrl+C", () => CopyNotes(several.ToList()));
    }
}
