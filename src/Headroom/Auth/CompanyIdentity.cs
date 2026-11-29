using Headroom.Data;
using Headroom.People;
using Microsoft.EntityFrameworkCore;

namespace Headroom.Auth;

// Who Entra ID says logged in. Issuer holds the tenant id (tid) and Subject the object id (oid).
// Email is the preferred_username. Never use the email claim: a user can set it.
public record CompanyIdentity(string Issuer, string Subject, string? Email, string? Name)
{
    public static CompanyIdentity? FromClaims(Func<string, string?> claim)
    {
        static string? NonBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return NonBlank(claim("tid")) is { } issuer && NonBlank(claim("oid")) is { } subject
            ? new(issuer, subject, NonBlank(claim("preferred_username")), NonBlank(claim("name"))) : null;
    }

    // The stored identifier decides. Only a Person without one matches on email, and then takes the identifier.
    // The caller saves the link after it checks that the Person may log in.
    public async Task<Person?> FindPersonAsync(HeadroomDbContext db)
    {
        var linked = await db.People.FirstOrDefaultAsync(p => p.CompanyLoginIssuer == Issuer && p.CompanyLoginSubject == Subject);
        if (linked is not null || Email is null) return linked;
        var person = await db.People.FirstOrDefaultAsync(p => p.Email == Email && p.CompanyLoginSubject == null);
        if (person is not null) (person.CompanyLoginIssuer, person.CompanyLoginSubject) = (Issuer, Subject);
        return person;
    }

    // A Person name has at most 200 characters.
    public static string Cut(string name) => name.Length > 200 ? name[..200] : name;

    // Entra ID owns the name and email of a linked Person. A missing or invalid claim keeps the stored value.
    // The caller saves, after it checks that the Person may log in.
    public async Task UpdatePersonAsync(HeadroomDbContext db, Person person, ILogger log)
    {
        if (Name is { } name) person.Name = Cut(name);
        if (Email is not { } email || !PeopleWrites.IsEmail(email)) return;
        // The database collation ignores case, so this compare ignores case too.
        if (await db.People.AnyAsync(p => p.Email == email && p.Id != person.Id))
            log.LogWarning("Company login kept the old email of Person {PersonId}: another Person has the new email.", person.Id);
        else person.Email = email;
    }
}
