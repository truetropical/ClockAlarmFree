using System.Threading;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public partial class App : Application
    {
        private Mutex? _singleInstanceMutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            _singleInstanceMutex = new Mutex(true, "ClockAlarmWidget.App.SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                MessageBox.Show("ClockAlarm is already running.", "ClockAlarm", MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown(0);
                return;
            }


        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                _singleInstanceMutex?.ReleaseMutex();
                _singleInstanceMutex?.Dispose();
            }
            catch { }

            base.OnExit(e);
        }
    }
}
