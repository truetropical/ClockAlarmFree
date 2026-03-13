using System;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ═════════════════════════════════════════════════════════════
        // Auto-cycle — apply mode
        // ═════════════════════════════════════════════════════════════
        private void ApplyAutoCycleMode(AutoCycleMode mode)
        {
            _settings.AutoCycleMode = (int)mode;
            SyncAutoCycleMenuChecks(mode);
            StopAutoCycle();
            if (mode != AutoCycleMode.Off)
                StartAutoCycle(mode);
        }

        internal void SyncAutoCycleMenuChecks(AutoCycleMode mode)
        {
            MenuAutoCycle5Min.IsChecked   = mode == AutoCycleMode.FiveMin;
            MenuAutoCycleCustom.IsChecked = mode == AutoCycleMode.Custom;
        }

        // ═════════════════════════════════════════════════════════════
        // Auto-cycle — start / stop
        // ═════════════════════════════════════════════════════════════
        internal void StartAutoCycle(AutoCycleMode mode)
        {
            int seconds = mode == AutoCycleMode.Custom
                ? _settings.AutoCycleIntervalSeconds
                : 300;

            _autoCycleTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(seconds)
            };
            _autoCycleTimer.Tick += (s, e) => AdvanceCycleMode();
            _autoCycleTimer.Start();
        }

        internal void StopAutoCycle()
        {
            _autoCycleTimer?.Stop();
            _autoCycleTimer = null;
        }

        // ═════════════════════════════════════════════════════════════
        // Auto-cycle — advance to next available mode
        // ═════════════════════════════════════════════════════════════
        private void AdvanceCycleMode()
        {
            var weatherAvailable    = _settings.WeatherEnabled &&
                !string.IsNullOrWhiteSpace(_settings.WeatherApiKey);
            var worldClockAvailable = _settings.WorldClockEnabled &&
                _homeTz != null && _secondTz != null;
            var countdownAvailable  = _countdownService.NextEvent() != null
                                   || _activeCountdownNotification != null;

            _mode = _mode switch
            {
                WidgetMode.Clock      when weatherAvailable    => WidgetMode.Weather,
                WidgetMode.Clock      when worldClockAvailable => WidgetMode.WorldClock,
                WidgetMode.Clock      when countdownAvailable  => WidgetMode.Countdown,
                WidgetMode.Clock                               => WidgetMode.Clock,
                WidgetMode.Weather    when worldClockAvailable => WidgetMode.WorldClock,
                WidgetMode.Weather    when countdownAvailable  => WidgetMode.Countdown,
                WidgetMode.Weather                             => WidgetMode.Clock,
                WidgetMode.WorldClock when countdownAvailable  => WidgetMode.Countdown,
                WidgetMode.WorldClock                          => WidgetMode.Clock,
                WidgetMode.Countdown                           => WidgetMode.Clock,
                _                                              => WidgetMode.Clock
            };

            ApplyModeVisibility();
            if (_mode == WidgetMode.Weather)    UpdateWeatherDisplay();
            if (_mode == WidgetMode.WorldClock) UpdateWorldClockDisplay();
            if (_mode == WidgetMode.Countdown)  UpdateCountdownDisplay();
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu — Auto-cycle
        // ═════════════════════════════════════════════════════════════
        private void MenuAutoCycle5Min_Click(object sender, RoutedEventArgs e)
        {
            var newMode = MenuAutoCycle5Min.IsChecked
                ? AutoCycleMode.FiveMin
                : AutoCycleMode.Off;
            ApplyAutoCycleMode(newMode);
            SaveSettings();
        }

        private void MenuAutoCycleCustom_Click(object sender, RoutedEventArgs e)
        {
            if (!MenuAutoCycleCustom.IsChecked)
            {
                ApplyAutoCycleMode(AutoCycleMode.Off);
                SaveSettings();
                return;
            }

            var dlg = new AutoCycleIntervalDialog(_settings.AutoCycleIntervalSeconds)
                { Owner = this };

            if (dlg.ShowDialog() == true)
            {
                _settings.AutoCycleIntervalSeconds = dlg.ResultSeconds;
                ApplyAutoCycleMode(AutoCycleMode.Custom);
                SaveSettings();
            }
            else
            {
                MenuAutoCycleCustom.IsChecked = false;
                SyncAutoCycleMenuChecks((AutoCycleMode)_settings.AutoCycleMode);
            }
        }
    }
}
