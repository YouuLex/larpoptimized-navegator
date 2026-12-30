using System.Globalization;
using System.Text.Json;

namespace LarpOptimized;

// Ciudad elegida por el usuario para el clima.
internal sealed record Place(string Name, string Region, double Latitude, double Longitude)
{
    public override string ToString() => Region.Length > 0 ? $"{Name}, {Region}" : Name;
}

// Lo que muestra la tarjeta del clima.
internal sealed record WeatherNow(string Icon, string Degrees, string Detail);

// Datos de Open-Meteo.com: sin cuenta ni clave, gratis para uso no comercial.
internal static class Weather
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LarpOptimized");
        return client;
    }

    public static async Task<List<Place>> SearchAsync(string city, CancellationToken cancel)
    {
        var json = await Client.GetStringAsync(
            "https://geocoding-api.open-meteo.com/v1/search?count=6&language=es&name=" + Uri.EscapeDataString(city),
            cancel);
        using var document = JsonDocument.Parse(json);
        var places = new List<Place>();
        if (!document.RootElement.TryGetProperty("results", out var results)) return places;

        foreach (var found in results.EnumerateArray())
        {
            var region = string.Join(", ", new[] { Text(found, "admin1"), Text(found, "country") }
                .Where(part => part.Length > 0));
            places.Add(new Place(
                Text(found, "name"), region,
                found.GetProperty("latitude").GetDouble(), found.GetProperty("longitude").GetDouble()));
        }

        return places;
    }

    public static async Task<WeatherNow> CurrentAsync(Place place, CancellationToken cancel)
    {
        var metric = RegionInfo.CurrentRegion.IsMetric;
        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={place.Latitude}&longitude={place.Longitude}")
            + "&current=temperature_2m,weather_code,is_day&timezone=auto"
            + (metric ? "" : "&temperature_unit=fahrenheit");

        using var document = JsonDocument.Parse(await Client.GetStringAsync(url, cancel));
        var current = document.RootElement.GetProperty("current");
        // Sumar cero evita mostrar "-0".
        var degrees = Math.Round(current.GetProperty("temperature_2m").GetDouble(), MidpointRounding.AwayFromZero) + 0.0;
        var (icon, text) = Describe(
            current.GetProperty("weather_code").GetInt32(), current.GetProperty("is_day").GetInt32() == 1);

        return new WeatherNow(icon, $"{degrees} °{(metric ? "C" : "F")}", $"{text} · {place.Name}");
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";

    // Códigos de tiempo de la Organización Meteorológica Mundial.
    private static (string Icon, string Text) Describe(int code, bool day) => code switch
    {
        0 => (day ? "☀️" : "🌙", "Despejado"),
        1 => (day ? "🌤️" : "🌙", "Casi despejado"),
        2 => (day ? "⛅" : "☁️", "Parcialmente nublado"),
        3 => ("☁️", "Nublado"),
        45 or 48 => ("🌫️", "Niebla"),
        51 or 53 or 55 or 56 or 57 => ("🌦️", "Llovizna"),
        61 or 63 or 65 or 66 or 67 => ("🌧️", "Lluvia"),
        71 or 73 or 75 or 77 or 85 or 86 => ("❄️", "Nieve"),
        80 or 81 or 82 => ("🌧️", "Chubascos"),
        95 or 96 or 99 => ("⛈️", "Tormenta"),
        _ => ("🌡️", "Clima"),
    };
}
