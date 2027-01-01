using Headroom.Client.Api;
using Headroom.Client.Projects;

namespace Headroom.Tests.Shell;

public class ProjectTimelineTests
{
    [Fact]
    public void BarsAreSizedAgainstTheProjectSpanWithTheEndDayIncluded()
    {
        var start = new DateOnly(2026, 3, 1);
        var end = new DateOnly(2026, 3, 10);
        var bars = ProjectTimeline.Bars(start, end, [new ScheduleAllocation(Guid.NewGuid(), new(2026, 3, 6), new(2026, 3, 10), 50)]);

        var bar = Assert.Single(bars);
        Assert.Equal(50, bar.Left, 6);
        Assert.Equal(50, bar.Width, 6);
        Assert.Equal(50, bar.Allocation.Percentage);
    }

    [Fact]
    public void MonthsCoverTheSpanAndANarrowMonthGetsTheShortName()
    {
        var months = ProjectTimeline.Months(new DateOnly(2026, 11, 26), new DateOnly(2027, 1, 31));

        Assert.Equal(["Nov", "December 2026", "January 2027"], months.Select(m => m.Label));
        Assert.Equal(["Nov", "Dec", "Jan"], months.Select(m => m.ShortLabel));
        Assert.Equal(0, months[0].Left, 6);
        Assert.Equal(100, months.Sum(m => m.Width), 6);
        Assert.Equal(months[0].Width, months[1].Left, 6);
    }

    [Theory]
    [InlineData(2026, 2, 28, null)]
    [InlineData(2026, 3, 1, 5.0)]
    [InlineData(2026, 3, 10, 95.0)]
    [InlineData(2026, 3, 11, null)]
    public void TheTodayLineSitsInTheMiddleOfTodayAndOnlyInsideTheSpan(int year, int month, int day, double? expected)
    {
        var at = ProjectTimeline.TodayAt(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 10), new DateOnly(year, month, day));

        Assert.Equal(expected, at is { } v ? Math.Round(v, 6) : null);
    }

    [Fact]
    public void PeopleAreOrderedByTheirFirstAllocationThenByName()
    {
        ProjectPersonResponse Person(string name, params int[] startDays) => new("ProjectPerson", Guid.NewGuid(), name,
            startDays.Select(d => new ScheduleAllocation(Guid.NewGuid(), new(2026, 3, d), new(2026, 3, d + 1), 50)).ToList());

        var ordered = ProjectTimeline.ByStart([Person("Cas", 9), Person("Bo", 2, 12), Person("Ann", 9), Person("Dee")]);

        Assert.Equal(["Bo", "Ann", "Cas", "Dee"], ordered.Select(p => p.Name));
    }

    [Theory]
    [InlineData(2026, 12, 23, "until 2026-12-23")]
    [InlineData(2026, 11, 3, "ended 2026-11-03")]
    [InlineData(2027, 1, 23, "until 2027-01-23")]
    public void TheEndLabelSaysUntilOrEndedAndAddsAnotherYear(int year, int month, int day, string expected) =>
        Assert.Equal(expected, ProjectTimeline.EndLabel(new DateOnly(year, month, day), new DateOnly(2026, 11, 30)));

    [Fact]
    public void AProjectWithoutAllocationsHasNoEnd() =>
        Assert.Equal("no Allocations", ProjectTimeline.EndLabel(null, new DateOnly(2026, 11, 30)));
}
