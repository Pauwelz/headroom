using Headroom.Client.Api;
using Headroom.Client.Schedule;

namespace Headroom.Client.Utilisation;

// PROTOTYPE (day heatmap variants, ?variant=A|B|C on /utilisation). Throwaway: delete when a variant wins.
// One calendar year of per-day Utilisation for every Person, from the Schedule API.

public record PrototypeYearPerson(Guid Id, string Name, IReadOnlyDictionary<DateOnly, ScheduleDay> Days, IReadOnlyList<ScheduleTimeOff> TimeOff);

public record PrototypeYear(int Year, IReadOnlyList<ScheduleDayOff> DaysOff, IReadOnlyList<PrototypeYearPerson> People)
{
    /// <summary>The Schedule API serves at most 140 days per call, so this loads the year in three parts of 4 months.</summary>
    public static async Task<PrototypeYear> LoadAsync(ScheduleApi api, int year)
    {
        var first = new DateOnly(year, 1, 1);
        var parts = await Task.WhenAll(Enumerable.Range(0, 3)
            .Select(i => api.GetAsync(first.AddMonths(i * 4), first.AddMonths(i * 4 + 4).AddDays(-1))));
        var people = parts.SelectMany(p => p.People).GroupBy(p => p.Id)
            .Select(g => new PrototypeYearPerson(
                g.Key,
                g.First().Name,
                g.SelectMany(p => p.Days).ToDictionary(d => d.Date),
                g.SelectMany(p => p.TimeOff).DistinctBy(t => t.Id).ToList()))
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new PrototypeYear(year, parts.SelectMany(p => p.DaysOff).DistinctBy(d => d.Date).ToList(), people);
    }

    public ScheduleDayOff? DayOff(DateOnly date) => DaysOff.FirstOrDefault(d => d.Date == date);

    /// <summary>The CSS class of a day: a Utilisation band, or why there is no Capacity (weekend, ph, co, timeoff, none).</summary>
    public string Kind(PrototypeYearPerson person, DateOnly date)
    {
        if (person.Days.TryGetValue(date, out var day) && day.Utilisation is { } u) return UtilisationBand.Of(u);
        if (ScheduleRange.IsWeekend(date)) return "weekend";
        if (DayOff(date) is { } off) return off.ShadeClass;
        if (person.TimeOff.Any(t => t.StartDate <= date && t.EndDate >= date)) return "timeoff";
        return "none"; // no Contract, or before the start date
    }

    /// <summary>The tooltip of a day: "12 Mar: 6 h of 8 h, 75%".</summary>
    public string Describe(PrototypeYearPerson person, DateOnly date, DateOnly today)
    {
        var text = $"{person.Name}, {DisplayDate.Day(date, today)}";
        if (DayOff(date) is { } off) return $"{text}: {off.Name}";
        if (!person.Days.TryGetValue(date, out var day)) return text;
        if (day.Capacity == 0)
            return Kind(person, date) == "timeoff" ? $"{text}: Time off" : $"{text}: no Capacity";
        return $"{text}: {UtilisationBand.Hours(day.Hours)} h of {UtilisationBand.Hours(day.Capacity)} h, {UtilisationBand.Percent(day.Utilisation)}";
    }

    /// <summary>Allocated hours ÷ Capacity over the whole year, null without Capacity.</summary>
    public static decimal? YearUtilisation(PrototypeYearPerson person)
    {
        var capacity = person.Days.Values.Sum(d => d.Capacity);
        return capacity == 0 ? null : person.Days.Values.Sum(d => d.Hours) / capacity;
    }

    public static int OverDays(PrototypeYearPerson person) => person.Days.Values.Count(d => d.Utilisation > 1m);
}
