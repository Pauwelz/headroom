using System.Globalization;

namespace Headroom.Client.Api;

/// <summary>
/// The one date format users see: Belgian dd/mm/yyyy. The server and the client both use it.
/// API fields keep YYYY-MM-DD with no time zone: never use this class for them.
/// </summary>
public static class DisplayDate
{
    public const string Pattern = "dd/MM/yyyy";

    public static string Format(DateOnly date) => date.ToString(Pattern, CultureInfo.InvariantCulture);

    /// <summary>A month heading: "November 2026", or "Nov" when little room is left.</summary>
    public static string Month(DateOnly date, bool shortName) =>
        date.ToString(shortName ? "MMM" : "MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>A day in running text: "23 Jan", or "23 Jan 2027" when the year is not the year of today.</summary>
    public static string Day(DateOnly date, DateOnly today) =>
        date.ToString(date.Year == today.Year ? "d MMM" : "d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>A span of days: "3 Feb – 28 Jun". When a date is not in the year of today, both dates show the year.</summary>
    public static string Span(DateOnly first, DateOnly last, DateOnly today)
    {
        var format = first.Year == today.Year && last.Year == today.Year ? "d MMM" : "d MMM yyyy";
        return $"{first.ToString(format, CultureInfo.InvariantCulture)} – {last.ToString(format, CultureInfo.InvariantCulture)}";
    }

    public static string Format(DateOnly? date, string whenNull = "") => date is { } d ? Format(d) : whenNull;

    /// <summary>A timestamp in the time zone of the browser, for "last changed at".</summary>
    public static string FormatTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToLocalTime().ToString(Pattern + " HH:mm", CultureInfo.InvariantCulture);
}
