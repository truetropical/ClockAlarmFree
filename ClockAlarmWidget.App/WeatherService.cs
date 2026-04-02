using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Linq;

namespace ClockAlarmWidget.App
{
    public class WeatherCurrent
    {
        public double TempC { get; set; }
        public double TempF => TempC * 9.0 / 5.0 + 32.0;
        public double FeelsLikeC { get; set; }
        public double FeelsLikeF => FeelsLikeC * 9.0 / 5.0 + 32.0;
        public string Condition { get; set; } = "";
        public string Icon { get; set; } = "";
        public int Humidity { get; set; }
        public double WindKph { get; set; }
        public double WindMph => WindKph / 1.60934;
    }

    public class WeatherDay
    {
        public string Date { get; set; } = "";
        public double MaxC { get; set; }
        public double MaxF => MaxC * 9.0 / 5.0 + 32.0;
        public double MinC { get; set; }
        public double MinF => MinC * 9.0 / 5.0 + 32.0;
        public string Condition { get; set; } = "";
        public string Icon { get; set; } = "";
        public int ChanceOfRain { get; set; }
    }

    public class WeatherData
    {
        public string CityName { get; set; } = "";
        public string Country { get; set; } = "";
        public WeatherCurrent Current { get; set; } = new();
        public WeatherDay[] Forecast { get; set; } = Array.Empty<WeatherDay>();
        public DateTime LastUpdated { get; set; }
        public bool IsStale => (DateTime.Now - LastUpdated).TotalMinutes > 60;
    }

    public class WeatherService
    {
        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

        private WeatherData? _cached;
        public WeatherData? Cached => _cached;

        public async Task<(WeatherData? data, string? error)> FetchAsync(
            string apiKey, string location, bool useCelsius)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                return (null, "No API key configured.");
            if (string.IsNullOrWhiteSpace(location))
                return (null, "No location configured.");

            try
            {
                // Visual Crossing Timeline API (metric units, 3 days for free tier panel)
                var url = $"https://weather.visualcrossing.com/VisualCrossingWebServices/rest/services/timeline/{Uri.EscapeDataString(location)}?key={Uri.EscapeDataString(apiKey)}&unitGroup=metric&days=3&contentType=json";

                var response = await _http.GetStringAsync(url);
                var data = Parse(response);
                if (data != null)
                {
                    data.LastUpdated = DateTime.Now;
                    _cached = data;
                }
                return (data, null);
            }
            catch (HttpRequestException ex) when (ex.Message.Contains("401") || ex.Message.Contains("403"))
            {
                return (null, "Invalid API key.");
            }
            catch (HttpRequestException ex) when (ex.Message.Contains("400"))
            {
                return (null, "Location not found.");
            }
            catch (TaskCanceledException)
            {
                return (_cached, "Request timed out — showing cached data.");
            }
            catch (Exception ex)
            {
                return (_cached, $"Network error: {ex.Message}");
            }
        }

        public async Task<(bool success, string message)> TestAsync(string apiKey, string location)
        {
            var (data, error) = await FetchAsync(apiKey, location, true);
            if (data != null)
                return (true, $"Connected — {data.CityName}, {data.Country}  {data.Current.TempC:F1}°C");
            return (false, error ?? "Unknown error.");
        }

        private static WeatherData? Parse(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var resolvedAddress = root.GetProperty("resolvedAddress").GetString() ?? "";
                var parts = resolvedAddress.Split(',');

                var current = root.GetProperty("currentConditions");
                var daysEl = root.GetProperty("days");

                var data = new WeatherData
                {
                    CityName = parts[0].Trim(),
                    Country = parts.Length > 1 ? parts[^1].Trim() : "",
                    Current = new WeatherCurrent
                    {
                        TempC = GetDoubleSafe(current, "temp"),
                        FeelsLikeC = GetDoubleSafe(current, "feelslike"),
                        Condition = current.GetProperty("conditions").GetString() ?? "",
                        Icon = current.GetProperty("icon").GetString() ?? "",
                        Humidity = (int)GetDoubleSafe(current, "humidity"),
                        WindKph = GetDoubleSafe(current, "windspeed")
                    }
                };

                var days = new System.Collections.Generic.List<WeatherDay>();
                foreach (var day in daysEl.EnumerateArray().Take(3))
                {
                    var dateStr = day.GetProperty("datetime").GetString() ?? "";
                    var dayName = DateTime.TryParse(dateStr, out var dt) ? dt.ToString("ddd") : dateStr;

                    days.Add(new WeatherDay
                    {
                        Date = dayName,
                        MaxC = GetDoubleSafe(day, "tempmax"),
                        MinC = GetDoubleSafe(day, "tempmin"),
                        Condition = day.GetProperty("conditions").GetString() ?? "",
                        Icon = day.GetProperty("icon").GetString() ?? "",
                        ChanceOfRain = (int)GetDoubleSafe(day, "precipprob")
                    });
                }
                data.Forecast = days.ToArray();
                return data;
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

        public static string IconToEmoji(string icon)
        {
            return icon.ToLowerInvariant() switch
            {
                "clear-day" => "☀️",
                "clear-night" => "🌙",
                "partly-cloudy-day" => "⛅",
                "partly-cloudy-night" => "☁️",
                "cloudy" => "☁️",
                "fog" => "🌫️",
                "wind" => "💨",
                "rain" => "🌧️",
                "showers-day" => "🌦️",
                "showers-night" => "🌧️",
                "thunder-rain" => "⛈️",
                "thunder-showers-day" => "⛈️",
                "thunder-showers-night" => "⛈️",
                "snow" => "❄️",
                "snow-showers-day" => "🌨️",
                "snow-showers-night" => "🌨️",
                _ => "🌡️"
            };
        }

        // Backwards compatibility for MainWindow.Weather.cs which still expects ConditionEmoji
        public static string ConditionEmoji(string condition) => IconToEmoji(condition);
    }
}