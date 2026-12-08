using Headroom.Client.Api;
using Headroom.Client.Utilisation;

namespace Headroom.Tests.Utilisation;

public class UtilisationCellClassTests
{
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
        Assert.Equal(expected, UtilisationCellClass.Of(Cell(allocated: allocated)));

    [Fact]
    public void A_week_of_Time_off_gets_timeoff() => Assert.Equal("timeoff", UtilisationCellClass.Of(Cell(timeOff: 40)));

    [Fact]
    public void Time_off_wins_over_a_public_holiday_in_the_same_week() =>
        Assert.Equal("timeoff", UtilisationCellClass.Of(Cell(holiday: 8, timeOff: 32)));

    [Fact]
    public void A_week_of_public_holidays_gets_holiday() => Assert.Equal("holiday", UtilisationCellClass.Of(Cell(holiday: 40)));

    [Fact]
    public void A_week_of_Company_days_off_gets_company() => Assert.Equal("company", UtilisationCellClass.Of(Cell(company: 40)));

    [Fact]
    public void A_week_without_contract_hours_gets_nocontract() => Assert.Equal("nocontract", UtilisationCellClass.Of(Cell(contract: 0)));
}
