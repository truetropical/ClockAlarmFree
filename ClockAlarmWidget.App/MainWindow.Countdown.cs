using System;
using System.Media;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ═════════════════════════════════════════════════════════════
        // Countdown — display
        // ═════════════════════════════════════════════════════════════
        internal void UpdateCountdownDisplay()
        {
            if (_activeCountdownNotification != null)
            {
                CountdownEventLabel.Text   = $"🎉  {_activeCountdownNotification.Label}  —  time's up!";
                CountdownTimerDisplay.Text = "00d 00h 00m 00s";
                CountdownTargetLabel.Text  = "Right-click → Stop Countdown Notification to dismiss";
                return;
            }

            var ev = _countdownService.NextEvent();

            if (ev == null)
            {
                CountdownEventLabel.Text   = "No events set";
                CountdownTimerDisplay.Text = "--  --  --  --";
                CountdownTargetLabel.Text  = "Add events via Countdown Events in the menu";
                return;
            }

            CountdownEventLabel.Text  = ev.Label;
            CountdownTargetLabel.Text = $"Event falls on {FormatDateOnly(ev.Target)}";

            if (ev.IsExpired)
            {
                CountdownTimerDisplay.Text = "00d 00h 00m 00s";
                return;
            }

            var ts      = ev.Remaining;
            int days    = (int)ts.TotalDays;
            int hours   = ts.Hours;
            int minutes = ts.Minutes;
            int seconds = ts.Seconds;

            CountdownTimerDisplay.Text = days > 0
                ? $"{days}d {hours:D2}h {minutes:D2}m {seconds:D2}s"
                : $"{hours:D2}h {minutes:D2}m {seconds:D2}s";
        }

        // ═════════════════════════════════════════════════════════════
        // Countdown — fired
        // ═════════════════════════════════════════════════════════════
        private void OnCountdownFired(object? sender, CountdownFiredEventArgs e)
        {
            _activeCountdownNotification  = e.Event;
            _countdownNotificationFiredAt = DateTime.Now;

            _mode = WidgetMode.Countdown;
            ApplyModeVisibility();
            UpdateCountdownDisplay();

            StartPulse(PulseType.Countdown);
            PlayCountdownSound(e.Event.SoundFile);
            MenuStopCountdown.Visibility = Visibility.Visible;
        }

        private static void PlayCountdownSound(string? soundFile)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(soundFile) &&
                    System.IO.File.Exists(soundFile))
                {
                    using var player = new SoundPlayer(soundFile);
                    player.Play();
                }
                else
                {
                    SystemSounds.Exclamation.Play();
                }
            }
            catch { SystemSounds.Exclamation.Play(); }
        }

        // ═════════════════════════════════════════════════════════════
        // Countdown — auto-clear after timeout
        // ═════════════════════════════════════════════════════════════
        private void CheckCountdownAutoClear()
        {
            if (_activeCountdownNotification == null ||
                _countdownNotificationFiredAt == null) return;

            var elapsed = (DateTime.Now - _countdownNotificationFiredAt.Value).TotalSeconds;
            if (elapsed >= CountdownAutoClearSeconds)
                DismissCountdownNotification();
        }

        private void DismissCountdownNotification()
        {
            if (_activeCountdownNotification != null)
                _countdownService.AcknowledgeFired(_activeCountdownNotification.Id);

            _activeCountdownNotification  = null;
            _countdownNotificationFiredAt = null;
            MenuStopCountdown.Visibility  = Visibility.Collapsed;

            if (_activePulse == PulseType.Countdown) StopPulse();
            if (_mode == WidgetMode.Countdown) UpdateCountdownDisplay();
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu — Countdown Events / Stop Notification
        // ═════════════════════════════════════════════════════════════
        private void MenuCountdownEvents_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new CountdownManagerDialog(_countdownService, _dateFormat)
                { Owner = this };
            dlg.ShowDialog();
            if (_mode == WidgetMode.Countdown) UpdateCountdownDisplay();
        }

        private void MenuStopCountdown_Click(object sender, RoutedEventArgs e)
            => DismissCountdownNotification();
    }
}
