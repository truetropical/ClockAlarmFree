using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Animation;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace ClockAlarmWidget.App
{
    public partial class AlarmPopup : Window
    {
        private readonly AlarmModel _alarm;
        private readonly Action<AlarmModel, int> _snoozeCallback;
        private WasapiOut? _wasapiOut;
        private LoopStream? _loopStream;
        private bool _handled;

        // Fallback search order if alarm has no saved sound
        private static readonly string[] _fallbacks =
        {
            @"Media\Windows Alarm.wav",
            @"Media\Alarm01.wav",
            @"Media\Windows Notify.wav",
        };

        public AlarmPopup(AlarmModel alarm, Action<AlarmModel, int> snoozeCallback)
        {
            _alarm = alarm;
            _snoozeCallback = snoozeCallback;

            InitializeComponent();

            TimeLabel.Text = $"{alarm.Hour:D2}:{alarm.Minute:D2}";
            NameLabel.Text = StripSnoozeSuffix(alarm.Label);

            var screen = SystemParameters.WorkArea;
            Left = screen.Right - Width - 16;
            Top  = screen.Bottom - Height - 16;

            Loaded += (s, e) => { StartPulse(); PlaySound(); };
        }

        private static string StripSnoozeSuffix(string label)
        {
            const string suffix = " (snooze)";
            while (label.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                label = label[..^suffix.Length];
            return label;
        }

        // ── Resolve sound file ────────────────────────────────────────
        private string? ResolveSoundFile()
        {
            // Use alarm's saved sound if it exists
            if (!string.IsNullOrEmpty(_alarm.SoundFile) && File.Exists(_alarm.SoundFile))
                return _alarm.SoundFile;

            // Fall back to defaults
            var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            foreach (var candidate in _fallbacks)
            {
                var path = Path.Combine(winDir, candidate);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        // ── Pulse ─────────────────────────────────────────────────────
        private void StartPulse()
        {
            var sb = (Storyboard)FindResource("PulseStoryboard");
            sb.Begin();
        }

        private void StopPulse()
        {
            try { ((Storyboard)FindResource("PulseStoryboard")).Stop(); } catch { }
        }

        // ── Sound — WasapiOut shared mode ─────────────────────────────
        private void PlaySound()
        {
            try
            {
                var soundFile = ResolveSoundFile();
                if (soundFile == null) return;

                float gain = (float)Math.Clamp(_alarm.Volume, 0.0, 1.0);
                var reader  = new AudioFileReader(soundFile) { Volume = gain };
                _loopStream = new LoopStream(reader);

                _wasapiOut = new WasapiOut(AudioClientShareMode.Shared, 200);
                _wasapiOut.Init(_loopStream);
                _wasapiOut.Play();
            }
            catch { }
        }

        private void StopSound()
        {
            try
            {
                _wasapiOut?.Stop();
                _wasapiOut?.Dispose();
                _wasapiOut = null;
                _loopStream?.Dispose();
                _loopStream = null;
            }
            catch { }
        }

        // ── Buttons ───────────────────────────────────────────────────
        private void Snooze_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button btn) return;
            if (!int.TryParse(btn.Tag?.ToString(), out int minutes)) minutes = 5;
            _handled = true;
            StopPulse();
            StopSound();
            _snoozeCallback(_alarm, minutes);
            Close();
        }

        private void Dismiss_Click(object sender, RoutedEventArgs e)
        {
            _handled = true;
            StopPulse();
            StopSound();
            Close();
        }

        private void Window_Closing(object sender,
            System.ComponentModel.CancelEventArgs e)
        {
            if (!_handled) { StopPulse(); StopSound(); }
        }
    }

    // ── Looping WaveStream ────────────────────────────────────────────
    public class LoopStream : WaveStream
    {
        private readonly WaveStream _source;

        public LoopStream(WaveStream source) => _source = source;

        public override WaveFormat WaveFormat => _source.WaveFormat;
        public override long Length => _source.Length;
        public override long Position
        {
            get => _source.Position;
            set => _source.Position = value;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int totalRead = 0;
            while (totalRead < count)
            {
                int read = _source.Read(buffer, offset + totalRead, count - totalRead);
                if (read == 0)
                    _source.Position = 0;
                else
                    totalRead += read;
            }
            return totalRead;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _source.Dispose();
            base.Dispose(disposing);
        }
    }
}
