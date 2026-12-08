using System.Net.Http.Json;
using Headroom.Client.Api;

namespace Headroom.Client.Utilisation;

// Typed client of /api/utilisation. Period is "week" or "month".
public class UtilisationApi(HttpClient http)
{
    public Task<UtilisationResponse> GetAsync(UtilisationRange range, string period) => GetAsync(range.From, range.To, period);

    public async Task<UtilisationResponse> GetAsync(DateOnly from, DateOnly to, string period) =>
        (await http.GetFromJsonAsync<UtilisationResponse>(
            $"api/utilisation?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&period={period}"))!;
}
