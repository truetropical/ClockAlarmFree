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
            TipChangeDisplayRun.Text = " — Double-click the widget to instantly rotate through modes: Clock → World Clock → Countdown.";
            TipAutoCycleRun.Text = " — Use Settings > Widget Cycle Interval to rotate displays every 5 minutes.";
            TipClockFormatRun.Text = " — Use Settings > Clock Format for 12/24 hour and date presets.";
            TipThemesRun.Text = " — Use Settings > Display Format to choose System, Dark, or Light, and adjust Background Opacity and Text Opacity.";
            TipAlarmsRun.Text = " — Use Alarm Builder for up to 10 alarms, basic repeating (Once or Days of Week), and standard Windows notification sounds.";
            TipEventsRun.Text = " — Use Countdown Event Builder to track one active upcoming date.";
            TipWorldClockRun.Text = " — Set your Home city and one alternative city via Settings > World Clock.";
            WindowStartupLocation = WindowStartupLocation.Manual;
            var s = SettingsService.Load();
            Topmost = s.AlwaysOnTop;
            WindowHelper.ApplyOverlapPosition(this);
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            e.Handled = true;
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
