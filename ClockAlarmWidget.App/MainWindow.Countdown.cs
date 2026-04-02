using System;
using System.IO;
using System.Windows;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ── Active countdown alert audio ──────────────────────────────
        private WasapiOut?  _countdownAlertOut;
        private LoopStream? _countdownAlertLoop;

        // ═════════════════════════════════════════════════════════════
        // Countdown display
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
                CountdownTargetLabel.Text  = "Add events via Countdown Events Builder";
                return;
            }

            CountdownEventLabel.Text  = ev.Label;
            CountdownTargetLabel.Text = $"Event falls on {FormatDateOnly(ev.Target)}";

            if (ev.IsExpired)
            {
                CountdownTimerDisplay.Text = "00d 00h 00m 00s";
                return;
            }

            var ts = ev.Remaining;
            int days = (int)ts.TotalDays;
            CountdownTimerDisplay.Text = days > 0
                ? $"{days}d {ts.Hours:D2}h {ts.Minutes:D2}m {ts.Seconds:D2}s"
                : $"{ts.Hours:D2}h {ts.Minutes:D2}m {ts.Seconds:D2}s";
        }

        // ═════════════════════════════════════════════════════════════
        // Countdown fired — switch to Countdown panel, suspend auto-cycle
        // ═════════════════════════════════════════════════════════════
        private void OnCountdownFired(object? sender, CountdownFiredEventArgs e)
        {
            _activeCountdownNotification  = e.Event;
            _countdownNotificationFiredAt = DateTime.Now;

            // Switch to Countdown panel and hold it there
            _mode = WidgetMode.Countdown;
            ApplyModeVisibility();
            UpdateCountdownDisplay();

            // Prevent auto-cycle from switching away
            SuspendAutoCycleForAlert();

            StartPulse(PulseType.Countdown);
            PlayCountdownSound(e.Event.SoundFile);
            MenuStopCountdown.Visibility = Visibility.Visible;
        }

        // ── Play alert sound using NAudio (same engine as alarms) ─────
        private void PlayCountdownSound(string? soundFile)
        {
            StopCountdownSound();

            // Resolve sound file: use event's saved file if it exists,
            // otherwise fall through to the Windows Media fallback chain.
            string? path = null;

            if (!string.IsNullOrWhiteSpace(soundFile) && File.Exists(soundFile))
            {
                path = soundFile;
            }
            else
            {
                // Same fallback chain used by AlarmPopup
                var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string[] fallbacks =
                {
                    @"Media\Windows Alarm.wav",
                    @"Media\Alarm01.wav",
                    @"Media\Windows Notify.wav",
                    @"Media\Windows Exclamation.wav",
                    @"Media\Windows Ding.wav"
                };
                foreach (var candidate in fallbacks)
                {
                    var full = Path.Combine(winDir, candidate);
                    if (File.Exists(full)) { path = full; break; }
                }
            }

            if (path == null) return;

            try
            {
                var reader          = new AudioFileReader(path) { Volume = 0.85f };
                _countdownAlertLoop = new LoopStream(reader);
                _countdownAlertOut  = new WasapiOut(AudioClientShareMode.Shared, 200);
                _countdownAlertOut.Init(_countdownAlertLoop);
                _countdownAlertOut.Play();
            }
            catch { }
        }

        private void StopCountdownSound()
        {
            try
            {
                _countdownAlertOut?.Stop();
                _countdownAlertOut?.Dispose();
                _countdownAlertOut = null;
                _countdownAlertLoop?.Dispose();
                _countdownAlertLoop = null;
            }
            catch { }
        }

        // ═════════════════════════════════════════════════════════════
        // Auto-clear after timeout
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

            StopCountdownSound();
            if (_activePulse == PulseType.Countdown) StopPulse();
            if (_mode == WidgetMode.Countdown) UpdateCountdownDisplay();

            // Resume cycling now the event is dismissed
            ResumeAutoCycleAfterAlert();
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu
        // ═════════════════════════════════════════════════════════════
        private void MenuCountdownEvents_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new CountdownManagerDialog(_countdownService, _dateFormat) { Owner = this };
            dlg.ShowDialog();
            if (_mode == WidgetMode.Countdown) UpdateCountdownDisplay();
        }

        private void MenuStopCountdown_Click(object sender, RoutedEventArgs e)
            => DismissCountdownNotification();
    }
}
