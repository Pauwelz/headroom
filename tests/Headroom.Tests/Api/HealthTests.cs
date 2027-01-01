using System.Net;
using Headroom.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Headroom.Tests.Api;

public class HealthTests : IClassFixture<HeadroomApp>
{
    private readonly HeadroomApp _app;

    public HealthTests(HeadroomApp app) => _app = app;

    [Fact]
    public async Task Health_is_200_without_login_and_without_details_when_the_database_answers()
    {
        var response = await _app.Factory.CreateClient().GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Health_is_503_when_the_database_is_down()
    {
        await using var down = new HeadroomApp();
        await down.InitializeAsync();
        using (var scope = down.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<HeadroomDbContext>().Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);

        var response = await down.Factory.CreateClient().GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    // The clock moves to the next day, so the daily delete is due. On a request that runs it, it fails and logs.
    [Fact]
    public async Task Alive_is_200_without_login_and_without_database_work_when_the_database_is_down()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var down = new ClockedHeadroomApp();
        await down.InitializeAsync();
        var log = new LogCapture();
        await using var factory = down.Factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<ILoggerProvider>(log)));
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<HeadroomDbContext>().Database.EnsureDeletedAsync(ct);
        down.Time.Advance(TimeSpan.FromDays(1));
        var client = factory.CreateClient();

        var alive = await client.GetAsync("/alive", ct);

        Assert.Equal(HttpStatusCode.OK, alive.StatusCode);
        Assert.Equal("Healthy", await alive.Content.ReadAsStringAsync(ct));
        Assert.DoesNotContain("The daily delete failed.", log.Messages);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health", ct)).StatusCode);
        Assert.Contains("The daily delete failed.", log.Messages); // proves that it was due
    }
}
