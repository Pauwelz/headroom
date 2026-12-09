using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;

namespace Headroom.Tests.Api;

// Microsoft Graph in the test process, with the response shapes that the check in #112 recorded.
// The member list sends two members per page, so a caller must follow the next link.
public sealed class FakeGraph : HttpMessageHandler
{
    public record Member(string Id, string? Name, string? UserName, string Type = "#microsoft.graph.user");

    public List<(string Id, string Name)> Groups { get; } = [];
    public List<Member> Members { get; } = [];
    public Dictionary<string, byte[]> Photos { get; } = [];

    // When set, every photo request fails like a throttled Graph.
    public bool ThrottlePhotos { get; set; }

    // When set, a group search fails with this body, like a Graph error.
    public string? GroupsError { get; set; }

    // Every request, in order. Tests check the bearer token and the headers.
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (Requests) Requests.Add(request);
        var path = request.RequestUri!.AbsolutePath;
        var query = HttpUtility.ParseQueryString(request.RequestUri.Query);
        if (path == "/v1.0/groups" && GroupsError is not null)
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent(GroupsError) });
        if (path == "/v1.0/groups")
            return Json(new { value = Groups.Select(g => new { id = g.Id, displayName = g.Name }) });
        if (path.StartsWith("/v1.0/groups/") && path.EndsWith("/members"))
        {
            var page = int.Parse(query["page"] ?? "0");
            var next = (page + 1) * 2 < Members.Count ? $"https://graph.microsoft.com{path}?page={page + 1}" : null;
            var value = Members.Skip(page * 2).Take(2)
                .Select(m => new Dictionary<string, string?> { ["@odata.type"] = m.Type, ["id"] = m.Id, ["displayName"] = m.Name, ["userPrincipalName"] = m.UserName });
            return Json(next is null ? new Dictionary<string, object> { ["value"] = value } : new() { ["value"] = value, ["@odata.nextLink"] = next });
        }
        var parts = path.Split('/');
        if (parts is [_, "v1.0", "users", var id, "photos", "64x64", "$value"])
            return Task.FromResult(ThrottlePhotos ? new HttpResponseMessage(HttpStatusCode.TooManyRequests) : Photos.TryGetValue(id, out var bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) { Headers = { ContentType = new("image/jpeg") } } }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
    }

    private static Task<HttpResponseMessage> Json(object body) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
    });
}
