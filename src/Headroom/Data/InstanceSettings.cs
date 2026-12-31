namespace Headroom.Data;

public class InstanceSettings : Record
{
    // Set by a Planner in Settings. Null until then.
    public string? CompanyName { get; set; }

    // The Entra ID group that the import reads. A Planner chooses it in Settings. Null until then.
    public string? EntraGroupId { get; set; }
    public string? EntraGroupName { get; set; }
}
