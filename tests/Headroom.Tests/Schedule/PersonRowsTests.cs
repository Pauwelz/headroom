using Headroom.Client.Api;
using Headroom.Client.Schedule;

namespace Headroom.Tests.Schedule;

public class PersonRowsTests
{
    private static readonly DateOnly Jan5 = new(2026, 1, 5);

    private static ScheduleProject Project(string name, string client = "Acme") =>
        new(Guid.NewGuid(), Guid.NewGuid(), client, name, "confirmed", [new ScheduleAllocation(Guid.NewGuid(), new(2026, 11, 2), new(2026, 11, 6), 50)],
            new(2026, 11, 2), new(2026, 11, 6));

    private static ScheduleProject EarlierRow(ScheduleProject p) => p with { Allocations = [], FirstStartDate = Jan5, LastEndDate = Jan5.AddDays(4) };

    private static SchedulePerson Person(ScheduleProject[] projects, ScheduleProject[]? earlier = null) =>
        new("Person", Guid.NewGuid(), "Ann", "Active", false, [], projects, [], earlier ?? []);

    [Fact]
    public void Current_rows_add_the_added_rows_once_sorted_by_Client_then_Project()
    {
        var web = Project("Web", "Beta");
        var app = Project("App", "Acme");
        var person = Person([web]);

        var rows = PersonRows.Current(person, [app, web with { Allocations = [] }]);

        Assert.Equal([app.ProjectId, web.ProjectId], rows.Select(r => r.ProjectId));
        Assert.Same(web, rows[1]);
    }

    [Fact]
    public void Earlier_rows_leave_out_a_picked_earlier_Project()
    {
        var picked = EarlierRow(Project("Old"));
        var other = EarlierRow(Project("Older"));
        var person = Person([], [picked, other]);

        var current = PersonRows.Current(person, [picked]);

        Assert.Equal([other.ProjectId], PersonRows.Earlier(person, current).Select(r => r.ProjectId));
    }

    [Fact]
    public void The_picker_offers_an_earlier_Project_only_while_the_earlier_rows_are_hidden()
    {
        var shown = Project("Web");
        var old = EarlierRow(Project("Old"));
        var fresh = Project("New") with { Allocations = [], FirstStartDate = null, LastEndDate = null };
        var person = Person([shown], [old]);
        ScheduleProject[] pickable = [shown with { Allocations = [] }, old with { FirstStartDate = null, LastEndDate = null }, fresh];

        var hidden = PersonRows.Choices(person, person.Projects, earlierShown: false, pickable);
        var open = PersonRows.Choices(person, person.Projects, earlierShown: true, pickable);

        Assert.Equal([old.ProjectId, fresh.ProjectId], hidden.Select(c => c.ProjectId));
        Assert.Equal(old.LastEndDate, hidden[0].LastEndDate);
        Assert.Equal([fresh.ProjectId], open.Select(c => c.ProjectId));
    }

    [Fact]
    public void A_row_with_no_Allocation_in_the_new_data_stays_with_no_span()
    {
        var kept = Project("Website");
        var still = Project("App");

        var row = Assert.Single(PersonRows.Kept([kept, still], Person([still]), null));

        Assert.Equal(kept.ProjectId, row.ProjectId);
        Assert.Empty(row.Allocations);
        Assert.Null(row.FirstStartDate);
        Assert.Null(row.LastEndDate);
    }

    [Fact]
    public void A_row_that_is_now_earlier_goes_back_to_the_earlier_list()
    {
        var row = Project("Old");

        Assert.Empty(PersonRows.Kept([row], Person([], [EarlierRow(row)]), null));
    }

    [Fact]
    public void An_earlier_row_with_a_running_pick_stays_with_its_span()
    {
        var row = Project("Old");
        var earlier = EarlierRow(row);

        Assert.Same(earlier, Assert.Single(PersonRows.Kept([row], Person([], [earlier]), row.ProjectId)));
    }
}
