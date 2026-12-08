using Headroom.Client.Api;
using Headroom.Client.Utilisation;
using Headroom.Utilisation;

namespace Headroom.Tests.Utilisation;

public class StripLayoutTests
{
    private static List<UtilisationPeriod> Weeks(DateOnly from, DateOnly to) => UtilisationBuilder.Periods(from, to, UtilisationBuilder.Week);

    [Fact]
    public void A_week_belongs_to_the_month_of_its_Thursday()
    {
        // The week of Mon 27 Apr 2026 ends on Sun 3 May. Its Thursday is 30 Apr, so it is an April week.
        // The week of Mon 28 Sep 2026 has its Thursday on 1 Oct, so it is an October week.
        var groups = StripLayout.Months(Weeks(new(2026, 4, 1), new(2026, 10, 31)));

        Assert.Equal(5, groups.Single(g => g.Month == new DateOnly(2026, 4, 1)).Cells);
        Assert.Equal(5, groups.Single(g => g.Month == new DateOnly(2026, 10, 1)).Cells);
        Assert.Equal(4, groups.Single(g => g.Month == new DateOnly(2026, 9, 1)).Cells);
    }

    [Fact]
    public void The_first_week_of_the_year_can_start_in_December_and_belongs_to_January()
    {
        var weeks = Weeks(new(2026, 1, 1), new(2026, 12, 31));

        var groups = StripLayout.Months(weeks);

        Assert.Equal(new DateOnly(2025, 12, 29), weeks[0].StartDate);
        Assert.Equal(new DateOnly(2026, 1, 1), groups[0].Month);
        Assert.Equal(0, groups[0].First);
        Assert.Equal(12, groups.Count);
        Assert.Equal(weeks.Count, groups.Sum(g => g.Cells));
    }

    [Fact]
    public void Each_group_starts_where_the_previous_one_ends()
    {
        var groups = StripLayout.Months(Weeks(new(2026, 1, 1), new(2026, 12, 31)));

        Assert.Equal(groups.Select(g => g.First), groups.Select((_, i) => groups.Take(i).Sum(g => g.Cells)));
    }

    [Fact]
    public void A_month_period_is_its_own_group()
    {
        var months = UtilisationBuilder.Periods(new(2026, 1, 1), new(2026, 3, 31), UtilisationBuilder.Month);

        Assert.Equal([1, 1, 1], StripLayout.Months(months).Select(g => g.Cells));
    }

    [Fact]
    public void Day_periods_group_by_their_own_month()
    {
        var days = UtilisationBuilder.Periods(new(2026, 1, 1), new(2026, 12, 31), UtilisationBuilder.Day);

        var groups = StripLayout.Months(days);

        Assert.Equal(12, groups.Count);
        Assert.Equal(31, groups[0].Cells);
        Assert.Equal(28, groups[1].Cells);
        Assert.Equal(365, groups.Sum(g => g.Cells));
    }
}
