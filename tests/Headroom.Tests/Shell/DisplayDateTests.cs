using System.Globalization;
using Headroom.Client.Api;

namespace Headroom.Tests.Shell;

public class DisplayDateTests
{
    [Fact]
    public void ADateShowsAsDdMmYyyyInAnyCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
        try { Assert.Equal("02/11/2026", DisplayDate.Format(new DateOnly(2026, 11, 2))); }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void ASpanShowsBothDatesInIso8601()
    {
        Assert.Equal("2026-02-03 – 2026-06-28", DisplayDate.Span(new(2026, 2, 3), new(2026, 6, 28)));
        Assert.Equal("2026-11-03 – 2027-02-28", DisplayDate.Span(new(2026, 11, 3), new(2027, 2, 28)));
    }

    [Fact]
    public void ANullDateShowsTheFallback() => Assert.Equal("open", DisplayDate.Format(null, "open"));
}
