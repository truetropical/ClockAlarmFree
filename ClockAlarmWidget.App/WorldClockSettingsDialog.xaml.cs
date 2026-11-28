using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ClockAlarmWidget.App
{
    public class TimezoneEntry
    {
        public string Id { get; }
        public string DisplayName { get; }
        public TimeZoneInfo Info { get; }

        public TimezoneEntry(TimeZoneInfo tz)
        {
            Info = tz;
            Id = tz.Id;
            DisplayName = tz.DisplayName;
        }

        public override string ToString() => DisplayName;
    }

    public partial class WorldClockSettingsDialog : Window
    {
        public string ResultHomeCity { get; private set; } = "";
        public string ResultHomeTimezone { get; private set; } = "";
        public string ResultSecondCity { get; private set; } = "";
        public string ResultSecondTimezone { get; private set; } = "";

        private readonly List<TimezoneEntry> _allZones;

        private string _selectedHomeId = "";
        private string _selectedSecondId = "";
        private bool _suppressHomeSearch = false;
        private bool _suppressSecondSearch = false;

        public WorldClockSettingsDialog()
        {
            InitializeComponent();
            _allZones = new List<TimezoneEntry>();
        }

        public WorldClockSettingsDialog(
            string homeCity, string homeTimezone,
            string secondCity, string secondTimezone
            )
        {
            InitializeComponent();

            WindowStartupLocation = WindowStartupLocation.Manual;
            var s = SettingsService.Load();
            Topmost = s.WorldClockSettingsAlwaysOnTop;
            WindowHelper.ApplyOverlapPosition(this);

            Height = 360; MinHeight = 360;

            _allZones = TimeZoneInfo.GetSystemTimeZones()
                .Select(tz => new TimezoneEntry(tz))
                .ToList();

            _selectedHomeId = homeTimezone;
            _selectedSecondId = secondTimezone;

            HomeCityBox.Text = homeCity;
            SecondCityBox.Text = secondCity;

            HomeTzCombo.ItemsSource = _allZones;
            SecondTzCombo.ItemsSource = _allZones;

            var hMatch = _allZones.FirstOrDefault(z => z.Id.Equals(_selectedHomeId, StringComparison.OrdinalIgnoreCase));
            if (hMatch != null) { HomeTzCombo.SelectedItem = hMatch; HomeTzCombo.Text = hMatch.DisplayName; }

            var sMatch = _allZones.FirstOrDefault(z => z.Id.Equals(_selectedSecondId, StringComparison.OrdinalIgnoreCase));
            if (sMatch != null) { SecondTzCombo.SelectedItem = sMatch; SecondTzCombo.Text = sMatch.DisplayName; }

            Loaded += (s, e) => {
                Dispatcher.InvokeAsync(() => {
                    MainScroll.ScrollToTop();
                }, DispatcherPriority.ContextIdle);
            };
        }

        private static ScrollViewer? GetScrollViewer(DependencyObject depObj)
        {
            if (depObj is ScrollViewer sv) return sv;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(depObj); i++)
            {
                var child = VisualTreeHelper.GetChild(depObj, i);
                var result = GetScrollViewer(child);
                if (result != null) return result;
            }
            return null;
        }

        private List<TimezoneEntry> FilterZones(string query) =>
            string.IsNullOrWhiteSpace(query)
                ? _allZones
                : _allZones
                    .Where(z => z.DisplayName.ToLowerInvariant()
                                             .Contains(query.Trim().ToLowerInvariant()))
                    .ToList();

        private void HomeTzCombo_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressHomeSearch) return;
            var text = HomeTzCombo.Text ?? "";
            var filtered = FilterZones(text);

            _suppressHomeSearch = true;
            try
            {
                var combo = HomeTzCombo;
                int selStart = (combo.Template?.FindName("PART_EditableTextBox", combo) as TextBox)?.SelectionStart ?? text.Length;
                combo.ItemsSource = filtered;
                combo.IsDropDownOpen = filtered.Count > 0 && !string.IsNullOrWhiteSpace(text);
                if (combo.Template?.FindName("PART_EditableTextBox", combo) is TextBox innerTb)
                {
                    innerTb.SelectionStart = Math.Min(selStart, innerTb.Text.Length); innerTb.SelectionLength = 0;
                }
            }
            finally { _suppressHomeSearch = false; }

            var exactMatch = _allZones.FirstOrDefault(z => z.DisplayName.Equals(text, StringComparison.OrdinalIgnoreCase));
            if (exactMatch != null && _selectedHomeId != exactMatch.Id)
            {
                _selectedHomeId = exactMatch.Id;
            }
        }

        private void HomeTzCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (HomeTzCombo.SelectedItem is not TimezoneEntry tz) return;
            _selectedHomeId = tz.Id;
            _suppressHomeSearch = true;
            try { HomeTzCombo.Text = tz.DisplayName; HomeTzCombo.IsDropDownOpen = false; } finally { _suppressHomeSearch = false; }
        }

        private void SecondTzCombo_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressSecondSearch) return;
            var text = SecondTzCombo.Text ?? "";
            var filtered = FilterZones(text);

            _suppressSecondSearch = true;
            try
            {
                var combo = SecondTzCombo;
                int selStart = (combo.Template?.FindName("PART_EditableTextBox", combo) as TextBox)?.SelectionStart ?? text.Length;
                combo.ItemsSource = filtered;
                combo.IsDropDownOpen = filtered.Count > 0 && !string.IsNullOrWhiteSpace(text);
                if (combo.Template?.FindName("PART_EditableTextBox", combo) is TextBox innerTb)
                {
                    innerTb.SelectionStart = Math.Min(selStart, innerTb.Text.Length); innerTb.SelectionLength = 0;
                }
            }
            finally { _suppressSecondSearch = false; }

            var exactMatch = _allZones.FirstOrDefault(z => z.DisplayName.Equals(text, StringComparison.OrdinalIgnoreCase));
            if (exactMatch != null && _selectedSecondId != exactMatch.Id)
            {
                _selectedSecondId = exactMatch.Id;
            }
        }

        private void SecondTzCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SecondTzCombo.SelectedItem is not TimezoneEntry tz) return;
            _selectedSecondId = tz.Id;
            _suppressSecondSearch = true;
            try { SecondTzCombo.Text = tz.DisplayName; SecondTzCombo.IsDropDownOpen = false; } finally { _suppressSecondSearch = false; }
        }

        private void HomeCityBox_TextChanged(object sender, TextChangedEventArgs e) { }
        private void SecondCityBox_TextChanged(object sender, TextChangedEventArgs e) { }
        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(HomeCityBox.Text) ||
                string.IsNullOrEmpty(_selectedHomeId))
            {
                ShowStatus("Please enter a Home City name and select a timezone.", false);
                return;
            }

            if (string.IsNullOrWhiteSpace(SecondCityBox.Text) ||
                string.IsNullOrEmpty(_selectedSecondId))
            {
                ShowStatus("Please enter a Second City name and select a timezone.", false);
                return;
            }

            ResultHomeCity = HomeCityBox.Text.Trim();
            ResultHomeTimezone = _selectedHomeId;
            ResultSecondCity = SecondCityBox.Text.Trim();
            ResultSecondTimezone = _selectedSecondId;

            HideStatus();
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
            => DialogResult = false;

        private void ShowStatus(string message, bool success)
        {
            StatusBorder.Visibility = Visibility.Visible;
            StatusBorder.Background = new SolidColorBrush(
                success ? Color.FromRgb(0xE8, 0xF5, 0xE9)
                        : Color.FromRgb(0xFF, 0xEB, 0xEE));
            StatusBorder.BorderBrush = new SolidColorBrush(
                success ? Color.FromRgb(0xA5, 0xD6, 0xA7)
                        : Color.FromRgb(0xEF, 0x9A, 0x9A));
            StatusLabel.Foreground = new SolidColorBrush(
                success ? Color.FromRgb(0x1B, 0x5E, 0x20)
                        : Color.FromRgb(0xB7, 0x1C, 0x1C));
            StatusLabel.Text = message;
        }

        private void HideStatus() =>
            StatusBorder.Visibility = Visibility.Collapsed;
    }
}
