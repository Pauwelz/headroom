using System.Net;
using System.Text.Json;

namespace Headroom.Tests.Api;

public class ManifestTests : IClassFixture<HeadroomApp>
{
    private readonly HeadroomApp _app;

    public ManifestTests(HeadroomApp app) => _app = app;

    [Fact]
    public async Task Manifest_is_served_without_login_and_every_icon_in_it_is_served()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = _app.Factory.CreateClient();

        var response = await client.GetAsync("/manifest.webmanifest", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/manifest+json", response.Content.Headers.ContentType?.MediaType);
        using var manifest = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var icons = manifest.RootElement.GetProperty("icons").EnumerateArray().Select(i => i.GetProperty("src").GetString()!).ToList();
        Assert.NotEmpty(icons);
        foreach (var src in icons)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(src, ct)).StatusCode);
    }
}
