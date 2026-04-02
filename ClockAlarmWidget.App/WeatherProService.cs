using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace ClockAlarmWidget.App
{
    public class GeoCity
    {
        public string Name { get; set; } = "";
        public string Country { get; set; } = "";
        public string Admin1 { get; set; } = "";
        public double Latitude { get; set; }
        public double Longitude { get; set; }

        public string DisplayName =>
            string.IsNullOrWhiteSpace(Admin1)
                ? $"{Name}, {Country}"
                : $"{Name}, {Admin1}, {Country}";
    }

    public class WeatherProHour
    {
        public DateTime Time { get; set; }
        public double TempC { get; set; }
        public double TempF => TempC * 9.0 / 5.0 + 32.0;
        public string Condition { get; set; } = "";
        public string Icon { get; set; } = "";
        public int PrecipitationProbability { get; set; }
        public double WindKph { get; set; }
        public double WindMph => WindKph / 1.60934;
    }

    public class WeatherProDay
    {
        public DateTime Date { get; set; }
        public double MaxC { get; set; }
        public double MinC { get; set; }
        public double MaxF => MaxC * 9.0 / 5.0 + 32.0;
        public double MinF => MinC * 9.0 / 5.0 + 32.0;
        public string Condition { get; set; } = "";
        public string Icon { get; set; } = "";
        public int PrecipitationProbabilityMax { get; set; }
        public double WindKph { get; set; }
        public double WindMph => WindKph / 1.60934;
    }

    public class WeatherProData
    {
        public string CityName { get; set; } = "";
        public string Country { get; set; } = "";
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public WeatherProHour[] Hourly { get; set; } = Array.Empty<WeatherProHour>();
        public WeatherProDay[] Daily { get; set; } = Array.Empty<WeatherProDay>();
        public DateTime LastUpdated { get; set; }
    }

    public class WeatherProService
    {
        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

        public WeatherProData? Cached { get; private set; }

        // Use VC's implicit geocoding by requesting a fast current-only payload
        public async Task<(List<GeoCity> results, string? error)> GeocodeAsync(string apiKey, string location)
        {
            if (string.IsNullOrWhiteSpace(apiKey)) return (new List<GeoCity>(), "No API key configured.");
            if (string.IsNullOrWhiteSpace(location)) return (new List<GeoCity>(), "Enter a location name.");

            try
            {
                var url = $"https://weather.visualcrossing.com/VisualCrossingWebServices/rest/services/timeline/{Uri.EscapeDataString(location.Trim())}?key={Uri.EscapeDataString(apiKey)}&include=current&elements=resolvedAddress,latitude,longitude&contentType=json";
                var json = await _http.GetStringAsync(url);
                return (ParseGeocode(json), null);
            }
            catch (TaskCanceledException) { return (new List<GeoCity>(), "Request timed out."); }
            catch (Exception) { return (new List<GeoCity>(), "Location not found or network error."); }
        }

        private static List<GeoCity> ParseGeocode(string json)
        {
            var list = new List<GeoCity>();
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var resolved = root.GetProperty("resolvedAddress").GetString() ?? "";
                var parts = resolved.Split(',');

                list.Add(new GeoCity
                {
                    Name = parts[0].Trim(),
                    Admin1 = parts.Length > 2 ? parts[1].Trim() : "",
                    Country = parts.Length > 1 ? parts[^1].Trim() : "",
                    Latitude = root.GetProperty("latitude").GetDouble(),
                    Longitude = root.GetProperty("longitude").GetDouble()
                });
            }
            catch { }
            return list;
        }

        public async Task<(WeatherProData? data, string? error)> FetchForecastAsync(
            string apiKey, double latitude, double longitude, string cityName, string country)
        {
            if (string.IsNullOrWhiteSpace(apiKey)) return (null, "No API key configured.");

            try
            {
                string loc = $"{latitude.ToString(CultureInfo.InvariantCulture)},{longitude.ToString(CultureInfo.InvariantCulture)}";
                var url = $"https://weather.visualcrossing.com/VisualCrossingWebServices/rest/services/timeline/{loc}?key={Uri.EscapeDataString(apiKey)}&unitGroup=metric&contentType=json";

                var json = await _http.GetStringAsync(url);
                var data = ParseForecast(json, cityName, country, latitude, longitude);
                if (data != null)
                {
                    data.LastUpdated = DateTime.Now;
                    Cached = data;
                }
                return (data, null);
            }
            catch (TaskCanceledException) { return (Cached, "Request timed out — showing cached data."); }
            catch (Exception ex) { return (Cached, $"Network error: {ex.Message}"); }
        }

        private static WeatherProData? ParseForecast(string json, string cityName, string country, double lat, double lon)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var daysEl = root.GetProperty("days");

                var hours = new List<WeatherProHour>();
                var days = new List<WeatherProDay>();

                foreach (var day in daysEl.EnumerateArray())
                {
                    var dateStr = day.GetProperty("datetime").GetString() ?? "";
                    if (!DateTime.TryParse(dateStr, out var dtDate)) continue;

                    days.Add(new WeatherProDay
                    {
                        Date = dtDate,
                        MaxC = GetDoubleSafe(day, "tempmax"),
                        MinC = GetDoubleSafe(day, "tempmin"),
                        Condition = day.GetProperty("conditions").GetString() ?? "",
                        Icon = day.GetProperty("icon").GetString() ?? "",
                        PrecipitationProbabilityMax = (int)GetDoubleSafe(day, "precipprob"),
                        WindKph = GetDoubleSafe(day, "windspeed")
                    });

                    if (day.TryGetProperty("hours", out var hoursEl))
                    {
                        foreach (var hour in hoursEl.EnumerateArray())
                        {
                            var timeStr = hour.GetProperty("datetime").GetString() ?? "";
                            if (DateTime.TryParse($"{dateStr} {timeStr}", out var dtTime))
                            {
                                hours.Add(new WeatherProHour
                                {
                                    Time = dtTime,
                                    TempC = GetDoubleSafe(hour, "temp"),
                                    Condition = hour.GetProperty("conditions").GetString() ?? "",
                                    Icon = hour.GetProperty("icon").GetString() ?? "",
                                    PrecipitationProbability = (int)GetDoubleSafe(hour, "precipprob"),
                                    WindKph = GetDoubleSafe(hour, "windspeed")
                                });
                            }
                        }
                    }
                }

                return new WeatherProData
                {
                    CityName = cityName,
                    Country = country,
                    Latitude = lat,
                    Longitude = lon,
                    Hourly = hours.ToArray(),
                    Daily = days.ToArray()
                };
            }
            catch { return null; }
        }

        private static double GetDoubleSafe(JsonElement el, string prop)
        {
            if (el.TryGetProperty(prop, out var val) && val.ValueKind != JsonValueKind.Null)
            {
                if (val.ValueKind == JsonValueKind.Number) return val.GetDouble();
                if (val.ValueKind == JsonValueKind.String && double.TryParse(val.GetString(), out var d)) return d;
            }
            return 0;
        }

        public static string IconToEmoji(string icon) => WeatherService.IconToEmoji(icon);
    }
}