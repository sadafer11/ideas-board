namespace IdeasBoard;

/// What the calendar shows at once.
public enum Reach { Day, Week, Month, Year }

/// The days, weeks, months and years the calendar goes through.
public static class Spans
{
    public static DateOnly MondayOf(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
    public static (DateOnly From, DateOnly To) Of(Reach by, DateOnly d)
    {
        var from = by switch { Reach.Day => d, Reach.Week => MondayOf(d), Reach.Month => new DateOnly(d.Year, d.Month, 1), _ => new DateOnly(d.Year, 1, 1) };
        return (from, by switch { Reach.Day => d, Reach.Week => from.AddDays(6), Reach.Month => from.AddMonths(1).AddDays(-1), _ => new DateOnly(d.Year, 12, 31) });
    }
    /// So many spans further, or back. It ends at its first day.
    public static DateOnly Turn(Reach by, DateOnly d, int by_)
    {
        var from = Of(by, d).From; if (from.Year + (by == Reach.Year ? by_ : 0) is < 1902 or > 2198) return from;
        return by switch { Reach.Day => from.AddDays(by_), Reach.Week => from.AddDays(7 * by_), Reach.Month => from.AddMonths(by_), _ => from.AddYears(by_) };
    }
    /// How far it is from now.
    public static string Say(Reach by, DateOnly d, DateOnly today)
    {
        DateOnly a = Of(by, d).From, b = Of(by, today).From; int off = by switch { Reach.Day => a.DayNumber - b.DayNumber, Reach.Week => (a.DayNumber - b.DayNumber) / 7, Reach.Month => (a.Year - b.Year) * 12 + a.Month - b.Month, _ => a.Year - b.Year };
        string word = by.ToString().ToLowerInvariant(); if (by == Reach.Day && Math.Abs(off) < 2) return off switch { 0 => "Today", 1 => "Tomorrow", _ => "Yesterday" };
        return off switch { 0 => "This " + word, 1 => "Next " + word, -1 => "Last " + word, > 0 => "In " + off + " " + word + "s", _ => -off + " " + word + "s ago" };
    }

    /// Things that happen at the same time stand beside each other: in which column each one is, and how many there are.
    public static (int Column, int Of)[] Beside(IReadOnlyList<(double From, double To)> all)
    {
        var at = new (int Column, int Of)[all.Count]; var ends = new List<double>(); var group = new List<int>(); double last = double.MinValue;
        void Close() { foreach (var i in group) at[i].Of = ends.Count; group.Clear(); ends.Clear(); }
        foreach (var i in Enumerable.Range(0, all.Count).OrderBy(i => all[i].From).ThenByDescending(i => all[i].To))
        {
            if (all[i].From >= last) Close(); int c = ends.FindIndex(e => e <= all[i].From); if (c < 0) { c = ends.Count; ends.Add(0); }
            ends[c] = all[i].To; at[i].Column = c; group.Add(i); last = Math.Max(group.Count == 1 ? double.MinValue : last, all[i].To);
        }
        Close(); return at;
    }
}
