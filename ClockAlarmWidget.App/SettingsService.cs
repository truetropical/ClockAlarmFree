using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClockAlarmWidget.App
{
    public enum DateFormatMode
    {
        Long = 0,
        Short = 1,
        LongUS = 2,
        ShortUS = 3
    }

    public class WidgetSettings
    {
        public double WindowLeft { get; set; } = -1;
        public double WindowTop { get; set; } = -1;
        public double WindowWidth { get; set; } = 380;

        public bool Is24Hour { get; set; } = true;
        public string DateFormat { get; set; } = "dddd, d MMMM yyyy";
        public DateFormatMode DateFormatMode { get; set; } = DateFormatMode.Long;

        public bool AlwaysOnTop { get; set; } = false;
        public bool StartWithWindows { get; set; } = false;

        public bool AllAlarmsDisabled { get; set; } = false;

        public string Theme { get; set; } = "dark";
        public double BgOpacity { get; set; } = 0.90;
        public double TextOpacity { get; set; } = 1.0;

        public bool WeatherEnabled { get; set; } = false;
        public string WeatherApiKey { get; set; } = "";
        public string WeatherLocation { get; set; } = "";
        public bool WeatherUseCelsius { get; set; } = true;

        public bool WorldClockEnabled { get; set; } = false;
        public string HomeCity { get; set; } = "";
        public string HomeTimezone { get; set; } = "";
        public string SecondCity { get; set; } = "";
        public string SecondTimezone { get; set; } = "";

        public int AutoCycleMode { get; set; } = 0;

        // Individual Window Always-On-Top Settings
        public bool AlarmManagerAlwaysOnTop { get; set; } = true;
        public bool CountdownManagerAlwaysOnTop { get; set; } = true;
        public bool WeatherSettingsAlwaysOnTop { get; set; } = true;
        public bool WorldClockSettingsAlwaysOnTop { get; set; } = true;
    }

    public static class SettingsService
    {
        private static readonly string _folder =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClockAlarmWidget");

        private static readonly string _path = Path.Combine(_folder, "settings.json");

        private static readonly JsonSerializerOptions _options = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = null,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static WidgetSettings Load()
        {
            try
            {
                if (File.Exists(_path))
                {
                    var json = File.ReadAllText(_path);
                    return JsonSerializer.Deserialize<WidgetSettings>(json, _options) ?? new WidgetSettings();
                }
            }
            catch { }
            return new WidgetSettings();
        }

        public static void Save(WidgetSettings settings)
        {
            try
            {
                Directory.CreateDirectory(_folder);
                File.WriteAllText(_path, JsonSerializer.Serialize(settings, _options));
            }
            catch { }
        }
    }
}