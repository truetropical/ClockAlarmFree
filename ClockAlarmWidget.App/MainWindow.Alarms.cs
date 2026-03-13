using System;
using System.Linq;
using System.Media;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ═════════════════════════════════════════════════════════════
        // Alarm fired
        // ═════════════════════════════════════════════════════════════
        private void OnAlarmFired(object? sender, AlarmFiredEventArgs e)
        {
            if (_snoozeUntil.HasValue && DateTime.Now >= _snoozeUntil.Value)
                _snoozeUntil = null;

            _activePopup?.Close();
            _activePopup = new AlarmPopup(e.Alarm, SnoozeAlarm);
            _activePopup.Closed += (s, _) =>
            {
                if (_activePopup == s)
                {
                    _activePopup = null;
                    if (_activePulse == PulseType.Alarm) StopPulse();
                }
            };
            _activePopup.Show();
            StartPulse(PulseType.Alarm);
            UpdateAlarmDisplay();
        }

        // ═════════════════════════════════════════════════════════════
        // Snooze
        // ═════════════════════════════════════════════════════════════
        private void SnoozeAlarm(AlarmModel alarm, int minutes)
        {
            var snoozeTime = DateTime.Now.AddMinutes(minutes);
            _snoozeUntil   = snoozeTime;
            if (_activePulse == PulseType.Alarm) StopPulse();
            _alarmService.Add(new AlarmModel
            {
                Label     = StripSnoozeSuffix(alarm.Label),
                Hour      = snoozeTime.Hour,
                Minute    = snoozeTime.Minute,
                Volume    = alarm.Volume,
                SoundFile = alarm.SoundFile,
                IsEnabled = true
            });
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
        // Alarm display (clock face strip)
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

            DateTime? soonest = null;
            foreach (var alarm in enabled)
            {
                DateTime candidate;
                if (alarm.IsOneShot)
                {
                    candidate = now.Date.Add(alarm.TimeOfDay);
                    if (candidate <= now) candidate = candidate.AddDays(1);
                }
                else
                {
                    candidate = DateTime.MaxValue;
                    for (int offset = 0; offset < 8; offset++)
                    {
                        var day = now.Date.AddDays(offset);
                        if (!alarm.DaysOfWeek[(int)day.DayOfWeek]) continue;
                        var t = day.Add(alarm.TimeOfDay);
                        if (t <= now) continue;
                        candidate = t;
                        break;
                    }
                    if (candidate == DateTime.MaxValue) continue;
                }
                if (soonest == null || candidate < soonest) soonest = candidate;
            }
            return soonest;
        }

        // ═════════════════════════════════════════════════════════════
        // Shared date / time format helpers
        // ═════════════════════════════════════════════════════════════
        internal string FormatAlarmTime(DateTime dt)
        {
            var datePart = FormatDateOnly(dt);
            var timePart = _is24Hour ? dt.ToString("HH:mm") : dt.ToString("h:mm tt");
            return $"{datePart}  {timePart}";
        }

        internal string FormatDateOnly(DateTime dt)
        {
            try   { return dt.ToString(_dateFormat); }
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
        // Context menu — Alarms
        // ═════════════════════════════════════════════════════════════
        private void MenuManageAlarms_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new AlarmManagerDialog(_alarmService) { Owner = this };
            dlg.ShowDialog();
            UpdateAlarmDisplay();
        }

        private void MenuStopAlarm_Click(object sender, RoutedEventArgs e)
        {
            _activePopup?.Close();
            _activePopup = null;
            _snoozeUntil = null;
            if (_activePulse == PulseType.Alarm) StopPulse();
            UpdateAlarmDisplay();
        }

        private void MenuTurnOffAllAlarms_Click(object sender, RoutedEventArgs e)
        {
            _settings.AllAlarmsDisabled = MenuTurnOffAllAlarms.IsChecked;
            _alarmService.AllDisabled   = MenuTurnOffAllAlarms.IsChecked;
            UpdateAlarmDisplay();
            SaveSettings();
        }
    }
}
