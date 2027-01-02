using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using static IdeasBoard.Ui;

namespace IdeasBoard;

public sealed partial class MainWindow
{
    Side _settings = null!; readonly Border _setHost = new();
    void BuildSettings() => _settings = new("Settings", "Put the settings away (Esc)", _setHost, CloseSettings, () => StepOut()) { Closed = () => { _setHost.Child = null; _connections = false; _unfolded.Clear(); } };

    static readonly string[] Pages = ["Look", "Board", "App", "Data"]; const int InLook = 0, InBoard = 1, InApp = 2, InData = 3;
    /// What can be found in the settings, by name: its page, and the line that has to be open there.
    static readonly (string Name, int Page, string? Part)[] SettingsParts = [("Look", InLook, null), ("Background", InLook, null), ("Lettering", InLook, null), ("Shape of all projects", InBoard, null), ("Pictures", InBoard, null), ("Map and moving around", InBoard, null), ("Daily reminder", InApp, "remind"), ("Videos and music", InApp, null), ("Start with Windows", InApp, null), ("New versions", InApp, "updates"), ("Your data", InData, null)];
    int _page; readonly HashSet<string> _unfolded = new();   // the page that is showing, and the lines on it that are open
    void ShowSettings(int page, string? part = null) { _page = page; _connections = false; if (part != null) _unfolded.Add(part); _setHost.Child = null; OpenSide(_settings); FillSettings(); }
    void ToggleSettings() { if (_settings.Open) CloseSettings(); else ShowSettings(_page); }
    void CloseSettings() => CloseSide(_settings);
    /// One step back: from an app to all of them, from there to the settings, and then out.
    void StepOut() { if (_connections && _app != null) OpenApp(null); else if (_connections) ShowSettings(InApp); else CloseSettings(); }

    /// Every change shows at once on the board behind the panel.
    void Changed(bool look = true) { if (look) ApplyTheme(); else _board.Restyle(); SaveSoon(); }

    /// Names with what they stand for, in the order they are shown in: the way the app comes is first.
    static Control Order((string Name, int Is)[] all, int now, Action<int> act) => Choice(all.Select(a => a.Name).ToArray(), Array.FindIndex(all, a => a.Is == now), i => act(all[i].Is), false, (_, b) => b.Padding = new Thickness(2, 6));

    void FillSettings()
    {
        if (!_settings.Open) return; _settings.Back!.IsVisible = _connections; _settings.Title.Text = _connections ? _app ?? "Connections" : "Settings"; if (_connections) { FillHub(); return; }
        var s = Settings.Now; var all = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        void Head(string text) => all.Children.Add(Side.Heading(text));
        void Put(Control c, double above = 4) { c.Margin = new Thickness(8, above, 8, 4); all.Children.Add(c); }
        void Say(string text) { var t = Words(text, 12.5, "IbSoft"); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 17; Put(t, 2); }
        void Slide(string name, string low, string high, DotSlider d, Action<double> set)
        {
            d.Changed += v => { set(v); Changed(false); }; var ends = Words(low + " to " + high.ToLowerInvariant(), 12.5, "IbSoft");
            Put(new DockPanel { Children = { Docked(ends, Dock.Right), Side.Name(name) } }, 12); d.Margin = new Thickness(0, -2, 0, 2); all.Children.Add(d);
        }
        // A name with its choice beside it, in a line.
        void Pair(string name, Control choice, double wide = 206) { choice.Width = wide; Put(new DockPanel { MinHeight = 38, Children = { Docked(choice, Dock.Right), Side.Name(name) } }, 3); }
        // Something that is on or off.
        void Flip(string icon, string name, string detail, bool on, Action<bool> act) { void Go() { act(!on); FillSettings(); } var line = Side.Line(Side.Tile(icon), Side.Name(name), detail, Switch(on, name, Go), Go, detail); all.Children.Add(line); }
        // A line that leads somewhere else.
        void Lead(string icon, string name, string detail, Action act, string? tip = null) => all.Children.Add(Side.Line(Side.Tile(icon), Side.Name(name), detail, new Icon("right", 13, true) { Opacity = 0.6 }, act, tip));
        // A line that opens, with its choices under it.
        void Fold(string key, string icon, string name, string detail, Action fill)
        {
            bool open = _unfolded.Contains(key); all.Children.Add(Side.Line(Side.Tile(icon), Side.Name(name), detail, new Icon("right", 13, true) { Opacity = 0.6, RenderTransform = open ? new RotateTransform(90) : null }, () => { if (!_unfolded.Remove(key)) _unfolded.Add(key); FillSettings(); }));
            if (open) { fill(); all.Children.Add(new Border { Height = 6 }); }
        }
        void Buttons(params Button[] some) { var row = new WrapPanel(); foreach (var b in some) { Soft(b); b.Focusable = true; b.Margin = new Thickness(0, 4, 7, 2); row.Children.Add(b); } Put(row, 2); }
        switch (_page)
        {
        case InLook:
        {
            int now = s.Background ?? 0; _walls ??= Wall.IsPlain(now) ? 2 : now >= Wall.Liquid ? 1 : 0; string style = s.Style == Skin.Dots ? "Dots" : s.Style == Skin.Glass ? "Minimal" : "Crystal";
            var title = Words(style + ", " + (Palette.Dark ? "dark" : "light"), Look.ProjectSize(19), "IbInk", Look.Project); Put(title, 12);
            Put(Words(string.Join("  ·  ", new[] { Wall.NameOf(now), s.SeeThrough == 0 ? null : s.SeeThrough == 1 ? "clear" : "frosted", Palette.AccentsNow[Math.Min(s.AccentNow, Palette.AccentsNow.Length - 1)].Name.ToLowerInvariant() }.OfType<string>()), 13, "IbSoft"), -2);
            var styles = Styles_(s.Style, st => { s.Style = st; Changed(); FillSettings(); }); Put(styles, 8); styles.Margin = new Thickness(3, 8, 3, 6);
            Pair("Brightness", Order([("Dark", 1), ("Light", 0), ("Windows", 2)], (int)s.Mode, i => { s.Mode = (Mode)i; Changed(); FillSettings(); }));
            Pair("Size", Choice(Settings.Sizes.Select(z => Math.Round(z * 100).ToString()).ToArray(), Array.FindIndex(Settings.Sizes, z => Math.Abs(z - s.Size) < 0.01), i => { s.Size = Settings.Sizes[i]; Resized_(); FillSettings(); }, false, (_, b) => b.Padding = new Thickness(1, 6)));
            if (_unit < s.Size - 0.01) Say("This window is small, so the app is at " + Math.Round(_unit * 100) + "% until there is room.");
            Pair("Background", Choice(["Soft", "Waves", "Plain"], _walls.Value, i => { _walls = i; FillSettings(); }));
            var walls = Walls(_walls.Value, now, i => { s.Background = i; Changed(); FillSettings(); }); Put(walls); walls.Margin = new Thickness(3, 4, 3, 6); if (Look.Flat && _walls < 2) Say("Minimal takes only the main color of it.");
            if (_walls == 2 && now == Wall.PlainOwn)
            {
                var hue = new DotSlider(0, 360, s.PlainHue); var strength = new DotSlider(0, 1, s.PlainStrength); hue.ColorAt = h => Palette.Custom(h, 0.9); strength.ColorAt = v => Palette.Custom(hue.Value, v);
                void Mix(double _) { s.PlainHue = hue.Value; s.PlainStrength = strength.Value; Wall.ForgetOwnColor(); strength.InvalidateVisual(); Changed(); }
                hue.Changed += Mix; strength.Changed += Mix; Put(Words("Color", 12.5, "IbSoft")); all.Children.Add(hue); Put(Words("Strength", 12.5, "IbSoft")); all.Children.Add(strength);
                Buttons(Btn("Back to grey", "Takes the color out of the background", () => { s.PlainStrength = 0; Wall.ForgetOwnColor(); Changed(); FillSettings(); }));
            }
            Pair("See-through", Order([("Frosted", 2), ("Clear", 1), ("Off", 0)], s.SeeThrough, i => { s.SeeThrough = i; SeeThrough(); Changed(false); FillSettings(); }));
            if (s.SeeThrough > 0) { Slide("How much", "A little", "A lot", new DotSlider(0, 1, s.SeeMuch), v => { s.SeeMuch = v; SeeThrough(); }); Say("Your desktop shows through the background while the window is not maximized." + (Look.Flat ? " In Minimal, notes and panels stay solid." : "")); }
            Put(Side.Name("Accent color"), 12); var tiles = Tiles(Palette.AccentsNow, s.AccentNow, i => { s.AccentNow = i; Changed(); FillSettings(); }, Look.Glass ? Palette.White : 0); Put(tiles); tiles.Margin = new Thickness(3, 2, 3, 4);
            Put(Side.Name("Lettering"), 10); int first = Look.Glass ? 6 : 0; var letters = Enumerable.Range(0, Look.Mixes.Length).OrderBy(i => i != first).ToArray();
            Put(Choice(letters.Select(i => Look.Mixes[i].Name).ToArray(), Array.IndexOf(letters, s.LetteringNow), i => { s.LetteringNow = letters[i]; Changed(); FillSettings(); }, true, (i, b) => { var mix = Look.Mixes[letters[i]]; b.FontFamily = mix.Project; b.FontSize = 16 * mix.Size; b.Width = 99; b.Height = 36; b.VerticalContentAlignment = VerticalAlignment.Center; b.Padding = new Thickness(2); }));
            Put(Side.Name("Corners"), 10); string[] corners = ["Full", "Soft", "Window", "Sharp"];
            Put(Choice(corners, s.Corners, i => { s.Corners = i; Changed(); FillSettings(); }, false, (i, b) => { int was = s.Corners; s.Corners = i; b.CornerRadius = new CornerRadius(Rounds.Value(Rounds.Item)); s.Corners = was; b.Padding = new Thickness(4, 6); }));
            if (Look.Liquid) Slide("Panels", "Solid", "Clear", new DotSlider(0, 1, s.ClearNow), v => { s.ClearNow = v; Glass.Touch(); });
            if (!s.IsMainLook) Buttons(Btn("Use the app's main look", "Crystal, dark, soft mist, frosted see-through and white", () => { s.MainLook(); _walls = null; Changed(); SeeThrough(); FillSettings(); }));
            break;
        }
        case InBoard:
            Head("Projects and notes"); Put(Side.Name("Shape of projects")); Put(ShapeChoice(s.Shape, f => { _board.UseShape(f); SaveSoon(); Sync(); }));
            Flip("image", "Pictures in color", "Off: grey until you point at them", s.PicturesInColor, on => { s.PicturesInColor = on; Changed(false); });
            Flip("round", "Round pictures", "Off: the whole picture", s.RoundPictures, on => { s.RoundPictures = on; Changed(false); });
            if (!Look.Glass)
            {
                Head("Dots"); Slide("Around things", "Straight", "Bent", new DotSlider(0, 0.9, s.Bend), v => s.Bend = v); Slide("Grid", "Open", "Dense", new DotSlider(-22, -9, -s.DotGap), v => s.DotGap = -v); Slide("Near the pointer", "Still", "Lively", new DotSlider(0, 2, s.React), v => s.React = v);
            }
            Head("Moving around"); Flip("tidy", "Line up notes", "They snap in place as you drag", s.Guides, on => { s.Guides = on; SaveSoon(); });
            Pair("Small map", Choice(["Auto", "Always", "Never"], s.Map, i => { s.Map = i; Sync(); SaveSoon(); })); Slide("Zooming", "Slow", "Fast", new DotSlider(-1.2, -0.15, -s.ZoomSeconds), v => s.ZoomSeconds = -v);
            break;
        case InApp:
            Head("Reminder");
            Fold("remind", "bell", "Daily reminder", s.Reminders ? "At " + s.RemindAt + ":00" : "Off", () =>
            {
                Say("Once a day, Windows tells you what is due. It works while the app is running."); Put(Choice(["Off", .. Reminders.Hours.Select(h => h + ":00")], s.Reminders ? 1 + Math.Max(0, Array.IndexOf(Reminders.Hours, s.RemindAt)) : 0, i => { s.Reminders = i > 0; if (i > 0) s.RemindAt = Reminders.Hours[i - 1]; SaveSoon(); FillSettings(); }, false, (_, b) => b.Padding = new Thickness(2, 6)));
                Buttons(Btn("Show me one now", "What a reminder looks like", ShowReminder));
            });
            Head("Videos and music");
            Flip("film", "Play in the app", s.PlayInside ? "Videos, music and PDFs" : "They open outside the app", s.PlayInside, on => { s.PlayInside = on; _toolsFor = null; SaveSoon(); Sync(); });
            Flip("run", "Start videos at once", "Uses some memory for it", s.PlayerReady, on => { s.PlayerReady = on; if (on) _early.Start(); SaveSoon(); });
            Head("Opening and closing");
            Flip("board", "Open where I left off", "Off: always the main board", !s.StartOnMain, on => { s.StartOnMain = !on; SaveSoon(); });
            Flip("days", "Start with Windows", "Waits next to the clock", WithWindows.On, on => { if (!WithWindows.Set(on) && on) Tell("Windows did not allow this."); if (on) { s.StayAround = true; ShowTray(); } SaveSoon(); });
            Flip("float", "Keep running when closed", "Next to the clock, for the reminder", s.StayAround, on => { s.StayAround = on; SaveSoon(); ShowTray(); });
            Head("More"); Lead("link", "Connections", Apps().Sum(g => g.Apps.Count(a => a.On)) + " apps on", ShowConnections); UpdateSettings(Flip, Fold, Say, Buttons);
            Lead("smart", "Welcome tour", "The app in six steps", () => { CloseSettings(); StartTour(); });
            break;
        default:
            Head("Your boards"); Lead("reset", "Backups", "A copy is made every day", ShowBackups, "Look at them, go back to one, or keep a second copy somewhere else");
            Lead("folder", "Data folder", "Your boards, pictures and settings", () => { Directory.CreateDirectory(Store.Folder); Start(Store.Folder); }); Lead("trash", "Trash", "What you deleted", ShowTrash);
            Head("The internet"); Flip("globe", "Names and pictures of links", "Asks the page when you add its link", s.LinkPreviews, on => { s.LinkPreviews = on; SaveSoon(); });
            Head("The app"); Lead("file", "Problem log", "Nothing from your boards is in it", OpenLog, "What went wrong and when");
            if (File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "Other licenses.txt"))) Lead("book", "What it is made with", "The free parts, and their licenses", () => { Start(System.IO.Path.Combine(AppContext.BaseDirectory, "Other licenses.txt")); Start(System.IO.Path.Combine(AppContext.BaseDirectory, "Font licenses.txt")); });
            Lead("undo", "Reset the look", "Your boards and connections stay", () => { _board.UseShape(Shape.Circle); bool preview = s.LinkPreviews, main = s.StartOnMain; Settings.Now = new Settings { Style = s.Style, Size = s.Size, LinkPreviews = preview, StartOnMain = main, Mode = s.Mode, StayAround = s.StayAround, BackupInto = s.BackupInto, TurnedOff = s.TurnedOff, Reminders = s.Reminders, RemindAt = s.RemindAt, RemindedOn = s.RemindedOn, LookForUpdates = s.LookForUpdates, PlayInside = s.PlayInside, Floats = s.Floats, Loud = s.Loud, SoundFolders = s.SoundFolders, SoundsBy = s.SoundsBy, Stops = s.Stops, FromBrowser = s.FromBrowser }; _walls = null; Changed(); FillSettings(); });
            Say("Version " + ProblemLog.Version);
            break;
        }
        var tabs = Choice(Pages, _page, i => { _page = i; _unfolded.Clear(); _setHost.Child = null; FillSettings(); }); tabs.Margin = new Thickness(0, 4, 0, 4); ShowInSettings(Docked(tabs, Dock.Top), all);
    }
    /// The same page again stays where it was scrolled to.
    void ShowInSettings(Control? above, Control page)
    {
        var old = _setHost.Child is DockPanel d && d.Children[^1] is ScrollViewer was ? was.Offset : default; var scroll = Side.List(page); _settings.Tint(WallTint);
        var all = new DockPanel(); if (above != null) all.Children.Add(above); all.Children.Add(scroll); _setHost.Child = all; if (old != default) { _setHost.UpdateLayout(); scroll.Offset = old; }
    }

    /// The outlines, drawn.
    static Control ShapeChoice(Shape chosen, Action<Shape> act) => ShapeChoice(chosen, f => act(f!.Value), false);
    /// whole: a picture can also be shown as it is.
    static Control ShapeChoice(Shape? chosen, Action<Shape?> act, bool whole) => Choice(whole ? ["The whole picture", .. Shapes.Names] : Shapes.Names, (chosen is { } c ? (int)c : -1) + (whole ? 1 : 0), i => act(whole ? i == 0 ? null : (Shape)(i - 1) : (Shape)i), false, (i, b) => { if (whole) i--; b.Content = i < 0 ? new Icon("image", 21, true) : new ShapePicture((Shape)i); ToolTip.SetTip(b, i < 0 ? "The whole picture" : Shapes.Names[i]); b.Height = 42; b.Padding = new Thickness(4); b.VerticalContentAlignment = VerticalAlignment.Center; });
    sealed class ShapePicture : Control
    {
        readonly Shape _f; public ShapePicture(Shape f) { _f = f; Width = 38; Height = 28; IsHitTestVisible = false; }
        public override void Render(DrawingContext g)
        {
            var z = Shapes.Fit(_f, 26, 26, false); double k = _f is Shape.Rectangle or Shape.Pill ? 1.2 : 0.96; var r = new Rect(19 - z.Width * k / 2, 14 - z.Height * k / 2, z.Width * k, z.Height * k);
            Shapes.Draw(g, _f, null, new Pen(new SolidColorBrush(Palette.Ink), 1.8), r, 0.24);
        }
    }

    void ShowShapes(List<Note> several, Point? at = null)
    {
        var list = several.Where(BoardView.Shaped).ToList(); if (list.Count == 0) return; bool pictures = list.All(n => n.Kind == ElementKind.Image);
        var pick = ShapeChoice(pictures ? list[0].Cut : list.First(n => n.IsProject).Form, f => { ClosePop(); _board.SetShape(list, f); _toolsFor = null; Sync(); }, pictures); pick.Width = pictures ? 312 : 260;
        var head = Words("Shape", 12.5, "IbSoft"); head.Margin = new Thickness(13, 6, 0, 4); var r = _board.PickedRect();
        Pop(new StackPanel { Children = { head, pick } }, at is { } p ? p + new Vector(4, 4) : new Point(r.Right + 18, r.Y));
    }

    /// Both looks, each as a small drawing of itself.
    static Control Styles_(Skin chosen, Action<Skin> act)
    {
        var grid = new UniformGrid { Columns = 3 };
        foreach (var st in new[] { Skin.Liquid, Skin.Glass, Skin.Dots })
        {
            bool on = st == chosen; var name = st == Skin.Dots ? "Dots" : st == Skin.Glass ? "Minimal" : "Crystal";
            var b = Btn(new StackPanel { Spacing = 5, Children = { new Border { Child = new StylePicture(st), [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Padding = new Thickness(2), BorderThickness = new Thickness(2) }.Use(Border.BorderBrushProperty, on ? "IbAccent" : "IbEdge"), Centered(Words(name, 12.5, on ? "IbInk" : "IbSoft")) } }, name, () => act(st));
            ToolTip.SetTip(b, null); b.Padding = new Thickness(5); b.Focusable = true; b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; grid.Children.Add(b);
        }
        return grid;
    }
    sealed class StylePicture(Skin st) : Control
    {
        protected override Size MeasureOverride(Size a) => new(double.IsFinite(a.Width) ? a.Width : 140, 74);
        public override void Render(DrawingContext g)
        {
            var box = new Rect(Bounds.Size); bool dark = Palette.Dark; static IBrush B(Color c) => new SolidColorBrush(c); var mid = new Point(box.Width * 0.36, box.Height * 0.5);
            if (st == Skin.Dots)
            {
                var wall = Wall.Of(Settings.Now.WallNow, dark, 160); var ground = wall.Mean; var ink = dark ? Colors.White : Colors.Black; g.Custom(new WallOperation(box, wall.Image, 1, 11)); g.DrawRectangle(B(Palette.Fade(Wall.IsPlain(Settings.Now.WallNow) ? ground : BoardView.VeilColor, BoardView.Veil)), null, new RoundedRect(box, 11));
                for (double y = 7; y < box.Height; y += 9) for (double x = 7; x < box.Width; x += 9) if ((new Point(x, y) - mid) is var d && d.X * d.X + d.Y * d.Y > 30 * 30) g.DrawEllipse(B(Palette.Fade(ink, 0.3)), null, new Point(x, y), 0.9, 0.9);
                g.DrawEllipse(B(Palette.Mix(ground, Color.Parse("#A5C7E6"), 0.35)), null, mid, 23, 23); for (int i = 0; i < 28; i++) { double a = i * Math.PI / 14; g.DrawEllipse(B(Color.Parse("#3F86C4")), null, new Point(mid.X + 25 * Math.Cos(a), mid.Y + 25 * Math.Sin(a)), 1, 1); }
                g.DrawRectangle(B(Palette.Mix(ground, Colors.White, dark ? 0.08 : 0.45)), null, new RoundedRect(new Rect(box.Width * 0.66, box.Height - 25, box.Width * 0.28, 15), 7.5)); g.DrawEllipse(B(Color.Parse("#C9252C")), null, new Point(box.Width * 0.66 + 8, box.Height - 17.5), 3, 3);
                return;
            }
            if (st == Skin.Glass)
            {   // Flat: one plain color with solid cards on it.
                var flat = Wall.Of(Settings.Now.WallNow, dark, 160).Mean; IBrush On(string c, double a) => B(Palette.Mix(flat, Color.Parse(c), a)); g.DrawRectangle(B(flat), null, new RoundedRect(box, 11)); string plain = "#FFFFFF"; double much = dark ? 0.09 : 0.6;
                g.DrawEllipse(On("#4A90D9", dark ? 0.4 : 0.3), null, mid, 23, 23); g.DrawRectangle(On("#D9A62E", dark ? 0.35 : 0.3), null, new RoundedRect(new Rect(box.Width * 0.64, 13, box.Width * 0.27, 20), 6)); g.DrawRectangle(On(plain, much), null, new RoundedRect(new Rect(box.Width * 0.64, box.Height - 31, box.Width * 0.27, 18), 6)); return;
            }
            g.Custom(new WallOperation(box, Wall.Of(Settings.Now.WallNow, dark, 160).Image, 1, 11)); var pane = Palette.Fade(dark ? Color.Parse("#15151F") : Colors.White, (dark ? 0.55 : 0.62) * 0.55); var rim = new Pen(B(Palette.Fade(Colors.White, dark ? 0.2 : 0.85)), 1);
            g.DrawRectangle(pane is var p1 ? B(p1) : null, rim, new RoundedRect(new Rect(box.Width * 0.12, 13, box.Width * 0.42, box.Height - 26), 9)); g.DrawRectangle(B(pane), rim, new RoundedRect(new Rect(box.Width * 0.62, 13, box.Width * 0.27, 20), 7));
            g.DrawRectangle(B(pane), rim, new RoundedRect(new Rect(box.Width * 0.62, box.Height - 29, box.Width * 0.27, 16), 8)); g.DrawRectangle(B(Color.Parse(dark ? "#7DB2FF" : "#1F62D0")), null, new RoundedRect(new Rect(box.Width * 0.62 + 3, box.Height - 26, 20, 10), 5));
        }
    }

    int? _walls;   // which kind of background is showing: soft, waves or plain
    static Control Walls(int kind, int chosen, Action<int> act)
    {
        var list = kind switch { 0 => Wall.All.Select((w, i) => (i, w.Name)).OrderBy(w => w.i != Wall.Mist), 1 => Waves.All.Select((w, i) => (Wall.Liquid + i, w.Name)), _ => Wall.Plains.Select((w, i) => (Wall.PlainWall + i, w.Name)).Append((Wall.PlainOwn, "Your own")) };
        if (kind < 2 && Wall.OwnFile != null) list = list.Append((Wall.Own, "My desktop"));
        var grid = new UniformGrid { Columns = kind == 2 ? 5 : 3 };
        foreach (var (which, name) in list)
        {
            bool on = which == chosen;
            var b = Btn(new StackPanel { Spacing = 5, Children = { new Border { Child = new WallPicture(which == Wall.Own && kind == 1 ? Wall.LiquidOwn : which), [!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Field), Padding = new Thickness(2), BorderThickness = new Thickness(2) }.Use(Border.BorderBrushProperty, on ? "IbAccent" : "IbEdge"), Centered(Words(name, kind == 2 ? 11.5 : 12, on ? "IbInk" : "IbSoft")) } }, which == Wall.Own ? "Your desktop picture" : which == Wall.PlainOwn ? "Choose any color" : name, () => act(which));
            b.Focusable = true; b.Padding = new Thickness(kind == 2 ? 3 : 5); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; grid.Children.Add(b);
        }
        return grid;
    }
    sealed class WallPicture(int which) : Control
    {
        protected override Size MeasureOverride(Size a) => new(double.IsFinite(a.Width) ? a.Width : 80, 44);
        public override void Render(DrawingContext g) => g.Custom(new WallOperation(new Rect(Bounds.Size), Wall.Of(which, Palette.Dark, 160).Image, 1, 10));
    }

    static Control Tiles(Palette.Theme[] list, int chosen, Action<int> act, int first)
    {
        var grid = new UniformGrid { Columns = list.Length };
        foreach (int i in Enumerable.Range(0, list.Length).OrderBy(i => i != first))
        {
            int k = i; var c = Palette.Dark ? list[i].Dark : list[i].Light;
            var face = new Border { Width = 29, Height = 29, CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(2), BorderBrush = new SolidColorBrush(i == chosen ? c : Colors.Transparent), Child = Centered(new Ellipse { Width = 18, Height = 18, Fill = new SolidColorBrush(c) }) };
            var t = Btn(face, list[i].Name, () => act(k)); t.Focusable = true; t.Padding = default; t.HorizontalAlignment = HorizontalAlignment.Stretch; t.HorizontalContentAlignment = HorizontalAlignment.Center;
            grid.Children.Add(t);
        }
        return grid;
    }
}
