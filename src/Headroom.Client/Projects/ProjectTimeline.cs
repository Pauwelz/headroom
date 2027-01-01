using Headroom.Client.Api;

namespace Headroom.Client.Projects;

// A bar on the timeline of a Person. Left and Width are percentages of the Project span.
public record TimelineBar(double Left, double Width, ScheduleAllocation Allocation);

// A month on the axis above the timeline. Left and Width are percentages of the Project span.
public record TimelineMonth(string Label, string ShortLabel, double Left, double Width);

// The span runs from the first to the last Allocation of the Project, end day included.
public static class ProjectTimeline
{
    public static List<TimelineBar> Bars(DateOnly start, DateOnly end, IEnumerable<ScheduleAllocation> allocations)
    {
        double days = Days(start, end);
        return allocations
            .Select(a => new TimelineBar((a.StartDate.DayNumber - start.DayNumber) / days * 100,
                (a.EndDate.DayNumber - a.StartDate.DayNumber + 1) / days * 100, a))
            .ToList();
    }

    // One entry per month the span touches. A narrow month gets the short name, as on the Schedule.
    public static List<TimelineMonth> Months(DateOnly start, DateOnly end)
    {
        double days = Days(start, end);
        var months = new List<TimelineMonth>();
        for (var first = new DateOnly(start.Year, start.Month, 1); first <= end; first = first.AddMonths(1))
        {
            var from = first < start ? start : first;
            var last = first.AddMonths(1).AddDays(-1);
            var to = last > end ? end : last;
            var width = (to.DayNumber - from.DayNumber + 1) / days * 100;
            months.Add(new TimelineMonth(DisplayDate.Month(first, shortName: width < NarrowMonth), DisplayDate.Month(first, shortName: true), (from.DayNumber - start.DayNumber) / days * 100, width));
        }
        return months;
    }

    // Where the today line sits: the middle of today. Null when today is outside the span.
    public static double? TodayAt(DateOnly start, DateOnly end, DateOnly today) =>
        today < start || today > end ? null : (today.DayNumber - start.DayNumber + 0.5) / Days(start, end) * 100;

    // People in order of their first Allocation, so the bars form a staircase.
    public static List<ProjectPersonResponse> ByStart(IEnumerable<ProjectPersonResponse> people) =>
        people.OrderBy(p => p.Allocations.Count == 0 ? DateOnly.MaxValue : p.Allocations.Min(a => a.StartDate))
            .ThenBy(p => p.Name, StringComparer.CurrentCulture)
            .ToList();

    // The end of a Project in the list: "until 2027-01-23" or "ended 2026-11-03".
    public static string EndLabel(DateOnly? end, DateOnly today) => end is not { } e ? "no Allocations"
        : $"{(e < today ? "ended" : "until")} {DisplayDate.Format(e)}";

    // Below this share of the span, "November 2026" does not fit.
    private const double NarrowMonth = 15;

    private static int Days(DateOnly start, DateOnly end) => end.DayNumber - start.DayNumber + 1;
}
