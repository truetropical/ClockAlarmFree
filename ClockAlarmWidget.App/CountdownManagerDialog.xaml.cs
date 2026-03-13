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
    // ── ViewModel ────────────────────────────────────────────────────
    public class CountdownViewModel
    {
        public Guid   Id        { get; set; }
        public bool   IsEnabled { get; set; }
        public string Label     { get; set; } = "";
        public string TargetLabel    { get; set; } = "";
        public string RemainingLabel { get; set; } = "";

        public static CountdownViewModel From(CountdownEvent ev, string dateFormat = "ddd, d MMM yyyy")
        {
            string remaining;
            if (ev.IsExpired)
            {
                remaining = "Expired";
            }
            else
            {
                var ts = ev.Remaining;
                if (ts.TotalDays >= 1)
                    remaining = $"in {(int)ts.TotalDays}d {ts.Hours}h {ts.Minutes}m";
                else if (ts.TotalHours >= 1)
                    remaining = $"in {(int)ts.TotalHours}h {ts.Minutes}m";
                else
                    remaining = $"in {ts.Minutes}m {ts.Seconds}s";
            }

            string datePart;
            try   { datePart = ev.Target.ToString(dateFormat); }
            catch { datePart = ev.Target.ToString("ddd, d MMM yyyy"); }

            return new CountdownViewModel
            {
                Id             = ev.Id,
                IsEnabled      = ev.IsEnabled,
                Label          = ev.Label,
                TargetLabel    = $"{datePart}  {ev.Target:HH:mm}",
                RemainingLabel = remaining
            };
        }
    }

    public partial class CountdownManagerDialog : Window
    {
        private readonly CountdownService _service;
        private readonly string _dateFormat;
        private Guid? _editingId;
        private int   _hour   = 9;
        private int   _minute = 0;

        // ── Sound list ────────────────────────────────────────────────
        private List<SoundEntry> _sounds = new();

        // ── Preview player ────────────────────────────────────────────
        private WasapiOut?  _previewOut;
        private LoopStream? _previewLoop;

        public CountdownManagerDialog(CountdownService service, string dateFormat = "ddd, d MMM yyyy")
        {
            _service    = service;
            _dateFormat = dateFormat;
            InitializeComponent();
            LoadSounds();
            RefreshList();
            Closed += (s, e) => StopPreview();
        }

        // ════════════════════════════════════════════════════════════════
        // Sound list — identical to AlarmManagerDialog.LoadSounds()
        // ════════════════════════════════════════════════════════════════
        private void LoadSounds()
        {
            var mediaDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");

            var preferred = new[]
            {
                "Windows Alarm.wav", "Alarm01.wav", "Alarm02.wav", "Alarm03.wav",
                "Alarm04.wav", "Alarm05.wav", "Alarm06.wav", "Alarm07.wav",
                "Alarm08.wav", "Alarm09.wav", "Alarm10.wav",
                "Windows Notify.wav", "Windows Ding.wav", "Windows Exclamation.wav"
            };

            var found = new List<SoundEntry>();

            foreach (var name in preferred)
            {
                var path = Path.Combine(mediaDir, name);
                if (File.Exists(path))
                    found.Add(new SoundEntry
                    {
                        DisplayName = Path.GetFileNameWithoutExtension(name),
                        FilePath    = path
                    });
            }

            if (Directory.Exists(mediaDir))
            {
                var others = Directory.GetFiles(mediaDir, "*.wav")
                    .OrderBy(f => f)
                    .Where(f => !found.Any(s =>
                        s.FilePath.Equals(f, StringComparison.OrdinalIgnoreCase)));

                foreach (var f in others)
                    found.Add(new SoundEntry
                    {
                        DisplayName = Path.GetFileNameWithoutExtension(f),
                        FilePath    = f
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
        // Preview — identical pattern to AlarmManagerDialog
        // ════════════════════════════════════════════════════════════════
        private void SoundCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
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
                float gain   = (float)(VolumeSlider.Value / 100.0);
                var reader   = new AudioFileReader(path) { Volume = gain };
                _previewLoop = new LoopStream(reader);
                _previewOut  = new WasapiOut(AudioClientShareMode.Shared, 200);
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
                _previewOut  = null;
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
            EventList.ItemsSource = _service.Events
                .Select(ev => CountdownViewModel.From(ev, _dateFormat))
                .ToList();
        }

        private void EventEnabled_Changed(object sender, RoutedEventArgs e)
        {
            if (sender is not CheckBox cb) return;
            if (cb.DataContext is not CountdownViewModel vm) return;
            var ev = _service.Events.FirstOrDefault(x => x.Id == vm.Id);
            if (ev == null) return;
            ev.IsEnabled = cb.IsChecked == true;
            _service.Save();
        }

        private void DeleteEvent_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            if (btn.Tag is not Guid id) return;
            _service.Remove(id);
            if (_editingId == id) CloseEditPanel();
            RefreshList();
        }

        private void EditEvent_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            if (btn.Tag is not Guid id) return;
            var ev = _service.Events.FirstOrDefault(x => x.Id == id);
            if (ev == null) return;

            _editingId = ev.Id;
            EditPanelTitle.Text     = "Edit Event";
            LabelBox.Text           = ev.Label;
            DatePicker.SelectedDate = ev.Target.Date;
            SetSpinners(ev.Target.Hour, ev.Target.Minute);
            SelectSound(ev.SoundFile);
            VolumeSlider.Value = ev.Volume;
            ShowEditPanel();
        }

        // ════════════════════════════════════════════════════════════════
        // Toolbar
        // ════════════════════════════════════════════════════════════════
        private void NewEvent_Click(object sender, RoutedEventArgs e)
        {
            if (_service.AtFreeLimit())
            {
                MessageBox.Show(
                    $"The free version supports {CountdownService.FreeEventLimit} countdown event.\n\nUpgrade to Pro for unlimited events.",
                    "Event Limit Reached",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            _editingId = null;
            EditPanelTitle.Text     = "New Event";
            LabelBox.Text           = "Event";
            DatePicker.SelectedDate = DateTime.Today.AddDays(7);
            SetSpinners(9, 0);
            if (_sounds.Count > 0) SoundCombo.SelectedIndex = 0;
            VolumeSlider.Value = 80;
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
        private void ShowEditPanel()  => EditPanel.Visibility = Visibility.Visible;

        private void CloseEditPanel()
        {
            StopPreview();
            EditPanel.Visibility = Visibility.Collapsed;
            _editingId = null;
        }

        private void SaveEvent_Click(object sender, RoutedEventArgs e)
        {
            StopPreview();
            CommitSpinnerText();

            if (DatePicker.SelectedDate == null)
            {
                MessageBox.Show("Please select a date.", "Missing Date",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var target = DatePicker.SelectedDate.Value.Date
                .AddHours(_hour).AddMinutes(_minute);

            if (target <= DateTime.Now)
            {
                MessageBox.Show("Target date/time must be in the future.",
                    "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var ev = _editingId.HasValue
                ? _service.Events.FirstOrDefault(x => x.Id == _editingId.Value)
                  ?? new CountdownEvent()
                : new CountdownEvent();

            ev.Label     = string.IsNullOrWhiteSpace(LabelBox.Text) ? "Event" : LabelBox.Text.Trim();
            ev.Target    = target;
            ev.IsEnabled = true;
            ev.SoundFile = SelectedSoundPath;
            ev.Volume    = (int)VolumeSlider.Value;

            if (_editingId.HasValue && _service.Events.Any(x => x.Id == _editingId.Value))
                _service.Update(ev);
            else
                _service.Add(ev);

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
        // Hour spinner
        // ════════════════════════════════════════════════════════════════
        private void HourUp_Click(object sender, RoutedEventArgs e)
        { _hour = (_hour + 1) % 24; HourBox.Text = _hour.ToString("D2"); }

        private void HourDown_Click(object sender, RoutedEventArgs e)
        { _hour = (_hour - 1 + 24) % 24; HourBox.Text = _hour.ToString("D2"); }

        private void HourBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(HourBox.Text, out int h)) _hour = Math.Clamp(h, 0, 23);
            HourBox.Text = _hour.ToString("D2");
        }

        // ════════════════════════════════════════════════════════════════
        // Minute spinner
        // ════════════════════════════════════════════════════════════════
        private void MinuteUp_Click(object sender, RoutedEventArgs e)
        { _minute = (_minute + 1) % 60; MinuteBox.Text = _minute.ToString("D2"); }

        private void MinuteDown_Click(object sender, RoutedEventArgs e)
        { _minute = (_minute - 1 + 60) % 60; MinuteBox.Text = _minute.ToString("D2"); }

        private void MinuteBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(MinuteBox.Text, out int m)) _minute = Math.Clamp(m, 0, 59);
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

        private void NumericOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
            => e.Handled = !e.Text.All(char.IsDigit);
    }
}
