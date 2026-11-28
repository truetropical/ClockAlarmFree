using System;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ── Floating World Clock panel (Pro) ──────────────────────────

        // ═════════════════════════════════════════════════════════════
        // World Clock — timezone loading
        // ═════════════════════════════════════════════════════════════
        internal void LoadWorldClockTimezones()
        {
            _homeTz   = TryGetTimezone(_settings.HomeTimezone);
            _secondTz = TryGetTimezone(_settings.SecondTimezone);
        }

        private static TimeZoneInfo? TryGetTimezone(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            try   { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch { return null; }
        }

        private static string FormatUtcOffset(TimeZoneInfo tz)
        {
            var offset = tz.GetUtcOffset(DateTime.Now);
            var sign   = offset.TotalMinutes >= 0 ? "+" : "-";
            var abs    = offset.Duration();
            return abs.Minutes == 0
                ? $"UTC{sign}{(int)abs.TotalHours}"
                : $"UTC{sign}{(int)abs.TotalHours}:{abs.Minutes:D2}";
        }

        // ═════════════════════════════════════════════════════════════
        // World Clock — widget display update
        // ═════════════════════════════════════════════════════════════
        internal void UpdateWorldClockDisplay()
        {
            var utcNow = DateTime.UtcNow;

            if (_homeTz != null)
            {
                var t = TimeZoneInfo.ConvertTimeFromUtc(utcNow, _homeTz);
                WcHomeCityLabel.Text   = _settings.HomeCity;
                WcHomeTimeDisplay.Text = _is24Hour
                    ? t.ToString("HH:mm:ss")
                    : t.ToString("hh:mm:ss tt");
                WcHomeDateDisplay.Text = FormatDateOnly(t);
                WcHomeOffsetLabel.Text = FormatUtcOffset(_homeTz);
            }
            else
            {
                WcHomeCityLabel.Text   = "Home";
                WcHomeTimeDisplay.Text = "--:--:--";
                WcHomeDateDisplay.Text = "";
                WcHomeOffsetLabel.Text = "";
            }

            if (_secondTz != null)
            {
                var t = TimeZoneInfo.ConvertTimeFromUtc(utcNow, _secondTz);
                WcSecondCityLabel.Text   = _settings.SecondCity;
                WcSecondTimeDisplay.Text = _is24Hour
                    ? t.ToString("HH:mm:ss")
                    : t.ToString("hh:mm:ss tt");
                WcSecondDateDisplay.Text = FormatDateOnly(t);
                WcSecondOffsetLabel.Text = FormatUtcOffset(_secondTz);
            }
            else
            {
                WcSecondCityLabel.Text   = "City 2";
                WcSecondTimeDisplay.Text = "--:--:--";
                WcSecondDateDisplay.Text = "";
                WcSecondOffsetLabel.Text = "";
            }
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu — "World Clock (Pro)" — launch floating panel
        // ═════════════════════════════════════════════════════════════
        // ═════════════════════════════════════════════════════════════
        // Context menu — World Clock Settings dialog
        // ═════════════════════════════════════════════════════════════
        private void MenuWorldClockSettings_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new WorldClockSettingsDialog(
                _settings.HomeCity,
                _settings.HomeTimezone,
                _settings.SecondCity,
                _settings.SecondTimezone
                )
            { Owner = this };

            if (dlg.ShowDialog() == true)
            {
                _settings.HomeCity          = dlg.ResultHomeCity;
                _settings.HomeTimezone      = dlg.ResultHomeTimezone;
                _settings.SecondCity        = dlg.ResultSecondCity;
                _settings.SecondTimezone    = dlg.ResultSecondTimezone;
                _settings.WorldClockEnabled =
                    !string.IsNullOrWhiteSpace(dlg.ResultHomeTimezone) &&
                    !string.IsNullOrWhiteSpace(dlg.ResultSecondTimezone);

                SaveSettings();
                LoadWorldClockTimezones();
                if (_mode == WidgetMode.WorldClock) UpdateWorldClockDisplay();

            }
        }
    }
}
