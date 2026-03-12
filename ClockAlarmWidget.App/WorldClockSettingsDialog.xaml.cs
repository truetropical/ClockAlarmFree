using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ClockAlarmWidget.App
{
    public partial class WorldClockSettingsDialog : Window
    {
        // ── Results ───────────────────────────────────────────────────
        public string ResultHomeCity { get; private set; } = "";
        public string ResultHomeTimezone { get; private set; } = "";
        public string ResultSecondCity { get; private set; } = "";
        public string ResultSecondTimezone { get; private set; } = "";

        // ── All system timezones ──────────────────────────────────────
        private readonly List<TimezoneEntry> _allZones;
        private string _selectedHomeId = "";
        private string _selectedSecondId = "";

        // Prevent search TextChanged from re-filtering while we programmatically
        // set the text after a double-click confirmation
        private bool _suppressHomeSearch = false;
        private bool _suppressSecondSearch = false;

        public WorldClockSettingsDialog(
            string homeCity, string homeTimezone,
            string secondCity, string secondTimezone)
        {
            InitializeComponent();

            _allZones = TimeZoneInfo.GetSystemTimeZones()
                .Select(tz => new TimezoneEntry(tz))
                .ToList();

            HomeCityBox.Text   = homeCity;
            SecondCityBox.Text = secondCity;
            _selectedHomeId    = homeTimezone;
            _selectedSecondId  = secondTimezone;

            // Wire double-click handlers
            HomeTzList.MouseDoubleClick   += HomeTzList_MouseDoubleClick;
            SecondTzList.MouseDoubleClick += SecondTzList_MouseDoubleClick;

            // Populate lists
            RefreshList(HomeTzList,   _allZones, _selectedHomeId);
            RefreshList(SecondTzList, _allZones, _selectedSecondId);

            // Pre-fill search boxes with current selection
            PreFillSearch(HomeTzSearch,   _selectedHomeId,   ref _suppressHomeSearch);
            PreFillSearch(SecondTzSearch, _selectedSecondId, ref _suppressSecondSearch);
        }

        // ════════════════════════════════════════════════════════════════
        // Timezone list helpers
        // ════════════════════════════════════════════════════════════════
        private static void RefreshList(ListBox list,
            IEnumerable<TimezoneEntry> source, string selectedId)
        {
            list.ItemsSource = source.ToList();
            if (!string.IsNullOrEmpty(selectedId))
            {
                var match = source.FirstOrDefault(z =>
                    z.Id.Equals(selectedId, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    list.SelectedItem = match;
                    list.ScrollIntoView(match);
                }
            }
        }

        private List<TimezoneEntry> Filter(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return _allZones;
            var q = query.Trim().ToLowerInvariant();
            return _allZones
                .Where(z => z.DisplayName.ToLowerInvariant().Contains(q))
                .ToList();
        }

        private void PreFillSearch(TextBox searchBox, string tzId, ref bool suppressFlag)
        {
            if (string.IsNullOrEmpty(tzId)) return;
            var match = _allZones.FirstOrDefault(z =>
                z.Id.Equals(tzId, StringComparison.OrdinalIgnoreCase));
            if (match == null) return;
            suppressFlag = true;
            searchBox.Text = match.DisplayName;
            suppressFlag = false;
        }

        // ── Home timezone search ──────────────────────────────────────
        private void HomeTzSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressHomeSearch) return;
            var filtered = Filter(HomeTzSearch.Text);
            HomeTzList.ItemsSource = filtered;
            var match = filtered.FirstOrDefault(z =>
                z.Id.Equals(_selectedHomeId, StringComparison.OrdinalIgnoreCase));
            if (match != null) { HomeTzList.SelectedItem = match; HomeTzList.ScrollIntoView(match); }
        }

        private void HomeTzList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (HomeTzList.SelectedItem is TimezoneEntry tz)
                _selectedHomeId = tz.Id;
        }

        private void HomeTzList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (HomeTzList.SelectedItem is not TimezoneEntry tz) return;
            _selectedHomeId = tz.Id;
            _suppressHomeSearch = true;
            HomeTzSearch.Text = tz.DisplayName;
            _suppressHomeSearch = false;
        }

        // ── Second timezone search ────────────────────────────────────
        private void SecondTzSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressSecondSearch) return;
            var filtered = Filter(SecondTzSearch.Text);
            SecondTzList.ItemsSource = filtered;
            var match = filtered.FirstOrDefault(z =>
                z.Id.Equals(_selectedSecondId, StringComparison.OrdinalIgnoreCase));
            if (match != null) { SecondTzList.SelectedItem = match; SecondTzList.ScrollIntoView(match); }
        }

        private void SecondTzList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SecondTzList.SelectedItem is TimezoneEntry tz)
                _selectedSecondId = tz.Id;
        }

        private void SecondTzList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (SecondTzList.SelectedItem is not TimezoneEntry tz) return;
            _selectedSecondId = tz.Id;
            _suppressSecondSearch = true;
            SecondTzSearch.Text = tz.DisplayName;
            _suppressSecondSearch = false;
        }

        // ════════════════════════════════════════════════════════════════
        // Save / Cancel
        // ════════════════════════════════════════════════════════════════
        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(HomeCityBox.Text) ||
                string.IsNullOrEmpty(_selectedHomeId))
            {
                ShowStatus("Please enter a home city name and select a timezone.", false);
                return;
            }
            if (string.IsNullOrWhiteSpace(SecondCityBox.Text) ||
                string.IsNullOrEmpty(_selectedSecondId))
            {
                ShowStatus("Please enter a second city name and select its timezone.", false);
                return;
            }

            ResultHomeCity       = HomeCityBox.Text.Trim();
            ResultHomeTimezone   = _selectedHomeId;
            ResultSecondCity     = SecondCityBox.Text.Trim();
            ResultSecondTimezone = _selectedSecondId;
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
            => DialogResult = false;

        // ── Status ────────────────────────────────────────────────────
        private void ShowStatus(string message, bool success)
        {
            StatusBorder.Visibility  = Visibility.Visible;
            StatusBorder.Background  = new SolidColorBrush(
                success ? Color.FromRgb(0xE8, 0xF5, 0xE9)
                        : Color.FromRgb(0xFF, 0xEB, 0xEE));
            StatusBorder.BorderBrush = new SolidColorBrush(
                success ? Color.FromRgb(0xA5, 0xD6, 0xA7)
                        : Color.FromRgb(0xEF, 0x9A, 0x9A));
            StatusLabel.Foreground   = new SolidColorBrush(
                success ? Color.FromRgb(0x1B, 0x5E, 0x20)
                        : Color.FromRgb(0xB7, 0x1C, 0x1C));
            StatusLabel.Text = message;
        }
    }

    // ── Timezone display wrapper ──────────────────────────────────────
    public class TimezoneEntry
    {
        public string Id { get; }
        public string DisplayName { get; }
        public TimeZoneInfo Info { get; }

        public TimezoneEntry(TimeZoneInfo tz)
        {
            Info        = tz;
            Id          = tz.Id;
            DisplayName = tz.DisplayName;
        }

        public override string ToString() => DisplayName;
    }
}
