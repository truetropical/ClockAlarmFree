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

            Width  = _settings.WindowWidth;
            Height = _settings.WindowWidth / (16.0 / 7.0);

            if (_settings.WindowLeft >= 0 && _settings.WindowTop >= 0)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = _settings.WindowLeft;
                Top  = _settings.WindowTop;
            }

            _is24Hour = _settings.Is24Hour;
            Menu24Hour.IsChecked = _is24Hour;
            Menu12Hour.IsChecked = !_is24Hour;

            RestoreDateFormatMenu();

            Topmost = _settings.AlwaysOnTop;
            MenuAlwaysOnTop.IsChecked = _settings.AlwaysOnTop;

            bool stw = GetStartWithWindows();
            MenuStartWithWindows.IsChecked = stw;
            _settings.StartWithWindows     = stw;

            MenuTurnOffAllAlarms.IsChecked = _settings.AllAlarmsDisabled;

            _bgOpacity   = _settings.BgOpacity;
            _textOpacity = _settings.TextOpacity;
            BgOpacitySlider.Value   = _bgOpacity   * 100;
            TextOpacitySlider.Value = _textOpacity  * 100;

            // Auto-cycle
            var savedCycleMode = (AutoCycleMode)_settings.AutoCycleMode;
            SyncAutoCycleMenuChecks(savedCycleMode);
            if (savedCycleMode != AutoCycleMode.Off)
                StartAutoCycle(savedCycleMode);

            // Pre-reveal Pro items if the persisted flag already says Pro
            // (Full ShowProMenuItems() is called after ctor wiring completes)
            if (_settings.HasEverBeenPro)
            {
                MenuDateCustom.Visibility      = Visibility.Visible;
                MenuAutoCycleCustom.Visibility = Visibility.Visible;
            }

            // Theme
            if (_settings.Theme == "custom")
            {
                try
                {
                    _bgColor   = (Color)ColorConverter.ConvertFromString(_settings.CustomBg);
                    _textColor = (Color)ColorConverter.ConvertFromString(_settings.CustomText);
                    _subColor  = Color.FromArgb(0xAA, _textColor.R, _textColor.G, _textColor.B);
                    _dimColor  = Color.FromArgb(0x66, _textColor.R, _textColor.G, _textColor.B);
                    _currentTheme = "custom";
                    SetThemeChecked("custom");
                    ApplyColours();
                }
                catch { ApplyTheme("dark"); }
            }
            else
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
                var bounds = RestoreBounds;
                _settings.Theme             = _currentTheme;
                _settings.BgOpacity         = _bgOpacity;
                _settings.TextOpacity       = _textOpacity;
                _settings.Is24Hour          = _is24Hour;
                _settings.DateFormat        = _dateFormat;   // backwards compat
                _settings.AlwaysOnTop       = Topmost;
                _settings.StartWithWindows  = GetStartWithWindows();
                _settings.AllAlarmsDisabled = MenuTurnOffAllAlarms.IsChecked;
                _settings.WindowLeft        = double.IsNaN(bounds.Left)  ? Left  : bounds.Left;
                _settings.WindowTop         = double.IsNaN(bounds.Top)   ? Top   : bounds.Top;
                _settings.WindowWidth       = double.IsNaN(bounds.Width) ? Width : bounds.Width;
                _settings.CustomBg   = $"#{_bgColor.R:X2}{_bgColor.G:X2}{_bgColor.B:X2}";
                _settings.CustomText = $"#{_textColor.R:X2}{_textColor.G:X2}{_textColor.B:X2}";

                if (LicenceService.IsPro)
                    _settings.HasEverBeenPro = true;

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

            if (mode == DateFormatMode.Custom &&
                !string.IsNullOrWhiteSpace(_settings.CustomDateFormat))
            {
                _dateFormat = _settings.CustomDateFormat;
            }
            else
            {
                _dateFormat = _settings.DateFormat;
                mode = _settings.DateFormat switch
                {
                    "dddd, d MMMM yyyy"  => DateFormatMode.Long,
                    "ddd, d MMM yyyy"    => DateFormatMode.Short,
                    "dddd, MMMM d, yyyy" => DateFormatMode.LongUS,
                    "ddd, MMM d, yyyy"   => DateFormatMode.ShortUS,
                    _                    => DateFormatMode.Long
                };
            }

            SetDateFormatMenuChecked(mode);
        }

        // ═════════════════════════════════════════════════════════════
        // Date format — sync all 5 checkboxes
        // ═════════════════════════════════════════════════════════════
        internal void SetDateFormatMenuChecked(DateFormatMode mode)
        {
            MenuDateLong.IsChecked    = mode == DateFormatMode.Long;
            MenuDateShort.IsChecked   = mode == DateFormatMode.Short;
            MenuDateLongUS.IsChecked  = mode == DateFormatMode.LongUS;
            MenuDateShortUS.IsChecked = mode == DateFormatMode.ShortUS;
            MenuDateCustom.IsChecked  = mode == DateFormatMode.Custom;
        }

        // ═════════════════════════════════════════════════════════════
        // Custom Date Format dialog (Pro)
        // ═════════════════════════════════════════════════════════════
        private void MenuDateCustom_Click(object sender, RoutedEventArgs e)
        {
            var startingFmt = string.IsNullOrWhiteSpace(_settings.CustomDateFormat)
                ? _dateFormat
                : _settings.CustomDateFormat;

            var dlg = new CustomDateFormatDialog(startingFmt) { Owner = this };

            if (dlg.ShowDialog() == true)
            {
                _settings.CustomDateFormat = dlg.ResultFormat;
                _dateFormat                = dlg.ResultFormat;
                _settings.DateFormatMode   = DateFormatMode.Custom;
                SetDateFormatMenuChecked(DateFormatMode.Custom);
                UpdateClock();
                SaveSettings();
            }
            else
            {
                if (_settings.DateFormatMode != DateFormatMode.Custom)
                    MenuDateCustom.IsChecked = false;
            }
        }

        // ═════════════════════════════════════════════════════════════
        // Startup registry helpers (Win 10 / Win 11)
        // ═════════════════════════════════════════════════════════════
        internal static bool GetStartWithWindows()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
                return key?.GetValue(AppName) != null;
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
                        key.SetValue(AppName, $"\"{exe}\"");
                }
                else
                {
                    key.DeleteValue(AppName, throwOnMissingValue: false);
                }
            }
            catch { }
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu — Help & Tips
        // ═════════════════════════════════════════════════════════════
        private void MenuInstructions_Click(object sender, RoutedEventArgs e)
            => new InstructionsDialog { Owner = this }.ShowDialog();
    }
}
