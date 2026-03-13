using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _ = LicenceService.CheckLicenceAsync();

            // TODO: REMOVE BEFORE PUBLISHING — enables Pro features for local testing
#if DEBUG
            LicenceService.SimulatePro(true);
#endif
        }
    }
}
