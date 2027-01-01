using Azure.Core;
using Headroom.Telemetry;
using Npgsql;

namespace Headroom.Data;

// How the app logs in to PostgreSQL: with the password of the connection string, or else with a managed identity (ADR 0023).
public sealed class PostgresLogin
{
    private const string Scope = "https://ossrdbms-aad.database.windows.net/.default";

    public bool ManagedIdentity { get; }

    // One delegate for the app lifetime, although the options run per scope. EF keeps one data source per connection string.
    public Action<NpgsqlDataSourceBuilder> ConfigureDataSource { get; }

    public PostgresLogin(IConfiguration configuration, TokenCredential credential)
    {
        ManagedIdentity = string.IsNullOrEmpty(new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("Headroom")).Password);
        ConfigureDataSource = source =>
        {
            source.ConfigureTracing(HeadroomTelemetry.ConfigureNpgsql);
            if (ManagedIdentity)
                source.UsePeriodicPasswordProvider((_, ct) => TokenAsync(credential, ct), TimeSpan.FromMinutes(45), TimeSpan.FromSeconds(10));
        };
    }

    private static async ValueTask<string> TokenAsync(TokenCredential credential, CancellationToken ct)
    {
        try
        {
            return (await credential.GetTokenAsync(new TokenRequestContext([Scope]), ct)).Token;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new InvalidOperationException("The PostgreSQL managed-identity login failed: no token. Check the setting AZURE_CLIENT_ID and the identity of the host.", e);
        }
    }
}
