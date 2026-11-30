using Headroom.Client.Api;
using Headroom.Client.People;

namespace Headroom.Tests.People;

public class PeopleDeskTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static PersonResponse Person(string name, string status, DateOnly? firstStart, DateOnly? end = null, params DateOnly[] laterStarts)
    {
        DateOnly[] starts = firstStart is { } s ? [s, .. laterStarts] : [];
        var contracts = starts.Select(d => new ContractResponse("Contract", Guid.NewGuid(), Guid.Empty, d, null, WeekHours.FullTime, 40, null, default)).ToList();
        return new("Person", Guid.NewGuid(), name, null, false, false, end, status, true, 40,
            new PersonLocks(null, null, null, null), contracts, null, default, false);
    }

    [Fact]
    public void NewHasFirstContractsFrom30DaysAgoOrLaterAndSortsByStart()
    {
        var people = new[]
        {
            Person("Later", PersonStatus.StartsLater, Today.AddDays(10)),
            Person("Edge", PersonStatus.Active, Today.AddDays(-30)),
            Person("TooOld", PersonStatus.Active, Today.AddDays(-31)),
            Person("Gone", PersonStatus.Left, Today.AddDays(-5), Today.AddDays(-1)),
            Person("NoContract", PersonStatus.Active, null),
        };

        Assert.Equal(["Edge", "Later"], PeopleDesk.New(people, Today).Select(p => p.Name));
    }

    [Fact]
    public void NewLooksAtTheFirstContractOnly() =>
        Assert.Empty(PeopleDesk.New([Person("Old", PersonStatus.Active, Today.AddDays(-400), null, Today.AddDays(-2))], Today));

    [Fact]
    public void LeavingHasOnlyLeavingPeopleAndSortsByEndDate()
    {
        var people = new[]
        {
            Person("Feb", PersonStatus.Leaving, Today.AddDays(-100), new DateOnly(2027, 2, 28)),
            Person("TodayLast", PersonStatus.Leaving, Today.AddDays(-100), Today),
            Person("Gone", PersonStatus.Left, Today.AddDays(-100), Today.AddDays(-1)),
            Person("Stays", PersonStatus.Active, Today.AddDays(-100)),
        };

        Assert.Equal(["TodayLast", "Feb"], PeopleDesk.Leaving(people).Select(p => p.Name));
    }

    [Fact]
    public void CurrentIsTheContractOfTodayOrElseTheFirst()
    {
        var p = Person("Ann", PersonStatus.Active, Today.AddDays(-100), null, Today.AddDays(-1), Today.AddDays(5));
        Assert.Equal(Today.AddDays(-1), PeopleDesk.Current(p, Today)!.StartDate);

        var later = Person("Cy", PersonStatus.StartsLater, Today.AddDays(5));
        Assert.Equal(Today.AddDays(5), PeopleDesk.Current(later, Today)!.StartDate);
    }

    [Theory]
    [InlineData(8, 8, 8, 8, 8, 0, 0, "40 h, Mon–Fri")]
    [InlineData(8, 8, 8, 8, 0, 0, 0, "32 h, Mon–Thu")]
    [InlineData(0, 0, 7.5, 0, 0, 0, 0, "7.5 h, Wed")]
    [InlineData(8, 0, 8, 0, 8, 0, 0, "24 h: Mon 8, Wed 8, Fri 8")]
    [InlineData(8, 4, 0, 8, 4, 0, 0, "24 h: Mon 8, Tue 4, Thu 8, Fri 4")]
    [InlineData(7.5, 7.5, 7.5, 7.5, 7.5, 0, 0, "37.5 h, Mon–Fri")]
    [InlineData(0, 0, 0, 0, 0, 0, 0, "0 h")]
    public void HoursTextSummarisesTheWeek(double mon, double tue, double wed, double thu, double fri, double sat, double sun, string expected) =>
        Assert.Equal(expected, PeopleDesk.HoursText(new WeekHours((decimal)mon, (decimal)tue, (decimal)wed, (decimal)thu, (decimal)fri, (decimal)sat, (decimal)sun)));

    [Fact]
    public void HoursTextWithoutAContract() => Assert.Equal("No Contract", PeopleDesk.HoursText(null));

    [Theory]
    [InlineData("Ava Janssens", "AJ")]
    [InlineData("jan van der berg", "JB")]
    [InlineData("Cher", "C")]
    [InlineData("  ", "?")]
    public void InitialsAreTheFirstAndLastWord(string name, string expected) =>
        Assert.Equal(expected, PeopleDesk.Initials(name));
}
