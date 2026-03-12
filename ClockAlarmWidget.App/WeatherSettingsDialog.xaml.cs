using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Navigation;

namespace ClockAlarmWidget.App
{
    public partial class WeatherSettingsDialog : Window
    {
        private readonly WeatherService _service;
        private bool _showingKey = false;
        private bool _syncing = false;

        public string ResultApiKey { get; private set; } = "";
        public string ResultLocation { get; private set; } = "";
        public bool ResultUseCelsius { get; private set; } = true;

        public WeatherSettingsDialog(WeatherService service,
            string currentKey, string currentLocation, bool useCelsius)
        {
            _service = service;
            InitializeComponent();

            ApiKeyBox.Password   = currentKey;
            ApiKeyVisible.Text   = currentKey;
            LocationBox.Text     = currentLocation;
            RadioCelsius.IsChecked     = useCelsius;
            RadioFahrenheit.IsChecked  = !useCelsius;
        }

        // ── Show / hide API key ───────────────────────────────────────
        private void ShowKey_Click(object sender, RoutedEventArgs e)
        {
            _showingKey = !_showingKey;
            ApiKeyBox.Visibility     = _showingKey ? Visibility.Collapsed : Visibility.Visible;
            ApiKeyVisible.Visibility = _showingKey ? Visibility.Visible   : Visibility.Collapsed;
            ShowKeyBtn.Content       = _showingKey ? "Hide" : "Show";
        }

        private void ApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_syncing) return;
            _syncing = true;
            ApiKeyVisible.Text = ApiKeyBox.Password;
            _syncing = false;
        }

        private void ApiKeyVisible_TextChanged(object sender,
            System.Windows.Controls.TextChangedEventArgs e)
        {
            if (_syncing) return;
            _syncing = true;
            ApiKeyBox.Password = ApiKeyVisible.Text;
            _syncing = false;
        }

        // ── Hyperlink ─────────────────────────────────────────────────
        private void Hyperlink_RequestNavigate(object sender,
            RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri)
                { UseShellExecute = true });
            e.Handled = true;
        }

        // ── Status display ────────────────────────────────────────────
        private void ShowStatus(string message, bool success)
        {
            StatusBorder.Visibility  = Visibility.Visible;
            StatusBorder.Background  = new SolidColorBrush(
                success ? Color.FromRgb(0xE8, 0xF5, 0xE9)
                        : Color.FromRgb(0xFF, 0xEB, 0xEE));
            StatusBorder.BorderBrush = new SolidColorBrush(
                success ? Color.FromRgb(0xA5, 0xD6, 0xA7)
                        : Color.FromRgb(0xEF, 0x9A, 0x9A));
            StatusLabel.Foreground   = new SolidColorBrush(
                success ? Color.FromRgb(0x1B, 0x5E, 0x20)
                        : Color.FromRgb(0xB7, 0x1C, 0x1C));
            StatusLabel.Text = message;
        }

        // ── Test connection ───────────────────────────────────────────
        private async void TestConnection_Click(object sender, RoutedEventArgs e)
        {
            ShowStatus("Testing connection…", true);
            StatusBorder.Background  = new SolidColorBrush(Color.FromRgb(0xE3, 0xF2, 0xFD));
            StatusBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x90, 0xCA, 0xF9));
            StatusLabel.Foreground   = new SolidColorBrush(Color.FromRgb(0x0D, 0x47, 0xA1));

            var key = ApiKeyBox.Password.Trim();
            var loc = LocationBox.Text.Trim();

            var (success, message) = await _service.TestAsync(key, loc);
            ShowStatus(message, success);
        }

        // ── Save / Cancel ─────────────────────────────────────────────
        private void Save_Click(object sender, RoutedEventArgs e)
        {
            ResultApiKey      = ApiKeyBox.Password.Trim();
            ResultLocation    = LocationBox.Text.Trim();
            ResultUseCelsius  = RadioCelsius.IsChecked == true;
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
            => DialogResult = false;
    }
}
