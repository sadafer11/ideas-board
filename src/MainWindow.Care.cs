using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static IdeasBoard.Ui;

namespace IdeasBoard;

/// Looking after things: reminders, new versions, and what happens when something goes wrong.
public sealed partial class MainWindow
{
    readonly DispatcherTimer _minute = new() { Interval = TimeSpan.FromMinutes(1) }; DateTime _looked; bool _quiet, _caring, _updating; string _updateSays = "";

    void StartCare()
    {
        if (_caring) return; _caring = true;
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            if (!ProblemLog.GoesOn(e.Exception, DateTime.UtcNow)) return; e.Handled = true;
            Dispatcher.UIThread.Post(() => Tell("Something went wrong just now, and the app went on. If something looks odd, close and open it again.", false, ("Open the log", OpenLog)));
        };
        if (ProblemLog.StoppedBefore()) Tell("The app stopped by itself last time. Your board is as it was last saved, and the reason is in the problem log.", false, ("Open the log", OpenLog));
        WithWindows.Refresh(); if (Settings.Now.FromBrowser) FromBrowser.Set(true);
        _minute.Tick += (_, _) => { Remind(); if (DateTime.UtcNow - _looked > TimeSpan.FromHours(12)) _ = LookForNew(false); };
        _minute.Start(); DispatcherTimer.RunOnce(() => { Remind(); _ = LookForNew(false); }, TimeSpan.FromSeconds(6));
    }

    /// Started together with Windows: nothing to see but the icon next to the clock.
    public void StartQuiet() { _quiet = true; StartCapture(); StartCare(); StartConnections(); }

    void OpenLog() { if (File.Exists(ProblemLog.FilePath)) Start(ProblemLog.FilePath); else Tell("Nothing has gone wrong so far, so there is no log.", true); }

    // ---------- reminders ----------

    void Remind()
    {
        var s = Settings.Now; if (!s.Reminders || DateTime.Now.Hour < s.RemindAt) return;
        var today = Dues.Today; DateOnly? since = DateOnly.TryParseExact(s.RemindedOn, "yyyy-MM-dd", out var d) ? d : null; if (since == today) return;
        var say = Reminders.Say(Reminders.Open(_board.Root), today, since); if (say is not { } w) return;   // something may still get today's date later
        s.RemindedOn = today.ToString("yyyy-MM-dd"); SaveSoon(); Notify(w.Title, w.Text);
    }
    void Notify(string title, string text)
    {
        // While the board is in front of the person, it says so itself.
        if (IsVisible && IsActive || !Toast.Show(title, text, () => Dispatcher.UIThread.Post(() => { Come(); ShowWeek(); }))) Tell(title + ": " + text.Replace("\n", ", "), false, ("Show the week", ShowWeek));
    }

    // ---------- new versions ----------

    async Task LookForNew(bool asked)
    {
        if (_updating || !asked && !Settings.Now.LookForUpdates) return; _looked = DateTime.UtcNow;
        if (asked) { _updateSays = "Looking…"; RefillCare(); }
        var (newer, trouble) = await Updates.Look();
        _updateSays = newer ? "Version " + Updates.Newer + " is ready to install." : trouble ?? "You have the newest version."; if (asked) RefillCare();
        if (newer && !asked) Tell("Version " + Updates.Newer + " of Ideas Board is out. Your boards stay as they are.", false, ("Update", Update));
    }
    async void Update()
    {
        if (_updating) return; _updating = true;
        void Say(string t) { _updateSays = t; _noticeText.Text = t; }
        FinishEdit(true); Tell("Getting version " + Updates.Newer + "…"); int shown = -1;
        var end = await Updates.Install(p => Dispatcher.UIThread.Post(() => { if (p / 5 == shown || !_updating) return; shown = p / 5; Say(p >= 100 ? "Installing. The app opens again by itself." : "Getting version " + Updates.Newer + ": " + p + "%"); }), () => { bool ok = false; Dispatcher.UIThread.Invoke(() => ok = SaveNow()); return ok; });
        _updating = false; _updateSays = end; Tell(end); RefillCare();
    }
    void RefillCare() { if (_settings.IsVisible && !_connections && _page == 5) FillSettings(); }

    void CareSettings(StackPanel all, Action<string> head)
    {
        var s = Settings.Now; void Say(string text) { var t = Words(text, 12.5, "IbSoft"); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(2, -2, 0, 2); all.Children.Add(t); }
        head("Reminders"); Say("Once a day, Windows tells you what is due. It works while the app is running.");
        all.Children.Add(Choice(["Off", .. Reminders.Hours.Select(h => h + ":00")], s.Reminders ? 1 + Math.Max(0, Array.IndexOf(Reminders.Hours, s.RemindAt)) : 0, i => { s.Reminders = i > 0; if (i > 0) s.RemindAt = Reminders.Hours[i - 1]; SaveSoon(); }, true));
        var test = Btn("Show me one now", "What a reminder looks like", () => { var w = Reminders.Say(Reminders.Open(_board.Root), Dues.Today, null) ?? ("Nothing is due today", "This is how a reminder looks."); if (!Toast.Show(w.Item1, w.Item2, () => Dispatcher.UIThread.Post(() => { Come(); ShowWeek(); }))) Tell(w.Item1 + ": " + w.Item2.Replace("\n", ", "), true); }); test.HorizontalAlignment = HorizontalAlignment.Left; all.Children.Add(test);
    }
    void StartSettings(StackPanel all, Action<string> head)
    {
        var s = Settings.Now; void Say(string text) { var t = Words(text, 12.5, "IbSoft"); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(2, -2, 0, 2); all.Children.Add(t); }
        head("Start with Windows"); Say("The app waits next to the clock, for reminders and quick capture.");
        all.Children.Add(Choice(["No", "Yes"], WithWindows.On ? 1 : 0, i => { if (!WithWindows.Set(i == 1) && i == 1) Tell("Windows did not allow this."); if (i == 1) { s.StayAround = true; ShowTray(); } SaveSoon(); FillSettings(); }));
    }
    void UpdateSettings(StackPanel all, Action<string> head)
    {
        head("New versions"); void Say(string text) { var t = Words(text, 12.5, "IbSoft"); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(2, -2, 0, 2); all.Children.Add(t); }
        if (!Updates.Possible) { Say("You have version " + ProblemLog.Version + ". A new one comes as an installer that takes the place of this one."); return; }
        if (!Updates.Installed) { Say("You have version " + ProblemLog.Version + ", from a zip. Only the installed app can update itself."); all.Children.Add(Btn("Open the download page", "Where new versions are", () => Start(Updates.Page))); return; }
        Say(_updateSays == "" ? "You have version " + ProblemLog.Version + "." : _updateSays);
        all.Children.Add(Choice(["Tell me", "Don't look"], Settings.Now.LookForUpdates ? 0 : 1, i => { Settings.Now.LookForUpdates = i == 0; SaveSoon(); }));
        var go = Updates.Newer != null ? Btn("Update now", "Gets it and opens the app again", Update) : Btn("Look now", "Whether there is a newer version", () => _ = LookForNew(true)); go.HorizontalAlignment = HorizontalAlignment.Left; all.Children.Add(go);
    }
}
