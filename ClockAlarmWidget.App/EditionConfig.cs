using System;
using System.IO;

namespace ClockAlarmWidget.App
{
    public static class EditionConfig
    {
        public const string AppFolderName = "ClockAlarmWidget.Free";
        public const string RunValueName = "ClockAlarmWidget.Free";
        public static string AppDataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName);
    }
}
