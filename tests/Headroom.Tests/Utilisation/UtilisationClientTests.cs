using System.Net;
using Headroom.Client.Api;
using Headroom.Client.People;
using Headroom.Client.Utilisation;

namespace Headroom.Tests.Utilisation;

public class UtilisationClientTests
{
    private static UtilisationCell Cell(decimal? utilisation, decimal tentative = 0, decimal capacity = 40) =>
        new(capacity, 0, 0, 0, capacity, 0, tentative, 0, 0, utilisation, []);

    [Theory]
    [InlineData(null, "none")]
    [InlineData(0.74, "low")]
    [InlineData(0.75, "ideal")]
    [InlineData(0.90, "ideal")]
    [InlineData(0.91, "high")]
    [InlineData(1.00, "high")]
    [InlineData(1.01, "over")]
    public void Bands_are_fixed(double? utilisation, string band) =>
        // Since .NET 11 a double to decimal cast is exact, so 0.90 lands just above the 0.9 limit. Round it.
        Assert.Equal(band, UtilisationBand.Of(Cell(utilisation is { } u ? Math.Round((decimal)u, 2) : null)));

    [Fact]
    public void No_Capacity_shows_a_dash_and_Tentative_shows_its_share()
    {
        Assert.Equal("—", UtilisationBand.Percent(null));
        Assert.Equal("83%", UtilisationBand.Percent(50m / 60m));
        Assert.Equal("incl. 25% T", UtilisationBand.TentativeNote(Cell(0.5m, tentative: 10)));
        Assert.Null(UtilisationBand.TentativeNote(Cell(0.5m)));
    }

    [Fact]
    public void Free_is_Capacity_minus_all_allocated_hours_and_negative_when_over_allocated()
    {
        var cell = Cell(1.1m, capacity: 40) with { Confirmed = 30, Tentative = 10, Archived = 4 };

        Assert.Equal(44m, UtilisationBand.Allocated(cell));
        Assert.Equal(-4m, UtilisationBand.Free(cell));
    }

    private sealed class StatusHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status));
    }

    [Fact]
    public async Task A_refused_load_throws_ApiException()
    {
        var api = new UtilisationApi(new HttpClient(new StatusHandler(HttpStatusCode.InternalServerError)) { BaseAddress = new Uri("http://x/") });

        await Assert.ThrowsAsync<ApiException>(() => api.GetYearAsync(2026, UtilisationApi.Week));
    }
}
