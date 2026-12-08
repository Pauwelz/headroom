using System.Net.Http.Json;
using Headroom.Client.Api;

namespace Headroom.Client.Utilisation;

// Typed client of /api/utilisation. The page asks for one calendar year in weeks.
public class UtilisationApi(HttpClient http)
{
    public async Task<UtilisationResponse> GetYearAsync(int year) =>
        (await http.GetFromJsonAsync<UtilisationResponse>(
            $"api/utilisation?from={year}-01-01&to={year}-12-31&period=week"))!;
}
