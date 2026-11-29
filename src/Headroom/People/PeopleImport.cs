using Headroom.Auth;
using Headroom.Client.Api;
using Headroom.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Headroom.People;

// The import of People from the Entra ID group (ADR 0022). The Graph callback stores what it read for the Planner.
// The Planner then chooses a group or confirms the import without a second Graph call.
public static class PeopleImport
{
    // shortcut: the store is in memory, so a restart between the Graph callback and the choice loses it. The Operator guide asks for one replica.
    // Use a database table if an Instance ever runs more replicas.
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(30);

    private static string GroupsKey(Guid planner) => $"entra-groups:{planner}";
    private static string MembersKey(Guid planner) => $"entra-members:{planner}";

    public static void KeepGroups(IMemoryCache cache, Guid planner, List<EntraGroup> groups) => cache.Set(GroupsKey(planner), groups, Kept);
    public static void KeepMembers(IMemoryCache cache, Guid planner, List<EntraMember> members) => cache.Set(MembersKey(planner), members, Kept);

    public static async Task<EntraGroupSettingsResponse> GroupSettingsAsync(HeadroomDbContext db, IMemoryCache cache, Guid planner)
    {
        var settings = await db.InstanceSettings.AsNoTracking().FirstAsync();
        var found = cache.Get<List<EntraGroup>>(GroupsKey(planner)) ?? [];
        return new("EntraGroupSettings", settings.EntraGroupId is { } id ? Group(id, settings.EntraGroupName ?? id) : null,
            found.Select(g => Group(g.Id, g.Name)).ToList());
    }

    // Only a group of the last search may be chosen: the name then comes from Graph.
    public static async Task<Refusal?> ChooseGroupAsync(HeadroomDbContext db, IMemoryCache cache, Guid planner, string? id)
    {
        if (cache.Get<List<EntraGroup>>(GroupsKey(planner))?.FirstOrDefault(g => g.Id == id) is not { } group)
            return new(400, "Search for the group again, then choose it.");
        var settings = await db.InstanceSettings.FirstAsync();
        (settings.EntraGroupId, settings.EntraGroupName, settings.LastChangedBy) = (group.Id, group.Name[..Math.Min(group.Name.Length, 256)], planner);
        await db.SaveChangesAsync();
        cache.Remove(GroupsKey(planner));
        return null;
    }

    // Null when this Planner has no import to confirm.
    public static async Task<ImportPreviewResponse?> PreviewAsync(HeadroomDbContext db, IMemoryCache cache, Guid planner, string tenant, DateOnly today)
    {
        if (cache.Get<List<EntraMember>>(MembersKey(planner)) is not { } members) return null;
        var people = await db.People.AsNoTracking().ToListAsync();
        var linked = people.Where(p => p.CompanyLoginIssuer == tenant).Select(p => p.CompanyLoginSubject).ToHashSet();
        var newMembers = members.Where(m => !linked.Contains(m.Id)).Select(m =>
        {
            var same = m.UserName is null ? null
                : people.FirstOrDefault(p => !p.IsLinked && string.Equals(p.Email, m.UserName, StringComparison.OrdinalIgnoreCase));
            return new ImportMemberResponse("ImportMember", m.Id, NameOf(m), m.UserName, same is null ? null : Person(same));
        }).ToList();
        var groupName = await db.InstanceSettings.Select(s => s.EntraGroupName).FirstAsync() ?? "";
        return new("ImportPreview", groupName, newMembers, members.Count - newMembers.Count,
            people.Where(p => !p.IsLinked && IsCurrent(p, today)).OrderBy(p => p.Name).Select(Person).ToList(),
            LeftGroup(people, members, tenant, today));
    }

    // Each member: a chosen link, else the existing match by oid or email (CompanyIdentity), else a new Person.
    // One save per member, so a later match sees the links before it. One transaction: a refusal changes nothing.
    public static async Task<(ImportResultResponse? Result, Refusal? Refusal)> ApplyAsync(
        HeadroomDbContext db, IMemoryCache cache, Guid planner, string tenant, ImportRequest request, DateOnly today, ILogger log)
    {
        if (cache.Get<List<EntraMember>>(MembersKey(planner)) is not { } members)
            return (null, new(409, "This import has ended. Start the import again."));
        var links = request.Links ?? new Dictionary<string, Guid>();
        if (links.Keys.Any(id => members.All(m => m.Id != id))) return (null, new(400, "A link names someone who is not in the import."));

        int added = 0, linkedCount = 0, updated = 0;
        await using var transaction = await db.Database.BeginTransactionAsync();
        foreach (var member in members.OrderBy(m => links.ContainsKey(m.Id) ? 0 : 1))
        {
            var identity = new CompanyIdentity(tenant, member.Id, member.UserName, member.Name);
            var known = await db.People.FirstOrDefaultAsync(p => p.CompanyLoginIssuer == tenant && p.CompanyLoginSubject == member.Id);
            Person? person;
            if (links.TryGetValue(member.Id, out var personId))
            {
                person = await db.People.FindAsync(personId);
                if (person is null || person.IsLinked || known is not null)
                    return (null, new(409, $"{NameOf(member)} cannot link to that Person: one of the two is linked already."));
                (person.CompanyLoginIssuer, person.CompanyLoginSubject, person.LastChangedBy) = (tenant, member.Id, planner);
                linkedCount++;
            }
            else if (known is not null) { person = known; updated++; }
            else if (await identity.FindPersonAsync(db) is { } match) { (person = match).LastChangedBy = planner; linkedCount++; }
            else
            {
                person = new Person { Name = NameOf(member), CompanyLoginIssuer = tenant, CompanyLoginSubject = member.Id, LastChangedBy = planner };
                db.People.Add(person);
                db.Contracts.Add(PeopleWrites.NewContract(person.Id, today, WeekHours.FullTime, planner));
                added++;
            }
            await identity.UpdatePersonAsync(db, person, log);
            await SetPhotoAsync(db, person.Id, member);
            await db.SaveChangesAsync();
        }
        var left = LeftGroup(await db.People.AsNoTracking().ToListAsync(), members, tenant, today);
        await transaction.CommitAsync();
        cache.Remove(MembersKey(planner));
        return (new("ImportResult", added, linkedCount, updated, left), null);
    }

    // Photos refresh only here. A member without a photo loses the old one.
    private static async Task SetPhotoAsync(HeadroomDbContext db, Guid personId, EntraMember member)
    {
        var photo = await db.PersonPhotos.FindAsync(personId);
        if (member.Photo is null)
        {
            if (photo is not null) db.PersonPhotos.Remove(photo);
            return;
        }
        if (photo is null) db.PersonPhotos.Add(photo = new PersonPhoto { PersonId = personId });
        (photo.Bytes, photo.ContentType) = (member.Photo, member.PhotoType ?? "image/jpeg");
    }

    // Shown only, never stored: a Planner decides on the end date.
    private static List<ImportPersonResponse> LeftGroup(List<Person> people, List<EntraMember> members, string tenant, DateOnly today)
    {
        var ids = members.Select(m => m.Id).ToHashSet();
        return people.Where(p => p.CompanyLoginIssuer == tenant && !ids.Contains(p.CompanyLoginSubject!) && IsCurrent(p, today))
            .OrderBy(p => p.Name).Select(Person).ToList();
    }

    private static bool IsCurrent(Person p, DateOnly today) => p.EndDate is null || p.EndDate >= today;
    private static string NameOf(EntraMember m) => CompanyIdentity.Cut(m.Name ?? m.UserName ?? m.Id);
    private static EntraGroupResponse Group(string id, string name) => new("EntraGroup", id, name);
    private static ImportPersonResponse Person(Person p) => new("Person", p.Id, p.Name);
}
