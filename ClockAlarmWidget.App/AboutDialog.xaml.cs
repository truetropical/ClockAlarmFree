using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace ClockAlarmWidget.App
{
    public partial class AboutDialog : Window
    {
        public AboutDialog()
        {
            InitializeComponent();
            DescriptionText.Text = "A lightweight, transparent desktop widget that displays a customizable clock, alarms, countdown events, and world timezones. No ads. No telemetry. Fully native WPF desktop experience.";
            VersionText.Text = $"Version {typeof(AboutDialog).Assembly.GetName().Version?.ToString(3)} - Windows 10 1809+ | x64";

            WindowStartupLocation = WindowStartupLocation.Manual;
            var s = SettingsService.Load();
            Topmost = s.AlwaysOnTop;
            WindowHelper.ApplyOverlapPosition(this);
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch { }
            e.Handled = true;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
