using Headroom.People;
using Headroom.Tests.Api;

namespace Headroom.Tests.People;

public class EntraDirectoryTests
{
    private readonly FakeGraph _graph = new();
    private EntraDirectory Directory() => new(new HttpClient(_graph) { BaseAddress = EntraDirectory.BaseAddress });

    [Fact]
    public async Task Group_search_sends_the_token_and_the_consistency_header()
    {
        _graph.Groups.Add(("g1", "Team A"));
        var found = await Directory().SearchGroupsAsync("token", "Team \"A\"", TestContext.Current.CancellationToken);

        Assert.Equal([new EntraGroup("g1", "Team A")], found);
        var request = Assert.Single(_graph.Requests);
        Assert.Equal("Bearer token", request.Headers.Authorization!.ToString());
        Assert.Equal("eventual", request.Headers.GetValues("ConsistencyLevel").Single());
        Assert.Contains("displayName:Team A", Uri.UnescapeDataString(request.RequestUri!.Query));
    }

    [Fact]
    public async Task A_throttled_photo_keeps_the_stored_photo()
    {
        _graph.Members.Add(new("u1", "Ann", "ann@example.com"));
        _graph.ThrottlePhotos = true;

        var member = Assert.Single(await Directory().MembersAsync("token", "g1", TestContext.Current.CancellationToken));

        Assert.True(member.KeepPhoto);
        Assert.Null(member.Photo);
    }

    [Fact]
    public async Task Members_follow_the_next_link_skip_groups_and_get_photos()
    {
        _graph.Members.AddRange([
            new("u1", "Ann", "ann@example.com"), new("g9", "Nested", null, "#microsoft.graph.group"),
            new("u2", "Bob", "bob@example.com"), new("u3", null, "cy@example.com")]);
        _graph.Photos["u1"] = [1, 2, 3];

        var members = await Directory().MembersAsync("token", "g1", TestContext.Current.CancellationToken);

        Assert.Equal(["u1", "u2", "u3"], members.Select(m => m.Id));
        Assert.Equal([1, 2, 3], members[0].Photo);
        Assert.Equal("image/jpeg", members[0].PhotoType);
        Assert.Null(members[1].Photo);
        Assert.False(members[1].KeepPhoto);
        Assert.Equal("cy@example.com", members[2].UserName);
    }
}
