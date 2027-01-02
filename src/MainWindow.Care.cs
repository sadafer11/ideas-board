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
    readonly DispatcherTimer _minute = new() { Interval = TimeSpan.FromSeconds(20) }; DateTime _looked; bool _quiet, _caring, _updating; string _updateSays = "";

    void StartCare()
    {
        if (_caring) return; _caring = true;
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            if (!ProblemLog.GoesOn(e.Exception, DateTime.UtcNow)) return; e.Handled = true;
            Dispatcher.UIThread.Post(() => Tell("Something went wrong just now, and the app went on. If something looks odd, close and open it again.", false, ("Open the log", OpenLog)));
        };
        if (ProblemLog.StoppedBefore()) Tell("The app stopped by itself last time. Your board is as it was last saved, and the reason is in the problem log.", false, ("Open the log", OpenLog));
        WithWindows.Refresh(); if (Settings.Now.FromBrowser) { BrowserButton.Remove(); Settings.Now.FromBrowser = false; SaveSoon(); }
        _minute.Tick += (_, _) => { if (_music.Rest()) _warmFor = null; TidyMemory(); Remind(); if (_day.Open && _dayOf != Dues.Today) FillDay(); if (DateTime.UtcNow - _looked > TimeSpan.FromHours(12)) _ = LookForNew(false); };
        _minute.Start(); DispatcherTimer.RunOnce(() => { Remind(); _ = LookForNew(false); }, TimeSpan.FromSeconds(6));
    }

    /// Started together with Windows: nothing to see but the icon next to the clock.
    public void StartQuiet() { _quiet = true; ShowTray(); StartCare(); StartConnections(); }

    bool _swept;
    /// While another app is in use, this one gives back the memory it has to spare, once.
    void TidyMemory() { if (IsActive) { _swept = false; return; } if (_swept) return; _swept = true; GC.Collect(2, GCCollectionMode.Aggressive, true, true); }

    void OpenLog() { if (File.Exists(ProblemLog.FilePath)) Start(ProblemLog.FilePath); else Tell("Nothing has gone wrong so far, so there is no log.", true); }

    // ---------- reminders ----------

    void Remind()
    {
        RemindNow(); var s = Settings.Now; if (!s.Reminders || DateTime.Now.Hour < s.RemindAt) return;
        var today = Dues.Today; DateOnly? since = DateOnly.TryParseExact(s.RemindedOn, "yyyy-MM-dd", out var d) ? d : null; if (since == today) return;
        var say = Reminders.Say(Reminders.Open(_board.Root), today, since); if (say is not { } w) return;   // something may still get today's date later
        s.RemindedOn = today.ToString("yyyy-MM-dd"); SaveSoon(); Notify(w.Title, w.Text);
    }
    /// What has a time is said at that time. After the app was closed, what was missed since this morning.
    void RemindNow()
    {
        var s = Settings.Now; var now = DateTime.Now; const string form = "yyyy-MM-ddTHH:mm:ss"; var culture = System.Globalization.CultureInfo.InvariantCulture;
        var since = DateTime.TryParseExact(s.RemindedTo, form, culture, System.Globalization.DateTimeStyles.None, out var was) ? was : now; if (since < DateTime.Today) since = DateTime.Today.AddSeconds(-1); s.RemindedTo = now.ToString(form, culture);
        if (since >= now || !s.RemindOnTime || Reminders.SayNow(Reminders.Everything(_board.Root), since, now) is not { } w) return; SaveSoon(); RefillDays(); Notify(w.Title, w.Text, true);
    }
    void Notify(string title, string text, bool day = false)
    {
        // While the board is in front of the person, it says so itself.
        if (IsVisible && IsActive || !Toast.Show(title, text, () => Dispatcher.UIThread.Post(() => { Come(); if (day) ShowDay(); else ShowWeek(); }))) Tell(title + ": " + text.Replace("\n", ", "), false, day ? ("Show today", ShowDay) : ("Show the calendar", ShowWeek));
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
    void RefillCare() { if (_settings.Open && !_connections && _page == InApp) FillSettings(); }

    void ShowReminder()
    {
        var w = Reminders.Say(Reminders.Open(_board.Root), Dues.Today, null) ?? ("Nothing is due today", "This is how a reminder looks."); if (!Toast.Show(w.Item1, w.Item2, () => Dispatcher.UIThread.Post(() => { Come(); ShowWeek(); }))) Tell(w.Item1 + ": " + w.Item2.Replace("\n", ", "), true);
    }
    void UpdateSettings(Action<string, string, string, bool, Action<bool>> flip, Action<string, string, string, string, Action> fold, Action<string> say, Action<Button[]> buttons)
    {
        string have = "You have version " + ProblemLog.Version; if (_updateSays != "") have = _updateSays;
        fold("updates", "reset", "New versions", have.TrimEnd('.'), () =>
        {
            if (!Updates.Possible) { say("A new one comes as an installer that takes the place of this one."); return; }
            if (!Updates.Installed) { say("This one is from a zip. Only the installed app can update itself."); buttons([Btn("Open the download page", "Where new versions are", () => Start(Updates.Page))]); return; }
            flip("bell", "Tell me about new ones", "Looks twice a day", Settings.Now.LookForUpdates, on => { Settings.Now.LookForUpdates = on; SaveSoon(); });
            buttons([Updates.Newer != null ? Btn("Update now", "Gets it and opens the app again", Update) : Btn("Look now", "Whether there is a newer version", () => _ = LookForNew(true))]);
        });
    }
}
