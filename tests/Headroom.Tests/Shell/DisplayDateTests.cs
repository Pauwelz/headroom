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
    public void ASpanShowsTheYearsOnlyWhenTheyDiffer()
    {
        Assert.Equal("3 Feb – 28 Jun", DisplayDate.Span(new(2026, 2, 3), new(2026, 6, 28)));
        Assert.Equal("3 Nov 2026 – 28 Feb 2027", DisplayDate.Span(new(2026, 11, 3), new(2027, 2, 28)));
    }

    [Fact]
    public void ANullDateShowsTheFallback() => Assert.Equal("open", DisplayDate.Format(null, "open"));
}
