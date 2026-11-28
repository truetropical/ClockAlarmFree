using System;
using System.Windows;
using System.Windows.Threading;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        private bool _autoCycleSuspendedByAlert = false;

        internal void SuspendAutoCycleForAlert()
        {
            if (_autoCycleTimer != null && _autoCycleTimer.IsEnabled)
            {
                _autoCycleSuspendedByAlert = true;
                StopAutoCycle();
            }
        }

        internal void ResumeAutoCycleAfterAlert()
        {
            if (!_autoCycleSuspendedByAlert) return;
            _autoCycleSuspendedByAlert = false;

            var savedMode = (AutoCycleMode)_settings.AutoCycleMode;
            if (savedMode != AutoCycleMode.Off)
                StartAutoCycle(savedMode);
        }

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
            if (MenuAutoCycleOff != null) MenuAutoCycleOff.IsChecked = mode == AutoCycleMode.Off;
            if (MenuAutoCycle5Min != null) MenuAutoCycle5Min.IsChecked = mode == AutoCycleMode.FiveMin;
        }

        internal void StartAutoCycle(AutoCycleMode mode)
        {
            int seconds = 300;

            _autoCycleTimer = new DispatcherTimer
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

        private void AdvanceCycleMode()
        {
            var worldClockAvailable = _settings.WorldClockEnabled && _homeTz != null && _secondTz != null;
            var countdownAvailable = _countdownService.NextEvent() != null || _activeCountdownNotification != null;

            _mode = _mode switch
            {
                WidgetMode.Clock when worldClockAvailable => WidgetMode.WorldClock,
                WidgetMode.Clock when countdownAvailable => WidgetMode.Countdown,
                WidgetMode.Clock => WidgetMode.Clock,
                WidgetMode.WorldClock when countdownAvailable => WidgetMode.Countdown,
                WidgetMode.WorldClock => WidgetMode.Clock,
                WidgetMode.Countdown => WidgetMode.Clock,
                _ => WidgetMode.Clock
            };

            ApplyModeVisibility();
            if (_mode == WidgetMode.WorldClock) UpdateWorldClockDisplay();
            if (_mode == WidgetMode.Countdown) UpdateCountdownDisplay();
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu
        // ═════════════════════════════════════════════════════════════
        private void MenuAutoCycleOff_Click(object sender, RoutedEventArgs e)
        {
            ApplyAutoCycleMode(AutoCycleMode.Off);
            SaveSettings();
        }

        private void MenuAutoCycle5Min_Click(object sender, RoutedEventArgs e)
        {
            ApplyAutoCycleMode(AutoCycleMode.FiveMin);
            SaveSettings();
        }

    }
}
