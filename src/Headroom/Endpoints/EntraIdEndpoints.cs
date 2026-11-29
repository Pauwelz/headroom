using Headroom.Auth;
using Headroom.Client.Api;
using Headroom.Data;
using Headroom.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static Headroom.Endpoints.ApiProblem;

namespace Headroom.Endpoints;

// The Entra ID group and the import (ADR 0022). Planners only, except the photo.
public static class EntraIdEndpoints
{
    // Full-page steps: each one sends the Planner to Entra ID for a Graph token, then back to the app.
    public static void MapEntraIdPages(this IEndpointRouteBuilder app)
    {
        app.MapGet("/entra-id/groups", (HttpContext http, ILogger<Program> log, string? text) =>
            string.IsNullOrWhiteSpace(text) ? Task.FromResult(Results.Redirect("/settings#entra-group"))
                : GraphChallenge.StartAsync(http, GraphChallenge.Groups, text.Trim(), log)).RequirePlanner();
        app.MapGet("/entra-id/import", async (HttpContext http, HeadroomDbContext db, ILogger<Program> log) =>
            await db.InstanceSettings.AnyAsync(s => s.EntraGroupId != null)
                ? await GraphChallenge.StartAsync(http, GraphChallenge.Import, null, log)
                : Results.Redirect("/people/import")).RequirePlanner();
    }

    public static void MapEntraIdEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/settings/entra-group", async (HttpContext http, HeadroomDbContext db, IMemoryCache cache) =>
            Results.Ok(await PeopleImport.GroupSettingsAsync(db, cache, http.User.PersonId()!.Value))).RequirePlanner();
        api.MapPut("/settings/entra-group", async (ChooseEntraGroupRequest request, HttpContext http, HeadroomDbContext db, IMemoryCache cache) =>
            await PeopleImport.ChooseGroupAsync(db, cache, http.User.PersonId()!.Value, request.Id) is { } refusal
                ? Refused(refusal) : Results.NoContent()).RequirePlanner();
        api.MapGet("/people/import", async (HttpContext http, HeadroomDbContext db, IMemoryCache cache, IOptions<EntraIdOptions> entra, TimeProvider time) =>
            await PeopleImport.PreviewAsync(db, cache, http.User.PersonId()!.Value, entra.Value.Tenant, BrusselsTime.Today(time)) is { } preview
                ? Results.Ok(preview) : Results.NotFound()).RequirePlanner();
        api.MapPost("/people/import", Import).RequirePlanner();
        // Everyone who sees the Schedule sees the photos.
        api.MapGet("/people/{id:guid}/photo", async (Guid id, HeadroomDbContext db) =>
            await db.PersonPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.PersonId == id) is { } photo
                ? Results.File(photo.Bytes, photo.ContentType) : Results.NotFound()).RequireAuthorization();
    }

    private static async Task<IResult> Import(
        ImportRequest request, HttpContext http, HeadroomDbContext db, IMemoryCache cache, IOptions<EntraIdOptions> entra, TimeProvider time, ILogger<Program> log)
    {
        var (result, refusal) = await PeopleImport.ApplyAsync(
            db, cache, http.User.PersonId()!.Value, entra.Value.Tenant, request, BrusselsTime.Today(time), log);
        return refusal is not null ? Refused(refusal) : Results.Ok(result);
    }
}
