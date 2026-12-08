using Headroom.Client.Api;
using Headroom.Client.TimeOff;

namespace Headroom.Tests.TimeOff;

public class MyTimeOffTests
{
    private const string Am = DayPartName.Morning;
    private const string Pm = DayPartName.Afternoon;

    private static readonly DateOnly Today = new(2026, 6, 10);

    private static ScheduleTimeOff Off(DateOnly start, string startPart, DateOnly end, string endPart) =>
        new(Guid.NewGuid(), start, startPart, end, endPart);

    // Whole days: starts in the morning, ends in the afternoon.
    private static ScheduleTimeOff Whole(DateOnly start, DateOnly end) => Off(start, Am, end, Pm);

    private static ScheduleDayOff Holiday(DateOnly date) => new(DayOffTypeName.PublicHoliday, date, "Holiday");

    private static ScheduleDayOff Company(DateOnly date) => new(DayOffTypeName.CompanyDayOff, date, "Bridge");

    // 2026-06-01 is a Monday.
    [Fact]
    public void WorkingDaysSkipWeekends()
    {
        var t = Whole(new(2026, 6, 1), new(2026, 6, 7));

        Assert.Equal(5m, MyTimeOff.WorkingDays(t, [], 2026));
    }

    [Fact]
    public void WorkingDaysSkipPublicHolidaysAndCompanyDaysOff()
    {
        var t = Whole(new(2026, 6, 1), new(2026, 6, 5));

        Assert.Equal(3m, MyTimeOff.WorkingDays(t, [Holiday(new(2026, 6, 2)), Company(new(2026, 6, 3))], 2026));
    }

    [Fact]
    public void HalfFirstAndLastDaysEachCountHalf()
    {
        var t = Off(new(2026, 6, 1), Pm, new(2026, 6, 5), Am);

        Assert.Equal(4m, MyTimeOff.WorkingDays(t, [], 2026));
    }

    [Fact]
    public void AHalfDayCountsHalf()
    {
        Assert.Equal(0.5m, MyTimeOff.WorkingDays(Off(new(2026, 6, 1), Am, new(2026, 6, 1), Am), [], 2026));
        Assert.Equal(0.5m, MyTimeOff.WorkingDays(Off(new(2026, 6, 1), Pm, new(2026, 6, 1), Pm), [], 2026));
    }

    [Fact]
    public void AHalfDayOnAWeekendCountsZero()
    {
        Assert.Equal(0m, MyTimeOff.WorkingDays(Off(new(2026, 6, 6), Pm, new(2026, 6, 6), Pm), [], 2026));
    }

    [Fact]
    public void OverNewYearEachYearCountsOnlyItsOwnDays()
    {
        // Wed 30 Dec 2026 to Tue 5 Jan 2027. 1 Jan is a Friday.
        var t = Whole(new(2026, 12, 30), new(2027, 1, 5));

        Assert.Equal(2m, MyTimeOff.WorkingDays(t, [], 2026));
        Assert.Equal(3m, MyTimeOff.WorkingDays(t, [], 2027));
    }

    [Fact]
    public void AHalfEdgeOutsideTheYearDoesNotChangeTheCount()
    {
        // From the afternoon of Wed 30 Dec 2026 to the morning of Mon 4 Jan 2027.
        var t = Off(new(2026, 12, 30), Pm, new(2027, 1, 4), Am);

        Assert.Equal(1.5m, MyTimeOff.WorkingDays(t, [], 2026)); // half of 30 Dec, all of 31 Dec
        Assert.Equal(1.5m, MyTimeOff.WorkingDays(t, [], 2027)); // all of 1 Jan, half of 4 Jan
    }

    [Fact]
    public void InYearKeepsTimeOffThatTouchesTheYearInOrderOfStart()
    {
        var later = Whole(new(2026, 8, 3), new(2026, 8, 4));
        var over = Whole(new(2026, 12, 30), new(2027, 1, 5));
        var before = Whole(new(2025, 3, 3), new(2025, 3, 4));
        var earlier = Whole(new(2026, 2, 2), new(2026, 2, 3));

        Assert.Equal([earlier, later, over], MyTimeOff.InYear([later, over, before, earlier], 2026));
        Assert.Equal([over], MyTimeOff.InYear([later, over, before, earlier], 2027));
    }

    [Fact]
    public void DescribeAWholeDay()
    {
        Assert.Equal("23 Jan", MyTimeOff.Describe(Whole(new(2026, 1, 23), new(2026, 1, 23)), Today));
    }

    [Fact]
    public void DescribeAMorningAndAnAfternoon()
    {
        Assert.Equal("23 Jan morning", MyTimeOff.Describe(Off(new(2026, 1, 23), Am, new(2026, 1, 23), Am), Today));
        Assert.Equal("23 Jan afternoon", MyTimeOff.Describe(Off(new(2026, 1, 23), Pm, new(2026, 1, 23), Pm), Today));
    }

    [Fact]
    public void DescribeARangeWithHalfEdges()
    {
        Assert.Equal("23 Jan – 27 Jan", MyTimeOff.Describe(Whole(new(2026, 1, 23), new(2026, 1, 27)), Today));
        Assert.Equal("23 Jan afternoon – 27 Jan morning", MyTimeOff.Describe(Off(new(2026, 1, 23), Pm, new(2026, 1, 27), Am), Today));
    }

    [Fact]
    public void DescribeShowsTheYearWhenItIsNotThisYear()
    {
        Assert.Equal("30 Dec – 5 Jan 2027", MyTimeOff.Describe(Whole(new(2026, 12, 30), new(2027, 1, 5)), Today));
    }

    [Fact]
    public void HalfOnIsFullInTheMiddleAndForWholeEdges()
    {
        var t = Whole(new(2026, 6, 1), new(2026, 6, 3));

        Assert.Equal(DayCover.Whole, MyTimeOff.HalfOn(t, new(2026, 6, 1)));
        Assert.Equal(DayCover.Whole, MyTimeOff.HalfOn(t, new(2026, 6, 2)));
        Assert.Equal(DayCover.Whole, MyTimeOff.HalfOn(t, new(2026, 6, 3)));
    }

    [Fact]
    public void HalfOnIsPmOnAnAfternoonFirstDayAndAmOnAMorningLastDay()
    {
        var t = Off(new(2026, 6, 1), Pm, new(2026, 6, 3), Am);

        Assert.Equal(DayCover.Afternoon, MyTimeOff.HalfOn(t, new(2026, 6, 1)));
        Assert.Equal(DayCover.Whole, MyTimeOff.HalfOn(t, new(2026, 6, 2)));
        Assert.Equal(DayCover.Morning, MyTimeOff.HalfOn(t, new(2026, 6, 3)));
    }

    [Fact]
    public void HalfOnForASingleHalfDay()
    {
        Assert.Equal(DayCover.Morning, MyTimeOff.HalfOn(Off(new(2026, 6, 1), Am, new(2026, 6, 1), Am), new(2026, 6, 1)));
        Assert.Equal(DayCover.Afternoon, MyTimeOff.HalfOn(Off(new(2026, 6, 1), Pm, new(2026, 6, 1), Pm), new(2026, 6, 1)));
    }

    [Fact]
    public void CellClassNamesTheDayAndItsTimeOff()
    {
        var friday = new DateOnly(2026, 6, 5);
        var t = Off(friday, Pm, new(2026, 6, 8), Am);
        var holiday = Holiday(friday);

        Assert.Equal("cell ph off pm picked today", MyTimeOff.CellClass(t, holiday, friday, t.Id, friday));
        Assert.Equal("cell weekend off full", MyTimeOff.CellClass(t, null, new(2026, 6, 6), null, Today));
        Assert.Equal("cell", MyTimeOff.CellClass(null, null, new(2026, 6, 4), Guid.NewGuid(), Today));
    }

    [Fact]
    public void StatusIsTakenWhenTheTimeOffEndedBeforeToday()
    {
        Assert.Equal("Taken", MyTimeOff.Status(Whole(new(2026, 6, 8), new(2026, 6, 9)), Today));
    }

    [Fact]
    public void StatusIsNowWhenTodayIsInTheTimeOff()
    {
        Assert.Equal("Now", MyTimeOff.Status(Whole(new(2026, 6, 10), new(2026, 6, 12)), Today));
        Assert.Equal("Now", MyTimeOff.Status(Whole(new(2026, 6, 8), new(2026, 6, 10)), Today));
    }

    [Fact]
    public void StatusCountsDaysUntilTheStart()
    {
        Assert.Equal("Tomorrow", MyTimeOff.Status(Whole(new(2026, 6, 11), new(2026, 6, 11)), Today));
        Assert.Equal("In 2 days", MyTimeOff.Status(Whole(new(2026, 6, 12), new(2026, 6, 12)), Today));
        Assert.Equal("In 13 days", MyTimeOff.Status(Whole(new(2026, 6, 23), new(2026, 6, 23)), Today));
    }

    [Fact]
    public void StatusIsPlannedFrom14DaysAhead()
    {
        Assert.Equal("Planned", MyTimeOff.Status(Whole(new(2026, 6, 24), new(2026, 6, 24)), Today));
    }

    [Theory]
    [InlineData(1, "1 working day")]
    [InlineData(0.5, "0.5 working days")]
    [InlineData(3, "3 working days")]
    [InlineData(0, "0 working days")]
    public void DaysText(double days, string expected) => Assert.Equal(expected, MyTimeOff.Days((decimal)days));

    [Fact]
    public void LoadPartsCoverLastYearToNextYearInPartsOfAtMost140Days()
    {
        var parts = MyTimeOff.LoadParts(2026);

        Assert.Equal(new DateOnly(2025, 1, 1), parts[0].From);
        Assert.Equal(new DateOnly(2027, 12, 31), parts[^1].To);
        Assert.All(parts, p => Assert.InRange(p.To.DayNumber - p.From.DayNumber, 0, 139));
        for (var i = 1; i < parts.Count; i++) Assert.Equal(parts[i - 1].To.AddDays(1), parts[i].From);
    }

    [Fact]
    public void MergeKeepsOnlyThePersonsTimeOffAndEachTimeOffAndDayOffOnce()
    {
        var me = Guid.NewGuid();
        var shared = Whole(new(2026, 6, 1), new(2026, 6, 2)); // crosses two parts
        var other = Whole(new(2026, 6, 3), new(2026, 6, 3));
        var day = Holiday(new(2026, 6, 4));
        SchedulePerson Person(Guid id, params ScheduleTimeOff[] off) => new("Person", id, "N", "active", false, [], [], off, []);
        ScheduleResponse Part(params SchedulePerson[] people) => new("Schedule", new(2026, 1, 1), new(2026, 12, 31), [day], people);

        var (timeOff, daysOff) = MyTimeOff.Merge([Part(Person(me, shared), Person(Guid.NewGuid(), other)), Part(Person(me, shared))], me);

        Assert.Equal([shared], timeOff);
        Assert.Equal([day], daysOff);
    }

    [Fact]
    public void OnFindsTheTimeOffThatCoversADay()
    {
        var t = Whole(new(2026, 6, 1), new(2026, 6, 3));

        Assert.Same(t, MyTimeOff.On([t], new(2026, 6, 1)));
        Assert.Same(t, MyTimeOff.On([t], new(2026, 6, 3)));
        Assert.Null(MyTimeOff.On([t], new(2026, 6, 4)));
    }
}
