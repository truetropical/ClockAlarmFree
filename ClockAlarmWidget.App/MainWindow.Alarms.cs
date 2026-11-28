using System;
using System.Linq;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ═════════════════════════════════════════════════════════════
        // Alarm fired — switch to Clock panel, suspend auto-cycle,
        //               show "Stop Alarm" menu item
        // ═════════════════════════════════════════════════════════════
        private void OnAlarmFired(object? sender, AlarmFiredEventArgs e)
        {
            if (_snoozeUntil.HasValue && DateTime.Now >= _snoozeUntil.Value)
                _snoozeUntil = null;

            // Always show the Clock panel (alarm strip lives there)
            _mode = WidgetMode.Clock;
            ApplyModeVisibility();

            // Lock the widget on Clock until the alarm is handled
            SuspendAutoCycleForAlert();

            _activePopup?.Close();
            _activePopup = new AlarmPopup(e.Alarm, SnoozeAlarm);
            _activePopup.Closed += (s, _) =>
            {
                if (_activePopup == s)
                {
                    _activePopup = null;
                    if (_activePulse == PulseType.Alarm) StopPulse();

                    // Hide "Stop Alarm" once the popup is gone
                    MenuStopAlarm.Visibility = Visibility.Collapsed;
                    ResumeAutoCycleAfterAlert();
                }
            };
            _activePopup.Show();

            // Show "Stop Alarm" while alarm is active
            MenuStopAlarm.Visibility = Visibility.Visible;

            StartPulse(PulseType.Alarm);
            UpdateAlarmDisplay();
        }

        // ═════════════════════════════════════════════════════════════
        // Snooze — schedule next fire, hide "Stop Alarm", resume cycle
        // ═════════════════════════════════════════════════════════════
        private void SnoozeAlarm(AlarmModel alarm, int minutes)
        {
            var snoozeTime = DateTime.Now.AddMinutes(minutes);
            _snoozeUntil = snoozeTime;
            if (_activePulse == PulseType.Alarm) StopPulse();

            _alarmService.Add(new AlarmModel
            {
                Label = StripSnoozeSuffix(alarm.Label) + " (snooze)",
                Hour = snoozeTime.Hour,
                Minute = snoozeTime.Minute,
                Volume = alarm.Volume,
                SoundFile = alarm.SoundFile,
                RepeatMode = AlarmRepeatMode.Once,
                IsEnabled = true
            }, bypassCap: true);

            MenuStopAlarm.Visibility = Visibility.Collapsed;
            ResumeAutoCycleAfterAlert();
            UpdateAlarmDisplay();
        }

        private static string StripSnoozeSuffix(string label)
        {
            const string suffix = " (snooze)";
            while (label.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                label = label[..^suffix.Length];
            return label;
        }

        // ═════════════════════════════════════════════════════════════
        // Alarm display strip (clock face)
        // ═════════════════════════════════════════════════════════════
        internal void UpdateAlarmDisplay()
        {
            var now = DateTime.Now;

            if (_alarmService.AllDisabled)
            {
                AlarmDisplay.Text = "⏰ Alarms off";
                return;
            }

            if (_snoozeUntil.HasValue)
            {
                var remaining = _snoozeUntil.Value - now;
                if (remaining.TotalSeconds > 0)
                {
                    AlarmDisplay.Text =
                        $"⏰ Snoozed until {FormatAlarmTime(_snoozeUntil.Value)}  " +
                        $"in {FormatCountdown(remaining)}";
                    return;
                }
                _snoozeUntil = null;
            }

            var next = GetNextAlarmTime(now);
            AlarmDisplay.Text = next == null
                ? "No alarms set"
                : $"⏰ Next alarm at {FormatAlarmTime(next.Value)}  " +
                  $"in {FormatCountdown(next.Value - now)}";
        }

        private DateTime? GetNextAlarmTime(DateTime now)
        {
            var enabled = _alarmService.Alarms.Where(a => a.IsEnabled).ToList();
            if (enabled.Count == 0) return null;

            return enabled.Select(a => a.GetNextOccurrence(now))
                          .Where(dt => dt.HasValue)
                          .Min();
        }

        // ═════════════════════════════════════════════════════════════
        // Shared time / date format helpers
        // ═════════════════════════════════════════════════════════════
        internal string FormatAlarmTime(DateTime dt)
        {
            var timePart = _is24Hour ? dt.ToString("HH:mm") : dt.ToString("h:mm tt");
            return $"{FormatDateOnly(dt)}  {timePart}";
        }

        internal string FormatDateOnly(DateTime dt)
        {
            try { return dt.ToString(_dateFormat); }
            catch { return dt.ToString("ddd, d MMM yyyy"); }
        }

        internal static string FormatCountdown(TimeSpan ts)
        {
            int s = (int)Math.Ceiling(ts.TotalSeconds);
            if (s <= 0) return "now";
            if (s < 60) return $"{s}s";
            int m = (int)Math.Ceiling(ts.TotalMinutes);
            if (m < 60) return $"{m}m";
            int h = m / 60; int rm = m % 60;
            return rm == 0 ? $"{h}h" : $"{h}h {rm}m";
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu
        // ═════════════════════════════════════════════════════════════
        private void MenuManageAlarms_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new AlarmManagerDialog(_alarmService) { Owner = this };
            dlg.ShowDialog();
            UpdateAlarmDisplay();
        }

        private void MenuStopAlarm_Click(object sender, RoutedEventArgs e)
        {
            // Dismiss alarm popup if active
            _activePopup?.Close();
            _activePopup = null;
            _snoozeUntil = null;
            if (_activePulse == PulseType.Alarm) StopPulse();

            MenuStopAlarm.Visibility = Visibility.Collapsed;

            // Also dismiss countdown notification if active
            if (_activeCountdownNotification != null)
            {
                DismissCountdownNotification();
            }
            else
            {
                ResumeAutoCycleAfterAlert();
            }

            UpdateAlarmDisplay();
        }

        private void MenuTurnOffAllAlarms_Click(object sender, RoutedEventArgs e)
        {
            _settings.AllAlarmsDisabled = MenuTurnOffAllAlarms.IsChecked;
            _alarmService.AllDisabled = MenuTurnOffAllAlarms.IsChecked;
            UpdateAlarmDisplay();
            SaveSettings();
        }
    }
}
