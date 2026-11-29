using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Headroom.Auth;
using Headroom.Data;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Headroom.Tests.Api;

// Spike of issue #100: with EntraId:McpTokens on, /mcp accepts Entra ID access tokens.
public class EntraMcpApp : HeadroomApp
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?> { ["EntraId:McpTokens"] = "true" }));
}

public class EntraMcpTests(EntraMcpApp app) : IClassFixture<EntraMcpApp>, IAsyncLifetime
{
    private const string AnnOid = "ann-oid";
    private const string LeftOid = "left-oid";
    private readonly WebApplicationFactory<Program> _factory = app.Factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
        if (db.People.Any()) return;
        var ann = new Person { Name = "Ann", Email = "entra-ann@example.com", IsPlanner = true, CompanyLoginIssuer = TenantId, CompanyLoginSubject = AnnOid };
        db.People.Add(ann);
        db.People.Add(new Person
        {
            Name = "Left", Email = "entra-left@example.com", CompanyLoginIssuer = TenantId, CompanyLoginSubject = LeftOid, EndDate = new DateOnly(2021, 1, 1),
        });
        db.InstanceSettings.Add(new InstanceSettings { CompanyName = "Acme", LastChangedBy = ann.Id });
        await db.SaveChangesAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private const string TenantId = HeadroomApp.TenantId;

    private HttpClient Http(string token)
    {
        var http = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    private string Token(params (string, string)[] claims)
    {
        // The fake provider learns its issuer when the app builds the login options. A test that runs first must force that.
        _factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(CompanyLogin.Scheme);
        return app.Provider.AccessToken([("oid", AnnOid), .. claims]);
    }

    private Task<HttpResponseMessage> PostAsync(string token) => Http(token).PostAsync("/mcp", new StringContent("{}", Encoding.UTF8, "application/json"), Ct);

    private Task<McpClient> ConnectAsync(string token) => McpClient.CreateAsync(new HttpClientTransport(
        new HttpClientTransportOptions { Endpoint = new Uri("https://localhost/mcp") }, Http(token), ownsHttpClient: true), McpTests.ClientOptions(), cancellationToken: Ct);

    private static async Task<CallToolResult> AddDayOffAsync(McpClient mcp) =>
        await mcp.CallToolAsync("add_company_day_off", new Dictionary<string, object?> { ["date"] = "2032-05-02", ["name"] = "Bridge day" }, cancellationToken: Ct);

    [Fact]
    public async Task AReadTokenActsAsItsPersonAndCannotWrite()
    {
        await using var mcp = await ConnectAsync(Token());

        var me = await mcp.CallToolAsync("get_me", new Dictionary<string, object?>(), cancellationToken: Ct);
        var write = await AddDayOffAsync(mcp);

        Assert.Equal("entra-ann@example.com", JsonDocument.Parse(me.Content.OfType<TextContentBlock>().Single().Text).RootElement.GetProperty("email").GetString());
        Assert.True(write.IsError);
        Assert.Contains("read only", write.Content.OfType<TextContentBlock>().Single().Text);
    }

    [Fact]
    public async Task AWriteTokenCanChange()
    {
        await using var mcp = await ConnectAsync(Token(("scp", "mcp.read mcp.write")));

        var write = await AddDayOffAsync(mcp);

        Assert.True(write.IsError != true, string.Join(" ", write.Content.OfType<TextContentBlock>().Select(c => c.Text)));
    }

    [Theory]
    [InlineData("scp", "api.read")]
    [InlineData("aud", "another-app")]
    [InlineData("iss", "https://sts.windows.net/11111111-1111-1111-1111-111111111111/")]
    [InlineData("tid", "22222222-2222-2222-2222-222222222222")]
    [InlineData("oid", LeftOid)]
    public async Task ATokenWithAWrongClaimOrAPersonWhoLeftGets401(string claim, string value) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(Token((claim, value)))).StatusCode);

    [Fact]
    public async Task AValidTokenOfAPersonWhoNeverLoggedInGets403() =>
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(Token(("oid", "unknown-oid")))).StatusCode);

    [Fact]
    public async Task TheMetadataNamesEntraIdAndTheMcpScopes()
    {
        var metadata = JsonDocument.Parse(await _factory.CreateClient().GetStringAsync("/.well-known/oauth-protected-resource/mcp", Ct)).RootElement;

        Assert.Equal($"https://login.microsoftonline.com/{TenantId}/v2.0", metadata.GetProperty("authorization_servers")[0].GetString());
        Assert.Equal(["https://localhost/mcp/mcp.read", "https://localhost/mcp/mcp.write", "offline_access"], metadata.GetProperty("scopes_supported").EnumerateArray().Select(s => s.GetString()));
    }
}
