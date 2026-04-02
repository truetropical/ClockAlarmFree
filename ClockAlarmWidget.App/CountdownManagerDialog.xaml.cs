using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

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
        private double _previousHeight = 460;

        public CountdownManagerDialog(CountdownService service, string dateFormat = "ddd, d MMM yyyy")
        {
            _service = service;
            _dateFormat = dateFormat;
            InitializeComponent();

            WindowStartupLocation = WindowStartupLocation.Manual;
            var s = SettingsService.Load();
            Topmost = s.CountdownManagerAlwaysOnTop;
            WindowHelper.ApplyOverlapPosition(this);

            RefreshList();
        }

        private void RefreshList() { EventList.ItemsSource = _service.Events.Select(ev => CountdownViewModel.From(ev, _dateFormat)).ToList(); }
        private void EventEnabled_Changed(object sender, RoutedEventArgs e) { if (sender is CheckBox cb && cb.DataContext is CountdownViewModel vm) { var ev = _service.Events.FirstOrDefault(x => x.Id == vm.Id); if (ev != null) { ev.IsEnabled = cb.IsChecked == true; _service.Save(); } } }
        private void DeleteEvent_Click(object sender, RoutedEventArgs e) { if (sender is Button btn && btn.Tag is Guid id) { _service.Remove(id); if (_editingId == id) CloseEditPanel(); RefreshList(); } }

        private void EditEvent_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is Guid id)
            {
                var ev = _service.Events.FirstOrDefault(x => x.Id == id); if (ev == null) return;
                _editingId = ev.Id; EditPanelTitle.Text = "Edit Event"; LabelBox.Text = ev.Label; DatePicker.SelectedDate = ev.Target.Date; SetSpinners(ev.Target.Hour, ev.Target.Minute); ShowEditPanel();
            }
        }

        private void NewEvent_Click(object sender, RoutedEventArgs e)
        {
            if (_service.AtFreeLimit()) { MessageBox.Show($"The free version supports {CountdownService.FreeEventLimit} countdown event.\n\nUpgrade to Pro for unlimited events.", "Event Limit Reached", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            _editingId = null; EditPanelTitle.Text = "New Event"; LabelBox.Text = "Event"; DatePicker.SelectedDate = DateTime.Today.AddDays(7); SetSpinners(9, 0); ShowEditPanel();
        }

        private void Close_Click(object sender, RoutedEventArgs e) { Close(); }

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
            EditPanel.Visibility = Visibility.Collapsed;
            ListModeContainer.Visibility = Visibility.Visible;
            SizeToContent = SizeToContent.Manual;
            MinHeight = 460;
            Height = Math.Max(460, _previousHeight);
            _editingId = null;
        }

        private void SaveEvent_Click(object sender, RoutedEventArgs e)
        {
            CommitSpinnerText();
            if (DatePicker.SelectedDate == null) { MessageBox.Show("Please select a date.", "Missing Date", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var target = DatePicker.SelectedDate.Value.Date.AddHours(_hour).AddMinutes(_minute);
            if (target <= DateTime.Now) { MessageBox.Show("Target date/time must be in the future.", "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

            var ev = _editingId.HasValue ? _service.Events.FirstOrDefault(x => x.Id == _editingId.Value) ?? new CountdownEvent() : new CountdownEvent();
            ev.Label = string.IsNullOrWhiteSpace(LabelBox.Text) ? "Event" : LabelBox.Text.Trim(); ev.Target = target; ev.IsEnabled = true;
            if (_editingId.HasValue && _service.Events.Any(x => x.Id == _editingId.Value)) _service.Update(ev); else _service.Add(ev);
            CloseEditPanel(); RefreshList();
        }

        private void CancelEdit_Click(object sender, RoutedEventArgs e) => CloseEditPanel();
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