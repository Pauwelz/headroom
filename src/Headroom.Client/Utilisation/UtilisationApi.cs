using System.Net.Http.Json;
using Headroom.Client.Api;

namespace Headroom.Client.Utilisation;

// Typed client of /api/utilisation. The page asks for one calendar year as "day", "week" or "month".
public class UtilisationApi(HttpClient http)
{
    public async Task<UtilisationResponse> GetYearAsync(int year, string period) =>
        (await http.GetFromJsonAsync<UtilisationResponse>(
            $"api/utilisation?from={year}-01-01&to={year}-12-31&period={period}"))!;
}
