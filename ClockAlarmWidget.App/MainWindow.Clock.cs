using System;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ═════════════════════════════════════════════════════════════
        // Clock — start & tick
        // ═════════════════════════════════════════════════════════════
        private void StartClock()
        {
            UpdateClock();
            _clockTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _clockTimer.Tick += (s, e) =>
            {
                UpdateClock();
                UpdateAlarmDisplay();
                _countdownService.Tick();
                if (_mode == WidgetMode.Weather)    UpdateWeatherStaleLine();
                if (_mode == WidgetMode.WorldClock) UpdateWorldClockDisplay();
                if (_mode == WidgetMode.Countdown)  UpdateCountdownDisplay();
                CheckCountdownAutoClear();
            };
            _clockTimer.Start();
        }

        internal void UpdateClock()
        {
            var now = DateTime.Now;
            TimeDisplay.Text = _is24Hour
                ? now.ToString("HH:mm:ss")
                : now.ToString("hh:mm:ss tt");

            try   { DateDisplay.Text = now.ToString(_dateFormat); }
            catch { DateDisplay.Text = now.ToString("dddd, d MMMM yyyy"); }
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu — Clock Format
        // ═════════════════════════════════════════════════════════════
        private void Menu24Hour_Click(object sender, RoutedEventArgs e)
        {
            _is24Hour = true;
            Menu24Hour.IsChecked = true;
            Menu12Hour.IsChecked = false;
            UpdateClock();
            SaveSettings();
        }

        private void Menu12Hour_Click(object sender, RoutedEventArgs e)
        {
            _is24Hour = false;
            Menu12Hour.IsChecked = true;
            Menu24Hour.IsChecked = false;
            UpdateClock();
            SaveSettings();
        }

        internal void SetDateFormat(string fmt, DateFormatMode mode)
        {
            _dateFormat = fmt;
            _settings.DateFormatMode = mode;
            SetDateFormatMenuChecked(mode);
            UpdateClock();
            SaveSettings();
        }

        private void MenuDateLong_Click(object sender, RoutedEventArgs e)
            => SetDateFormat("dddd, d MMMM yyyy", DateFormatMode.Long);

        private void MenuDateShort_Click(object sender, RoutedEventArgs e)
            => SetDateFormat("ddd, d MMM yyyy", DateFormatMode.Short);

        private void MenuDateLongUS_Click(object sender, RoutedEventArgs e)
            => SetDateFormat("dddd, MMMM d, yyyy", DateFormatMode.LongUS);

        private void MenuDateShortUS_Click(object sender, RoutedEventArgs e)
            => SetDateFormat("ddd, MMM d, yyyy", DateFormatMode.ShortUS);

        // ═════════════════════════════════════════════════════════════
        // Context menu — Always on Top / Start with Windows
        // ═════════════════════════════════════════════════════════════
        private void MenuAlwaysOnTop_Click(object sender, RoutedEventArgs e)
        {
            Topmost = MenuAlwaysOnTop.IsChecked;
            SaveSettings();
        }

        private void MenuStartWithWindows_Click(object sender, RoutedEventArgs e)
        {
            SetStartWithWindows(MenuStartWithWindows.IsChecked);
            SaveSettings();
        }
    }
}
