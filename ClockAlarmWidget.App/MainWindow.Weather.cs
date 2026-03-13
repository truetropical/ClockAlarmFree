using System;
using System.Linq;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ═════════════════════════════════════════════════════════════
        // Weather — timer & fetch
        // ═════════════════════════════════════════════════════════════
        internal void StartWeatherTimer()
        {
            _weatherTimer?.Stop();
            _weatherTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(30)
            };
            _weatherTimer.Tick += async (s, e) => await RefreshWeatherAsync();
            _weatherTimer.Start();
        }

        internal async System.Threading.Tasks.Task RefreshWeatherAsync()
        {
            await _weatherService.FetchAsync(
                _settings.WeatherApiKey,
                _settings.WeatherLocation,
                _settings.WeatherUseCelsius);

            if (_mode == WidgetMode.Weather) UpdateWeatherDisplay();
        }

        // ═════════════════════════════════════════════════════════════
        // Weather — display
        // ═════════════════════════════════════════════════════════════
        internal void UpdateWeatherDisplay()
        {
            var data     = _weatherService.Cached;
            bool celsius = _settings.WeatherUseCelsius;

            if (data == null)
            {
                WeatherCurrentLine.Text  = "Weather unavailable";
                WeatherSubLine.Text      = "Configure in Weather Settings";
                WeatherForecastLine.Text = "";
                WeatherStaleLine.Text    = "";
                return;
            }

            var cur   = data.Current;
            var emoji = WeatherService.ConditionEmoji(cur.Condition);
            var temp  = celsius ? $"{cur.TempC:F0}°C" : $"{cur.TempF:F0}°F";
            var feels = celsius ? $"{cur.FeelsLikeC:F0}°C" : $"{cur.FeelsLikeF:F0}°F";
            var wind  = celsius ? $"{cur.WindKph:F0} km/h" : $"{cur.WindMph:F0} mph";

            WeatherCurrentLine.Text =
                $"{data.CityName}  {emoji}  {temp}  {cur.Condition}";
            WeatherSubLine.Text =
                $"Feels like {feels}  ·  Humidity {cur.Humidity}%  ·  Wind {wind}";

            var parts = data.Forecast.Select(d =>
            {
                var hi   = celsius ? $"{d.MaxC:F0}" : $"{d.MaxF:F0}";
                var lo   = celsius ? $"{d.MinC:F0}" : $"{d.MinF:F0}";
                var rain = d.ChanceOfRain > 0 ? $" {d.ChanceOfRain}%" : "";
                return $"{d.Date} {lo}/{hi}° {WeatherService.ConditionEmoji(d.Condition)}{rain}";
            });
            WeatherForecastLine.Text = string.Join("   ", parts);
            UpdateWeatherStaleLine();
        }

        internal void UpdateWeatherStaleLine()
        {
            var data = _weatherService.Cached;
            if (data == null) { WeatherStaleLine.Text = ""; return; }
            var age = DateTime.Now - data.LastUpdated;
            WeatherStaleLine.Text = age.TotalMinutes < 2
                ? "Updated just now"
                : age.TotalHours < 1
                    ? $"Updated {(int)age.TotalMinutes}m ago"
                    : $"Last updated {data.LastUpdated:HH:mm}";
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu — Weather Settings
        // ═════════════════════════════════════════════════════════════
        private void MenuWeatherSettings_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new WeatherSettingsDialog(
                _weatherService,
                _settings.WeatherApiKey,
                _settings.WeatherLocation,
                _settings.WeatherUseCelsius)
            { Owner = this };

            if (dlg.ShowDialog() == true)
            {
                _settings.WeatherApiKey     = dlg.ResultApiKey;
                _settings.WeatherLocation   = dlg.ResultLocation;
                _settings.WeatherUseCelsius = dlg.ResultUseCelsius;
                _settings.WeatherEnabled    =
                    !string.IsNullOrWhiteSpace(dlg.ResultApiKey) &&
                    !string.IsNullOrWhiteSpace(dlg.ResultLocation);

                SaveSettings();

                if (_settings.WeatherEnabled)
                {
                    StartWeatherTimer();
                    _ = RefreshWeatherAsync();
                }
                else
                {
                    _weatherTimer?.Stop();
                    if (_mode == WidgetMode.Weather)
                    {
                        _mode = WidgetMode.Clock;
                        ApplyModeVisibility();
                    }
                }
            }
        }
    }
}
