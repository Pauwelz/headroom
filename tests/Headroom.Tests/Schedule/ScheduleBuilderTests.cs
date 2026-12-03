using Headroom.Capacity;
using Headroom.Client.Api;
using Headroom.Client.Schedule;
using Headroom.Schedule;
using Microsoft.Extensions.Time.Testing;

namespace Headroom.Tests.Schedule;

public class ScheduleBuilderTests
{
    private static readonly DateOnly Mon = new(2026, 3, 2);
    private static readonly DateOnly Fri = Mon.AddDays(4);
    private static readonly ContractTerm FullTime = Contract(new(2026, 1, 1), 8);
    private static readonly IReadOnlyDictionary<DateOnly, string> NoCompanyDays = new Dictionary<DateOnly, string>();

    private sealed class Holidays(params DateOnly[] days) : IPublicHolidays
    {
        public bool IsPublicHoliday(DateOnly day) => days.Contains(day);
        public IReadOnlyDictionary<DateOnly, string> InYear(int year) => days.Where(d => d.Year == year).ToDictionary(d => d, _ => "Holiday");
    }

    private static ContractTerm Contract(DateOnly start, decimal hoursMonToFri) =>
        new(start, new Dictionary<DayOfWeek, decimal>
        {
            [DayOfWeek.Monday] = hoursMonToFri, [DayOfWeek.Tuesday] = hoursMonToFri, [DayOfWeek.Wednesday] = hoursMonToFri,
            [DayOfWeek.Thursday] = hoursMonToFri, [DayOfWeek.Friday] = hoursMonToFri,
        });

    private static AllocationInput Allocation(int percentage, string client = "Acme", string project = "Web",
        string status = "confirmed", DateOnly? start = null, DateOnly? end = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), client, project, status, start ?? Mon, end ?? Fri, percentage);

    private static SchedulePersonInput Person(string name, ContractTerm[]? contracts = null, AllocationInput[]? allocations = null,
        TimeOffInput[]? timeOff = null, DateOnly? end = null, ProjectSpanInput[]? spans = null) =>
        new(Guid.NewGuid(), name, PersonStatus.Active, end, contracts ?? [FullTime], allocations ?? [], timeOff ?? [], false,
            spans ?? (allocations ?? []).GroupBy(a => a.ProjectId).Select(g => new ProjectSpanInput(
                g.Key, g.First().ClientId, g.First().ClientName, g.First().ProjectName, g.First().ProjectStatus,
                g.Min(a => a.StartDate), g.Max(a => a.EndDate))).ToArray());

    private static ScheduleResponse Build(DateOnly from, DateOnly to, IPublicHolidays? holidays = null,
        IReadOnlyDictionary<DateOnly, string>? companyDays = null, params SchedulePersonInput[] people) =>
        ScheduleBuilder.Build(from, to, people, holidays ?? new Holidays(), companyDays ?? NoCompanyDays, Mon);

    // Today decides which Projects are current and which are earlier.
    private static ScheduleResponse BuildOn(DateOnly today, DateOnly from, DateOnly to, params SchedulePersonInput[] people) =>
        ScheduleBuilder.Build(from, to, people, new Holidays(), NoCompanyDays, today);

    private static SchedulePerson One(ScheduleResponse r) => Assert.Single(r.People);

    [Fact]
    public void A_row_shows_the_span_of_Allocations_that_start_before_and_end_after_the_range()
    {
        var inRange = Allocation(50, start: Mon.AddDays(1), end: Mon.AddDays(2));
        var before = inRange with { Id = Guid.NewGuid(), StartDate = Mon.AddDays(-30), EndDate = Mon.AddDays(-20) };
        var after = inRange with { Id = Guid.NewGuid(), StartDate = Mon.AddDays(20), EndDate = Mon.AddDays(40) };
        var spans = new[] { new ProjectSpanInput(inRange.ProjectId, inRange.ClientId, "Acme", "Web", "confirmed", before.StartDate, after.EndDate) };

        var row = One(Build(Mon, Fri, null, null, Person("Ann", allocations: [inRange], spans: spans))).Projects.Single();

        Assert.Equal(Mon.AddDays(-30), row.FirstStartDate);
        Assert.Equal(Mon.AddDays(40), row.LastEndDate);
    }

    [Fact]
    public void Allocations_with_gaps_give_one_span_from_the_first_start_to_the_last_end()
    {
        var a = Allocation(50, start: Mon, end: Mon.AddDays(1));
        var b = a with { Id = Guid.NewGuid(), StartDate = Mon.AddDays(3), EndDate = Mon.AddDays(4) };

        var row = One(Build(Mon, Fri, null, null, Person("Ann", allocations: [a, b]))).Projects.Single();

        Assert.Equal(Mon, row.FirstStartDate);
        Assert.Equal(Fri, row.LastEndDate);
    }

    [Fact]
    public void E1_half_day_of_Time_off_makes_the_day_over_allocated()
    {
        var wedPm = new TimeOffInput(Guid.NewGuid(), new(Mon.AddDays(2), DayPart.Afternoon, Mon.AddDays(2), DayPart.Afternoon));
        var person = One(Build(Mon, Fri, null, null, Person("Ann", allocations: [Allocation(100)], timeOff: [wedPm])));

        var wed = person.Days[2];
        Assert.Equal(4, wed.Capacity);
        Assert.Equal(8, wed.Hours);
        Assert.Equal(2m, wed.Utilisation);
    }

    [Fact]
    public void Load_is_hours_divided_by_Capacity_and_two_Allocations_add_up()
    {
        var person = One(Build(Mon, Fri, null, null, Person("Ann", allocations: [Allocation(60), Allocation(50, project: "App")])));

        Assert.All(person.Days, d => Assert.Equal(8.8m, d.Hours));
        Assert.All(person.Days, d => Assert.Equal(1.1m, d.Utilisation));
    }

    [Fact]
    public void A_day_without_Capacity_has_no_load()
    {
        var holiday = Mon.AddDays(1);
        var response = Build(Mon, Mon.AddDays(6), new Holidays(holiday), null, Person("Ann", allocations: [Allocation(100, end: Mon.AddDays(6))]));

        var days = One(response).Days;
        Assert.Null(days[1].Utilisation); // public holiday
        Assert.Null(days[5].Utilisation); // Saturday
        Assert.Equal(1m, days[0].Utilisation);
        Assert.Equal(0, days[1].Hours);
    }

    [Fact]
    public void Public_holidays_and_Company_days_off_are_listed_with_their_names()
    {
        var company = new Dictionary<DateOnly, string> { [Mon.AddDays(2)] = "Closure" };
        var response = Build(Mon, Fri, new Holidays(Mon), company, Person("Ann"));

        Assert.Contains(response.DaysOff, d => d.Date == Mon && d.Type == DayOffTypeName.PublicHoliday);
        Assert.Contains(response.DaysOff, d => d.Date == Mon.AddDays(2) && d is { Type: DayOffTypeName.CompanyDayOff, Name: "Closure" });
        Assert.Equal(0, One(response).Days[2].Capacity);
    }

    [Fact]
    public void People_are_sorted_by_name_without_case()
    {
        var response = Build(Mon, Fri, null, null, Person("zed"), Person("Bob"), Person("Ann"));

        Assert.Equal(["Ann", "Bob", "zed"], response.People.Select(p => p.Name));
    }

    [Fact]
    public void A_Person_shows_for_a_Contract_with_hours_an_Allocation_or_Time_off_in_the_range()
    {
        var later = Contract(Mon.AddDays(30), 8);
        var zero = Contract(new(2026, 1, 1), 0);
        var timeOff = new TimeOffInput(Guid.NewGuid(), new(Mon, DayPart.Morning, Mon, DayPart.Afternoon));
        var response = Build(Mon, Fri, null, null,
            Person("Contract"),
            Person("Starts later", [later]),
            Person("Zero hours", [zero]),
            Person("Zero hours with Allocation", [zero], [Allocation(50)]),
            Person("Zero hours with Time off", [zero], timeOff: [timeOff]),
            Person("Left before", end: Mon.AddDays(-1)),
            Person("Allocation outside", [zero], [Allocation(50, start: Mon.AddDays(10), end: Mon.AddDays(12))]));

        Assert.Equal(["Contract", "Zero hours with Allocation", "Zero hours with Time off"], response.People.Select(p => p.Name));
    }

    [Fact]
    public void Days_after_the_end_date_have_no_Capacity()
    {
        var person = One(Build(Mon, Fri, null, null, Person("Ann", end: Mon.AddDays(1))));

        Assert.Equal([8m, 8m, 0m, 0m, 0m], person.Days.Select(d => d.Capacity));
    }

    [Fact]
    public void Project_rows_are_sorted_by_Client_then_Project_and_bars_stay_on_their_row()
    {
        var second = Allocation(50, "Acme", "Web", start: Mon.AddDays(3), end: Fri);
        var first = second with { Id = Guid.NewGuid(), StartDate = Mon, EndDate = Mon.AddDays(1) };
        var other = Allocation(50, "Acme", "App");
        var beta = Allocation(50, "Beta", "A");
        var person = One(Build(Mon, Fri, null, null, Person("Ann", allocations: [beta, second, other, first])));

        Assert.Equal(["App", "Web", "A"], person.Projects.Select(p => p.ProjectName));
        Assert.Equal([Mon, Mon.AddDays(3)], person.Projects[1].Allocations.Select(a => a.StartDate));
    }

    [Fact]
    public void Time_off_bars_carry_the_day_parts()
    {
        var term = new TimeOffTerm(Mon.AddDays(2), DayPart.Afternoon, Fri, DayPart.Morning);
        var person = One(Build(Mon, Fri, null, null, Person("Ann", timeOff: [new(Guid.NewGuid(), term)])));

        var off = Assert.Single(person.TimeOff);
        Assert.Equal(("afternoon", "morning"), (off.StartPart, off.EndPart));
        Assert.Equal([8m, 8m, 4m, 0m, 4m], person.Days.Select(d => d.Capacity));
    }

    [Fact]
    public void A_Project_that_ends_today_or_later_outside_the_range_gets_an_empty_row_with_its_span()
    {
        var today = Mon.AddDays(30);
        var endsToday = Allocation(50, "Acme", "Ends today", start: today.AddDays(-10), end: today);
        var starts = Allocation(50, "Acme", "Starts later", start: today.AddDays(5), end: today.AddDays(9));
        var inRange = Allocation(50, "Acme", "In range", start: today, end: today.AddDays(1));

        var rows = One(BuildOn(today, today, today.AddDays(1), Person("Ann", allocations: [endsToday, starts, inRange]))).Projects;

        Assert.Equal(["Ends today", "In range", "Starts later"], rows.Select(r => r.ProjectName));
        Assert.Single(rows[1].Allocations);
        Assert.Equal(today.AddDays(5), rows[2].FirstStartDate);
        Assert.Equal(today.AddDays(9), rows[2].LastEndDate);
    }

    [Fact]
    public void A_Project_that_ended_before_today_and_is_outside_the_range_gets_no_row()
    {
        var today = Mon.AddDays(30);
        var ended = Allocation(50, start: today.AddDays(-20), end: today.AddDays(-1));
        var inRange = Allocation(50, "Beta", "Api", start: today, end: today);

        var rows = One(BuildOn(today, today, today.AddDays(1), Person("Ann", allocations: [ended, inRange]))).Projects;

        Assert.Equal("Api", Assert.Single(rows).ProjectName);
    }

    [Fact]
    public void Rows_sort_by_Client_then_Project_with_future_rows_mixed_in()
    {
        var today = Mon.AddDays(30);
        var later = Allocation(50, "Zed", "A", start: today.AddDays(5), end: today.AddDays(6));
        var inRange = Allocation(50, "acme", "b", start: today, end: today);
        var future = Allocation(50, "Acme", "A", start: today.AddDays(5), end: today.AddDays(6));

        var rows = One(BuildOn(today, today, today.AddDays(1), Person("Ann", allocations: [later, inRange, future]))).Projects;

        Assert.Equal([("Acme", "A"), ("acme", "b"), ("Zed", "A")], rows.Select(r => (r.ClientName, r.ProjectName)));
    }

    private static ProjectSpanInput Span(string project, DateOnly last, string status = "confirmed", string client = "Acme") =>
        new(Guid.NewGuid(), Guid.NewGuid(), client, project, status, last.AddDays(-10), last);

    [Fact]
    public void A_Project_that_ended_before_today_and_is_not_in_the_range_is_earlier()
    {
        var old = Span("Old", Mon.AddDays(-30));
        var person = One(BuildOn(Mon, Mon, Fri, Person("Ann", spans: [old])));

        var row = Assert.Single(person.EarlierProjects);
        Assert.Equal(old.ProjectId, row.ProjectId);
        Assert.Empty(row.Allocations);
        Assert.Equal(old.LastEndDate, row.LastEndDate);
        Assert.Equal(old.FirstStartDate, row.FirstStartDate);
    }

    [Fact]
    public void A_Project_in_the_range_is_not_earlier_even_when_it_ended_before_today()
    {
        var a = Allocation(50, start: Mon, end: Fri);

        var person = One(BuildOn(Mon.AddDays(14), Mon, Fri, Person("Ann", allocations: [a])));

        Assert.Single(person.Projects);
        Assert.Empty(person.EarlierProjects);
    }

    [Fact]
    public void A_Project_that_ends_today_or_later_is_not_earlier()
    {
        var person = One(BuildOn(Mon, Mon.AddDays(-60), Mon.AddDays(-50),
            Person("Ann", spans: [Span("Today", Mon), Span("Later", Mon.AddDays(5))])));

        Assert.Empty(person.EarlierProjects);
        Assert.Equal(["Later", "Today"], person.Projects.Select(p => p.ProjectName));
    }

    [Fact]
    public void An_Archived_Project_follows_the_same_date_rule()
    {
        var person = One(BuildOn(Mon, Mon, Fri,
            Person("Ann", spans: [Span("Old", Mon.AddDays(-3), "archived"), Span("New", Mon.AddDays(3), "archived")])));

        Assert.Equal("Old", Assert.Single(person.EarlierProjects).ProjectName);
    }

    [Fact]
    public void Earlier_Projects_are_sorted_newest_first()
    {
        var person = One(BuildOn(Mon, Mon, Fri, Person("Ann", spans:
            [Span("B", Mon.AddDays(-20)), Span("A", Mon.AddDays(-5)), Span("C", Mon.AddDays(-5), client: "Zed"), Span("D", Mon.AddDays(-9))])));

        Assert.Equal(["A", "C", "D", "B"], person.EarlierProjects.Select(p => p.ProjectName));
    }
}

public class ScheduleRangeTests
{
    [Fact]
    public void The_default_is_6_weeks_from_the_Monday_of_this_week()
    {
        var range = ScheduleRange.Default(new DateOnly(2026, 10, 30)); // a Friday

        Assert.Equal(new DateOnly(2026, 10, 26), range.From);
        Assert.Equal(new DateOnly(2026, 12, 6), range.To);
        Assert.Equal(42, range.Days);
    }

    [Theory]
    [InlineData(0, 2026, 11, 1, 2026, 11, 14)] // 2 weeks
    [InlineData(1, 2026, 11, 1, 2026, 12, 12)] // 6 weeks
    [InlineData(2, 2026, 11, 1, 2027, 1, 31)] // 3 months: 92 days
    [InlineData(2, 2027, 2, 1, 2027, 4, 30)] // 3 months: 89 days
    [InlineData(2, 2026, 11, 30, 2027, 2, 27)] // the month end is clamped
    public void A_preset_keeps_the_first_day(int preset, int y, int m, int d, int ty, int tm, int td)
    {
        var range = ScheduleRange.Presets[preset].Apply(new DateOnly(y, m, d));

        Assert.Equal(new ScheduleRange(new DateOnly(y, m, d), new DateOnly(ty, tm, td)), range);
    }

    [Theory]
    [InlineData(2026, 11, 1, 2027, 1, 31, null)]
    [InlineData(2026, 11, 1, 2026, 11, 1, null)] // one day
    [InlineData(2026, 11, 1, 2027, 2, 1, "Pick at most 3 months.")]
    [InlineData(2026, 11, 1, 2026, 10, 31, "The end date must be on or after the start date.")]
    public void A_range_is_valid_up_to_3_calendar_months_from_its_first_day(int y, int m, int d, int ty, int tm, int td, string? error) =>
        Assert.Equal(error, ScheduleRange.Validate(new DateOnly(y, m, d), new DateOnly(ty, tm, td)));

    [Fact]
    public void Moving_keeps_the_number_of_days_even_above_the_picker_limit()
    {
        var range = new ScheduleRange(new DateOnly(2026, 11, 1), new DateOnly(2027, 1, 31)); // 92 days

        var next = range.Move(1);
        Assert.Equal(new DateOnly(2027, 2, 1), next.From);
        Assert.Equal(92, next.Days);
        Assert.Equal(new DateOnly(2026, 11, 1).AddDays(-92), range.Move(-1).From);
        Assert.Equal(92, range.StartingAt(new DateOnly(2026, 12, 15)).Days);
    }

    [Theory]
    [InlineData(14, 56)]
    [InlineData(42, 84)]
    [InlineData(92, 134)]
    public void The_window_is_the_range_plus_3_weeks_on_each_side(int days, int window)
    {
        var range = new ScheduleRange(new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 2).AddDays(days - 1)); // a Monday

        Assert.Equal(window, range.WindowDays);
        Assert.Equal(new DateOnly(2026, 10, 12), range.WindowFrom(null));
    }

    [Theory]
    [InlineData(14)]
    [InlineData(42)]
    [InlineData(92)]
    public void The_window_stays_while_a_week_of_loaded_days_remains_on_both_sides(int days)
    {
        ScheduleRange At(DateOnly from) => new(from, from.AddDays(days - 1));
        var start = At(new DateOnly(2026, 11, 2));
        var window = start.WindowFrom(null);
        var windowEnd = window.AddDays(start.WindowDays - 1);

        Assert.Equal(window, At(window.AddDays(7)).WindowFrom(window));
        Assert.Equal(window, At(windowEnd.AddDays(-7 - days + 1)).WindowFrom(window));
        Assert.NotEqual(window, At(window.AddDays(6)).WindowFrom(window)); // scrolled to the left edge
        Assert.NotEqual(window, At(windowEnd.AddDays(-6 - days + 1)).WindowFrom(window)); // scrolled to the right edge
    }

    [Fact]
    public void Dates_show_as_dd_mm_yyyy_and_the_Sunday_belongs_to_the_week_before()
    {
        Assert.Equal("05/03/2026", DisplayDate.Format(new DateOnly(2026, 3, 5)));
        Assert.Equal(new DateOnly(2026, 10, 26), ScheduleRange.MondayOf(new DateOnly(2026, 11, 1)));
    }

    [Fact]
    public void Today_is_the_date_in_Brussels()
    {
        var lateUtc = new FakeTimeProvider(new DateTimeOffset(2026, 6, 30, 22, 30, 0, TimeSpan.Zero)); // 00:30 on 1 July in Brussels

        Assert.Equal(new DateOnly(2026, 7, 1), ScheduleRange.TodayInBrussels(lateUtc));
    }
}

public class ScheduleGridRowsTests
{
    private static ScheduleProject Project(string name) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Acme", name, "Confirmed", [new ScheduleAllocation(Guid.NewGuid(), new(2026, 11, 2), new(2026, 11, 6), 50)],
            new(2026, 11, 2), new(2026, 11, 6));

    [Fact]
    public void A_Project_with_no_Allocation_in_the_new_days_stays_as_an_empty_row()
    {
        var kept = Project("Website");
        var still = Project("App");
        var now = new SchedulePerson("SchedulePerson", Guid.NewGuid(), "Ann", "Active", false, [], [still], [], []);

        var rows = ScheduleGrid.EmptiedRows([kept, still], now).ToList();

        var row = Assert.Single(rows);
        Assert.Equal(kept.ProjectId, row.ProjectId);
        Assert.Empty(row.Allocations);
        Assert.Null(row.FirstStartDate);
        Assert.Empty(ScheduleGrid.EmptiedRows([kept], null));
    }

    [Fact]
    public void An_earlier_Project_with_a_running_pick_stays_with_its_span()
    {
        var picked = Project("Old");
        var earlier = picked with { Allocations = [], FirstStartDate = new(2026, 1, 5), LastEndDate = new(2026, 1, 9) };
        var now = new SchedulePerson("SchedulePerson", Guid.NewGuid(), "Ann", "Active", false, [], [], [], [earlier]);

        Assert.Equal(earlier, Assert.Single(ScheduleGrid.EmptiedRows([picked], now, picked.ProjectId)));
    }

    [Fact]
    public void A_Project_that_is_now_earlier_is_not_kept_as_an_empty_row()
    {
        var earlier = Project("Old");
        var now = new SchedulePerson("SchedulePerson", Guid.NewGuid(), "Ann", "Active", false, [], [], [], [earlier with { Allocations = [] }]);

        Assert.Empty(ScheduleGrid.EmptiedRows([earlier], now));
    }

    [Fact]
    public void A_month_heading_is_long_or_short()
    {
        Assert.Equal("November 2026", DisplayDate.Month(new DateOnly(2026, 11, 5), false));
        Assert.Equal("Nov", DisplayDate.Month(new DateOnly(2026, 11, 5), true));
    }
}
