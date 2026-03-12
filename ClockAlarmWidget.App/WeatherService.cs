using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace ClockAlarmWidget.App
{
    // ── Weather data models ───────────────────────────────────────────
    public class WeatherCurrent
    {
        public double TempC { get; set; }
        public double TempF { get; set; }
        public double FeelsLikeC { get; set; }
        public double FeelsLikeF { get; set; }
        public string Condition { get; set; } = "";
        public int Humidity { get; set; }
        public double WindKph { get; set; }
        public double WindMph { get; set; }
    }

    public class WeatherDay
    {
        public string Date { get; set; } = "";          // "Mon", "Tue" etc
        public double MaxC { get; set; }
        public double MaxF { get; set; }
        public double MinC { get; set; }
        public double MinF { get; set; }
        public string Condition { get; set; } = "";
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
        private static readonly HttpClient _http = new()
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        private WeatherData? _cached;
        public WeatherData? Cached => _cached;

        // ── Fetch from WeatherAPI.com ─────────────────────────────────
        public async Task<(WeatherData? data, string? error)> FetchAsync(
            string apiKey, string location, bool useCelsius)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                return (null, "No API key configured.");
            if (string.IsNullOrWhiteSpace(location))
                return (null, "No location configured.");

            try
            {
                var url = $"https://api.weatherapi.com/v1/forecast.json" +
                          $"?key={Uri.EscapeDataString(apiKey)}" +
                          $"&q={Uri.EscapeDataString(location)}" +
                          $"&days=3&aqi=no&alerts=no";

                var response = await _http.GetStringAsync(url);
                var data = Parse(response);
                if (data != null)
                {
                    data.LastUpdated = DateTime.Now;
                    _cached = data;
                }
                return (data, null);
            }
            catch (HttpRequestException ex) when
                (ex.Message.Contains("401") || ex.Message.Contains("403"))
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

        // ── Test connection (for settings dialog) ─────────────────────
        public async Task<(bool success, string message)> TestAsync(
            string apiKey, string location)
        {
            var (data, error) = await FetchAsync(apiKey, location, true);
            if (data != null)
                return (true, $"Connected — {data.CityName}, {data.Country}  " +
                              $"{data.Current.TempC:F1}°C");
            return (false, error ?? "Unknown error.");
        }

        // ── Parse JSON response ───────────────────────────────────────
        private static WeatherData? Parse(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var loc     = root.GetProperty("location");
                var current = root.GetProperty("current");
                var condEl  = current.GetProperty("condition");
                var forecastDays = root
                    .GetProperty("forecast")
                    .GetProperty("forecastday");

                var data = new WeatherData
                {
                    CityName = loc.GetProperty("name").GetString() ?? "",
                    Country  = loc.GetProperty("country").GetString() ?? "",
                    Current  = new WeatherCurrent
                    {
                        TempC      = current.GetProperty("temp_c").GetDouble(),
                        TempF      = current.GetProperty("temp_f").GetDouble(),
                        FeelsLikeC = current.GetProperty("feelslike_c").GetDouble(),
                        FeelsLikeF = current.GetProperty("feelslike_f").GetDouble(),
                        Condition  = condEl.GetProperty("text").GetString() ?? "",
                        Humidity   = current.GetProperty("humidity").GetInt32(),
                        WindKph    = current.GetProperty("wind_kph").GetDouble(),
                        WindMph    = current.GetProperty("wind_mph").GetDouble(),
                    }
                };

                var days = new System.Collections.Generic.List<WeatherDay>();
                foreach (var dayEl in forecastDays.EnumerateArray())
                {
                    var dateStr = dayEl.GetProperty("date").GetString() ?? "";
                    var day     = dayEl.GetProperty("day");
                    var dayCond = day.GetProperty("condition");

                    // Parse date to short day name
                    var dayName = DateTime.TryParse(dateStr, out var dt)
                        ? dt.ToString("ddd")
                        : dateStr;

                    days.Add(new WeatherDay
                    {
                        Date         = dayName,
                        MaxC         = day.GetProperty("maxtemp_c").GetDouble(),
                        MaxF         = day.GetProperty("maxtemp_f").GetDouble(),
                        MinC         = day.GetProperty("mintemp_c").GetDouble(),
                        MinF         = day.GetProperty("mintemp_f").GetDouble(),
                        Condition    = dayCond.GetProperty("text").GetString() ?? "",
                        ChanceOfRain = day.GetProperty("daily_chance_of_rain").GetInt32(),
                    });
                }
                data.Forecast = days.ToArray();
                return data;
            }
            catch { return null; }
        }

        // ── Condition to emoji ────────────────────────────────────────
        public static string ConditionEmoji(string condition)
        {
            var c = condition.ToLowerInvariant();
            if (c.Contains("sunny") || c.Contains("clear"))      return "☀️";
            if (c.Contains("partly cloudy"))                      return "⛅";
            if (c.Contains("cloudy") || c.Contains("overcast"))  return "☁️";
            if (c.Contains("thunder"))                            return "⛈️";
            if (c.Contains("snow") || c.Contains("blizzard"))    return "❄️";
            if (c.Contains("sleet") || c.Contains("ice"))        return "🌨️";
            if (c.Contains("drizzle") || c.Contains("mist")
                || c.Contains("fog"))                             return "🌫️";
            if (c.Contains("rain") || c.Contains("shower"))      return "🌧️";
            if (c.Contains("wind"))                               return "💨";
            return "🌡️";
        }
    }
}
