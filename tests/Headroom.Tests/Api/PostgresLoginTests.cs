using System.Collections.Concurrent;
using System.Net;
using Azure.Core;
using Azure.Identity;
using Headroom.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Headroom.Tests.Api;

// Stands in for the managed identity. Records the scopes of every call.
public sealed class FakeCredential(Func<string> token) : TokenCredential
{
    public ConcurrentQueue<string> Scopes { get; } = new();

    public override AccessToken GetToken(TokenRequestContext context, CancellationToken ct)
    {
        Scopes.Enqueue(string.Join(' ', context.Scopes));
        return new AccessToken(token(), DateTimeOffset.UtcNow.AddHours(1));
    }

    public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext context, CancellationToken ct) => new(GetToken(context, ct));
}

public class PostgresLoginApp : HeadroomApp
{
    public FakeCredential Credential { get; }

    public LogCapture Logs { get; } = new();

    // The token of the fake is the real password of the test database.
    public PostgresLoginApp() => Credential = new(() => new NpgsqlConnectionStringBuilder(ConnectionString).Password!);

    protected virtual bool SendsPassword => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Headroom"] = SendsPassword ? ConnectionString
                : new NpgsqlConnectionStringBuilder(ConnectionString) { Password = null }.ConnectionString,
            ["AZURE_CLIENT_ID"] = "33333333-3333-3333-3333-333333333333",
        }))
        .ConfigureServices(services => services.AddSingleton<TokenCredential>(Credential).AddSingleton<ILoggerProvider>(Logs));

    public void AssertOneLoginLine(string mode)
    {
        var line = Assert.Single(Logs.Messages, m => m.Contains("PostgreSQL login"));
        Assert.Equal("PostgreSQL login: " + mode, line);
    }
}

public class PasswordLoginApp : PostgresLoginApp
{
    protected override bool SendsPassword => true;
}

public class ManagedIdentityLoginTests(PostgresLoginApp app) : IClassFixture<PostgresLoginApp>
{
    [Fact]
    public async Task TheAppLogsInWithOneTokenForAllRequests()
    {
        var client = app.Factory.CreateClient();

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", TestContext.Current.CancellationToken)).StatusCode);

        Assert.Equal("https://ossrdbms-aad.database.windows.net/.default", Assert.Single(app.Credential.Scopes));
        app.AssertOneLoginLine("managed identity");
    }
}

public class AssertionIdentityTests(PostgresLoginApp app) : IClassFixture<PostgresLoginApp>
{
    [Fact]
    public async Task TheCompanyLoginAssertionUsesTheSameCredential()
    {
        var assertion = app.Factory.Services.GetRequiredService<IClientAssertionProvider>();

        await assertion.GetAsync(TestContext.Current.CancellationToken);

        Assert.Contains("api://AzureADTokenExchange/.default", app.Credential.Scopes);
    }
}

public class PasswordPostgresLoginTests(PasswordLoginApp app) : IClassFixture<PasswordLoginApp>
{
    [Fact]
    public async Task AConnectionStringWithAPasswordNeverCallsTheCredential()
    {
        var client = app.Factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", TestContext.Current.CancellationToken)).StatusCode);

        Assert.Empty(app.Credential.Scopes);
        app.AssertOneLoginLine("password");
    }
}

public class FailingPostgresLoginApp : PostgresLoginApp
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.AddSingleton<TokenCredential>(
            new FakeCredential(() => throw new InvalidOperationException("no identity here"))));
    }
}

public class FailingPostgresLoginTests(FailingPostgresLoginApp app) : IClassFixture<FailingPostgresLoginApp>
{
    [Fact]
    public void TheStartFailsAndNamesTheManagedIdentityLogin()
    {
        var error = Assert.ThrowsAny<Exception>(() => app.Factory.CreateClient());

        var text = error.ToString();
        Assert.Contains("PostgreSQL managed-identity login failed", text);
        Assert.Contains("AZURE_CLIENT_ID", text);
        Assert.Contains("no identity here", text);
    }
}

public class ManagedIdentityChoiceTests
{
    private static IConfiguration Settings(string? clientId) =>
        new ConfigurationBuilder().AddInMemoryCollection([new("AZURE_CLIENT_ID", clientId)]).Build();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void WithoutAClientIdTheIdentityIsSystemAssigned(string? clientId) =>
        Assert.Equal(ManagedIdentityId.SystemAssigned.ToString(), AzureIdentity.From(Settings(clientId)).ToString());

    [Fact]
    public void AClientIdSelectsTheUserAssignedIdentity() =>
        Assert.Equal(ManagedIdentityId.FromUserAssignedClientId("abc").ToString(), AzureIdentity.From(Settings("abc")).ToString());
}
