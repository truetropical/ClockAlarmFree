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
    public class CountdownViewModel
    {
        public Guid Id { get; set; }
        public bool IsEnabled { get; set; }
        public string Label { get; set; } = "";
        public string TargetLabel { get; set; } = "";
        public string RemainingLabel { get; set; } = "";

        public static CountdownViewModel From(CountdownEvent ev, string dateFormat = "ddd, d MMM yyyy")
        {
            string remaining;
            if (ev.IsExpired) remaining = "Expired";
            else { var ts = ev.Remaining; if (ts.TotalDays >= 1) remaining = $"in {(int)ts.TotalDays}d {ts.Hours}h {ts.Minutes}m"; else if (ts.TotalHours >= 1) remaining = $"in {(int)ts.TotalHours}h {ts.Minutes}m"; else remaining = $"in {ts.Minutes}m {ts.Seconds}s"; }
            string datePart; try { datePart = ev.Target.ToString(dateFormat); } catch { datePart = ev.Target.ToString("ddd, d MMM yyyy"); }
            return new CountdownViewModel { Id = ev.Id, IsEnabled = ev.IsEnabled, Label = ev.Label, TargetLabel = $"{datePart}  {ev.Target:HH:mm}", RemainingLabel = remaining };
        }
    }

    public partial class CountdownManagerDialog : Window
    {
        private readonly CountdownService _service;
        private readonly string _dateFormat;
        private Guid? _editingId;
        private int _hour = 9;
        private int _minute = 0;
        private List<SoundEntry> _sounds = new();
        private WasapiOut? _previewOut;
        private LoopStream? _previewLoop;
        private double _previousHeight = 590;

        public CountdownManagerDialog(CountdownService service, string dateFormat = "ddd, d MMM yyyy")
        {
            _service = service;
            _dateFormat = dateFormat;
            InitializeComponent();

            WindowStartupLocation = WindowStartupLocation.Manual;
            var s = SettingsService.Load();
            Topmost = s.CountdownManagerAlwaysOnTop;
            WindowHelper.ApplyOverlapPosition(this);

            SetResourceReference(BackgroundProperty, "ThemeBackgroundBrush");
            SetResourceReference(ForegroundProperty, "ThemeForegroundBrush");

            LoadSounds();
            RefreshList();

            Closed += (s, e) => StopPreview();
        }

        private void LoadSounds()
        {
            var mediaDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
            var preferred = new[] { "Windows Alarm.wav", "Alarm01.wav", "Windows Notify.wav" };
            var found = new List<SoundEntry>();
            foreach (var name in preferred) { var path = Path.Combine(mediaDir, name); if (File.Exists(path)) found.Add(new SoundEntry { DisplayName = Path.GetFileNameWithoutExtension(name), FilePath = path }); }
            if (Directory.Exists(mediaDir)) { var others = Directory.GetFiles(mediaDir, "*.wav").OrderBy(f => f).Where(f => !found.Any(s => s.FilePath.Equals(f, StringComparison.OrdinalIgnoreCase))); foreach (var f in others) found.Add(new SoundEntry { DisplayName = Path.GetFileNameWithoutExtension(f), FilePath = f }); }
            _sounds = found; SoundCombo.ItemsSource = _sounds; if (_sounds.Count > 0) SoundCombo.SelectedIndex = 0;
        }

        private void SelectSound(string? filePath)
        {
            if (filePath == null) { SoundCombo.SelectedIndex = 0; return; }
            var entry = _sounds.FirstOrDefault(s => s.FilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase));
            SoundCombo.SelectedItem = entry ?? (_sounds.Count > 0 ? _sounds[0] : null);
        }

        private string? SelectedSoundPath => (SoundCombo.SelectedItem as SoundEntry)?.FilePath;
        private void SoundCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (_previewOut != null) StartPreview(); }
        private void PreviewSound_Click(object sender, RoutedEventArgs e) => StartPreview();
        private void StopPreview_Click(object sender, RoutedEventArgs e) => StopPreview();

        private void StartPreview()
        {
            StopPreview(); var path = SelectedSoundPath; if (path == null || !File.Exists(path)) return;
            try { float gain = (float)(VolumeSlider.Value / 100.0); _previewLoop = new LoopStream(new AudioFileReader(path) { Volume = gain }); _previewOut = new WasapiOut(AudioClientShareMode.Shared, 200); _previewOut.Init(_previewLoop); _previewOut.Play(); } catch { }
        }

        private void StopPreview() { try { _previewOut?.Stop(); _previewOut?.Dispose(); _previewOut = null; _previewLoop?.Dispose(); _previewLoop = null; } catch { } }
        private void RefreshList() { EventList.ItemsSource = _service.Events.Select(ev => CountdownViewModel.From(ev, _dateFormat)).ToList(); }
        private void EventEnabled_Changed(object sender, RoutedEventArgs e) { if (sender is CheckBox cb && cb.DataContext is CountdownViewModel vm) { var ev = _service.Events.FirstOrDefault(x => x.Id == vm.Id); if (ev != null) { ev.IsEnabled = cb.IsChecked == true; _service.Save(); } } }
        private void DeleteEvent_Click(object sender, RoutedEventArgs e) { if (sender is Button btn && btn.Tag is Guid id) { _service.Remove(id); if (_editingId == id) CloseEditPanel(); RefreshList(); } }

        private void EditEvent_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is Guid id)
            {
                var ev = _service.Events.FirstOrDefault(x => x.Id == id); if (ev == null) return;
                _editingId = ev.Id; EditPanelTitle.Text = "Edit Event"; LabelBox.Text = ev.Label; DatePicker.SelectedDate = ev.Target.Date; SetSpinners(ev.Target.Hour, ev.Target.Minute); SelectSound(ev.SoundFile); VolumeSlider.Value = ev.Volume; ShowEditPanel();
            }
        }

        private void NewEvent_Click(object sender, RoutedEventArgs e)
        {
            _editingId = null; EditPanelTitle.Text = "New Event"; LabelBox.Text = "Event"; DatePicker.SelectedDate = DateTime.Today.AddDays(7); SetSpinners(9, 0); if (_sounds.Count > 0) SoundCombo.SelectedIndex = 0; VolumeSlider.Value = 80; ShowEditPanel();
        }

        private void Close_Click(object sender, RoutedEventArgs e) { StopPreview(); Close(); }

        private void ShowEditPanel()
        {
            _previousHeight = ActualHeight;
            ListModeContainer.Visibility = Visibility.Collapsed;
            EditPanel.Visibility = Visibility.Visible;
            MinHeight = 0;
            SizeToContent = SizeToContent.Height;
        }

        private void CloseEditPanel()
        {
            StopPreview();
            EditPanel.Visibility = Visibility.Collapsed;
            ListModeContainer.Visibility = Visibility.Visible;
            SizeToContent = SizeToContent.Manual;
            MinHeight = 590;
            Height = Math.Max(590, _previousHeight);
            _editingId = null;
        }

        private void SaveEvent_Click(object sender, RoutedEventArgs e)
        {
            if (!_editingId.HasValue && _service.Events.Count >= CountdownService.MaxEvents)
            {
                MessageBox.Show("The free edition supports one event.");
                return;
            }
            StopPreview(); CommitSpinnerText();
            if (DatePicker.SelectedDate == null) { MessageBox.Show("Please select a date.", "Missing Date", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var target = DatePicker.SelectedDate.Value.Date.AddHours(_hour).AddMinutes(_minute);
            if (target <= DateTime.Now) { MessageBox.Show("Target date/time must be in the future.", "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

            var ev = _editingId.HasValue ? _service.Events.FirstOrDefault(x => x.Id == _editingId.Value) ?? new CountdownEvent() : new CountdownEvent();
            ev.Label = string.IsNullOrWhiteSpace(LabelBox.Text) ? "Event" : LabelBox.Text.Trim(); ev.Target = target; ev.IsEnabled = true; ev.SoundFile = SelectedSoundPath; ev.Volume = (int)VolumeSlider.Value;
            if (_editingId.HasValue && _service.Events.Any(x => x.Id == _editingId.Value)) _service.Update(ev); else _service.Add(ev);
            CloseEditPanel(); RefreshList();
        }

        private void CancelEdit_Click(object sender, RoutedEventArgs e) => CloseEditPanel();
        private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) { if (VolumeLabel != null) VolumeLabel.Text = $"{(int)VolumeSlider.Value}%"; }
        private void HourUp_Click(object sender, RoutedEventArgs e) { _hour = (_hour + 1) % 24; HourBox.Text = _hour.ToString("D2"); }
        private void HourDown_Click(object sender, RoutedEventArgs e) { _hour = (_hour - 1 + 24) % 24; HourBox.Text = _hour.ToString("D2"); }
        private void HourBox_LostFocus(object sender, RoutedEventArgs e) { if (int.TryParse(HourBox.Text, out int h)) _hour = Math.Clamp(h, 0, 23); HourBox.Text = _hour.ToString("D2"); }
        private void MinuteUp_Click(object sender, RoutedEventArgs e) { _minute = (_minute + 1) % 60; MinuteBox.Text = _minute.ToString("D2"); }
        private void MinuteDown_Click(object sender, RoutedEventArgs e) { _minute = (_minute - 1 + 60) % 60; MinuteBox.Text = _minute.ToString("D2"); }
        private void MinuteBox_LostFocus(object sender, RoutedEventArgs e) { if (int.TryParse(MinuteBox.Text, out int m)) _minute = Math.Clamp(m, 0, 59); MinuteBox.Text = _minute.ToString("D2"); }
        private void SetSpinners(int h, int m) { _hour = h; _minute = m; HourBox.Text = _hour.ToString("D2"); MinuteBox.Text = _minute.ToString("D2"); }
        private void CommitSpinnerText() { if (int.TryParse(HourBox.Text, out int h)) _hour = Math.Clamp(h, 0, 23); if (int.TryParse(MinuteBox.Text, out int m)) _minute = Math.Clamp(m, 0, 59); }
        private void NumericOnly_PreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !e.Text.All(char.IsDigit);
    }
}
