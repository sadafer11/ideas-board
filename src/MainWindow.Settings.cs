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
    readonly Pane _settings = new() { IsVisible = false };

    void BuildSettings()
    {
        _settings.Width = 348; _settings.HorizontalAlignment = HorizontalAlignment.Right; _settings.VerticalAlignment = VerticalAlignment.Top;
        _settings.Margin = new Thickness(0, BarHeight, 12, 14); _settings[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Panel); _settings.BoxShadow = BoxShadows.Parse("0 14 34 -14 #40000000");
        _settings.Use(Border.BackgroundProperty, "IbPanel");
    }

    static readonly (string Icon, string Name)[] Pages = [("image", "Look"), ("board", "Shapes and words"), ("map", "Moving around"), ("run", "Quick capture"), ("bell", "Reminders"), ("reset", "New versions"), ("folder", "Your data")];
    int _page;   // which page of the settings is showing
    void ShowSettings(int page) { _page = page; if (_settings.IsVisible && !_connections) FillSettings(); else { _settings.IsVisible = false; ToggleSettings(); } }
    void ToggleSettings()
    {
        FinishEdit(true); ClosePop();
        _settings.IsVisible = !_settings.IsVisible;
        _connections = false; if (_settings.IsVisible) FillSettings(); else { _settings.Child = null; _board.Focus(); }
    }

    /// Every change shows at once on the board behind the panel.
    void Changed(bool look = true) { if (look) ApplyTheme(); else _board.Restyle(); SaveSoon(); }

    void FillSettings()
    {
        var s = Settings.Now; var all = new StackPanel { Spacing = 7, Margin = new Thickness(18, 0, 18, 18) };
        void Head(string text) { var t = Words(text, 14, "IbInk", Look.Title); t.Margin = new Thickness(2, all.Children.Count == 0 ? 0 : 13, 0, 0); all.Children.Add(t); }
        void Slide(string low, string high, DotSlider d, Action<double> set)
        {
            d.Changed += v => { set(v); Changed(false); };
            all.Children.Add(d);
            all.Children.Add(new DockPanel { Margin = new Thickness(6, -8, 6, 0), Children = { Docked(Words(low, 12, "IbSoft"), Dock.Left), Docked(Words(high, 12, "IbSoft"), Dock.Right), new Panel() } });
        }

        _settings.Width = _connections ? 720 : 548; _settings.HorizontalAlignment = _connections ? HorizontalAlignment.Center : HorizontalAlignment.Right; _settings.Margin = new Thickness(0, BarHeight, _connections ? 0 : 12, 14); if (_connections) { FillHub(); return; }
        void Say(string text) { var t = Words(text, 12.5, "IbSoft"); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(2, -2, 0, 2); all.Children.Add(t); }
        void Button_(string text, string tip, Action act) { var b = Btn(text, tip, act); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(-6, 0, 0, 0); all.Children.Add(b); }
        switch (_page)
        {
        case 0:
        Head("Style");
        all.Children.Add(Styles_(s.Style, st => { s.Style = st; Changed(); FillSettings(); }));
        Head("Brightness");
        all.Children.Add(Choice(["Light", "Dark", "As Windows"], (int)s.Mode, i => { s.Mode = (Mode)i; Changed(); FillSettings(); }));

        Head("Background");
        {
            void Take(int i) { s.Background = i; Changed(); FillSettings(); }
            int now = s.Background ?? 0; _walls ??= Wall.IsPlain(now) ? 2 : now >= Wall.Liquid ? 1 : 0;
            all.Children.Add(Choice(["Soft", "Waves", "Plain"], _walls.Value, i => { _walls = i; FillSettings(); }));
            all.Children.Add(Walls(_walls.Value, now, Take));
            if (_walls == 2 && now == Wall.PlainOwn)
            {
                var hue = new DotSlider(0, 360, s.PlainHue); var strength = new DotSlider(0, 1, s.PlainStrength); hue.ColorAt = h => Palette.Custom(h, 0.9); strength.ColorAt = v => Palette.Custom(hue.Value, v);
                void Mix(double _) { s.PlainHue = hue.Value; s.PlainStrength = strength.Value; Wall.ForgetOwnColor(); strength.InvalidateVisual(); Changed(); }
                hue.Changed += Mix; strength.Changed += Mix;
                TextBlock Label(string t) { var l = Words(t, 12.5, "IbSoft"); l.Margin = new Thickness(6, 3, 0, -6); return l; }
                all.Children.Add(Label("Color")); all.Children.Add(hue); all.Children.Add(Label("Strength")); all.Children.Add(strength);
                all.Children.Add(Btn("Back to grey", "Takes the color out of the background", () => { s.PlainStrength = 0; Wall.ForgetOwnColor(); Changed(); FillSettings(); }));
            }
        }
        Head("See-through window");
        all.Children.Add(Choice(["Off", "Clear", "Frosted"], s.SeeThrough, i => { s.SeeThrough = i; SeeThrough(); Changed(false); FillSettings(); }));
        if (s.SeeThrough > 0) { Slide("A little", "A lot", new DotSlider(0, 1, s.SeeMuch), v => { s.SeeMuch = v; SeeThrough(); }); Say("Your desktop shows through the background while the window is not maximized."); }
        Head("Accent color");
        all.Children.Add(Tiles(Palette.AccentsNow, s.AccentNow, i => { s.AccentNow = i; Changed(); FillSettings(); }));
        if (!s.IsMainLook) { Head("Main look"); Button_("Use the app's main look", "Crystal, dark, soft mist, frosted see-through and white", () => { s.MainLook(); _walls = null; Changed(); SeeThrough(); FillSettings(); }); }

        break;
        case 1:
        Head("Lettering");
        all.Children.Add(Choice(Look.Mixes.Select(m => m.Name).ToArray(), s.LetteringNow, i => { s.LetteringNow = i; Changed(); FillSettings(); }, true, (i, b) =>
        { b.FontFamily = Look.Mixes[i].Project; b.FontSize = 18 * Look.Mixes[i].Size; b.Width = 100; b.Height = 38; b.VerticalContentAlignment = VerticalAlignment.Center; b.Padding = new Thickness(2); }));

        Head("Shape of projects");
        all.Children.Add(ShapeChoice(s.Shape, f => { _board.UseShape(f); SaveSoon(); Sync(); }));

        Head("Corners"); all.Children.Add(Choice(Rounds.Names, s.Corners, i => { s.Corners = i; Changed(); FillSettings(); }, true, (i, b) => { int was = s.Corners; s.Corners = i; b.CornerRadius = new CornerRadius(Rounds.Value(Rounds.Item)); s.Corners = was; }));
        if (Look.Glass) { Head("Panels"); Slide("Solid", "Clear", new DotSlider(0, 1, s.ClearNow), v => { s.ClearNow = v; Glass.Touch(); }); }
        else {
        Head("Dots around things");
        Slide("Straight", "Bent", new DotSlider(0, 0.9, s.Bend), v => s.Bend = v);
        Head("Dot grid");
        Slide("Open", "Dense", new DotSlider(-22, -9, -s.DotGap), v => s.DotGap = -v);
        Head("Dots near the pointer");
        Slide("Still", "Lively", new DotSlider(0, 2, s.React), v => s.React = v);
        }

        Head("Your pictures");
        all.Children.Add(Choice(["Grey at rest", "In color"], s.PicturesInColor ? 1 : 0, i => { s.PicturesInColor = i == 1; Changed(false); }));
        all.Children.Add(Choice(["Round", "Whole"], s.RoundPictures ? 0 : 1, i => { s.RoundPictures = i == 0; Changed(false); }));

        break;
        case 2:
        Head("Zooming in and out");
        Slide("Slow", "Fast", new DotSlider(-1.2, -0.15, -s.ZoomSeconds), v => s.ZoomSeconds = -v);
        Head("Line up notes while dragging");
        all.Children.Add(Choice(["On", "Off"], s.Guides ? 0 : 1, i => { s.Guides = i == 0; SaveSoon(); }));
        Head("Map of the main board");
        all.Children.Add(Choice(["Auto", "Always", "Never"], s.Map, i => { s.Map = i; Sync(); SaveSoon(); }));

        Head("Videos, music and PDFs"); Say("Videos and PDFs open in a window you can move around, and music plays at the right of the board. Or all of it opens outside the app.");
        all.Children.Add(Choice(["In the app", "Outside"], s.PlayInside ? 0 : 1, i => { s.PlayInside = i == 0; _toolsFor = null; SaveSoon(); Sync(); }));
        Head("Start videos at once"); Say("The player gets ready a moment after the app opens, so that the first video does not take seconds to start. It uses some memory for that.");
        all.Children.Add(Choice(["On", "Off"], s.PlayerReady ? 0 : 1, i => { s.PlayerReady = i == 0; if (s.PlayerReady) _early.Start(); SaveSoon(); }));

        Head("When the app opens");
        all.Children.Add(Choice(["Where I left off", "Main board"], s.StartOnMain ? 1 : 0, i => { s.StartOnMain = i == 1; SaveSoon(); }));
        break;
        case 3:
        Head("Quick capture");
        Say("Opens a small window over any other app to write an idea down.");
        all.Children.Add(Choice(Hotkey.Keys.Select(k => k.Name).ToArray(), s.CaptureKey, i => { s.CaptureKey = i; SaveSoon(); StartCapture(); }, true));
        Head("From your browser"); Say("A button in your bookmarks bar sends the page you are on to quick capture, with the words you selected.");
        if (s.FromBrowser) all.Children.Add(Choice(["On", "Off"], 0, i => { if (i == 1) { s.FromBrowser = false; FromBrowser.Set(false); SaveSoon(); FillSettings(); } }));
        Button_(s.FromBrowser ? "Show the page with the button again" : "Set up the button", "Opens a page in your browser with the button on it, to drag to your bookmarks", BrowserButton);
        Head("When you close the window");
        all.Children.Add(Choice(["Close the app", "Keep capturing"], s.StayAround ? 1 : 0, i => { s.StayAround = i == 1; SaveSoon(); ShowTray(); }));

        StartSettings(all, Head);
        break;
        case 4: CareSettings(all, Head); break;
        case 5: UpdateSettings(all, Head); break;
        default:
        Head("Names and pictures of links");
        Say("The app can ask a web page for its name and picture when you add its link.");
        all.Children.Add(Choice(["Get them", "Stay offline"], s.LinkPreviews ? 0 : 1, i => { s.LinkPreviews = i == 0; SaveSoon(); }));
        Head("Backups"); Say("A copy of all your boards is made every day the app runs.");
        Button_("Open Backups", "Look at them, go back to one, or keep a second copy somewhere else", ShowBackups);
        Head("On this PC"); Say("Your boards, pictures and settings stay in one folder.");
        Button_("Open data folder", "Where your board, pictures and settings are kept", () => { Directory.CreateDirectory(Store.Folder); Start(Store.Folder); });
        var log = Btn("Open problem log", "What went wrong and when. It has nothing from your boards in it", OpenLog); log.HorizontalAlignment = HorizontalAlignment.Left; log.Margin = new Thickness(-6, -4, 0, 0); all.Children.Add(log);
        if (File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "Other licenses.txt"))) { var made = Btn("What it is made with", "The free parts this app is built from, and their licenses", () => { Start(System.IO.Path.Combine(AppContext.BaseDirectory, "Other licenses.txt")); Start(System.IO.Path.Combine(AppContext.BaseDirectory, "Font licenses.txt")); }); made.HorizontalAlignment = HorizontalAlignment.Left; made.Margin = new Thickness(-6, -4, 0, 0); all.Children.Add(made); }
        Head("Start over with the look"); Say("Brings back the original look. Your boards and connections stay.");
        var reset = Btn("Reset the look", "Back to the original look", () => { _board.UseShape(Shape.Circle); bool preview = s.LinkPreviews, main = s.StartOnMain; Settings.Now = new Settings { Style = s.Style, LinkPreviews = preview, StartOnMain = main, Mode = s.Mode, CaptureKey = s.CaptureKey, CaptureInto = s.CaptureInto, StayAround = s.StayAround, BackupInto = s.BackupInto, TurnedOff = s.TurnedOff, Reminders = s.Reminders, RemindAt = s.RemindAt, RemindedOn = s.RemindedOn, LookForUpdates = s.LookForUpdates, PlayInside = s.PlayInside, Floats = s.Floats, Loud = s.Loud, SoundFolders = s.SoundFolders, SoundsBy = s.SoundsBy, Stops = s.Stops, FromBrowser = s.FromBrowser }; Changed(); FillSettings(); });
        reset.HorizontalAlignment = HorizontalAlignment.Left; reset.Margin = new Thickness(-6, 0, 0, 0); all.Children.Add(reset);
        break;
        }
        var pages = new StackPanel { Spacing = 2, Width = 176, Margin = new Thickness(10, 0, 0, 14) };
        void Page(string icon, string name, bool on, Action go)
        {
            var b = Btn(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 11, Children = { new Icon(icon, 17), new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } } }, name, go); ToolTip.SetTip(b, null);
            b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Padding = new Thickness(11, 9); b[!Border.CornerRadiusProperty] = Rounds.Of(Rounds.Item); b.Focusable = true; if (on) b.Use(Button.BackgroundProperty, "IbChosen"); pages.Children.Add(b);
        }
        for (int i = 0; i < Pages.Length; i++) { int k = i; Page(Pages[k].Icon, Pages[k].Name, k == _page, () => { _page = k; _settings.Child = null; FillSettings(); }); }
        pages.Children.Add(Gap()); Page("link", "Connections", false, ShowConnections);
        var version = Words("Version " + ProblemLog.Version, 12, "IbSoft"); version.Margin = new Thickness(13, 10, 0, 0); pages.Children.Add(version);

        var name = Words("Settings", Look.ProjectSize(23), "IbInk", Look.Project);
        var head = new DockPanel { Margin = new Thickness(20, 12, 10, 4), Children = { Docked(IconBtn("close", "Close (Esc)", ToggleSettings), Dock.Right), name } };
        var old = ((_settings.Child as DockPanel)?.Children[^1] as ScrollViewer)?.Offset ?? default;
        var scroll = new ScrollViewer { Content = all, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        _settings.Child = new DockPanel { Children = { Docked(head, Dock.Top), Docked(pages, Dock.Left), scroll } }; scroll.MinHeight = 340;
        if (old != default) { _settings.UpdateLayout(); scroll.Offset = old; }
    }

    /// The outlines, drawn.
    static Control ShapeChoice(Shape chosen, Action<Shape> act) => Choice(Shapes.Names, (int)chosen, i => act((Shape)i), false, (i, b) => { b.Content = new ShapePicture((Shape)i); ToolTip.SetTip(b, Shapes.Names[i]); b.Height = 42; b.Padding = new Thickness(4); b.VerticalContentAlignment = VerticalAlignment.Center; });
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
        var list = several.Where(n => n.IsProject && n.Album == null).ToList(); if (list.Count == 0) return;
        var pick = ShapeChoice(list[0].Form, f => { ClosePop(); _board.SetShape(list, f); }); pick.Width = 260;
        var head = Words("Shape", 12.5, "IbSoft"); head.Margin = new Thickness(13, 6, 0, 4); var r = _board.PickedRect();
        Pop(new StackPanel { Children = { head, pick } }, at is { } p ? p + new Vector(4, 4) : new Point(r.Right + 18, r.Y));
    }

    /// Both looks, each as a small drawing of itself.
    static Control Styles_(Skin chosen, Action<Skin> act)
    {
        var grid = new UniformGrid { Columns = 3 };
        foreach (var st in new[] { Skin.Glass, Skin.Dots, Skin.Liquid })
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
            g.Custom(new WallOperation(box, Wall.Of(Settings.Now.WallNow, dark, 160).Image, 1, 11)); var pane = Palette.Fade(dark ? Color.Parse("#15151F") : Colors.White, (dark ? 0.55 : 0.62) * (st == Skin.Liquid ? 0.55 : 1)); var rim = new Pen(B(Palette.Fade(Colors.White, dark ? 0.2 : 0.85)), 1);
            g.DrawRectangle(pane is var p1 ? B(p1) : null, rim, new RoundedRect(new Rect(box.Width * 0.12, 13, box.Width * 0.42, box.Height - 26), 9)); g.DrawRectangle(B(pane), rim, new RoundedRect(new Rect(box.Width * 0.62, 13, box.Width * 0.27, 20), 7));
            g.DrawRectangle(B(pane), rim, new RoundedRect(new Rect(box.Width * 0.62, box.Height - 29, box.Width * 0.27, 16), 8)); g.DrawRectangle(B(Color.Parse(st == Skin.Liquid ? dark ? "#7DB2FF" : "#1F62D0" : dark ? "#A392FF" : "#6A48E0")), null, new RoundedRect(new Rect(box.Width * 0.62 + 3, box.Height - 26, 20, 10), 5));
        }
    }

    int? _walls;   // which kind of background is showing: soft, waves or plain
    static Control Walls(int kind, int chosen, Action<int> act)
    {
        var list = kind switch { 0 => Wall.All.Select((w, i) => (i, w.Name)), 1 => Waves.All.Select((w, i) => (Wall.Liquid + i, w.Name)), _ => Wall.Plains.Select((w, i) => (Wall.PlainWall + i, w.Name)).Append((Wall.PlainOwn, "Your own")) };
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

    static Control Tiles(Palette.Theme[] list, int chosen, Action<int> act)
    {
        var grid = new UniformGrid { Columns = list.Length };
        for (int i = 0; i < list.Length; i++)
        {
            int k = i; var c = Palette.Dark ? list[i].Dark : list[i].Light;
            var face = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2), BorderBrush = new SolidColorBrush(i == chosen ? c : Colors.Transparent), Child = Centered(new Ellipse { Width = 20, Height = 20, Fill = new SolidColorBrush(c) }) };
            var t = Btn(face, list[i].Name, () => act(k)); t.Focusable = true; t.Padding = new Thickness(2); t.HorizontalAlignment = HorizontalAlignment.Stretch; t.HorizontalContentAlignment = HorizontalAlignment.Center;
            grid.Children.Add(t);
        }
        return grid;
    }
}
