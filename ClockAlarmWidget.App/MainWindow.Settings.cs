using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Color = System.Windows.Media.Color;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ═════════════════════════════════════════════════════════════
        // Settings — Load
        // ═════════════════════════════════════════════════════════════
        private void LoadSettings()
        {
            _settings = SettingsService.Load();

            Width = _settings.WindowWidth;
            Height = _settings.WindowWidth / AspectRatio;

            if (_settings.WindowLeft >= 0 && _settings.WindowTop >= 0)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = _settings.WindowLeft;
                Top = _settings.WindowTop;
            }

            _is24Hour = _settings.Is24Hour;
            Menu24Hour.IsChecked = _is24Hour;
            Menu12Hour.IsChecked = !_is24Hour;

            RestoreDateFormatMenu();

            Topmost = _settings.AlwaysOnTop;
            MenuAlwaysOnTop.IsChecked = _settings.AlwaysOnTop;

            bool stw = GetStartWithWindows();
            MenuStartWithWindows.IsChecked = stw;
            _settings.StartWithWindows = stw;

            MenuTurnOffAllAlarms.IsChecked = _settings.AllAlarmsDisabled;

            _bgOpacity = _settings.BgOpacity;
            _textOpacity = _settings.TextOpacity;
            BgOpacitySlider.Value = _bgOpacity * 100;
            TextOpacitySlider.Value = _textOpacity * 100;

            // Auto-cycle
            var savedCycleMode = (AutoCycleMode)_settings.AutoCycleMode;
            SyncAutoCycleMenuChecks(savedCycleMode);
            if (savedCycleMode != AutoCycleMode.Off)
                StartAutoCycle(savedCycleMode);


            // Theme
            {
                ApplyTheme(_settings.Theme);
                SetThemeChecked(_settings.Theme);
            }

            _settingsLoaded = true;
        }

        // ═════════════════════════════════════════════════════════════
        // Settings — Save
        // ═════════════════════════════════════════════════════════════
        internal void SaveSettings()
        {
            if (!_settingsLoaded) return;
            try
            {
                _settings.Theme = _currentTheme;
                _settings.BgOpacity = _bgOpacity;
                _settings.TextOpacity = _textOpacity;
                _settings.Is24Hour = _is24Hour;
                _settings.DateFormat = _dateFormat;
                _settings.AlwaysOnTop = Topmost;
                _settings.StartWithWindows = GetStartWithWindows();
                _settings.AllAlarmsDisabled = MenuTurnOffAllAlarms.IsChecked;

                // Bulletproof Window bounds (WPF can return NaN prior to render which breaks JSON saving)
                if (!double.IsNaN(Left)) _settings.WindowLeft = Left;
                if (!double.IsNaN(Top)) _settings.WindowTop = Top;
                if (!double.IsNaN(Width)) _settings.WindowWidth = Width;

                SettingsService.Save(_settings);
            }
            catch { }
        }

        // ═════════════════════════════════════════════════════════════
        // Date format — restore from persisted mode
        // ═════════════════════════════════════════════════════════════
        private void RestoreDateFormatMenu()
        {
            var mode = _settings.DateFormatMode;

            {
                _dateFormat = _settings.DateFormat;
                mode = _settings.DateFormat switch
                {
                    "dddd, d MMMM yyyy" => DateFormatMode.Long,
                    "ddd, d MMM yyyy" => DateFormatMode.Short,
                    "dddd, MMMM d, yyyy" => DateFormatMode.LongUS,
                    "ddd, MMM d, yyyy" => DateFormatMode.ShortUS,
                    _ => DateFormatMode.Long
                };
            }

            SetDateFormatMenuChecked(mode);
        }

        // ═════════════════════════════════════════════════════════════
        // Date format — sync all 5 checkboxes
        // ═════════════════════════════════════════════════════════════
        internal void SetDateFormatMenuChecked(DateFormatMode mode)
        {
            MenuDateLong.IsChecked = mode == DateFormatMode.Long;
            MenuDateShort.IsChecked = mode == DateFormatMode.Short;
            MenuDateLongUS.IsChecked = mode == DateFormatMode.LongUS;
            MenuDateShortUS.IsChecked = mode == DateFormatMode.ShortUS;
        }

        // ═════════════════════════════════════════════════════════════
        // Custom Date Format dialog (Pro)
        // ═════════════════════════════════════════════════════════════
        // ═════════════════════════════════════════════════════════════
        // Startup registry helpers (Win 10 / Win 11)
        // ═════════════════════════════════════════════════════════════
        internal static bool GetStartWithWindows()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
                return key?.GetValue(EditionConfig.RunValueName) != null;
            }
            catch { return false; }
        }

        internal static void SetStartWithWindows(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                if (key == null) return;
                if (enable)
                {
                    var exe = System.Diagnostics.Process
                        .GetCurrentProcess().MainModule?.FileName ?? "";
                    if (!string.IsNullOrEmpty(exe))
                        key.SetValue(EditionConfig.RunValueName, $"\"{exe}\"");
                }
                else
                {
                    key.DeleteValue(EditionConfig.RunValueName, throwOnMissingValue: false);
                }
            }
            catch { }
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu — Help & Tips
        // ═════════════════════════════════════════════════════════════
        private void MenuInstructions_Click(object sender, RoutedEventArgs e)
            => new InstructionsDialog { Owner = this }.ShowDialog();
        private void MenuAbout_Click(object sender, RoutedEventArgs e) => new AboutDialog { Owner = this }.ShowDialog();
        private void MenuTips_Click(object sender, RoutedEventArgs e) => new InstructionsDialog { Owner = this }.ShowDialog();
        private void MenuLicense_Click(object sender, RoutedEventArgs e) => OpenUrl("https://truetropical.github.io/license.html");
        private void MenuUserGuide_Click(object sender, RoutedEventArgs e) => OpenUrl("https://truetropical.github.io/clockalarm/clockalarm-guide.html");
        private void MenuTechSupport_Click(object sender, RoutedEventArgs e) => OpenUrl("https://truetropical.github.io/tech-support.html");
        private void MenuDonate_Click(object sender, RoutedEventArgs e) => OpenUrl("https://truetropical.github.io/donate.html");

        private void OpenUrl(string url)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { MessageBox.Show("Unable to open the link.", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
        private void MenuExploreApps_Click(object sender, RoutedEventArgs e) => OpenUrl("https://truetropical.github.io/");
    }
}
