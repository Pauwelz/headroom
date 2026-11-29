using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Headroom.People;

public record EntraGroup(string Id, string Name);

// A direct user member of the group. UserName is the userPrincipalName. Photo is null when Graph has none.
// KeepPhoto: Graph failed on the photo, so the stored photo stays.
public record EntraMember(string Id, string? Name, string? UserName, byte[]? Photo, string? PhotoType, bool KeepPhoto = false);

// Reads Microsoft Graph with the delegated token of one request (ADR 0022). It never keeps the token.
public class EntraDirectory(HttpClient http)
{
    public static readonly Uri BaseAddress = new("https://graph.microsoft.com/v1.0/");

    public static readonly string[] Scopes =
        ["https://graph.microsoft.com/GroupMember.Read.All", "https://graph.microsoft.com/User.ReadBasic.All"];

    private record Page([property: JsonPropertyName("value")] List<Item> Value, [property: JsonPropertyName("@odata.nextLink")] string? NextLink);

    private record Item(
        [property: JsonPropertyName("@odata.type")] string? Type, [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("displayName")] string? DisplayName, [property: JsonPropertyName("userPrincipalName")] string? UserPrincipalName);

    // $search needs the ConsistencyLevel header. A double quote or backslash would end the search term, so they go.
    public async Task<List<EntraGroup>> SearchGroupsAsync(string token, string text, CancellationToken ct)
    {
        var term = new string(text.Where(c => c is not ('"' or '\\')).ToArray()).Trim();
        using var request = Get(token, $"groups?$search={Uri.EscapeDataString($"\"displayName:{term}\"")}&$select=id,displayName&$top=25");
        request.Headers.Add("ConsistencyLevel", "eventual");
        var page = await SendAsync(request, ct);
        return page.Value.Select(g => new EntraGroup(g.Id, g.DisplayName ?? g.Id)).ToList();
    }

    // Direct members only. The list also holds nested groups and devices, so only users stay.
    public async Task<List<EntraMember>> MembersAsync(string token, string groupId, CancellationToken ct)
    {
        var users = new List<Item>();
        string? next = $"groups/{Uri.EscapeDataString(groupId)}/members?$select=id,displayName,userPrincipalName&$top=999";
        while (next is not null)
        {
            using var request = Get(token, next);
            var page = await SendAsync(request, ct);
            users.AddRange(page.Value.Where(i => i.Type == "#microsoft.graph.user"));
            next = page.NextLink;
        }
        var members = new EntraMember[users.Count];
        await Parallel.ForEachAsync(Enumerable.Range(0, users.Count), new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct },
            async (i, itemCt) =>
            {
                var (photo, type, keep) = await PhotoAsync(token, users[i].Id, itemCt);
                members[i] = new(users[i].Id, users[i].DisplayName, users[i].UserPrincipalName, photo, type, keep);
            });
        return members.ToList();
    }

    // Only 404 means no photo. Any other failure keeps the stored photo, so throttling never removes one and never stops the import.
    private async Task<(byte[]?, string?, bool Keep)> PhotoAsync(string token, string userId, CancellationToken ct)
    {
        try
        {
            using var request = Get(token, $"users/{Uri.EscapeDataString(userId)}/photos/64x64/$value");
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return (null, null, false);
            if (!response.IsSuccessStatusCode) return (null, null, true);
            return (await response.Content.ReadAsByteArrayAsync(ct), response.Content.Headers.ContentType?.MediaType ?? "image/jpeg", false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return (null, null, true);
        }
    }

    private static HttpRequestMessage Get(string token, string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private async Task<Page> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await http.SendAsync(request, ct);
        // The body holds the Graph error code, such as Request_UnsupportedQuery or Authorization_RequestDenied. It has no user data.
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(await response.Content.ReadAsStringAsync(ct), null, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<Page>(ct) ?? new([], null);
    }
}
