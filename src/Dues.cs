namespace IdeasBoard;

/// One thing with a due date: a note, or a single step of a list.
public sealed record Due(Note Note, CheckItem? Step, DateOnly On, bool Done) { public string Name => Step?.Text ?? Search.TitleOf(Note); }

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
                if (c.Due is { } d) list.Add(new(c, null, d, IsDone(c)));
                if (c.HasSteps && c.Items != null) foreach (var i in c.Items) if (i.Due is { } e) list.Add(new(c, i, e, i.Done));
                Walk(c);
            }
        }
        Walk(root);
        return list.OrderBy(d => d.On).ThenBy(d => d.Done).ToList();
    }

    static readonly string[] Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
    public static string Short(DateOnly d) => d.Day + " " + Months[d.Month - 1] + (d.Year == Today.Year || Math.Abs(d.DayNumber - Today.DayNumber) < 60 ? "" : " " + d.Year);

    /// How a date is said on the board.
    public static string Say(DateOnly d, bool done)
    {
        int days = d.DayNumber - Today.DayNumber;
        if (done) return Short(d);
        return days switch { 0 => "Today", 1 => "Tomorrow", -1 => "Late, yesterday", < 0 => "Late, " + Short(d), < 7 => d.DayOfWeek.ToString(), _ => d.DayOfWeek.ToString()[..3] + " " + Short(d) };
    }
    /// Due now or late, and still to do.
    public static bool Presses(DateOnly d, bool done) => !done && d <= Today;
}
