using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClockAlarmWidget.App
{
    // ── Date format mode enum ─────────────────────────────────────────────────
    public enum DateFormatMode
    {
        Long    = 0,   // dddd, d MMMM yyyy
        Short   = 1,   // ddd, d MMM yyyy
        LongUS  = 2,   // dddd, MMMM d, yyyy
        ShortUS = 3,   // ddd, MMM d, yyyy
        Custom  = 4    // Pro — user-defined format string
    }

    // ── Settings model ────────────────────────────────────────────────────────
    public class WidgetSettings
    {
        // Window geometry
        public double WindowLeft    { get; set; } = -1;
        public double WindowTop     { get; set; } = -1;
        public double WindowWidth   { get; set; } = 380;

        // Clock
        public bool   Is24Hour      { get; set; } = true;

        /// <summary>
        /// Kept for backwards compatibility. New code should read
        /// DateFormatMode + CustomDateFormat instead.
        /// </summary>
        public string DateFormat    { get; set; } = "dddd, d MMMM yyyy";

        /// <summary>Which of the 5 date format options is active.</summary>
        public DateFormatMode DateFormatMode { get; set; } = DateFormatMode.Long;

        /// <summary>
        /// The user-supplied format string when DateFormatMode == Custom.
        /// Persisted so it survives restarts.
        /// </summary>
        public string CustomDateFormat { get; set; } = "";

        // Window behaviour
        public bool   AlwaysOnTop       { get; set; } = false;
        public bool   StartWithWindows  { get; set; } = false;

        // Alarms
        public bool   AllAlarmsDisabled { get; set; } = false;

        // Theme
        public string Theme             { get; set; } = "dark";
        public string CustomBg          { get; set; } = "#1e1e1e";
        public string CustomText        { get; set; } = "#FFFFFF";
        public double BgOpacity         { get; set; } = 0.90;
        public double TextOpacity       { get; set; } = 1.0;

        // Weather
        public bool   WeatherEnabled    { get; set; } = false;
        public string WeatherApiKey     { get; set; } = "";
        public string WeatherLocation   { get; set; } = "";
        public bool   WeatherUseCelsius { get; set; } = true;

        // World Clock
        public bool   WorldClockEnabled { get; set; } = false;
        public string HomeCity          { get; set; } = "";
        public string HomeTimezone      { get; set; } = "";
        public string SecondCity        { get; set; } = "";
        public string SecondTimezone    { get; set; } = "";

        // Auto-cycle
        // 0 = Off, 1 = FiveMin, 2 = Custom  (maps to AutoCycleMode enum)
        public int    AutoCycleMode            { get; set; } = 0;
        public int    AutoCycleIntervalSeconds { get; set; } = 300;

        // ── Pro licence — LIFETIME, never reverted ────────────────────
        /// <summary>
        /// Set to true the first time IsPro is confirmed.
        /// Never written back to false — this is how lifetime Pro is
        /// preserved even if the Store/licence call fails in future.
        /// </summary>
        public bool HasEverBeenPro { get; set; } = false;
    }

    // ── Persistence service ───────────────────────────────────────────────────
    public static class SettingsService
    {
        private static readonly string _folder =
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ClockAlarmWidget");

        private static readonly string _path =
            Path.Combine(_folder, "settings.json");

        private static readonly JsonSerializerOptions _options = new()
        {
            WriteIndented        = true,
            PropertyNamingPolicy = null,          // keep PascalCase
            DefaultIgnoreCondition =
                JsonIgnoreCondition.WhenWritingNull
        };

        public static WidgetSettings Load()
        {
            try
            {
                if (File.Exists(_path))
                {
                    var json     = File.ReadAllText(_path);
                    var settings = JsonSerializer.Deserialize<WidgetSettings>(json, _options)
                                   ?? new WidgetSettings();

                    // ── Lifetime Pro: if the file says HasEverBeenPro, honour it
                    //    permanently regardless of what LicenceService currently says.
                    if (settings.HasEverBeenPro)
                        LicenceService.GrantLifetimePro();

                    return settings;
                }
            }
            catch { /* corrupt file — fall through to defaults */ }

            return new WidgetSettings();
        }

        public static void Save(WidgetSettings settings)
        {
            try
            {
                // Seal the Pro flag before writing — can only go true, never false.
                if (LicenceService.IsPro)
                    settings.HasEverBeenPro = true;

                Directory.CreateDirectory(_folder);
                var json = JsonSerializer.Serialize(settings, _options);
                File.WriteAllText(_path, json);
            }
            catch { }
        }
    }
}
