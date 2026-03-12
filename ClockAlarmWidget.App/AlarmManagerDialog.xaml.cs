using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NAudio.Wave;
using NAudio.CoreAudioApi;

namespace ClockAlarmWidget.App
{
    // ── Sound entry for ComboBox ──────────────────────────────────────
    public class SoundEntry
    {
        public string DisplayName { get; set; } = "";
        public string FilePath { get; set; } = "";
    }

    // ── ViewModel ────────────────────────────────────────────────────
    public class AlarmViewModel
    {
        public Guid Id { get; set; }
        public bool IsEnabled { get; set; }
        public string TimeLabel { get; set; } = "";
        public string Label { get; set; } = "";
        public string DaysLabel { get; set; } = "";

        public static AlarmViewModel From(AlarmModel m)
        {
            string[] names = { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };
            var days = m.IsOneShot
                ? "One-time"
                : string.Join(" ", Enumerable.Range(0, 7)
                    .Where(i => m.DaysOfWeek[i])
                    .Select(i => names[i]));

            return new AlarmViewModel
            {
                Id = m.Id,
                IsEnabled = m.IsEnabled,
                TimeLabel = $"{m.Hour:D2}:{m.Minute:D2}",
                Label = m.Label,
                DaysLabel = days
            };
        }
    }

    public partial class AlarmManagerDialog : Window
    {
        private readonly AlarmService _service;
        private Guid? _editingId;

        private int _hour = 7;
        private int _minute = 0;

        // ── Sound list ────────────────────────────────────────────────
        private List<SoundEntry> _sounds = new();

        // ── Preview player ────────────────────────────────────────────
        private WasapiOut? _previewOut;
        private LoopStream? _previewLoop;

        public AlarmManagerDialog(AlarmService service)
        {
            _service = service;
            InitializeComponent();
            LoadSounds();
            RefreshList();
            Closed += (s, e) => StopPreview();
        }

        // ════════════════════════════════════════════════════════════════
        // Sound list — scan Windows\Media for all .wav files
        // ════════════════════════════════════════════════════════════════
        private void LoadSounds()
        {
            var mediaDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");

            // Preferred sounds first, then everything else alphabetically
            var preferred = new[]
            {
                "Windows Alarm.wav", "Alarm01.wav", "Alarm02.wav", "Alarm03.wav",
                "Alarm04.wav", "Alarm05.wav", "Alarm06.wav", "Alarm07.wav",
                "Alarm08.wav", "Alarm09.wav", "Alarm10.wav",
                "Windows Notify.wav", "Windows Ding.wav", "Windows Exclamation.wav"
            };

            var found = new List<SoundEntry>();

            // Add preferred in order if they exist
            foreach (var name in preferred)
            {
                var path = Path.Combine(mediaDir, name);
                if (File.Exists(path))
                    found.Add(new SoundEntry
                    {
                        DisplayName = Path.GetFileNameWithoutExtension(name),
                        FilePath = path
                    });
            }

            // Add remaining .wav files not already listed
            if (Directory.Exists(mediaDir))
            {
                var others = Directory.GetFiles(mediaDir, "*.wav")
                    .OrderBy(f => f)
                    .Where(f => !found.Any(s => s.FilePath.Equals(f, StringComparison.OrdinalIgnoreCase)));

                foreach (var f in others)
                    found.Add(new SoundEntry
                    {
                        DisplayName = Path.GetFileNameWithoutExtension(f),
                        FilePath = f
                    });
            }

            _sounds = found;
            SoundCombo.ItemsSource = _sounds;
            if (_sounds.Count > 0)
                SoundCombo.SelectedIndex = 0;
        }

        private void SelectSound(string? filePath)
        {
            if (filePath == null)
            {
                SoundCombo.SelectedIndex = 0;
                return;
            }
            var entry = _sounds.FirstOrDefault(s =>
                s.FilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase));
            SoundCombo.SelectedItem = entry ?? (_sounds.Count > 0 ? _sounds[0] : null);
        }

        private string? SelectedSoundPath =>
            (SoundCombo.SelectedItem as SoundEntry)?.FilePath;

        // ════════════════════════════════════════════════════════════════
        // Preview
        // ════════════════════════════════════════════════════════════════
        private void SoundCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Auto-preview on selection change if already previewing
            if (_previewOut != null)
                StartPreview();
        }

        private void PreviewSound_Click(object sender, RoutedEventArgs e)
            => StartPreview();

        private void StopPreview_Click(object sender, RoutedEventArgs e)
            => StopPreview();

        private void StartPreview()
        {
            StopPreview();
            var path = SelectedSoundPath;
            if (path == null || !File.Exists(path)) return;

            try
            {
                float gain = (float)(VolumeSlider.Value / 100.0);
                var reader = new AudioFileReader(path) { Volume = gain };
                _previewLoop = new LoopStream(reader);
                _previewOut = new WasapiOut(AudioClientShareMode.Shared, 200);
                _previewOut.Init(_previewLoop);
                _previewOut.Play();
            }
            catch { }
        }

        private void StopPreview()
        {
            try
            {
                _previewOut?.Stop();
                _previewOut?.Dispose();
                _previewOut = null;
                _previewLoop?.Dispose();
                _previewLoop = null;
            }
            catch { }
        }

        // ════════════════════════════════════════════════════════════════
        // List
        // ════════════════════════════════════════════════════════════════
        private void RefreshList()
        {
            AlarmList.ItemsSource = _service.Alarms
                .Select(AlarmViewModel.From)
                .ToList();
        }

        private void AlarmEnabled_Changed(object sender, RoutedEventArgs e)
        {
            if (sender is not CheckBox cb) return;
            if (cb.DataContext is not AlarmViewModel vm) return;
            var alarm = _service.Alarms.FirstOrDefault(a => a.Id == vm.Id);
            if (alarm == null) return;
            alarm.IsEnabled = cb.IsChecked == true;
            _service.Save();
        }

        private void DeleteAlarm_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            if (btn.Tag is not Guid id) return;
            _service.Remove(id);
            if (_editingId == id) CloseEditPanel();
            RefreshList();
        }

        private void EditAlarm_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            if (btn.Tag is not Guid id) return;
            var alarm = _service.Alarms.FirstOrDefault(a => a.Id == id);
            if (alarm == null) return;

            _editingId = alarm.Id;
            EditPanelTitle.Text = "Edit Alarm";
            SetSpinners(alarm.Hour, alarm.Minute);
            LabelBox.Text = alarm.Label;
            ChkSun.IsChecked = alarm.DaysOfWeek[0];
            ChkMon.IsChecked = alarm.DaysOfWeek[1];
            ChkTue.IsChecked = alarm.DaysOfWeek[2];
            ChkWed.IsChecked = alarm.DaysOfWeek[3];
            ChkThu.IsChecked = alarm.DaysOfWeek[4];
            ChkFri.IsChecked = alarm.DaysOfWeek[5];
            ChkSat.IsChecked = alarm.DaysOfWeek[6];
            SelectSound(alarm.SoundFile);
            VolumeSlider.Value = alarm.Volume * 100;
            ShowEditPanel();
        }

        // ════════════════════════════════════════════════════════════════
        // Toolbar
        // ════════════════════════════════════════════════════════════════
        private void NewAlarm_Click(object sender, RoutedEventArgs e)
        {
            if (_service.AtFreeLimit())
            {
                MessageBox.Show(
                    $"The free version supports up to {AlarmService.FreeAlarmLimit} alarms.\n\nUpgrade to Pro for unlimited alarms.",
                    "Alarm Limit Reached",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            _editingId = null;
            EditPanelTitle.Text = "New Alarm";
            SetSpinners(7, 0);
            LabelBox.Text = "Alarm";
            ClearDays();
            if (_sounds.Count > 0) SoundCombo.SelectedIndex = 0;
            VolumeSlider.Value = 100;
            ShowEditPanel();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            StopPreview();
            Close();
        }

        // ════════════════════════════════════════════════════════════════
        // Edit panel
        // ════════════════════════════════════════════════════════════════
        private void ShowEditPanel() =>
            EditPanel.Visibility = Visibility.Visible;

        private void CloseEditPanel()
        {
            EditPanel.Visibility = Visibility.Collapsed;
            _editingId = null;
            StopPreview();
        }

        private void SaveAlarm_Click(object sender, RoutedEventArgs e)
        {
            StopPreview();
            CommitSpinnerText();

            var alarm = _editingId.HasValue
                ? _service.Alarms.FirstOrDefault(a => a.Id == _editingId.Value) ?? new AlarmModel()
                : new AlarmModel();

            alarm.Hour   = _hour;
            alarm.Minute = _minute;
            alarm.Label  = string.IsNullOrWhiteSpace(LabelBox.Text) ? "Alarm" : LabelBox.Text.Trim();
            alarm.DaysOfWeek[0] = ChkSun.IsChecked == true;
            alarm.DaysOfWeek[1] = ChkMon.IsChecked == true;
            alarm.DaysOfWeek[2] = ChkTue.IsChecked == true;
            alarm.DaysOfWeek[3] = ChkWed.IsChecked == true;
            alarm.DaysOfWeek[4] = ChkThu.IsChecked == true;
            alarm.DaysOfWeek[5] = ChkFri.IsChecked == true;
            alarm.DaysOfWeek[6] = ChkSat.IsChecked == true;
            alarm.SoundFile = SelectedSoundPath;
            alarm.Volume = VolumeSlider.Value / 100.0;
            alarm.IsEnabled = true;

            if (_editingId.HasValue && _service.Alarms.Any(a => a.Id == _editingId.Value))
                _service.Update(alarm);
            else
                _service.Add(alarm);

            CloseEditPanel();
            RefreshList();
        }

        private void CancelEdit_Click(object sender, RoutedEventArgs e)
            => CloseEditPanel();

        // ════════════════════════════════════════════════════════════════
        // Volume slider
        // ════════════════════════════════════════════════════════════════
        private void VolumeSlider_ValueChanged(object sender,
            RoutedPropertyChangedEventArgs<double> e)
        {
            if (VolumeLabel != null)
                VolumeLabel.Text = $"{(int)VolumeSlider.Value}%";
        }

        // ════════════════════════════════════════════════════════════════
        // Hour spinner — circular 0–23
        // ════════════════════════════════════════════════════════════════
        private void HourUp_Click(object sender, RoutedEventArgs e)
        {
            _hour = (_hour + 1) % 24;
            HourBox.Text = _hour.ToString("D2");
        }

        private void HourDown_Click(object sender, RoutedEventArgs e)
        {
            _hour = (_hour - 1 + 24) % 24;
            HourBox.Text = _hour.ToString("D2");
        }

        private void HourBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(HourBox.Text, out int h))
                _hour = Math.Clamp(h, 0, 23);
            HourBox.Text = _hour.ToString("D2");
        }

        // ════════════════════════════════════════════════════════════════
        // Minute spinner — circular 0–59
        // ════════════════════════════════════════════════════════════════
        private void MinuteUp_Click(object sender, RoutedEventArgs e)
        {
            _minute = (_minute + 1) % 60;
            MinuteBox.Text = _minute.ToString("D2");
        }

        private void MinuteDown_Click(object sender, RoutedEventArgs e)
        {
            _minute = (_minute - 1 + 60) % 60;
            MinuteBox.Text = _minute.ToString("D2");
        }

        private void MinuteBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(MinuteBox.Text, out int m))
                _minute = Math.Clamp(m, 0, 59);
            MinuteBox.Text = _minute.ToString("D2");
        }

        // ════════════════════════════════════════════════════════════════
        // Helpers
        // ════════════════════════════════════════════════════════════════
        private void SetSpinners(int h, int m)
        {
            _hour = h; _minute = m;
            HourBox.Text   = _hour.ToString("D2");
            MinuteBox.Text = _minute.ToString("D2");
        }

        private void CommitSpinnerText()
        {
            if (int.TryParse(HourBox.Text,   out int h)) _hour   = Math.Clamp(h, 0, 23);
            if (int.TryParse(MinuteBox.Text, out int m)) _minute = Math.Clamp(m, 0, 59);
        }

        private void ClearDays()
        {
            ChkSun.IsChecked = ChkMon.IsChecked = ChkTue.IsChecked =
            ChkWed.IsChecked = ChkThu.IsChecked = ChkFri.IsChecked =
            ChkSat.IsChecked = false;
        }

        private void NumericOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }
    }
}
