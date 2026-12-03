using Headroom.Client.Api;

namespace Headroom.Client.Schedule;

/// <summary>
/// The rules for the Project rows of an expanded Person. The grid keeps the state and renders the rows.
/// Current rows come from the server, plus rows added in the grid. Earlier rows come from the server.
/// </summary>
public static class PersonRows
{
    /// <summary>The current rows: the Projects of the Person, plus the added rows. Sorted by Client, then Project.</summary>
    public static IReadOnlyList<ScheduleProject> Current(SchedulePerson person, IReadOnlyList<ScheduleProject> added) =>
        added.Count == 0 ? person.Projects
        : person.Projects.Concat(added.Where(a => person.Projects.All(p => p.ProjectId != a.ProjectId)))
            .OrderBy(p => p.ClientName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.ProjectName, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>The earlier rows that are not also a current row. A picked earlier Project is a current row.</summary>
    public static IReadOnlyList<ScheduleProject> Earlier(SchedulePerson person, IReadOnlyList<ScheduleProject> current) =>
        person.EarlierProjects.Where(e => current.All(c => c.ProjectId != e.ProjectId)).ToList();

    /// <summary>
    /// The Projects "+ Project" offers: pickable Projects with no row on screen.
    /// While the earlier rows are hidden, it offers earlier Projects too. A picked earlier Project keeps its span.
    /// </summary>
    public static IReadOnlyList<ScheduleProject> Choices(
        SchedulePerson person, IReadOnlyList<ScheduleProject> current, bool earlierShown, IEnumerable<ScheduleProject> pickable)
    {
        var shown = current.Concat(earlierShown ? person.EarlierProjects : []).Select(p => p.ProjectId).ToHashSet();
        return pickable.Where(p => !shown.Contains(p.ProjectId))
            .Select(p => person.EarlierProjects.FirstOrDefault(e => e.ProjectId == p.ProjectId) ?? p)
            .ToList();
    }

    /// <summary>
    /// The added rows to keep after new data arrives. The rows on screen do not jump, and a running pick can go on.
    /// A row the new data shows as current is not added. A row with no Allocation shows no span.
    /// An earlier row goes back to the earlier list, unless a pick on it runs.
    /// </summary>
    public static IReadOnlyList<ScheduleProject> Kept(IEnumerable<ScheduleProject> before, SchedulePerson now, Guid? pending)
    {
        var kept = new List<ScheduleProject>();
        foreach (var row in before.Where(r => now.Projects.All(n => n.ProjectId != r.ProjectId)))
        {
            var earlier = now.EarlierProjects.FirstOrDefault(e => e.ProjectId == row.ProjectId);
            if (earlier is null) kept.Add(row with { Allocations = [], FirstStartDate = null, LastEndDate = null });
            else if (row.ProjectId == pending) kept.Add(earlier);
        }
        return kept;
    }
}
