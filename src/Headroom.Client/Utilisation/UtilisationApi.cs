using System.Net.Http.Json;
using Headroom.Client.Api;
using Headroom.Client.People;

namespace Headroom.Client.Utilisation;

// Typed client of /api/utilisation. The page asks for one calendar year as Day, Week or Month. Throws ApiException when the server says no.
public class UtilisationApi(HttpClient http)
{
    public const string Day = "day";
    public const string Week = "week";
    public const string Month = "month";

    public async Task<UtilisationResponse> GetYearAsync(int year, string period)
    {
        using var response = await http.GetAsync($"api/utilisation?from={year}-01-01&to={year}-12-31&period={period}");
        if (!response.IsSuccessStatusCode) throw new ApiException(await ApiCall.ErrorTextAsync(response));
        return (await response.Content.ReadFromJsonAsync<UtilisationResponse>())!;
    }
}
