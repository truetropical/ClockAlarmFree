using System.Diagnostics;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class ProUpsellWindow : Window
    {
        public ProUpsellWindow()
        {
            InitializeComponent();
            WindowHelper.ApplyOverlapPosition(this);
        }

        private void OpenStore_Click(object sender, RoutedEventArgs e)
        {
            // Replace YOUR_PRODUCT_ID with your actual MS Store App ID
            string storeLink = "ms-windows-store://pdp/?ProductId=YOUR_PRODUCT_ID";
            
            try
            {
                Process.Start(new ProcessStartInfo(storeLink) { UseShellExecute = true });
            }
            catch
            {
                // Fallback web link if the Store protocol fails
                string webLink = "https://apps.microsoft.com/detail/YOUR_PRODUCT_ID";
                try
                {
                    Process.Start(new ProcessStartInfo(webLink) { UseShellExecute = true });
                }
                catch
                {
                    MessageBox.Show("Unable to launch the store link.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            
            Close();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}