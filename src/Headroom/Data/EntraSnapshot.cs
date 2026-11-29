namespace Headroom.Data;

// What one Graph call read for one Planner: the found groups, or the members of an import.
// The Planner chooses or confirms later, without a second Graph call. A row older than 30 minutes is void.
public class EntraSnapshot
{
    public Guid PersonId { get; set; }

    // "groups" or "members".
    public string Kind { get; set; } = "";

    public string Json { get; set; } = "";

    public DateTimeOffset Created { get; set; }
}
