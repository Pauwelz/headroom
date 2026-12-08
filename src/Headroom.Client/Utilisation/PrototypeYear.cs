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

    /// <summary>Variant D: the periods of this year as (first day, last day), per "day", "week" or "month".
    /// The first week can start in December before, the last can end in January after.</summary>
    public IReadOnlyList<(DateOnly From, DateOnly To)> Periods(string unit)
    {
        var jan1 = new DateOnly(Year, 1, 1);
        return unit switch
        {
            "day" => Enumerable.Range(0, DateTime.IsLeapYear(Year) ? 366 : 365).Select(i => (jan1.AddDays(i), jan1.AddDays(i))).ToList(),
            "month" => Enumerable.Range(0, 12).Select(i => (jan1.AddMonths(i), jan1.AddMonths(i + 1).AddDays(-1))).ToList(),
            _ => Enumerable.Range(0, 54).Select(i => jan1.AddDays(-(((int)jan1.DayOfWeek + 6) % 7) + 7 * i))
                .Where(monday => monday.Year <= Year).Select(monday => (monday, monday.AddDays(6))).ToList(),
        };
    }

    // shortcut: a week across New Year counts only its days in this year, as only those are loaded.
    private static List<ScheduleDay> InPeriod(PrototypeYearPerson person, DateOnly from, DateOnly to) =>
        Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(i => person.Days.GetValueOrDefault(from.AddDays(i))).OfType<ScheduleDay>().ToList();

    /// <summary>Allocated hours ÷ Capacity over one period, null without Capacity.</summary>
    public static decimal? PeriodUtilisation(PrototypeYearPerson person, DateOnly from, DateOnly to)
    {
        var days = InPeriod(person, from, to);
        var capacity = days.Sum(d => d.Capacity);
        return capacity == 0 ? null : days.Sum(d => d.Hours) / capacity;
    }

    /// <summary>The CSS class of a period: a Utilisation band, or why it has no Capacity (as Kind for one day).</summary>
    public string PeriodKind(PrototypeYearPerson person, DateOnly from, DateOnly to)
    {
        if (from == to) return Kind(person, from);
        if (PeriodUtilisation(person, from, to) is { } u) return UtilisationBand.Of(u);
        var weekdays = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).Where(d => !ScheduleRange.IsWeekend(d)).ToList();
        if (weekdays.Any(d => person.TimeOff.Any(t => t.StartDate <= d && t.EndDate >= d))) return "timeoff";
        return weekdays.Select(DayOff).OfType<ScheduleDayOff>().FirstOrDefault()?.ShadeClass ?? "none";
    }

    /// <summary>The tooltip of a period: "Pat, week of 12 Mar: 30 h of 40 h, 75%" (as Describe for one day).</summary>
    public string DescribePeriod(PrototypeYearPerson person, DateOnly from, DateOnly to, DateOnly today)
    {
        if (from == to) return Describe(person, from, today);
        var text = from.Day == 1 && to == from.AddMonths(1).AddDays(-1)
            ? $"{person.Name}, {DisplayDate.Month(from, false)}"
            : $"{person.Name}, week of {DisplayDate.Day(from, today)}";
        var days = InPeriod(person, from, to);
        var capacity = days.Sum(d => d.Capacity);
        var hours = days.Sum(d => d.Hours);
        return capacity == 0
            ? $"{text}: no Capacity"
            : $"{text}: {UtilisationBand.Hours(hours)} h of {UtilisationBand.Hours(capacity)} h, {UtilisationBand.Percent(hours / capacity)}";
    }
}
