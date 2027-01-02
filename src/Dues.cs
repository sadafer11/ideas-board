using System.Text.Json.Serialization;

namespace IdeasBoard;

/// How often something comes back.
public enum Every { Day, Workday, Week, TwoWeeks, Month, Year }
/// What comes back after it was done. Day is the day of the month it stands for, so that the 31st is the 31st again after a short month.
public sealed class Repeat { public Every By { get; set; } public int Day { get; set; } }

/// One thing with a due date: a note, or a single step of a list. Ahead: a later day of something that repeats, which only becomes real when its turn comes.
public sealed record Due(Note Note, CheckItem? Step, DateOnly On, bool Done, TimeOnly? At = null, Repeat? Again = null, bool Ahead = false) { public string Name => Step?.Text ?? Search.TitleOf(Note); }

public static class Dues
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public static bool IsDone(Note n) => n.DueDone || n.Progress is { All: > 0 } p && p.Done == p.All;

    /// Everything on the board with a date, in order.
    public static List<Due> All(Note root)
    {
        var list = new List<Due>();
        void Walk(Note n)
        {
            foreach (var c in n.Own)
            {
                if (AddIns.Locked(c) == AddIns.Todoist) continue;   // its tasks are not known to be right any more
                if (c.Due is { } d) list.Add(new(c, null, d, IsDone(c), c.DueAt, c.Again));
                if (c.HasSteps && c.Items != null) foreach (var i in c.Items) if (i.Due is { } e) list.Add(new(c, i, e, i.Done, i.At, i.Again));
                Walk(c);
            }
        }
        Walk(root);
        return Sorted(list);
    }
    /// By day, what is done last, and on a day by the clock. What has no time comes first.
    public static List<Due> Sorted(IEnumerable<Due> list) => list.OrderBy(d => d.On).ThenBy(d => d.Done).ThenBy(d => d.At ?? TimeOnly.MinValue).ToList();

    // ---------- what repeats ----------

    public static readonly (Every? By, string Name)[] Repeats = [(null, "Never"), (Every.Day, "Day"), (Every.Workday, "Weekday"), (Every.Week, "Week"), (Every.TwoWeeks, "2 weeks"), (Every.Month, "Month"), (Every.Year, "Year")];
    public static string Say(Repeat r) => r.By switch { Every.Day => "every day", Every.Workday => "on weekdays", Every.Week => "every week", Every.TwoWeeks => "every 2 weeks", Every.Month => "every month", _ => "every year" };

    public static DateOnly Next(DateOnly d, Repeat r)
    {
        DateOnly In(DateOnly m) => new(m.Year, m.Month, Math.Min(Math.Max(d.Day, r.Day), DateTime.DaysInMonth(m.Year, m.Month)));
        switch (r.By)
        {
            case Every.Day: return d.AddDays(1);
            case Every.Workday: do d = d.AddDays(1); while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday); return d;
            case Every.Week: return d.AddDays(7);
            case Every.TwoWeeks: return d.AddDays(14);
            case Every.Month: return In(new DateOnly(d.Year, d.Month, 1).AddMonths(1));
            default: return In(new DateOnly(d.Year, d.Month, 1).AddYears(1));
        }
    }
    /// The day it is due again once it was done today: always later than today, and later than the day it was done for.
    public static DateOnly After(DateOnly d, Repeat r, DateOnly today) { do d = Next(d, r); while (d <= today); return d; }

    /// The days in this span on which something will be due again.
    public static List<Due> Coming(IEnumerable<Due> all, DateOnly from, DateOnly to)
    {
        var list = new List<Due>();
        foreach (var d in all) if (d is { Again: { } r, Done: false }) for (var on = After(d.On, r, Today); on <= to; on = Next(on, r)) if (on >= from) list.Add(d with { On = on, Ahead = true });
        return list;
    }

    /// Checks something off, or opens it again. What repeats stays open and moves to its next day, which is returned. A list that repeats starts again once all of it is done.
    public static DateOnly? Check(Note n, CheckItem? step, bool on, DateOnly today)
    {
        if (step == null)
        {
            if (on && n is { Again: { } r, Due: { } d }) { n.DueDone = false; return n.Due = After(d, r, today); }
            n.DueDone = on; return null;
        }
        if (on && n.Kind != ElementKind.Roadmap && step is { Again: { } again, Due: { } day, Id: null }) { step.Doing = false; return step.Due = After(day, again, today); }
        // On a roadmap, reaching a step means the ones before it are done, and going back undoes the ones after.
        if (n.Kind == ElementKind.Roadmap) { int i = n.Items!.IndexOf(step); for (int k = 0; k < n.Items.Count; k++) { if (on && k <= i) n.Items[k].Done = true; if (!on && k >= i) n.Items[k].Done = false; } } else step.Done = on;
        if (on) step.Doing = false;
        if (!on || n is not { Again: { } whole, Due: { } last } || !n.Items!.All(i => i.Done)) return null;
        foreach (var i in n.Items!) i.Done = i.Doing = false; n.DueDone = false; return n.Due = After(last, whole, today);
    }

    /// What can come back after it was done: not a project, whose steps decide, and not what lives in Todoist.
    public static bool CanRepeat(Note n, int? step) => step is { } i ? n.Kind == ElementKind.Checklist && n.Items![i].Id == null : n.Shelf == null && (n.HasSteps || n.Progress.All == 0);
    /// Gives a note, or one of its steps, a date, a time on it and how often it comes back. Without a date there is none of the rest.
    public static void Set(Note n, int? step, DateOnly? on, TimeOnly? at, Every? every)
    {
        if (step is { } k && (n.Items == null || k >= n.Items.Count)) return; var was = step is { } j ? (On: n.Items![j].Due, n.Items[j].Again) : (On: n.Due, n.Again);
        var again = on is { } d && every is { } by && CanRepeat(n, step) ? was.On == on && was.Again?.By == by ? was.Again : new Repeat { By = by, Day = d.Day } : null; if (on == null) at = null;
        if (step is { } i) (n.Items![i].Due, n.Items[i].At, n.Items[i].Again) = (on, at, again); else (n.Due, n.DueAt, n.Again, n.DueDone) = (on, at, again, false);
    }

    // ---------- words ----------

    static readonly string[] Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
    public static string Short(DateOnly d) => d.Day + " " + Months[d.Month - 1] + (d.Year == Today.Year || Math.Abs(d.DayNumber - Today.DayNumber) < 60 ? "" : " " + d.Year);

    /// How a date is said on the board.
    public static string Say(DateOnly d, bool done)
    {
        int days = d.DayNumber - Today.DayNumber;
        if (done) return Short(d);
        return days switch { 0 => "Today", 1 => "Tomorrow", -1 => "Late, yesterday", < 0 => "Late, " + Short(d), < 7 => d.DayOfWeek.ToString(), _ => d.DayOfWeek.ToString()[..3] + " " + Short(d) };
    }
    /// With its time, and how often it comes back. The day and the time stay together on one line.
    public static string Say(DateOnly d, bool done, TimeOnly? at, Repeat? again) => (Say(d, done) + (at is { } t ? " " + Clock(t) : "")).Replace(' ', '\u00A0') + (again is { } r ? ", " + Say(r) : "");
    public static string Clock(TimeOnly t) => t.Hour.ToString("00") + ":" + t.Minute.ToString("00");

    /// A time as people type it: 16:00, 16.30, 1630, 9, 9am, 4:30 pm.
    public static TimeOnly? ReadClock(string? s)
    {
        s = (s ?? "").Trim().ToLowerInvariant().Replace(" ", "").Replace("h", ":").TrimEnd(':'); bool pm = s.EndsWith("pm") || s.EndsWith('p'), am = s.EndsWith("am") || s.EndsWith('a'); s = s.TrimEnd('a', 'p', 'm');
        var parts = s.Split(':', '.'); if (parts.Length == 1 && s.Length is 3 or 4) parts = [s[..^2], s[^2..]];
        if (parts.Length is 0 or > 2 || parts.Any(p => p.Length is 0 or > 2 || !p.All(char.IsAsciiDigit))) return null;
        int h = int.Parse(parts[0]), m = parts.Length > 1 ? int.Parse(parts[1]) : 0; if ((pm || am) && h is 0 or > 12) return null; if (pm && h < 12) h += 12; if (am && h == 12) h = 0;
        return h < 24 && m < 60 ? new TimeOnly(h, m) : null;
    }

    /// Due now or late, and still to do.
    public static bool Presses(DateOnly d, bool done) => !done && d <= Today;
}
