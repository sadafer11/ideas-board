using System.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;

namespace IdeasBoard;

/// One event on one day or at one time. Repeating events come out as one of these for each time they happen.
/// For an all-day event, Start and End are midnights on this PC, and End is the day after the last one.
public sealed record CalendarEntry(string Title, DateTimeOffset Start, DateTimeOffset End, bool AllDay, string? Place, string Calendar);

/// Reads a calendar by its private address: Google Calendar's "Secret address in iCal format", or the same from Outlook or Apple.
/// Needs the Ical.Net package (MIT). Anyone with the address can read the calendar, so store it encrypted and never show or log it.
public sealed class CalendarFeed(HttpClient http)
{
    const int MostEvents = 500;

    /// Takes https and webcal addresses. Null when it is something else.
    public static string? AddressFrom(string typed)
    {
        typed = typed.Trim();
        if (typed.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) typed = "https://" + typed[9..];
        return Uri.TryCreate(typed, UriKind.Absolute, out var u) && u.Scheme == "https" ? u.AbsoluteUri : null;
    }

    public async Task<List<CalendarEntry>> Upcoming(string address, int days = 14, CancellationToken stop = default)
    {
        var url = AddressFrom(address) ?? throw new ConnectionException("That is not a calendar address. In Google Calendar, copy the secret address in iCal format.");
        string text;
        try
        {
            using var answer = await http.GetAsync(url, stop);
            if (answer.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
                throw new ConnectionException("This calendar address no longer works. Copy the secret address again from the calendar's settings.");
            if (!answer.IsSuccessStatusCode) throw new ConnectionException($"The calendar did not answer properly (error {(int)answer.StatusCode}). Try again later.");
            text = await answer.Content.ReadAsStringAsync(stop);
        }
        catch (HttpRequestException e) { throw new ConnectionException("The calendar could not be reached. Check your internet connection.", e); }
        catch (TaskCanceledException e) when (!stop.IsCancellationRequested) { throw new ConnectionException("The calendar took too long to answer. Try again later.", e); }
        var today = DateTime.Today;
        return await Task.Run(() => Read(text, DateOnly.FromDateTime(today), days, TimeZoneInfo.Local), stop);
    }

    /// Everything that is still going on or starts within these days, soonest first.
    public static List<CalendarEntry> Read(string ics, DateOnly from, int days, TimeZoneInfo zone)
    {
        // Without this check a sign-in page would read as an empty calendar.
        if (!ics.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase)) throw new ConnectionException("This address does not lead to a calendar. In Google Calendar, copy the secret address in iCal format.");
        DateTimeOffset Midnight(DateOnly d) { var t = d.ToDateTime(TimeOnly.MinValue); return new(t, zone.GetUtcOffset(t)); }
        DateTimeOffset At(CalDateTime t)
        {
            if (!t.HasTime) return Midnight(t.Date);
            if (t.TzId == null && !t.IsUtc) return new(t.Value, zone.GetUtcOffset(t.Value)); // no zone: whatever the clock says here
            return TimeZoneInfo.ConvertTime(new DateTimeOffset(t.AsUtc, TimeSpan.Zero), zone);
        }
        DateTimeOffset start = Midnight(from), end = Midnight(from.AddDays(days));
        try
        {
            var result = new List<CalendarEntry>();
            foreach (var cal in Ical.Net.CalendarCollection.Load(ics))
            {
                var name = cal.Properties["X-WR-CALNAME"]?.Value as string ?? "";
                // Asked with a day to spare on each side, because the event's zone can be another one than ours.
                foreach (var o in cal.GetOccurrences<CalendarEvent>(new CalDateTime(from.AddDays(-1))).TakeWhile(o => At(o.Period.StartTime) < end.AddDays(1)))
                {
                    if (o.Source is not CalendarEvent e || string.Equals(e.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase)) continue;
                    var s = At(o.Period.StartTime); var f = o.Period.EffectiveEndTime is { } x ? At(x) : s;
                    if (s >= end || (f <= start && s < start)) continue;
                    result.Add(new(string.IsNullOrWhiteSpace(e.Summary) ? "Busy" : e.Summary.Trim(), s, f, !o.Period.StartTime.HasTime, string.IsNullOrWhiteSpace(e.Location) ? null : e.Location.Trim(), name));
                    if (result.Count >= MostEvents) break;
                }
            }
            return result.OrderBy(e => e.Start).ThenByDescending(e => e.AllDay).ThenBy(e => e.Title, StringComparer.Ordinal).ToList();
        }
        catch (Exception e) when (e is not ConnectionException and not OperationCanceledException) { throw new ConnectionException("This calendar could not be read.", e); }
    }
}
