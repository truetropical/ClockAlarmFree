using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace ClockAlarmWidget.App
{
    public static class ThemeManager
    {
        public static void ApplyTheme(string theme)
        {
            bool isDark = true;
            if (theme == "light") isDark = false;
            else if (theme == "system" || theme == "custom")
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                    var val = key?.GetValue("AppsUseLightTheme");
                    isDark = !(val is int i && i == 1);
                }
                catch { isDark = true; }
            }

            var res = Application.Current.Resources;

            // Override standard Windows System Colors to force default WPF controls (ComboBox, DatePicker) to follow theme
            res[SystemColors.WindowBrushKey] = GetBrush(isDark ? "#0A0A0A" : "#FFFFFF");
            res[SystemColors.WindowTextBrushKey] = GetBrush(isDark ? "#FFFFFF" : "#111111");
            res[SystemColors.ControlBrushKey] = GetBrush(isDark ? "#1A1A1A" : "#F0F0F0");
            res[SystemColors.ControlTextBrushKey] = GetBrush(isDark ? "#FFFFFF" : "#111111");
            res[SystemColors.ControlLightBrushKey] = GetBrush(isDark ? "#252525" : "#F8F8F8");
            res[SystemColors.ControlLightLightBrushKey] = GetBrush(isDark ? "#333333" : "#FFFFFF");
            res[SystemColors.HighlightBrushKey] = GetBrush("#0078D7");
            res[SystemColors.HighlightTextBrushKey] = GetBrush("#FFFFFF");

            // App Brushes
            res["ThemeBackgroundBrush"] = GetBrush(isDark ? "#1A1A1A" : "#F8F8F8");
            res["ThemeForegroundBrush"] = GetBrush(isDark ? "#FFFFFF" : "#111111");
            res["ThemeSecondaryTextBrush"] = GetBrush(isDark ? "#AAFFFFFF" : "#666666");
            res["ThemeBorderBrush"] = GetBrush(isDark ? "#333333" : "#E5E5E5");
            res["ThemeControlBackgroundBrush"] = GetBrush(isDark ? "#252525" : "#FFFFFF");

            // Explicit darker background for input fields for deep contrast against panels
            res["ThemeInputBackgroundBrush"] = GetBrush(isDark ? "#0A0A0A" : "#FFFFFF");

            res["ThemeButtonBackgroundBrush"] = GetBrush(isDark ? "#333333" : "#E0E0E0");
            res["ThemeButtonHoverBrush"] = GetBrush(isDark ? "#454545" : "#C8C8C8");
            res["ThemeButtonPressedBrush"] = GetBrush(isDark ? "#555555" : "#A8A8A8");
            res["ThemeButtonDisabledBrush"] = GetBrush(isDark ? "#222222" : "#F0F0F0");
            res["ThemeButtonForegroundBrush"] = GetBrush(isDark ? "#FFFFFF" : "#333333");
            res["ThemeBannerBackgroundBrush"] = GetBrush(isDark ? "#332B00" : "#FFF8E1");
            res["ThemeBannerBorderBrush"] = GetBrush(isDark ? "#B28900" : "#FFD54F");
            res["ThemeBannerForegroundBrush"] = GetBrush(isDark ? "#FFD54F" : "#7B5800");
        }

        private static SolidColorBrush GetBrush(string hex) =>
            new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    }
}
