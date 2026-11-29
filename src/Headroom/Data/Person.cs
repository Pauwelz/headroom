namespace Headroom.Data;

public class Person : Record
{
    public string Name { get; set; } = "";

    // Unique without case.
    public string? Email { get; set; }

    public bool IsPlanner { get; set; }

    // Last working day, inclusive.
    public DateOnly? EndDate { get; set; }

    // Who the Company login said this Person is. Set at the first Company login, then the only match. Unique per Instance.
    public string? CompanyLoginIssuer { get; set; }
    public string? CompanyLoginSubject { get; set; }

    // Linked to an Entra ID account. Entra ID then owns the name and email. Every other Person is an Unlinked Person.
    public bool IsLinked => CompanyLoginIssuer is not null && CompanyLoginSubject is not null;

    // Unused since Delete replaced Erase. A later release drops the column.
    public int? ErasedNumber { get; set; }

    // Login stops the day after the end date.
    public bool CanLogIn(DateOnly today) => EndDate is null || EndDate >= today;
}
