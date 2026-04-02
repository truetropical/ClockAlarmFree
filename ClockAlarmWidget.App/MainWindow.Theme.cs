using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Color = System.Windows.Media.Color;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        internal string _panelTheme = "dark";

        internal void ApplyTheme(string theme)
        {
            _panelTheme = theme;

            switch (theme)
            {
                case "dark":
                    _currentTheme = "dark";
                    _bgColor = Color.FromRgb(0x1e, 0x1e, 0x1e);
                    _textColor = Colors.White;
                    _subColor = Color.FromArgb(0xAA, 0xFF, 0xFF, 0xFF);
                    _dimColor = Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF);
                    ApplyColours();
                    break;

                case "light":
                    _currentTheme = "light";
                    _bgColor = Color.FromRgb(0xF3, 0xF3, 0xF3);
                    _textColor = Color.FromRgb(0x11, 0x11, 0x11);
                    _subColor = Color.FromArgb(0xCC, 0x11, 0x11, 0x11);
                    _dimColor = Color.FromArgb(0x88, 0x11, 0x11, 0x11);
                    ApplyColours();
                    break;

                case "system":
                    _currentTheme = "system";
                    ApplyTheme(IsWindowsDarkMode() ? "dark" : "light");
                    _currentTheme = "system";
                    break;
            }

            ThemeManager.ApplyTheme(_panelTheme);
        }

        internal void ApplyColours()
        {
            if (WidgetBorder == null) return;

            byte bgA = (byte)(_bgOpacity * 255);
            WidgetBorder.Background = new SolidColorBrush(Color.FromArgb(bgA, _bgColor.R, _bgColor.G, _bgColor.B));

            byte tA = (byte)(_textOpacity * 255);
            byte sA = (byte)(_textOpacity * _subColor.A);
            byte dA = (byte)(_textOpacity * _dimColor.A);

            TimeDisplay.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            DateDisplay.Foreground = new SolidColorBrush(Color.FromArgb(sA, _subColor.R, _subColor.G, _subColor.B));
            AlarmDisplay.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R, _dimColor.G, _dimColor.B));
            ResizeHandle.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R, _dimColor.G, _dimColor.B));

            WeatherCurrentLine.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WeatherSubLine.Foreground = new SolidColorBrush(Color.FromArgb(sA, _subColor.R, _subColor.G, _subColor.B));
            WeatherForecastLine.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WeatherStaleLine.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R, _dimColor.G, _dimColor.B));

            WcHomeCityLabel.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcHomeTimeDisplay.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcHomeDateDisplay.Foreground = new SolidColorBrush(Color.FromArgb(sA, _subColor.R, _subColor.G, _subColor.B));
            WcHomeOffsetLabel.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R, _dimColor.G, _dimColor.B));
            WcSecondCityLabel.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcSecondTimeDisplay.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcSecondDateDisplay.Foreground = new SolidColorBrush(Color.FromArgb(sA, _subColor.R, _subColor.G, _subColor.B));
            WcSecondOffsetLabel.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R, _dimColor.G, _dimColor.B));

            CountdownEventLabel.Foreground = new SolidColorBrush(Color.FromArgb(sA, _subColor.R, _subColor.G, _subColor.B));
            CountdownTimerDisplay.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            CountdownTargetLabel.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R, _dimColor.G, _dimColor.B));
        }

        private static bool IsWindowsDarkMode()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var val = key?.GetValue("AppsUseLightTheme");
                return val is int i && i == 0;
            }
            catch { return true; }
        }

        internal void SetThemeChecked(string theme)
        {
            MenuThemeDark.IsChecked = theme == "dark";
            MenuThemeLight.IsChecked = theme == "light";
            MenuThemeSystem.IsChecked = theme == "system";
        }

        private void MenuThemeDark_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("dark"); ApplyTheme("dark"); SaveSettings(); }

        private void MenuThemeLight_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("light"); ApplyTheme("light"); SaveSettings(); }

        private void MenuThemeSystem_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("system"); ApplyTheme("system"); SaveSettings(); }

        private void BgOpacitySlider_ValueChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
        {
            _bgOpacity = BgOpacitySlider.Value / 100.0;
            ApplyColours();
            SaveSettings();
        }

        private void TextOpacitySlider_ValueChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
        {
            _textOpacity = TextOpacitySlider.Value / 100.0;
            ApplyColours();
            SaveSettings();
        }
    }
}