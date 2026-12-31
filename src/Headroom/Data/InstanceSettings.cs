namespace Headroom.Data;

public class InstanceSettings : Record
{
    // Set by a Planner in Settings. Null until then.
    public string? CompanyName { get; set; }

    // Unused since Delete replaced Erase. A later release drops the column.
    public int ErasedCount { get; set; }

    // Unused since telemetry always holds both values (ADR 0024). Release 0.8.0 reads the columns. A later release drops them.
    public bool? TelemetryEndUserId { get; set; }
    public bool? TelemetryClientAddress { get; set; }

    // The Entra ID group that the import reads. A Planner chooses it in Settings. Null until then.
    public string? EntraGroupId { get; set; }
    public string? EntraGroupName { get; set; }
}
