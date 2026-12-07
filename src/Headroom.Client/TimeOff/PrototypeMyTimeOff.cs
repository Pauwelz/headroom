using System.Globalization;
using Headroom.Client.Api;

namespace Headroom.Client.TimeOff;

// PROTOTYPE (my Time off variants, ?variant=A|B|C on /time-off). Throwaway: delete when a variant wins.
// An in-memory stand-in for TimeOffApi. Nothing is saved, and the server rules (merge, overlap) do not apply.
public class PrototypeMyTimeOff(List<ScheduleTimeOff> items, IReadOnlyList<ScheduleDayOff> daysOff)
{
    public IReadOnlyList<ScheduleTimeOff> Items => items.OrderBy(t => t.StartDate).ToList();

    public IReadOnlyList<ScheduleDayOff> DaysOff => daysOff;

    public void Save(Guid? id, TimeOffRequest r)
    {
        if (id is { } existing) items.RemoveAll(t => t.Id == existing);
        items.Add(new ScheduleTimeOff(id ?? Guid.NewGuid(), r.StartDate, r.StartPart, r.EndDate, r.EndPart));
    }

    public void Delete(Guid id) => items.RemoveAll(t => t.Id == id);

    public ScheduleTimeOff? On(DateOnly date) => items.FirstOrDefault(t => t.StartDate <= date && t.EndDate >= date);

    public ScheduleDayOff? DayOff(DateOnly date) => daysOff.FirstOrDefault(d => d.Date == date);

    /// <summary>The schedule data with the user's own Time off replaced by the in-memory list.</summary>
    public ScheduleResponse Into(ScheduleResponse data, Guid me) => data with
    {
        People = data.People.Select(p => p.Id == me
            ? p with { TimeOff = items.Where(t => t.StartDate <= data.EndDate && t.EndDate >= data.StartDate).ToList() }
            : p).ToList(),
    };

    /// <summary>Weekdays that are not a public holiday or Company day off. A half first or last day counts 0.5.</summary>
    public decimal WorkingDays(ScheduleTimeOff t)
    {
        decimal total = 0;
        for (var d = t.StartDate; d <= t.EndDate; d = d.AddDays(1))
        {
            if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || DayOff(d) is not null) continue;
            total += 1;
            if (d == t.StartDate && t.StartPart == DayPartName.Afternoon) total -= 0.5m;
            if (d == t.EndDate && t.EndPart == DayPartName.Morning) total -= 0.5m;
        }
        return Math.Max(total, 0);
    }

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

    /// <summary>"am" or "pm" when only that half of the day is off, else "full".</summary>
    public static string HalfOn(ScheduleTimeOff t, DateOnly date)
    {
        var offMorning = date != t.StartDate || t.StartPart == DayPartName.Morning;
        var offAfternoon = date != t.EndDate || t.EndPart == DayPartName.Afternoon;
        return offMorning && offAfternoon ? "full" : offMorning ? "am" : "pm";
    }
}
