using System.Net.Http.Json;
using System.Text.Json.Serialization;
using FamilyBudgetSystem.Models;

namespace FamilyBudgetSystem.Integration;

public class ExternalApiService
{
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    private static readonly Dictionary<string, (string Name, decimal Rate)> FallbackRates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USD"] = ("Долар США (резервний курс)", 41.50m),
        ["EUR"] = ("Євро (резервний курс)", 45.00m),
        ["PLN"] = ("Польський злотий (резервний курс)", 10.40m)
    };

    public async Task<CurrencyRateInfo> GetNbuRateAsync(string currencyCode)
    {
        var code = currencyCode.Trim().ToUpperInvariant();
        if (code == "UAH")
        {
            return new CurrencyRateInfo("UAH", "Українська гривня", 1m, DateTime.Now, false);
        }

        try
        {
            var url = $"https://bank.gov.ua/NBUStatService/v1/statdirectory/exchange?valcode={code}&json";
            var items = await HttpClient.GetFromJsonAsync<List<NbuRateDto>>(url);
            var first = items?.FirstOrDefault();

            if (first != null && first.Rate > 0)
            {
                return new CurrencyRateInfo(
                    first.Cc ?? code,
                    first.Txt ?? code,
                    first.Rate,
                    DateTime.Now,
                    false
                );
            }
        }
        catch
        {
            // Якщо немає інтернету або API недоступне — повертаємо резервний курс
        }

        if (FallbackRates.TryGetValue(code, out var fallback))
        {
            return new CurrencyRateInfo(code, fallback.Name, fallback.Rate, DateTime.Now, true);
        }

        return new CurrencyRateInfo(code, $"Валюта {code} (резервний курс)", 40.00m, DateTime.Now, true);
    }

    private sealed class NbuRateDto
    {
        [JsonPropertyName("cc")]
        public string? Cc { get; set; }

        [JsonPropertyName("txt")]
        public string? Txt { get; set; }

        [JsonPropertyName("rate")]
        public decimal Rate { get; set; }
    }
}