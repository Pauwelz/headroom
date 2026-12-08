using Headroom.Client.Api;

namespace Headroom.Client.Utilisation;

/// <summary>A month header of the strip: the first day of the month, the index of its first cell and its number of cells.</summary>
public record MonthGroup(DateOnly Month, int First, int Cells);

public static class StripLayout
{
    /// <summary>
    /// The month header groups. A week belongs to the month of its Thursday (ISO rule), so the first week of January
    /// can start in December. The first cell of each group starts a month.
    /// </summary>
    public static IReadOnlyList<MonthGroup> Months(IReadOnlyList<UtilisationPeriod> periods)
    {
        var groups = new List<MonthGroup>();
        for (var i = 0; i < periods.Count; i++)
        {
            var anchor = periods[i].EndDate.DayNumber - periods[i].StartDate.DayNumber == 6 ? periods[i].StartDate.AddDays(3) : periods[i].StartDate;
            var month = new DateOnly(anchor.Year, anchor.Month, 1);
            if (groups.Count > 0 && groups[^1].Month == month) groups[^1] = groups[^1] with { Cells = groups[^1].Cells + 1 };
            else groups.Add(new(month, i, 1));
        }
        return groups;
    }
}
