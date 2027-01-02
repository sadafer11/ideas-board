namespace IdeasBoard;

/// The calendars the person connected. Their addresses work like passwords: they are kept encrypted, and never shown.
/// The events themselves are only held in memory.
public static class Calendars
{
    public const string Card = "calendar"; public const int Days = 62, Most = 6;
    /// What is read: last year, this one and the next.
    public static DateOnly From => new(Dues.Today.Year - 1, 1, 1); public static DateOnly To => new(Dues.Today.Year + 1, 12, 31);
    static List<string> _addresses = new(); static readonly Dictionary<string, List<CalendarEntry>> Read = new();
    public static int Count => _addresses.Count;
    public static DateTimeOffset? ReadAt { get; private set; }
    /// Why the last reading failed, or null.
    public static string? Trouble { get; private set; }
    public static List<CalendarEntry> Events { get; private set; } = new();
    static readonly CalendarFeed Feed = new(Films.Http);

    public static void Load() => _addresses = (Secrets.Read("calendar") ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).Take(Most).ToList();
    static void Merge() => Events = Read.Where(r => _addresses.Contains(r.Key)).SelectMany(r => r.Value).OrderBy(e => e.Start).ThenByDescending(e => e.AllDay).ToList();

    /// Tries the address first. Gives a sentence when something is wrong.
    public static async Task<string?> Add(string typed)
    {
        if (CalendarFeed.AddressFrom(typed) is not { } a) return "That is not a calendar address. It starts with https:// and ends with .ics.";
        if (_addresses.Contains(a)) return "This calendar is already connected.";
        if (_addresses.Count >= Most) return "Up to " + Most + " calendars can be connected.";
        var (events, problem) = await Connection.Try(() => Feed.Upcoming(a, From, To.DayNumber - From.DayNumber + 1)); if (events == null) return problem ?? "The calendar could not be read.";
        if (!Secrets.Write("calendar", string.Join("\n", _addresses.Append(a)))) return "The calendar works, but its address could not be saved on this PC.";
        _addresses.Add(a); Read[a] = events; ReadAt = DateTimeOffset.Now; Trouble = null; Merge(); return null;
    }
    public static void Forget() { _addresses.Clear(); Read.Clear(); Events = new(); ReadAt = null; Trouble = null; Secrets.Write("calendar", null); }

    /// What could not be read keeps the events it had.
    public static async Task<string?> Update()
    {
        string? trouble = null;
        foreach (var a in _addresses.ToList())
        {
            var (events, problem) = await Connection.Try(() => Feed.Upcoming(a, From, To.DayNumber - From.DayNumber + 1));
            if (events != null) { Read[a] = events; ReadAt = DateTimeOffset.Now; } else trouble = problem;
        }
        Merge(); return Trouble = trouble;
    }

    public static bool IsOn(CalendarEntry e, DateOnly day)
    {
        var from = DateOnly.FromDateTime(e.Start.LocalDateTime); var last = e.End > e.Start ? DateOnly.FromDateTime(e.End.LocalDateTime.AddTicks(-1)) : from; return day >= from && day <= last;
    }
    public static string Time(CalendarEntry e) => e.AllDay ? "All day" : e.Start.LocalDateTime.ToString("HH:mm") + (e.End > e.Start && e.End - e.Start < TimeSpan.FromHours(24) ? " to " + e.End.LocalDateTime.ToString("HH:mm") : "");

    /// The next events in words, for the card on the board.
    public static string Next(int most = 8)
    {
        var now = DateTimeOffset.Now; var list = Events.Where(e => (e.End > now || e.Start > now) && e.Start < now.AddDays(Days)).Take(most).ToList(); if (list.Count == 0) return "Nothing in the next two months";
        return string.Join("\n", list.Select(e => { var d = DateOnly.FromDateTime(e.Start.LocalDateTime); if (d < Dues.Today) d = Dues.Today; return Dues.Say(d, false) + (e.AllDay ? "" : " " + e.Start.LocalDateTime.ToString("HH:mm")) + "  " + (e.Title.Length > 60 ? e.Title[..58].TrimEnd() + "…" : e.Title); }));
    }
}
