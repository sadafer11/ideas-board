using IdeasBoard; using Avalonia; using Avalonia.Controls; using System.IO;
static class T17 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  T Wait<T>(Func<System.Threading.Tasks.Task<T>> f) => System.Threading.Tasks.Task.Run(f).Result;
  {
    var keep = Settings.Now; Settings.Now = new Settings(); Ok(Bubble.Corner(36) == 18 && Bubble.Corner(64) == 32 && Rounds.Value(Rounds.Item) == 16, "fully round by default"); double last = 99; for (int i = 0; i < Rounds.Names.Length; i++) { Settings.Now.Corners = i; double b = Rounds.Value(Rounds.Big); Ok(b < last && Rounds.All.All(k => Rounds.Value(k) > 0), "corners " + Rounds.Names[i]); last = b; } Settings.Now = keep;
    Button K(double w) => new() { Width = w, Height = 38 }; var volume = new DotSlider(0, 1, 0.5); var film = new FilmPanel(new TextBlock { Text = "Name" }, new TextBlock { Text = "Folder" }, new DotSlider(0, 1, 0), [K(38), K(38)], K(38), [K(38), K(50)], volume, K(32));
    foreach (var (z, much) in new[] { (new Size(320, 180), FilmPanel.Much.Line), (new Size(360, 640), FilmPanel.Much.Line), (new Size(439, 780), FilmPanel.Much.Buttons), (new Size(400, 225), FilmPanel.Much.Buttons), (new Size(640, 360), FilmPanel.Much.All), (new Size(1920, 1080), FilmPanel.Much.All) })
    {
        double high = film.HighAt(z); film.Measure(new Size(z.Width, high)); film.Arrange(new Rect(0, 0, z.Width, high)); film.Measure(new Size(z.Width, high)); film.Arrange(new Rect(0, 0, z.Width, high)); var at = film.All.Select(c => c.Bounds).ToList(); var inside = ((Panel)film.All.First().Child!).Children.Where(c => c.IsVisible).Select(c => c.Bounds).ToList(); bool apart = !at[0].Intersects(at[1]); for (int i = 0; i < inside.Count; i++) for (int j = 0; j < i; j++) apart &= !inside[i].Deflate(0.5).Intersects(inside[j].Deflate(0.5));
        Ok(film.Shown == much && apart && at.All(r => r.X >= 0 && r.Right <= z.Width && r.Y >= 0 && r.Bottom <= high) && inside.All(r => r.X >= 0 && r.Right <= at[0].Width && r.Bottom <= at[0].Height) && high <= z.Height - WindowPill.Row - 12, $"the film's panel fits at {z.Width}x{z.Height}: {film.Shown}, {high}, {string.Join(" ", inside)}");
    }
    var said = new List<string>(); double sp = 1; do { said.Add(Playable.SpeedWord(sp)); sp = Playable.NextSpeed(sp); } while (sp != 1); Ok(string.Join(" ", said) == "1× 1.25× 1.5× 2× 0.5× 0.75×", "speeds: " + string.Join(" ", said));
    Ok(Settings.Strength(1) == 1 && Settings.Strength(0) == 0 && Settings.Strength(0.5) == 0.125 && Settings.Strength(0.1) <= 0.0011 && Settings.Strength(7) == 1, "the sound goes up gently");
    { var path = Path.Combine(Store.Folder, "settings.json"); var had = File.Exists(path) ? File.ReadAllText(path) : null; var now = Settings.Now; double Read(string j) { File.WriteAllText(path, j); Settings.Load(false); Settings.Now.Save(); Settings.Load(false); return Math.Round(Settings.Now.Loud, 3); } Ok(Read("{\"Volume\":0.064}") == 0.4 && Read("{\"Volume\":1}") == 0.7 && Read("{\"Volume\":0}") == 0 && Read("{\"Loud\":1}") == 1 && Read("{}") == 0.7, "what was quiet before stays as loud, and the loudest is no longer the start"); if (had != null) File.WriteAllText(path, had); else File.Delete(path); Settings.Now = now; }
  }
  {
    var dir = Path.Combine(Path.GetTempPath(), "ibr" + Guid.NewGuid().ToString("N")[..6]); var home = Path.Combine(dir, "Home"); var other = Path.Combine(dir, "Other"); Directory.CreateDirectory(Path.Combine(other, "Sub", "Deep")); Directory.CreateDirectory(home);
    string F(string d, string n, string t) { var p = Path.Combine(d, n); File.WriteAllText(p, t); return p; } var a = F(other, "a.txt", "one"); F(Path.Combine(other, "Sub", "Deep"), "b.txt", "two"); F(home, "a.txt", "mine");
    var r = RealFiles.Copy([(a, "a.txt"), (Path.Combine(other, "Sub"), "Sub"), (Path.Combine(home, "a.txt"), "a.txt"), (Path.Combine(other, "none"), "none")], home);
    Ok(File.ReadAllText(Path.Combine(home, "a.txt")) == "mine" && File.ReadAllText(Path.Combine(home, "a (2).txt")) == "one", "a file never replaces another one"); Ok(File.ReadAllText(Path.Combine(home, "Sub", "Deep", "b.txt")) == "two", "a whole folder is copied");
    Ok(r.Done.Count == 2 && r.There.Count == 1 && r.Problem != null && File.Exists(a), "what was there, what is missing, and the original stays"); Ok(!Directory.EnumerateFiles(home, "*.part").Any(), "nothing half done is left");
    Ok(RealFiles.Copy([(dir, "x")], home) is { Done.Count: 0, Problem: not null } && RealFiles.Copy([(a, "a.txt")], Path.Combine(dir, "gone")).Problem != null, "not into itself, and not into nothing");

    for (int i = 0; i < 60; i++) F(home, $"n{i:00}.txt", "x"); ThingSet Read() => Wait(() => Sets.ReadFolder(home)).Set!;
    var root = new Note { Title = "Main board" }; root.Link(); var v = new BoardView(new BoardFile { Root = root }); v.Measure(new Size(1280, 800)); v.Arrange(new Rect(0, 0, 1280, 800)); var top = Sets.FolderNote(home); v.AddElements([top], new Point(200, 200)); Sets.Keep(Read()); v.FillFolder(Sets.ByShelf(top.Shelf!.Of)!);
    for (int i = 0; i < 80; i++) { System.Threading.Thread.Sleep(5); } v.FlyTo(top); var l = top.Album!; BoardView.Lay(top); double high = l.Panel.Height / top.K;
    Ok(l.Tall > high + 500 && high <= BoardView.Tallest + 1, "a long folder keeps its size"); double first = top.Children.Min(c => c.Y); v.RollTo(1); double last = top.Children.Max(c => c.Y + c.H); Ok(last <= high && last > high - 90 && l.Roll > 0, "its end can be reached, inside the panel");
    BoardView.Lay(top); Ok(Math.Abs(top.Children.Max(c => c.Y + c.H) - last) < 1, "and it stays there when something changes"); v.RollTo(0); Ok(Math.Abs(top.Children.Min(c => c.Y) - first) < 0.01, "and back at its start"); v.RollTo(1);
    var card = top.Children.First(c => c.Title == "n05.txt"); Ok(BoardView.IsReal(card) && !BoardView.IsReal(top), "files in a folder are known as real ones, the folder on the board is not"); v.FlyTo(root); 
    for (int i = 0; i < 3; i++) Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    Ok(BoardView.CanHold(top, [new Note { Kind = ElementKind.File, FilePath = a }]) && !BoardView.CanHold(top, [new Note { Title = "Words" }]), "a folder takes files, and no notes");
    // What was hidden before stays on disk.
    top.Remove(card); Sets.Keep(Read()); v.FillFolder(Sets.ByShelf(top.Shelf.Of)!); Ok(v.HiddenIn(top) == 1 && !top.Children.Any(c => c.Title == "n05.txt") && File.Exists(Path.Combine(home, "n05.txt")), "a hidden file stays hidden, and on disk");
    v.Expect(top, [Path.Combine(home, "n05.txt")]); v.FillFolder(Sets.ByShelf(top.Shelf.Of)!); Ok(v.HiddenIn(top) == 0 && top.Children.Any(c => c.Title == "n05.txt"), "and comes back when it is added again");
    var gone = top.Children.First(c => c.Title == "n06.txt"); var path = gone.Thing!.Id; var went = Wait(() => RealFiles.Recycle([path], 0)); v.Gone([gone]); Ok(went.SequenceEqual([path]) && !File.Exists(path) && !top.Children.Contains(gone) && v.HiddenIn(top) == 0 && Directory.EnumerateFiles(Path.Combine(Store.Folder, "recycled")).Any(f => f.EndsWith("n06.txt")), "a removed file goes to the bin, and its card goes too");
    var pic = new Note { Kind = ElementKind.Image, Media = "abc.png", FileName = "My trip.jpg" }; Ok(BoardView.FileOf(pic) is { } p && p.Name == "My trip.png" && BoardView.FileOf(new Note { Title = "x" }) == null, "a picture of the board gets its own name back"); Ok(Playable.From(new Note { Kind = ElementKind.File, FilePath = Path.Combine(home, "z.jpg") })?.Kind == Playable.Picture, "a picture in a folder can be a window");
    Directory.Delete(dir, true);
  }
  return bad; }
}
