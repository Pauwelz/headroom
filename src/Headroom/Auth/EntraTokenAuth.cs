using System.Security.Claims;
using System.Text.Encodings.Web;
using Headroom.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Headroom.Auth;

// Spike of issue #100: /mcp accepts access tokens from Entra ID beside the OAuth server of ADR 0008.
// Off unless EntraId:McpTokens is true. The token maps to a Person by tid + oid only, never by email.
public static class EntraTokenAuth
{
    public const string Scheme = "EntraToken";
    public const string ReadScope = "mcp.read";
    public const string WriteScope = "mcp.write";

    // Entra ID compares the RFC 8707 resource with the scope (AADSTS9010010). So the app ID URI must be the /mcp URL.
    // Clients ask for these full scope names. Entra ID puts only the short name in scp.
    // Entra ID gives a refresh token only when the client asks for offline_access. Without it, a member signs in again each hour.
    public static string[] ScopeUris(OAuthSetup.Resources r) => [$"{r.Mcp}/{ReadScope}", $"{r.Mcp}/{WriteScope}", "offline_access"];

    // A JWT on /mcp while the switch is on. OpenIddict tokens are Data Protection blobs without dots, so they never match.
    public static bool Applies(HttpRequest request) =>
        request.Path.StartsWithSegments(Mcp.McpSetup.Path)
        && request.HttpContext.RequestServices.GetRequiredService<IOptions<EntraIdOptions>>().Value.McpTokens
        && request.Headers.Authorization.ToString().Count(c => c == '.') == 2;

    // Validates the token against the Entra ID metadata of the Company login, then builds the same principal as an Access token.
    // A valid token of a Person who never logged in gets a principal without a Person id: the /mcp policy answers 403.
    internal sealed class Handler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
        HeadroomDbContext db, TimeProvider time, IOptions<EntraIdOptions> entra, OAuthSetup.Resources resources, IOptionsMonitor<OpenIdConnectOptions> oidc)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!AccessTokenAuth.HasBearerHeader(Request)) return AuthenticateResult.NoResult();
            var token = AccessTokenAuth.BearerToken(Request);
            var config = await oidc.Get(CompanyLogin.Scheme).ConfigurationManager!.GetConfigurationAsync(Context.RequestAborted);
            var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
            {
                ValidIssuer = config.Issuer,
                // A v2 token carries the client id as aud. The app ID URI is also allowed in case Entra ID sends it.
                ValidAudiences = [entra.Value.ClientId, resources.Mcp],
                IssuerSigningKeys = config.SigningKeys,
            });
            if (!result.IsValid)
            {
                // The spike needs the reason: issuer, audience, signature or lifetime.
                Logger.LogInformation(result.Exception, "Entra ID token refused.");
                return AuthenticateResult.Fail("Invalid Entra ID token.");
            }
            string? Claim(string type) => result.Claims.TryGetValue(type, out var value) ? value?.ToString() : null;
            var scopes = (Claim("scp") ?? "").Split(' ');
            if (!scopes.Contains(ReadScope) && !scopes.Contains(WriteScope)) return AuthenticateResult.Fail("This token has no MCP scope.");
            // Compare as GUIDs, like CompanyLoginCallback. Look up with the tid as Entra ID sends it, as the login stores it.
            var tid = Claim("tid");
            if (!(Guid.TryParse(tid, out var tenant) && tenant == Guid.Parse(entra.Value.TenantId))) return AuthenticateResult.Fail("This token is from another tenant.");
            var oid = Claim("oid");
            var person = await db.People.AsNoTracking().FirstOrDefaultAsync(p => p.CompanyLoginIssuer == tid && p.CompanyLoginSubject == oid);
            if (person is null)
            {
                Logger.LogInformation("Entra ID token for oid {Oid} has no linked Person. Log in to Headroom once first.", oid);
                return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(EntraTokenAuth.Scheme)), EntraTokenAuth.Scheme));
            }
            if (!person.CanLogIn(BrusselsTime.Today(time))) return AuthenticateResult.Fail("The Person of this token has left.");
            var claims = new List<Claim> { new(AccessTokenAuth.TokenClaim, Claim("uti") ?? "entra") };
            if (scopes.Contains(WriteScope)) claims.Add(new Claim(AccessTokenAuth.CanChangeClaim, "true"));
            return AuthenticateResult.Success(new AuthenticationTicket(PersonPrincipal.Create(person, EntraTokenAuth.Scheme, [.. claims]), EntraTokenAuth.Scheme));
        }
    }
}
