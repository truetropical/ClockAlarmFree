using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace ClockAlarmWidget.App
{
    public partial class InstructionsDialog : Window
    {
        public InstructionsDialog()
        {
            InitializeComponent();
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri)
                { UseShellExecute = true });
            e.Handled = true;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
            => Close();
    }
}
