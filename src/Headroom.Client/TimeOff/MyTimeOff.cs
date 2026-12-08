using System.Globalization;
using Headroom.Client.Api;

namespace Headroom.Client.TimeOff;

// The logic of "Your Time off in <year>" on the Time off calendar page. The page only renders it.
public static class MyTimeOff
{
    // The Schedule API serves at most 140 days. Four months are at most 123.
    private const int MonthsPerPart = 4;

    /// <summary>The Time off that touches the year, by start date.</summary>
    public static IReadOnlyList<ScheduleTimeOff> InYear(IEnumerable<ScheduleTimeOff> timeOff, int year) =>
        timeOff.Where(t => t.StartDate.Year <= year && t.EndDate.Year >= year).OrderBy(t => t.StartDate).ToList();

    /// <summary>
    /// Weekdays in the year that are not a public holiday or Company day off. A half first or last day counts 0.5.
    /// A half edge outside the year does not count here.
    /// </summary>
    public static decimal WorkingDays(ScheduleTimeOff t, IEnumerable<ScheduleDayOff> daysOff, int year)
    {
        var off = daysOff.Select(d => d.Date).ToHashSet();
        var first = Max(t.StartDate, new DateOnly(year, 1, 1));
        var last = Min(t.EndDate, new DateOnly(year, 12, 31));
        decimal total = 0;
        for (var d = first; d <= last; d = d.AddDays(1))
        {
            if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || off.Contains(d)) continue;
            total += HalfOn(t, d) == "full" ? 1m : 0.5m;
        }
        return total;
    }

    /// <summary>"1 working day", "0.5 working days".</summary>
    public static string Days(decimal n) =>
        $"{n.ToString("0.#", CultureInfo.InvariantCulture)} working {(n == 1 ? "day" : "days")}";

    /// <summary>"23 Jan", "23 Jan morning", "23 Jan afternoon – 27 Jan".</summary>
    public static string Describe(ScheduleTimeOff t, DateOnly today)
    {
        if (t.StartDate == t.EndDate)
        {
            var part = (t.StartPart, t.EndPart) switch
            {
                (DayPartName.Morning, DayPartName.Morning) => " morning",
                (DayPartName.Afternoon, DayPartName.Afternoon) => " afternoon",
                _ => "",
            };
            return DisplayDate.Day(t.StartDate, today) + part;
        }
        var start = DisplayDate.Day(t.StartDate, today) + (t.StartPart == DayPartName.Afternoon ? " afternoon" : "");
        var end = DisplayDate.Day(t.EndDate, today) + (t.EndPart == DayPartName.Morning ? " morning" : "");
        return $"{start} – {end}";
    }

    /// <summary>The Time off that covers the day, if any. Time off of one Person does not overlap.</summary>
    public static ScheduleTimeOff? On(IEnumerable<ScheduleTimeOff> timeOff, DateOnly date) =>
        timeOff.FirstOrDefault(t => t.StartDate <= date && date <= t.EndDate);

    /// <summary>"am" or "pm" when only that half of the day is off, else "full".</summary>
    public static string HalfOn(ScheduleTimeOff t, DateOnly date)
    {
        var offMorning = date != t.StartDate || t.StartPart == DayPartName.Morning;
        var offAfternoon = date != t.EndDate || t.EndPart == DayPartName.Afternoon;
        return offMorning && offAfternoon ? "full" : offMorning ? "am" : "pm";
    }

    /// <summary>Taken, Now, Tomorrow, "In n days" (under 14 days) or Planned.</summary>
    public static string Status(ScheduleTimeOff t, DateOnly today)
    {
        if (t.EndDate < today) return "Taken";
        if (t.StartDate <= today) return "Now";
        var days = t.StartDate.DayNumber - today.DayNumber;
        return days switch { 1 => "Tomorrow", < 14 => $"In {days} days", _ => "Planned" };
    }

    /// <summary>The day ranges to ask the Schedule API for: 1 Jan of last year to 31 Dec of next year.</summary>
    public static IReadOnlyList<(DateOnly From, DateOnly To)> LoadParts(int thisYear)
    {
        var first = new DateOnly(thisYear - 1, 1, 1);
        return Enumerable.Range(0, 36 / MonthsPerPart)
            .Select(i => (first.AddMonths(i * MonthsPerPart), first.AddMonths((i + 1) * MonthsPerPart).AddDays(-1)))
            .ToList();
    }

    /// <summary>The Person's own Time off and the days off of all the parts, each once.</summary>
    public static (IReadOnlyList<ScheduleTimeOff> TimeOff, IReadOnlyList<ScheduleDayOff> DaysOff) Merge(
        IEnumerable<ScheduleResponse> parts, Guid personId)
    {
        var list = parts.ToList();
        return (
            list.SelectMany(p => p.People.Where(x => x.Id == personId).SelectMany(x => x.TimeOff)).DistinctBy(t => t.Id).ToList(),
            list.SelectMany(p => p.DaysOff).DistinctBy(d => d.Date).ToList());
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
