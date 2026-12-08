using Headroom.Client.Api;
using Headroom.Client.Utilisation;

namespace Headroom.Tests.Utilisation;

public class UtilisationCellClassTests
{
    private static readonly UtilisationPeriod Week = new(new(2026, 3, 2), new(2026, 3, 8));
    private static UtilisationPeriod Day(int d) => new(new(2026, 3, d), new(2026, 3, d));

    private static UtilisationCell Cell(decimal contract = 40, decimal holiday = 0, decimal company = 0, decimal timeOff = 0, decimal allocated = 0)
    {
        var capacity = contract - holiday - company - timeOff;
        return new(contract, holiday, company, timeOff, capacity, allocated, 0, 0, 0, capacity > 0 ? allocated / capacity : null, []);
    }

    [Theory]
    [InlineData(20, "low")]
    [InlineData(30, "ideal")]
    [InlineData(38, "high")]
    [InlineData(44, "over")]
    public void A_cell_with_Capacity_gets_the_band_of_its_Utilisation(decimal allocated, string expected) =>
        Assert.Equal(expected, UtilisationCellClass.Of(Week, Cell(allocated: allocated)));

    [Fact]
    public void A_week_of_Time_off_gets_timeoff() => Assert.Equal("timeoff", UtilisationCellClass.Of(Week, Cell(timeOff: 40)));

    [Fact]
    public void Time_off_wins_over_a_public_holiday_in_the_same_week() =>
        Assert.Equal("timeoff", UtilisationCellClass.Of(Week, Cell(holiday: 8, timeOff: 32)));

    [Fact]
    public void A_week_of_public_holidays_gets_holiday() => Assert.Equal("holiday", UtilisationCellClass.Of(Week, Cell(holiday: 40)));

    [Fact]
    public void A_week_of_Company_days_off_gets_company() => Assert.Equal("company", UtilisationCellClass.Of(Week, Cell(company: 40)));

    [Fact]
    public void A_week_without_contract_hours_gets_nocontract() => Assert.Equal("nocontract", UtilisationCellClass.Of(Week, Cell(contract: 0)));

    [Fact]
    public void A_weekend_day_without_contract_hours_gets_weekend() =>
        Assert.Equal("weekend", UtilisationCellClass.Of(Day(7), Cell(contract: 0)));

    [Fact]
    public void A_weekend_day_with_a_public_holiday_hour_still_gets_holiday() =>
        Assert.Equal("holiday", UtilisationCellClass.Of(Day(7), Cell(contract: 8, holiday: 8)));

    [Fact]
    public void A_weekday_public_holiday_gets_holiday() => Assert.Equal("holiday", UtilisationCellClass.Of(Day(4), Cell(contract: 8, holiday: 8)));

    [Fact]
    public void A_weekday_Company_day_off_gets_company() => Assert.Equal("company", UtilisationCellClass.Of(Day(4), Cell(contract: 8, company: 8)));

    [Fact]
    public void A_weekday_of_Time_off_gets_timeoff() => Assert.Equal("timeoff", UtilisationCellClass.Of(Day(4), Cell(contract: 8, timeOff: 8)));

    [Fact]
    public void A_weekday_before_the_first_Contract_gets_nocontract() => Assert.Equal("nocontract", UtilisationCellClass.Of(Day(4), Cell(contract: 0)));
}
