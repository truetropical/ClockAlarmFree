using System;
using System.IO;
using System.Text.Json;

namespace ClockAlarmWidget.App
{
    public class WidgetSettings
    {
        public string Theme { get; set; } = "dark";
        public string CustomBg { get; set; } = "#1e1e1e";
        public string CustomText { get; set; } = "#ffffff";
        public double BgOpacity { get; set; } = 0.90;
        public double TextOpacity { get; set; } = 1.0;
        public bool Is24Hour { get; set; } = true;
        public string DateFormat { get; set; } = "dddd, d MMMM yyyy";
        public bool AlwaysOnTop { get; set; } = false;
        public bool StartWithWindows { get; set; } = false;
        public double WindowLeft { get; set; } = -1;
        public double WindowTop { get; set; } = -1;
        public double WindowWidth { get; set; } = 380;

        // ── Weather ───────────────────────────────────────────────────
        public string WeatherApiKey { get; set; } = "";
        public string WeatherLocation { get; set; } = "";
        public bool WeatherUseCelsius { get; set; } = true;
        public bool WeatherEnabled { get; set; } = false;

        // ── Alarms ────────────────────────────────────────────────────
        public bool AllAlarmsDisabled { get; set; } = false;

        // ── World Clock ───────────────────────────────────────────────
        public bool WorldClockEnabled { get; set; } = false;
        public string HomeCity { get; set; } = "";
        public string HomeTimezone { get; set; } = "";
        public string SecondCity { get; set; } = "";
        public string SecondTimezone { get; set; } = "";
    }

    public static class SettingsService
    {
        private static readonly string _appDir =
            Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData),
                "ClockAlarmWidget");

        private static readonly string _settingsPath =
            Path.Combine(_appDir, "settings.json");

        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true
        };

        public static WidgetSettings Load()
        {
            try
            {
                if (!File.Exists(_settingsPath))
                    return new WidgetSettings();
                var json = File.ReadAllText(_settingsPath);
                return JsonSerializer.Deserialize<WidgetSettings>(json,
                    _jsonOptions) ?? new WidgetSettings();
            }
            catch { return new WidgetSettings(); }
        }

        public static void Save(WidgetSettings settings)
        {
            try
            {
                Directory.CreateDirectory(_appDir);
                var tmp = _settingsPath + ".tmp";
                var json = JsonSerializer.Serialize(settings, _jsonOptions);
                File.WriteAllText(tmp, json);
                File.Move(tmp, _settingsPath, overwrite: true);
            }
            catch { }
        }
    }
}
