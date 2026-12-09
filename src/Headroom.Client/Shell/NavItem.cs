namespace Headroom.Client.Shell;

public record NavItem(string Section, string Label, string Href, string Icon, bool PlannerOnly = false)
{
    // The server also refuses the endpoints of the Planner-only screens.
    private static readonly NavItem[] All =
    [
        new("Planning", "Schedule", "/schedule", MudBlazor.Icons.Material.Filled.CalendarMonth),
        new("Planning", "Time off", "/time-off", MudBlazor.Icons.Material.Filled.EventBusy),
        new("Planning", "Projects", "/projects", MudBlazor.Icons.Material.Filled.Folder),
        new("Planning", "Utilisation", "/utilisation", MudBlazor.Icons.Material.Filled.BarChart),
        new("Planning", "People", "/people", MudBlazor.Icons.Material.Filled.People, PlannerOnly: true),
        new("Settings", "My account", "/account", MudBlazor.Icons.Material.Filled.VpnKey),
        new("Settings", "Company", "/settings", MudBlazor.Icons.Material.Filled.Settings, PlannerOnly: true),
    ];

    /// <summary>The first route segment of each screen. It is also the name of its help topic.</summary>
    public static IEnumerable<string> Topics => All.Select(i => i.Href.TrimStart('/'));

    public static IEnumerable<NavItem> For(bool isPlanner) => All.Where(i => isPlanner || !i.PlannerOnly);
}
