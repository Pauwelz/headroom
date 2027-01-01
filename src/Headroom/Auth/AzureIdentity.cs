using Azure.Identity;

namespace Headroom.Auth;

// The managed identity of the app, for PostgreSQL and for the Company login (ADR 0023).
public static class AzureIdentity
{
    // Empty: the system-assigned identity.
    public static ManagedIdentityId From(IConfiguration configuration) => configuration["AZURE_CLIENT_ID"] is { } id && !string.IsNullOrWhiteSpace(id)
        ? ManagedIdentityId.FromUserAssignedClientId(id) : ManagedIdentityId.SystemAssigned;
}
