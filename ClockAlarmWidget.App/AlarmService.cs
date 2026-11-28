using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Threading;

namespace ClockAlarmWidget.App
{
    public class AlarmFiredEventArgs : EventArgs
    {
        public AlarmModel Alarm { get; }
        public AlarmFiredEventArgs(AlarmModel alarm) => Alarm = alarm;
    }

    public class AlarmService
    {

        public bool AllDisabled { get; set; } = false;

        private static readonly string _appDir =
            EditionConfig.AppDataDir;

        private static readonly string _alarmsPath = Path.Combine(_appDir, "alarms.json");

        private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

        public List<AlarmModel> Alarms { get; private set; } = new();

        private readonly HashSet<Guid> _firedThisMinute = new();
        private int _lastCheckedMinute = -1;

        private DispatcherTimer? _timer;

        public event EventHandler<AlarmFiredEventArgs>? AlarmFired;

        public void Start()
        {
            Load();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _timer.Tick += Tick;
            _timer.Start();
        }

        public void Stop() => _timer?.Stop();

        private void Tick(object? sender, EventArgs e)
        {
            if (AllDisabled) return;

            var now = DateTime.Now;
            int currentMinute = now.Hour * 60 + now.Minute;

            if (currentMinute != _lastCheckedMinute)
            {
                _firedThisMinute.Clear();
                _lastCheckedMinute = currentMinute;
            }

            foreach (var alarm in Alarms.Where(a => a.IsEnabled))
            {
                if (_firedThisMinute.Contains(alarm.Id)) continue;
                if (alarm.Hour != now.Hour || alarm.Minute != now.Minute) continue;

                // Advanced Calendar Evaluation checks if the math dictates it should fire today
                if (!alarm.IsFiringToday(now.Date)) continue;

                _firedThisMinute.Add(alarm.Id);
                AlarmFired?.Invoke(this, new AlarmFiredEventArgs(alarm));

                if (alarm.IsOneShot)
                {
                    alarm.IsEnabled = false;
                    Save();
                }
            }
        }

        public const int MaxAlarms = 10;
        public void Add(AlarmModel alarm, bool bypassCap = false)
        {
            if (!bypassCap && Alarms.Count >= MaxAlarms)
            {
                System.Windows.MessageBox.Show("The free edition supports up to 10 alarms.");
                return;
            }
            Alarms.Add(alarm); Save();
        }
        public void Remove(Guid id) { Alarms.RemoveAll(a => a.Id == id); Save(); }
        public void Update(AlarmModel alarm)
        {
            var idx = Alarms.FindIndex(a => a.Id == alarm.Id);
            if (idx >= 0) Alarms[idx] = alarm;
            Save();
        }

        public void Load()
        {
            try
            {
                if (!File.Exists(_alarmsPath)) return;
                var json = File.ReadAllText(_alarmsPath);
                Alarms = JsonSerializer.Deserialize<List<AlarmModel>>(json, _json)
                         ?? new List<AlarmModel>();
            }
            catch { Alarms = new List<AlarmModel>(); }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(_appDir);
                var tmp = _alarmsPath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(Alarms, _json));
                File.Move(tmp, _alarmsPath, overwrite: true);
            }
            catch { }
        }
    }
}
