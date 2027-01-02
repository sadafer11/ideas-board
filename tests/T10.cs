using IdeasBoard; using Avalonia.Media;
static class T10 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  {
    // The second look: its own choices, and words that stay readable on it.
    var keep = Settings.Now; Settings.Now = new Settings { Style = Skin.Dots, Accent = 1, Lettering = 3 };
    Ok(new Settings().Style == Skin.Glass && new Settings().WallNow == 0, "starts with the minimal look");
    Settings.Now.Style = Skin.Glass; Ok(Settings.Now.AccentNow == 5 && Look.Mixes[Settings.Now.LetteringNow].Name == "Clean", "glass has choices of its own");
    Settings.Now.WallNow = 203; Settings.Now.AccentNow = 4; Settings.Now.Style = Skin.Dots; Ok(Settings.Now.AccentNow == 1 && Settings.Now.WallNow == 203, "the dots keep their own accent, the background is shared");
    static double Lum(Color c) { static double F(byte b) { double v = b / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); } return 0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B); }
    static double Apart(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
    Settings.Now.Style = Skin.Glass; double worst = 99, soft = 99, over = 99, button = 99; string where = "";
    foreach (bool dark in new[] { false, true }) for (int w = 0; w < Wall.All.Length; w++)
    {
        Settings.Now.WallNow = w; Settings.Now.GlassClear = 1; Palette.Apply(dark);
        var g = Wall.All[w]; foreach (var c in (dark ? g.DarkSpots.Select(x => x.C).Append(g.Dark) : g.LightSpots.Select(x => x.C).Append(g.Light)).Select(c => Color.FromUInt32(0xFF000000 | c)))
        { worst = Math.Min(worst, Apart(Palette.Ink, c)); double q = Apart(Palette.SoftInk, Glass.Over(c)); if (q < soft) { soft = q; where = g.Name + dark; } }
        over = Math.Min(over, Apart(Palette.Ink, Glass.Over(dark ? Colors.White : Colors.Black)));
        for (int a = 0; a < Palette.AccentsNow.Length; a++) { Settings.Now.GlassAccent = a; Palette.Apply(dark); button = Math.Min(button, Apart(Palette.OnAccent, Palette.Accent)); }
    }
    Console.WriteLine($"contrast on glass: board {worst:0.0} soft {soft:0.0} ({where}) over a picture {over:0.0} buttons {button:0.0}");
    Ok(worst >= 4.5 && soft >= 4.5, "words readable on every background"); Ok(over >= 4.5, "words readable with any picture behind the glass"); Ok(button >= 4.5, "words on accent buttons");
    Settings.Now = new Settings { Style = Skin.Glass }; Palette.Apply(false); var top = new Note { Title = "Plan", W = 400 }; var all = new Note { Title = "Main board" }; all.Add(top); top.Add(new Note { Title = "First", Body = "Some words" }); top.Add(new Note { Title = "Second", X = 420, Y = 80 }); all.Link();
    var file = "/tmp/ex16.png"; System.IO.File.Delete(file); _ = BoardView.Export(top, BoardView.Paper.Picture, file); for (int k = 0; k < 40 && !System.IO.File.Exists(file); k++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); System.Threading.Thread.Sleep(50); }
    Ok(System.IO.File.Exists(file) && new System.IO.FileInfo(file).Length > 5000, "a project as a picture, in glass");
    Settings.Now = keep; Palette.Apply(false);
  }
  {
    // Folders are albums, also inside each other.
    var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ibn" + Guid.NewGuid().ToString("N")[..6]); var sub = System.IO.Path.Combine(dir, "Sub"); System.IO.Directory.CreateDirectory(System.IO.Path.Combine(sub, "Deep")); System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "a.pdf"), "x"); System.IO.File.WriteAllText(System.IO.Path.Combine(sub, "b.txt"), "y");
    ThingSet Read(string p) => System.Threading.Tasks.Task.Run(() => Sets.ReadFolder(p)).Result.Set!;
    var root = new Note { Title = "Main board" }; root.Link(); var v = new BoardView(new BoardFile { Root = root }); var top = Sets.FolderNote(dir); v.AddElements([top], new Avalonia.Point(200, 200)); var opened = new List<string>(); v.FolderOpened += n => opened.Add(n.Title);
    Ok(top.Album != null && top.Parent == root && Sets.FolderOf(top) == dir, "a folder becomes an album on the board");
    Sets.Keep(Read(dir)); Ok(v.FillFolder(Sets.ByShelf(top.Shelf!.Of)!) == 2 && top.Children[0] is { Album: not null } s0 && Sets.FolderOf(s0) == sub && top.Children[1].Kind == ElementKind.File, "with its files, and its folders as albums"); var inner = top.Children[0];
    v.FlyTo(top); v.FlyTo(inner); Ok(opened.SequenceEqual(new[] { top.Title, "Sub" }) && top.Album!.Open && inner.Album!.Open, "a folder inside opens within the one around it");
    Sets.Keep(Read(sub)); v.FillFolder(Sets.ByShelf(inner.Shelf!.Of)!); Ok(inner.Children.Count == 2 && inner.Album!.Panel.Width == top.Album!.Panel.Width / top.K && inner.Album.Panel.Height * top.K >= top.Album.Panel.Height - 1, "and takes its place");
    Ok(Sets.TopFolders().Count(f => f.Id == dir || f.Id == sub) == 1, "the hub lists only the outer one");
    System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "c.zip"), "z"); System.IO.File.Delete(System.IO.Path.Combine(dir, "a.pdf")); Sets.Keep(Read(dir)); v.FillFolder(Sets.ByShelf(top.Shelf.Of)!); Ok(top.Children.Count == 2 && top.Children.Any(c => c.Title == "c.zip") && top.Children.Contains(inner) && inner.Children.Count == 2, "new files come, gone ones go, and what is inside stays");
    var copy = BoardView.Copy(inner); Ok(Sets.FolderOf(copy) == sub && copy.Children.Count == 2, "a copy is still that folder");
    Store.Save(new BoardFile { Root = root }); var back = Store.Load(out _).Root.Find(inner.Id); Ok(back is { Album: not null } && Sets.FolderOf(back) == sub, "kept on disk");
    var old = new Note { Kind = ElementKind.File, Title = "Old", FilePath = sub, Body = "Folder" }; var root2 = new Note { Title = "Main board" }; root2.Add(old); root2.Link(); var v2 = new BoardView(new BoardFile { Root = root2 }); v2.AsFolder(old, sub); Ok(old.Album != null && old.Kind == ElementKind.Text && Sets.FolderOf(old) == sub, "a folder card from before opens as an album"); v2.Undo(); Ok(v2.Root.Children[0].Kind == ElementKind.File, "which can be undone");
    System.IO.Directory.Delete(dir, true); Ok(System.Threading.Tasks.Task.Run(() => Sets.ReadFolder(dir)).Result.Problem != null, "a folder that is gone is said so");
  }
  {
    var keep = Settings.Now; Settings.Now = new Settings { Style = Skin.Liquid }; Ok(LiquidOperation.Works, "the liquid glass can be drawn"); Ok(Settings.Now.AccentNow == 4 && Settings.Now.WallNow == 0 && Look.Glass && Look.Liquid, "with choices of its own");
    static double Lum(Color c) { static double F(byte b) { double v = b / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); } return 0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B); }
    static double Apart(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
    double over = 99, soft = 99; foreach (bool dark in new[] { false, true }) for (int w = 0; w < 6; w++) { Settings.Now.WallNow = Wall.Liquid + w; Settings.Now.LiquidClear = 1; Palette.Apply(dark); over = Math.Min(over, Apart(Palette.Ink, Glass.Over(dark ? Colors.White : Colors.Black))); foreach (var c in (dark ? Waves.All[w].Dark : Waves.All[w].Light)) soft = Math.Min(soft, Apart(Palette.SoftInk, Glass.Over(Color.FromUInt32(0xFF000000 | c)))); }
    Console.WriteLine($"contrast on liquid glass: over a picture {over:0.0} soft words {soft:0.0}"); Ok(over >= 4.5, "words readable with any picture behind the liquid glass"); Ok(soft >= 4.5, "and the soft ones on its own backgrounds");
    Settings.Now.WallNow = Wall.Own; Ok(Settings.Now.WallNow == Wall.LiquidOwn, "the desktop picture is clearer behind liquid glass"); Settings.Now.Style = Skin.Glass; Ok(Settings.Now.WallNow == Wall.LiquidOwn, "and just as clear in Minimal"); Settings.Now.Style = Skin.Dots; Ok(Settings.Now.WallNow == Wall.Own, "and softer under the words of Dots"); Settings.Now = keep; Palette.Apply(false);
  }
  {
    // The small map: a click goes to a project, and what is moved by way of it lands there.
    var root = new Note { Title = "Main board" }; Note P(string t, double x) { var n = new Note { Title = t, X = x, W = 400, H = 400 }; n.Add(new Note { Title = t + " first" }); root.Add(n); return n; }
    var a = P("Alpha", 0); var b = P("Beta", 3000); var c = P("Gamma", 6000); var loose = new Note { Title = "Loose", X = 1500 }; root.Add(loose); root.Link(); var v = new BoardView(new BoardFile { Root = root }); var map = new MiniMap(v); map.Refresh();
    Ok(map.At(map.PointOf(b), true) == b && map.At(map.PointOf(loose), true) == null && map.At(map.PointOf(loose), false) == loose, "the map knows what lies where"); Ok(map.Saying.StartsWith("Click"), "and says what it does");
    Ok(v.Carried.Count == 0 && !v.Carrying && v.Map!(new Avalonia.Point(5, 5), []) == null, "nothing held, nothing moves");
    var first = a.Children[0]; v.PutOnMain([first], new Avalonia.Point(1500, 900)); Ok(first.Parent == root && Math.Abs(first.Box.Center.X - 1500) < 60 && Math.Abs(first.Box.Center.Y - 900) < 60 && a.Children.Count == 0, "put on the main board at a spot"); v.Undo(); Ok(v.Root.Find(first.Id)!.Parent!.Title == "Alpha", "and back with undo");
    var l2 = v.Root.Find(loose.Id)!; var b2 = v.Root.Find(b.Id)!; v.SendTo([l2], b2); Ok(l2.Parent == b2 && b2.Children.Count == 2, "sent into a project");
  }
  {
    // Plain backgrounds, for both glass looks.
    var keep = Settings.Now; Settings.Now = new Settings { Style = Skin.Glass };
    static double Lum(Color c) { static double F(byte b) { double v = b / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); } return 0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B); }
    static double Apart(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
    double ink = 99, title = 99, soft = 99; string where = "";
    foreach (var st in new[] { Skin.Dots, Skin.Glass, Skin.Liquid }) foreach (bool dark in new[] { false, true }) foreach (int which in Enumerable.Range(0, 6).Concat(Enumerable.Range(100, 6)).Concat(Enumerable.Range(200, Wall.Plains.Length)).Append(Wall.PlainOwn)) for (int h = 0; h < (which == Wall.PlainOwn ? 12 : 1); h++)
    {
        Settings.Now.Style = st; Settings.Now.WallNow = which; Settings.Now.ClearNow = 1; Settings.Now.PlainHue = h * 30; Settings.Now.PlainStrength = 1; Wall.ForgetOwnColor(); Palette.Apply(dark);
        // The words on the board itself, at every spot of the picture.
        using var px = SkiaSharp.SKBitmap.FromImage(Wall.Of(which, dark, 160).Image); for (int y = 0; y < px.Height; y += 4) for (int x = 0; x < px.Width; x += 4)
        {
            var p = px.GetPixel(x, y); var c = Color.FromRgb(p.Red, p.Green, p.Blue); if (st == Skin.Dots && !Wall.IsPlain(which)) c = Palette.Mix(c, BoardView.VeilColor, BoardView.Veil);
            double a = Apart(Palette.Ink, c), b = Apart(Palette.SoftInk, st == Skin.Dots ? c : Glass.Over(c)); if (st == Skin.Dots) ink = Math.Min(ink, a); else title = Math.Min(title, a); if (b < soft) { soft = b; where = $"{st} {which} {dark}"; }
        }
    }
    Console.WriteLine($"contrast on every background in every look: {ink:0.0} large titles {title:0.0} soft {soft:0.0} ({where})"); Ok(ink >= 4.5 && title >= 3 && soft >= 4.5, "words readable on every background in every look");
    Settings.Now.Style = Skin.Glass; Settings.Now.WallNow = Wall.PlainOwn; Settings.Now.PlainHue = 300; Settings.Now.Save(); Settings.Load(false); Ok(Settings.Now.Background == Wall.PlainOwn && Settings.Now.PlainHue == 300, "kept on disk");
    Settings.Now.WallNow = 77; Settings.Now.Save(); Settings.Load(false); Ok(Settings.Now.WallNow == 0, "an unknown background becomes the first");
    int Old(string json) { System.IO.File.WriteAllText(System.IO.Path.Combine(Store.Folder, "settings.json"), json); Settings.Load(false); return Settings.Now.Background ?? -1; }
    Ok(Old("{\"Style\":\"Dots\",\"Theme\":2,\"GlassTheme\":4}") == 203 && Settings.Now.Style == Skin.Dots && Old("{\"Style\":\"Glass\",\"GlassTheme\":4}") == 4 && Old("{\"Style\":\"Glass\",\"GlassTheme\":52}") == 204 && Old("{\"Style\":\"Liquid\",\"LiquidTheme\":3}") == 103 && Old("{\"Style\":\"Liquid\",\"LiquidTheme\":57}") == Wall.PlainOwn && Old("{\"Style\":\"Liquid\",\"LiquidTheme\":6}") == Wall.Own, "the background from an older version stays"); Settings.Now.Save(); Ok(!System.IO.File.ReadAllText(System.IO.Path.Combine(Store.Folder, "settings.json")).Contains("LiquidTheme"), "and the old choices are gone from the file");
    Settings.Now = keep; Wall.ForgetOwnColor(); Palette.Apply(false);
  }
  return bad; } }
