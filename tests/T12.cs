using IdeasBoard; using Avalonia; using System.Reflection;
static class T12 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  {
    // Words with signs in them.
    var (t, r) = Rich.Read("# Plan\nBring **the big** and _two_, see [the map](https://example.org/m).\n- one\n2 * 3 * 4 and snake_case_name and ** alone\nhttps://example.org/a_b_c, done");
    Ok(t == "Plan\nBring the big and two, see the map.\n•  one\n2 * 3 * 4 and snake_case_name and ** alone\nhttps://example.org/a_b_c, done", "signs are not shown, ordinary characters are");
    string W(Rich.Run x) => t.Substring(x.From, x.Length);
    Ok(r.Count == 5 && r[0].Heading && W(r[0]) == "Plan" && r[1].Bold && W(r[1]) == "the big" && r[2].Slanted && W(r[2]) == "two" && r[3].Link == "https://example.org/m" && W(r[3]) == "the map" && r[4].Link == "https://example.org/a_b_c", "and the words are dressed");
    Ok(Rich.Read("[x](javascript:alert(1)) [y](file:///c:/a.exe)").Runs.Count == 0, "only web addresses become links"); Ok(Rich.Plain("just words") == "just words" && Rich.Plain("**a** b") == "a b", "searched without signs");
    var (a, f, u) = Rich.Around("one two", 4, 7, "**"); Ok(a == "one **two**" && a[f..u] == "two" && Rich.Around(a, f, u, "**").Text == "one two", "bold on and off again");
    var l = Rich.Lines("one\ntwo\nthree", 1, 5, "- "); Ok(l.Text == "- one\n- two\nthree" && Rich.Lines(l.Text, 0, 8, "- ").Text == "one\ntwo\nthree" && Rich.Lines(l.Text, 0, 1, "# ").Text.StartsWith("# one\n- two"), "a list on and off, a list line into a heading");
    var rnd = new Random(3); bool whole = true; for (int i = 0; i < 4000; i++) { var s = new string(Enumerable.Range(0, rnd.Next(24)).Select(_ => "ab *_#-[]()\nh"[rnd.Next(13)]).ToArray()); var x = Rich.Read(s); whole &= x.Runs.All(k => k.From >= 0 && k.Length > 0 && k.From + k.Length <= x.Text.Length); } Ok(whole, "4000 random texts are read without trouble");
  }
  {
    var root = new Note { Title = "Main board" }; root.Link(); var a = new Note { Title = "A", X = 0, Y = 0, W = 260 }; var b = new Note { Title = "B", X = 600, Y = 0, W = 260 }; root.Add(a); root.Add(b); var v = new BoardView(new BoardFile { Root = root }); v.Restyle();
    void Settle(Mark m) => typeof(BoardView).GetMethod("Settle", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(v, [m]);
    var box = new Mark { Kind = MarkKind.Box, X = a.X - 20, Y = a.Y - 20, W = a.W + 40, H = a.H + 40 }; Settle(box); var arrow = new Mark { Kind = MarkKind.Arrow, X = 400, Y = 300, W = b.Box.Center.X - 400, H = b.Box.Center.Y - 300 }; Settle(arrow); var free = new Mark { Kind = MarkKind.Pen, X = 0, Y = 900, W = 90, H = 40, Path = [0, 0, 0.5, 1, 1, 0] }; Settle(free); var both = new Mark { Kind = MarkKind.Round, X = -100, Y = -300, W = 1200, H = 900 }; Settle(both);
    Ok(v.StuckTo(box) == a && v.StuckTo(arrow) == b && v.StuckTo(free) == null && v.StuckTo(both) == null && root.Marks!.Count == 2, "a box sticks to what it is around, an arrow to what it points at; around two or on nothing it stays on the board");
    var before = v.MarkRect(box); a.X += 100; Ok(Math.Abs((v.MarkRect(box).X - before.X) / before.Width - 100 / (a.W + 40)) < 1e-6, "it moves with its note"); a.X -= 100;
    v.SetLoose(box, true); Ok(v.StuckTo(box) == null && Near(v.MarkRect(box), before), "unstuck where it is"); v.SetLoose(box, false); Ok(v.StuckTo(box) == a && Near(v.MarkRect(box), before), "and stuck again");
    v.SetMarkText(box, "Hello", false); v.CopyMark(box); Ok(v.PickedMark is { Text: "Hello" } copy && copy != box, "copied with its words"); v.RemoveMark();
    var file = new BoardFile { Root = v.Root }; Store.Save(file); var back = Store.Load(out _).Root; Ok(back.Find(a.Id)!.Pins!.Single() is { Text: "Hello", Kind: MarkKind.Box } && back.Find(b.Id)!.Pins!.Count == 1 && back.Marks!.First(m => m.Path != null).Path!.Count == 6, "drawings are kept");
    Ok(!File.ReadAllText(Path.Combine(Store.Folder, "board.json")).Contains("\"Least\""), "a board without sizes has nothing new in it"); Ok(BoardView.Copy(a).Pins!.Count == 1, "a copy of a note has its drawings");
    v.SetSize(box, 1); Ok(BoardView.SizeOf(box) == 1 && v.StuckTo(box) == a, "a drawing takes a ready-made size and still sticks");
    // Sizes.
    var c = new Note { Title = "C", Body = string.Join(" ", Enumerable.Repeat("many words", 60)), X = 1200, W = 200 }; root.Add(c); var p = new Note { Title = "P", X = 0, Y = 2000 }; root.Add(p); p.Add(new Note { Title = "in" }); var q = new Note { Title = "Q", X = 900, Y = 2000 }; root.Add(q); q.Add(new Note { Title = "in" });
    var mid = a.Box.Center; v.SetSize([a], 2); Ok(BoardView.SizeOf(a) == 2 && a.W == 360 && a.H > 200 && Math.Abs(a.Box.Center.X - mid.X) + Math.Abs(a.Box.Center.Y - mid.Y) < 1e-6, "large, around its middle");
    v.SetSize([a, b, c], 1); Ok(a.W == b.W && b.W == c.W && Math.Abs(a.H - c.H) < 0.6 && Math.Abs(b.H - c.H) < 0.6 && c.H > 250, "several get the same size, even when one has many words"); v.FitWords([a, b, c]); Ok(a.Least == 0 && a.H < 60 && c.H > 250, "and only as tall as the words again");
    v.SetSize([p], 3); Ok(p.W == 640 && p.H == 640 && p.K > 0, "a round project stays round"); v.SameSize([p, q]); Ok(q.W == 640 && q.H == 640 && BoardView.SizeOf(q) == 3, "all like the largest");
    double old = b.H; v.SetSize([b], 0); v.Undo(); Ok(Math.Abs(v.Root.Find(b.Id)!.W - 260) < 1e-9, "one step to undo");
    b = v.Root.Find(b.Id)!; v.SetSize([b], 2); v.NewAlbum("Shelf", [b], null); v.Restyle(); Ok(b.Parent!.Album != null && b.H < 100, "in an album it is as tall as its words");
    v.SetCustomColor([p], 120, 1, true); v.SetColor([p], Palette.Grey); var g = Palette.Card(p); Ok(p.CustomHue == null && Math.Max(g.R, Math.Max(g.G, g.B)) - Math.Min(g.R, Math.Min(g.G, g.B)) < 20, "back to grey is grey");
    var ex = new Note { Title = "Main board" }; ex.Link(); var one = new Note { Title = "Trip", W = 260, Body = "See **the map** and\n- tickets\n- water" }; ex.Add(one); one.Least = 160; v = new BoardView(new BoardFile { Root = ex }); v.Restyle(); Settle(new Mark { Kind = MarkKind.Arrow, X = 520, Y = 330, W = -240, H = -230, Color = 9, Thick = 5 }); Settle(new Mark { Kind = MarkKind.Sticky, X = 180, Y = 120, W = 130, H = 130, Color = 1, Text = "Ask Marta" }); Settle(new Mark { Kind = MarkKind.Round, X = -150, Y = 300, W = 160, H = 120, Color = 5, Text = "Later" });
    var file2 = "/tmp/ex21.png"; File.Delete(file2); _ = BoardView.Export(ex, BoardView.Paper.Picture, file2); for (int k = 0; k < 40 && !File.Exists(file2); k++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); Thread.Sleep(50); } Ok(File.Exists(file2), "drawings go into an exported picture");
    static bool Near(Rect x, Rect y) => Math.Abs(x.X - y.X) + Math.Abs(x.Y - y.Y) + Math.Abs(x.Width - y.Width) < 1e-6;
  }
  return bad; } }
