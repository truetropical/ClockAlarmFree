using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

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

        public static CountdownViewModel From(CountdownEvent ev)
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

            return new CountdownViewModel
            {
                Id             = ev.Id,
                IsEnabled      = ev.IsEnabled,
                Label          = ev.Label,
                TargetLabel    = ev.Target.ToString("ddd, d MMM yyyy  HH:mm"),
                RemainingLabel = remaining
            };
        }
    }

    public partial class CountdownManagerDialog : Window
    {
        private readonly CountdownService _service;
        private Guid?   _editingId;
        private int     _hour   = 9;
        private int     _minute = 0;
        private string? _soundFile = null;   // null = system default

        public CountdownManagerDialog(CountdownService service)
        {
            _service = service;
            InitializeComponent();
            RefreshList();
        }

        // ════════════════════════════════════════════════════════════════
        // List
        // ════════════════════════════════════════════════════════════════
        private void RefreshList()
        {
            EventList.ItemsSource = _service.Events
                .Select(CountdownViewModel.From)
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
            EditPanelTitle.Text = "Edit Event";
            LabelBox.Text       = ev.Label;
            DatePicker.SelectedDate = ev.Target.Date;
            SetSpinners(ev.Target.Hour, ev.Target.Minute);
            SetSoundFile(ev.SoundFile);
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
            EditPanelTitle.Text = "New Event";
            LabelBox.Text       = "Event";
            DatePicker.SelectedDate = DateTime.Today.AddDays(7);
            SetSpinners(9, 0);
            SetSoundFile(null);
            ShowEditPanel();
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        // ════════════════════════════════════════════════════════════════
        // Edit panel
        // ════════════════════════════════════════════════════════════════
        private void ShowEditPanel()  => EditPanel.Visibility = Visibility.Visible;
        private void CloseEditPanel() { EditPanel.Visibility  = Visibility.Collapsed; _editingId = null; }

        private void SaveEvent_Click(object sender, RoutedEventArgs e)
        {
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
            ev.SoundFile = _soundFile;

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
        // Sound picker
        // ════════════════════════════════════════════════════════════════
        private void BrowseSound_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title  = "Select Notification Sound",
                Filter = "Audio files (*.wav;*.mp3)|*.wav;*.mp3|All files (*.*)|*.*"
            };
            if (dlg.ShowDialog() == true)
                SetSoundFile(dlg.FileName);
        }

        private void ClearSound_Click(object sender, RoutedEventArgs e)
            => SetSoundFile(null);

        private void SetSoundFile(string? path)
        {
            _soundFile = string.IsNullOrWhiteSpace(path) ? null : path;
            SoundFileBox.Text = _soundFile == null
                ? "Windows Exclamation (default)"
                : System.IO.Path.GetFileName(_soundFile);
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
