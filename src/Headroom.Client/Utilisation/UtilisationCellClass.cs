using Headroom.Client.Api;

namespace Headroom.Client.Utilisation;

/// <summary>The CSS class of a heatmap cell: a Utilisation band, or the reason there is no Capacity.</summary>
public static class UtilisationCellClass
{
    /// <summary>"low", "ideal", "high" or "over"; else "timeoff", "holiday", "company" or "nocontract", or "weekend" for a one-day period on Saturday or Sunday. The hours in the cell give the reason.</summary>
    public static string Of(UtilisationPeriod period, UtilisationCell cell)
    {
        if (cell.Capacity > 0) return UtilisationBand.Of(cell);
        if (cell.TimeOffHours > 0) return "timeoff";
        if (cell.PublicHolidayHours > 0) return "holiday";
        if (cell.CompanyDayOffHours > 0) return "company";
        if (period.StartDate == period.EndDate && period.StartDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return "weekend";
        return "nocontract";
    }
}
