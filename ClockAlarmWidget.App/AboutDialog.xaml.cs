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