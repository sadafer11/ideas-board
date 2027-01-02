using IdeasBoard;
static class T11 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  {
    // Reminders.
    var t = new DateOnly(2027, 1, 5); (string, DateOnly) D(string n, int off) => (n, t.AddDays(off));
    Ok(Reminders.Say([D("later", 1)], t, null) == null, "nothing due, nothing said");
    Ok(Reminders.Say([D("Film", 0)], t, null) is { Title: "Due today", Text: "Film" }, "one thing today");
    Ok(Reminders.Say([D("Film", 0)], t, t) == null, "only once a day");
    Ok(Reminders.Say([D("A", 0), D("B", 0), D("C", -3), D("D", 4)], t, t.AddDays(-1)) is { Title: "2 things are due today" } two && two.Text.EndsWith("1 more is late"), "and what is late with it");
    Ok(Reminders.Say([D("C", -3)], t, t.AddDays(-1)) == null, "what is late does not nag every day");
    Ok(Reminders.Say([D("C", -3)], t, t.AddDays(-5)) is { Title: "1 thing is late", Text: "C" }, "but is said when the PC was off that day");
    var many = Reminders.Say(Enumerable.Range(0, 9).Select(i => D(new string('x', 200), 0)), t, null)!.Value; Ok(many.Text.Length < 256 && many.Text.EndsWith("and 5 more"), "short enough for Windows");
    var root = new Note { Title = "Main board" }; root.Add(new Note { Title = "Open", Due = t }); root.Add(new Note { Title = "Finished", Due = t, DueDone = true }); root.Link(); Ok(Reminders.Open(root).Count(x => x.Name is "Open" or "Finished") == 1, "finished things stay quiet");
    var keep = Settings.Now; System.IO.File.WriteAllText(System.IO.Path.Combine(Store.Folder, "settings.json"), "{\"RemindAt\":77}"); Settings.Load(false); Ok(Settings.Now.RemindAt == 9 && Settings.Now.Reminders && Settings.Now.LookForUpdates, "settings from an older version get reminders at nine"); Settings.Now = keep;
  }
  {
    // The problem log has nothing of the person's in it.
    System.IO.File.Delete(ProblemLog.FilePath); const string key = "abcd1234efgh5678ijkl9012";
    string[] secrets = ["My secret idea", "Ana", "example.org", key, "me@home.net"];
    foreach (var m in new[] { "Could not find 'C:\\Users\\Ana\\My secret idea.txt'", "Path C:\\Users\\Ana\\My secret idea.txt is locked", "GET https://example.org/feed?key=" + key, "bad token " + key, "note \"My secret idea\" from me@home.net", "/home/Ana/My secret idea" + "/x" }) Ok(!secrets.Any(ProblemLog.Clean(m).Contains), "cleaned: " + ProblemLog.Clean(m));
    try { try { throw new InvalidOperationException("inside"); } catch (Exception e) { throw new System.IO.IOException("Access to 'C:\\Users\\Ana\\a.txt' denied", e); } } catch (Exception e) { ProblemLog.Add("a test", e); for (int i = 0; i < 50; i++) ProblemLog.Add("a test", e); }
    var log = System.IO.File.ReadAllText(ProblemLog.FilePath); Ok(log.Contains("version " + ProblemLog.Version + ",") && log.Contains("caused by System.InvalidOperationException") && log.Contains("T11.Run") && !log.Contains("Ana"), "written with version and place"); Ok(log.Split("a test").Length < 7, "the same thing over and over is written a few times only");
    System.IO.File.WriteAllText(ProblemLog.FilePath, new string('x', 300_000)); ProblemLog.Add("a test", new Exception("new one")); Ok(new System.IO.FileInfo(ProblemLog.FilePath).Length < 5000, "and it does not grow forever");
    var at = DateTime.UtcNow; bool on = true; for (int i = 0; i < 5; i++) on &= ProblemLog.GoesOn(new Exception("e" + i), at); Ok(on && !ProblemLog.GoesOn(new Exception("e6"), at) && ProblemLog.GoesOn(new Exception("e7"), at.AddMinutes(2)), "goes on after a mistake, not after many at once");
    System.IO.File.WriteAllText(System.IO.Path.Combine(Store.Folder, "stopped"), ""); Ok(ProblemLog.StoppedBefore() && !ProblemLog.StoppedBefore(), "says once that it stopped");
    Ok(!Updates.Installed && Updates.Shown("0.22.0") == "0.22" && Updates.Shown("0.21.3") == "0.21.3", "a copy that was not installed does not update itself");
  }
  return bad; } }
