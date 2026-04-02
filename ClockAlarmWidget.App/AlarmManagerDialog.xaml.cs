using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ClockAlarmWidget.App
{
    public class AlarmViewModel
    {
        public Guid Id { get; set; }
        public bool IsEnabled { get; set; }
        public string TimeLabel { get; set; } = "";
        public string Label { get; set; } = "";
        public string DaysLabel { get; set; } = "";

        public static AlarmViewModel From(AlarmModel m)
        {
            string days = "";
            switch (m.RepeatMode)
            {
                case AlarmRepeatMode.Once:
                    days = "One-time";
                    break;
                case AlarmRepeatMode.DaysOfWeek:
                    string[] names = { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };
                    days = string.Join(" ", Enumerable.Range(0, 7).Where(i => m.DaysOfWeek[i]).Select(i => names[i]));
                    break;
            }

            return new AlarmViewModel { Id = m.Id, IsEnabled = m.IsEnabled, TimeLabel = $"{m.Hour:D2}:{m.Minute:D2}", Label = m.Label, DaysLabel = days };
        }
    }

    public partial class AlarmManagerDialog : Window
    {
        private readonly AlarmService _service;
        private Guid? _editingId;
        private int _hour = 7;
        private int _minute = 0;
        private double _previousHeight = 460;

        public AlarmManagerDialog(AlarmService service)
        {
            _service = service;
            InitializeComponent();

            WindowStartupLocation = WindowStartupLocation.Manual;
            var s = SettingsService.Load();
            Topmost = s.AlarmManagerAlwaysOnTop;
            WindowHelper.ApplyOverlapPosition(this);

            RefreshList();
        }

        private void RefreshList() { AlarmList.ItemsSource = _service.Alarms.Select(AlarmViewModel.From).ToList(); }

        private void AlarmEnabled_Changed(object sender, RoutedEventArgs e) { if (sender is CheckBox cb && cb.DataContext is AlarmViewModel vm) { var alarm = _service.Alarms.FirstOrDefault(a => a.Id == vm.Id); if (alarm != null) { alarm.IsEnabled = cb.IsChecked == true; _service.Save(); } } }
        private void DeleteAlarm_Click(object sender, RoutedEventArgs e) { if (sender is Button btn && btn.Tag is Guid id) { _service.Remove(id); if (_editingId == id) CloseEditPanel(); RefreshList(); } }

        private void RepeatCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DaysOfWeekPanel == null) return;
            DaysOfWeekPanel.Visibility = RepeatCombo.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void EditAlarm_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is Guid id)
            {
                var alarm = _service.Alarms.FirstOrDefault(a => a.Id == id); if (alarm == null) return;
                _editingId = alarm.Id; EditPanelTitle.Text = "Edit Alarm"; SetSpinners(alarm.Hour, alarm.Minute); LabelBox.Text = alarm.Label;

                RepeatCombo.SelectedIndex = (int)alarm.RepeatMode;
                ChkSun.IsChecked = alarm.DaysOfWeek[0]; ChkMon.IsChecked = alarm.DaysOfWeek[1]; ChkTue.IsChecked = alarm.DaysOfWeek[2]; ChkWed.IsChecked = alarm.DaysOfWeek[3]; ChkThu.IsChecked = alarm.DaysOfWeek[4]; ChkFri.IsChecked = alarm.DaysOfWeek[5]; ChkSat.IsChecked = alarm.DaysOfWeek[6];

                ShowEditPanel();
            }
        }

        private void NewAlarm_Click(object sender, RoutedEventArgs e)
        {
            if (_service.AtFreeLimit()) { MessageBox.Show($"The free version supports up to {AlarmService.FreeAlarmLimit} alarms.\n\nUpgrade to Pro for unlimited alarms.", "Alarm Limit Reached", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            _editingId = null; EditPanelTitle.Text = "New Alarm"; SetSpinners(7, 0); LabelBox.Text = "Alarm"; ClearDays(); RepeatCombo.SelectedIndex = 1; ShowEditPanel();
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

        private void SaveAlarm_Click(object sender, RoutedEventArgs e)
        {
            CommitSpinnerText();
            var alarm = _editingId.HasValue ? _service.Alarms.FirstOrDefault(a => a.Id == _editingId.Value) ?? new AlarmModel() : new AlarmModel();

            if (alarm.Id == Guid.Empty) alarm.StartDate = DateTime.Today;

            alarm.Hour = _hour; alarm.Minute = _minute; alarm.Label = string.IsNullOrWhiteSpace(LabelBox.Text) ? "Alarm" : LabelBox.Text.Trim();

            alarm.RepeatMode = (AlarmRepeatMode)RepeatCombo.SelectedIndex;
            alarm.DaysOfWeek[0] = ChkSun.IsChecked == true; alarm.DaysOfWeek[1] = ChkMon.IsChecked == true; alarm.DaysOfWeek[2] = ChkTue.IsChecked == true; alarm.DaysOfWeek[3] = ChkWed.IsChecked == true; alarm.DaysOfWeek[4] = ChkThu.IsChecked == true; alarm.DaysOfWeek[5] = ChkFri.IsChecked == true; alarm.DaysOfWeek[6] = ChkSat.IsChecked == true;

            alarm.IsEnabled = true;

            if (_editingId.HasValue && _service.Alarms.Any(a => a.Id == _editingId.Value)) _service.Update(alarm); else _service.Add(alarm);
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
        private void ClearDays() { ChkSun.IsChecked = ChkMon.IsChecked = ChkTue.IsChecked = ChkWed.IsChecked = ChkThu.IsChecked = ChkFri.IsChecked = ChkSat.IsChecked = false; }
        private void NumericOnly_PreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !e.Text.All(char.IsDigit);
    }
}