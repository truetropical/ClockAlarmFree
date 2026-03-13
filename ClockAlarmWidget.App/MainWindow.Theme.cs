using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Color = System.Windows.Media.Color;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ═════════════════════════════════════════════════════════════
        // Theme — apply named theme
        // ═════════════════════════════════════════════════════════════
        internal void ApplyTheme(string theme)
        {
            switch (theme)
            {
                case "dark":
                    _currentTheme = "dark";
                    _bgColor   = Color.FromRgb(0x1e, 0x1e, 0x1e);
                    _textColor = Colors.White;
                    _subColor  = Color.FromArgb(0xAA, 0xFF, 0xFF, 0xFF);
                    _dimColor  = Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF);
                    ApplyColours();
                    break;

                case "light":
                    _currentTheme = "light";
                    _bgColor   = Color.FromRgb(0xF3, 0xF3, 0xF3);
                    _textColor = Color.FromRgb(0x11, 0x11, 0x11);
                    _subColor  = Color.FromArgb(0xCC, 0x11, 0x11, 0x11);
                    _dimColor  = Color.FromArgb(0x88, 0x11, 0x11, 0x11);
                    ApplyColours();
                    break;

                case "system":
                    _currentTheme = "system";
                    ApplyTheme(IsWindowsDarkMode() ? "dark" : "light");
                    _currentTheme = "system";   // restore after recursive call
                    break;

                case "custom":
                    PickCustomColours();
                    break;
            }
        }

        // ═════════════════════════════════════════════════════════════
        // Theme — push colours to all UI elements
        // ═════════════════════════════════════════════════════════════
        internal void ApplyColours()
        {
            if (WidgetBorder == null) return;

            byte bgA = (byte)(_bgOpacity * 255);
            WidgetBorder.Background = new SolidColorBrush(
                Color.FromArgb(bgA, _bgColor.R, _bgColor.G, _bgColor.B));

            byte tA = (byte)(_textOpacity * 255);
            byte sA = (byte)(_textOpacity * _subColor.A);
            byte dA = (byte)(_textOpacity * _dimColor.A);

            // Clock panel
            TimeDisplay.Foreground  = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            DateDisplay.Foreground  = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            AlarmDisplay.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));
            ResizeHandle.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));

            // Weather panel
            WeatherCurrentLine.Foreground  = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WeatherSubLine.Foreground      = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            WeatherForecastLine.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WeatherStaleLine.Foreground    = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));

            // World Clock panel
            WcHomeCityLabel.Foreground     = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcHomeTimeDisplay.Foreground   = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcHomeDateDisplay.Foreground   = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            WcHomeOffsetLabel.Foreground   = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));
            WcSecondCityLabel.Foreground   = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcSecondTimeDisplay.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcSecondDateDisplay.Foreground = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            WcSecondOffsetLabel.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));

            // Countdown panel
            CountdownEventLabel.Foreground   = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            CountdownTimerDisplay.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            CountdownTargetLabel.Foreground  = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));
        }

        // ═════════════════════════════════════════════════════════════
        // Theme — system dark mode detection (Win 10 1903+, Win 11)
        // ═════════════════════════════════════════════════════════════
        private static bool IsWindowsDarkMode()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var val = key?.GetValue("AppsUseLightTheme");
                return val is int i && i == 0;
            }
            catch { return true; }
        }

        // ═════════════════════════════════════════════════════════════
        // Theme — custom colour picker
        // ═════════════════════════════════════════════════════════════
        private void PickCustomColours()
        {
            var origBg   = _bgColor;
            var origText = _textColor;

            var dialog = new CustomColourDialog(_bgColor, _textColor) { Owner = this };
            dialog.LivePreview = (bg, text) =>
            {
                _bgColor  = bg;
                _textColor = text;
                _subColor  = Color.FromArgb(0xAA, text.R, text.G, text.B);
                _dimColor  = Color.FromArgb(0x66, text.R, text.G, text.B);
                ApplyColours();
            };

            if (dialog.ShowDialog() == true)
            {
                _bgColor   = dialog.SelectedBgColor;
                _textColor = dialog.SelectedTextColor;
                _subColor  = Color.FromArgb(0xAA, _textColor.R, _textColor.G, _textColor.B);
                _dimColor  = Color.FromArgb(0x66, _textColor.R, _textColor.G, _textColor.B);
                _currentTheme = "custom";
                SetThemeChecked("custom");
                ApplyColours();
                SaveSettings();
            }
            else
            {
                _bgColor   = origBg;
                _textColor = origText;
                _subColor  = Color.FromArgb(0xAA, origText.R, origText.G, origText.B);
                _dimColor  = Color.FromArgb(0x66, origText.R, origText.G, origText.B);
                ApplyColours();
            }
        }

        // ═════════════════════════════════════════════════════════════
        // Context menu — theme checks
        // ═════════════════════════════════════════════════════════════
        internal void SetThemeChecked(string theme)
        {
            MenuThemeDark.IsChecked   = theme == "dark";
            MenuThemeLight.IsChecked  = theme == "light";
            MenuThemeSystem.IsChecked = theme == "system";
            MenuThemeCustom.IsChecked = theme == "custom";
        }

        private void MenuThemeDark_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("dark");   ApplyTheme("dark");   SaveSettings(); }

        private void MenuThemeLight_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("light");  ApplyTheme("light");  SaveSettings(); }

        private void MenuThemeSystem_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("system"); ApplyTheme("system"); SaveSettings(); }

        private void MenuThemeCustom_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("custom"); ApplyTheme("custom"); }

        // ═════════════════════════════════════════════════════════════
        // Context menu — opacity sliders
        // ═════════════════════════════════════════════════════════════
        private void BgOpacitySlider_ValueChanged(object sender,
            System.Windows.RoutedPropertyChangedEventArgs<double> e)
        {
            _bgOpacity = BgOpacitySlider.Value / 100.0;
            ApplyColours();
            SaveSettings();
        }

        private void TextOpacitySlider_ValueChanged(object sender,
            System.Windows.RoutedPropertyChangedEventArgs<double> e)
        {
            _textOpacity = TextOpacitySlider.Value / 100.0;
            ApplyColours();
            SaveSettings();
        }
    }
}
