using Headroom.Data;
using Headroom.People;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.EntityFrameworkCore;

namespace Headroom.Auth;

// The Graph token for the group search and the import (ADR 0022). The Company login scheme asks Entra ID again, with the Graph scopes.
// The callback reads Graph at once and drops the token. The Planner stays logged in with their own cookie: nothing signs in here.
public static class GraphChallenge
{
    public const string Groups = "groups";
    public const string Import = "import";

    private const string PurposeItem = "graph";
    private const string TextItem = "graph-text";
    private static readonly object TokenItem = new();

    public static string FailedUrl(string purpose) => purpose == Groups ? "/settings?entraId=failed#entra-group" : "/people/import?entraId=failed";

    public static async Task<IResult> StartAsync(HttpContext http, string purpose, string? text, ILogger log)
    {
        var properties = new OpenIdConnectChallengeProperties { Scope = ["openid", "profile", .. EntraDirectory.Scopes] };
        properties.Items[PurposeItem] = purpose;
        if (text is not null) properties.Items[TextItem] = text;
        try
        {
            await http.ChallengeAsync(CompanyLogin.Scheme, properties);
            return Results.Empty;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError("Could not start the Graph sign-in: {ExceptionType}", ex.GetType().Name);
            return Results.Redirect(FailedUrl(purpose));
        }
    }

    public static string? PurposeOf(AuthenticationProperties? properties) =>
        properties?.Items.TryGetValue(PurposeItem, out var purpose) == true ? purpose : null;

    // The default form_post is a cross-site POST, and the browser does not send the Lax login cookie with it.
    // A GET back from Entra ID is a top-level navigation, so the cookie comes along and the callback knows the Planner.
    // The login_hint names the Planner's own account, so Entra ID does not ask which account to use.
    public static async Task PrepareRedirect(RedirectContext context)
    {
        if (PurposeOf(context.Properties) is null) return;
        context.ProtocolMessage.ResponseMode = OpenIdConnectResponseMode.Query;
        var http = context.HttpContext;
        if (http.User.PersonId() is { } id && await http.RequestServices.GetRequiredService<HeadroomDbContext>().People
                .Where(p => p.Id == id).Select(p => p.Email).FirstOrDefaultAsync() is { } email)
            context.ProtocolMessage.LoginHint = email;
    }

    // The token lives in the request only. SaveTokens stays off, so it never reaches a cookie or the ticket.
    public static Task KeepToken(TokenResponseReceivedContext context)
    {
        if (PurposeOf(context.Properties) is not null) context.HttpContext.Items[TokenItem] = context.TokenEndpointResponse.AccessToken;
        return Task.CompletedTask;
    }

    public static async Task CallbackAsync(TicketReceivedContext context, string purpose)
    {
        context.HandleResponse();
        var http = context.HttpContext;
        var services = http.RequestServices;
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(GraphChallenge));
        var planner = await PlannerAsync(context, log);
        if (planner is null || http.Items[TokenItem] is not string token)
        {
            if (planner is not null) log.LogWarning("Graph sign-in returned no access token.");
            http.Response.Redirect(FailedUrl(purpose));
            return;
        }
        var directory = services.GetRequiredService<EntraDirectory>();
        var db = services.GetRequiredService<HeadroomDbContext>();
        var time = services.GetRequiredService<TimeProvider>();
        try
        {
            if (purpose == Groups)
            {
                var text = context.Properties!.Items.TryGetValue(TextItem, out var t) ? t ?? "" : "";
                await PeopleImport.KeepGroupsAsync(db, time, planner.Id, await directory.SearchGroupsAsync(token, text, http.RequestAborted));
                http.Response.Redirect("/settings#entra-group");
                return;
            }
            var settings = await db.InstanceSettings.AsNoTracking().FirstAsync();
            if (settings.EntraGroupId is { } groupId)
                await PeopleImport.KeepMembersAsync(db, time, planner.Id, settings.EntraGroupName ?? groupId,
                    await directory.MembersAsync(token, groupId, http.RequestAborted));
            http.Response.Redirect("/people/import");
        }
        // A timeout of HttpClient is a TaskCanceledException while the request itself goes on.
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !http.RequestAborted.IsCancellationRequested)
        {
            // Never the message: it holds the Graph answer, which can name a user.
            log.LogError("Microsoft Graph failed on the {Purpose} request: {ExceptionType} {Status}",
                purpose, ex.GetType().Name, (ex as HttpRequestException)?.StatusCode);
            http.Response.Redirect(FailedUrl(purpose));
        }
    }

    // The callback runs before the cookie is read, so read it here. The Planner must be the account that Entra ID sent back.
    private static async Task<Person?> PlannerAsync(TicketReceivedContext context, ILogger log)
    {
        var http = context.HttpContext;
        var user = (await http.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme)).Principal;
        if (user?.IsInRole(PersonPrincipal.PlannerRole) != true || user.PersonId() is not { } id)
        {
            log.LogWarning("Graph sign-in came back without the login cookie of a Planner.");
            return null;
        }
        var person = await http.RequestServices.GetRequiredService<HeadroomDbContext>().People.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        var identity = CompanyIdentity.FromClaims(claim => context.Principal?.FindFirst(claim)?.Value);
        // A linked Planner passed the tenant check at their login.
        if (person is not null && identity is not null && identity.Issuer == person.CompanyLoginIssuer && identity.Subject == person.CompanyLoginSubject)
            return person;
        log.LogWarning("Graph sign-in of a Planner came back with another Entra ID account.");
        return null;
    }
}
