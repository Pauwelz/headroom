using Headroom.Auth;
using Headroom.Client.Api;
using Headroom.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Headroom.People;

// The import of People from the Entra ID group (ADR 0022). The Graph callback stores what it read for the Planner.
// The Planner then chooses a group or confirms the import without a second Graph call.
public static class PeopleImport
{
    // A database row, not memory: the app may scale to zero while the Planner reads the list.
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(30);
    private const string GroupsKind = "groups";
    private const string MembersKind = "members";

    // The members and the name of the group they came from, so a later group choice cannot mislabel them.
    private record MemberSnapshot(string GroupName, List<EntraMember> Members);

    public static Task KeepGroupsAsync(HeadroomDbContext db, TimeProvider time, Guid planner, List<EntraGroup> groups) =>
        KeepAsync(db, time, planner, GroupsKind, groups);

    public static Task KeepMembersAsync(HeadroomDbContext db, TimeProvider time, Guid planner, string groupName, List<EntraMember> members) =>
        KeepAsync(db, time, planner, MembersKind, new MemberSnapshot(groupName, members));

    private static async Task KeepAsync<T>(HeadroomDbContext db, TimeProvider time, Guid planner, string kind, T value)
    {
        var row = await db.EntraSnapshots.FindAsync(planner, kind);
        if (row is null) db.EntraSnapshots.Add(row = new EntraSnapshot { PersonId = planner, Kind = kind });
        (row.Json, row.Created) = (JsonSerializer.Serialize(value), time.GetUtcNow());
        await db.SaveChangesAsync();
    }

    private static async Task<T?> ReadAsync<T>(HeadroomDbContext db, TimeProvider time, Guid planner, string kind) where T : class
    {
        var row = await db.EntraSnapshots.AsNoTracking().FirstOrDefaultAsync(s => s.PersonId == planner && s.Kind == kind);
        return row is null || row.Created < time.GetUtcNow() - Kept ? null : JsonSerializer.Deserialize<T>(row.Json);
    }

    private static Task RemoveAsync(HeadroomDbContext db, Guid planner, string kind) =>
        db.EntraSnapshots.Where(s => s.PersonId == planner && s.Kind == kind).ExecuteDeleteAsync();

    public static async Task<EntraGroupSettingsResponse> GroupSettingsAsync(HeadroomDbContext db, TimeProvider time, Guid planner)
    {
        var settings = await db.InstanceSettings.AsNoTracking().FirstAsync();
        var found = await ReadAsync<List<EntraGroup>>(db, time, planner, GroupsKind) ?? [];
        return new("EntraGroupSettings", settings.EntraGroupId is { } id ? Group(id, settings.EntraGroupName ?? id) : null,
            found.Select(g => Group(g.Id, g.Name)).ToList());
    }

    // Only a group of the last search may be chosen: the name then comes from Graph.
    public static async Task<Refusal?> ChooseGroupAsync(HeadroomDbContext db, TimeProvider time, Guid planner, string? id)
    {
        if ((await ReadAsync<List<EntraGroup>>(db, time, planner, GroupsKind))?.FirstOrDefault(g => g.Id == id) is not { } group)
            return new(400, "Search for the group again, then choose it.");
        var settings = await db.InstanceSettings.FirstAsync();
        (settings.EntraGroupId, settings.EntraGroupName, settings.LastChangedBy) = (group.Id, group.Name[..Math.Min(group.Name.Length, 256)], planner);
        await db.SaveChangesAsync();
        await RemoveAsync(db, planner, GroupsKind);
        return null;
    }

    // Null when this Planner has no import to confirm.
    public static async Task<ImportPreviewResponse?> PreviewAsync(HeadroomDbContext db, TimeProvider time, Guid planner, string tenant, DateOnly today)
    {
        if (await ReadAsync<MemberSnapshot>(db, time, planner, MembersKind) is not { } snapshot) return null;
        var members = snapshot.Members;
        var people = await db.People.AsNoTracking().ToListAsync();
        var linked = people.Where(p => p.CompanyLoginIssuer == tenant).Select(p => p.CompanyLoginSubject).ToHashSet();
        var newMembers = members.Where(m => !linked.Contains(m.Id)).Select(m =>
        {
            var same = m.UserName is null ? null
                : people.FirstOrDefault(p => !p.IsLinked && string.Equals(p.Email, m.UserName, StringComparison.OrdinalIgnoreCase));
            return new ImportMemberResponse("ImportMember", m.Id, NameOf(m), m.UserName, same is null ? null : Person(same));
        }).ToList();
        return new("ImportPreview", snapshot.GroupName, newMembers, members.Count - newMembers.Count,
            people.Where(p => !p.IsLinked && IsCurrent(p, today)).OrderBy(p => p.Name).Select(Person).ToList(),
            LeftGroup(people, members, tenant, today));
    }

    // Each member: a chosen link, else the existing match by oid or email (CompanyIdentity), else a new Person.
    // One save per member, so a later match sees the links before it. One transaction: a refusal changes nothing.
    public static async Task<(ImportResultResponse? Result, Refusal? Refusal)> ApplyAsync(
        HeadroomDbContext db, TimeProvider time, Guid planner, string tenant, ImportRequest request, ILogger log)
    {
        if (await ReadAsync<MemberSnapshot>(db, time, planner, MembersKind) is not { Members: var members })
            return (null, new(409, "This import has ended. Start the import again."));
        var today = BrusselsTime.Today(time);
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
        await RemoveAsync(db, planner, MembersKind);
        await transaction.CommitAsync();
        log.LogInformation("The People import added {Added}, linked {Linked} and updated {Updated} People. {Left} People left the group.",
            added, linkedCount, updated, left.Count);
        return (new("ImportResult", added, linkedCount, updated, left), null);
    }

    // Photos refresh only here. A member without a photo loses the old one.
    private static async Task SetPhotoAsync(HeadroomDbContext db, Guid personId, EntraMember member)
    {
        if (member.KeepPhoto) return;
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
