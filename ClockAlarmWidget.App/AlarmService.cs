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
        // ── Free tier limit ───────────────────────────────────────────
        public const int FreeAlarmLimit = 10;
        public bool AtFreeLimit() => Alarms.Count >= FreeAlarmLimit;

        // ── Holiday / global disable ──────────────────────────────────
        public bool AllDisabled { get; set; } = false;

        // ── Storage ───────────────────────────────────────────────────
        private static readonly string _appDir =
            Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData), "ClockAlarmWidget");

        private static readonly string _alarmsPath =
            Path.Combine(_appDir, "alarms.json");

        private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

        // ── State ─────────────────────────────────────────────────────
        public List<AlarmModel> Alarms { get; private set; } = new();

        // Track which alarms have already fired this minute so they
        // don't re-fire every tick within the same minute.
        private readonly HashSet<Guid> _firedThisMinute = new();
        private int _lastCheckedMinute = -1;

        private DispatcherTimer? _timer;

        public event EventHandler<AlarmFiredEventArgs>? AlarmFired;

        // ── Lifecycle ─────────────────────────────────────────────────
        public void Start()
        {
            Load();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _timer.Tick += Tick;
            _timer.Start();
        }

        public void Stop() => _timer?.Stop();

        // ── Tick ──────────────────────────────────────────────────────
        private void Tick(object? sender, EventArgs e)
        {
            // Global holiday/disable switch
            if (AllDisabled) return;

            var now = DateTime.Now;
            int currentMinute = now.Hour * 60 + now.Minute;

            // Reset fired-set when we move into a new minute
            if (currentMinute != _lastCheckedMinute)
            {
                _firedThisMinute.Clear();
                _lastCheckedMinute = currentMinute;
            }

            foreach (var alarm in Alarms.Where(a => a.IsEnabled))
            {
                if (_firedThisMinute.Contains(alarm.Id)) continue;
                if (alarm.Hour != now.Hour || alarm.Minute != now.Minute) continue;

                // Check day-of-week for recurring alarms
                if (!alarm.IsOneShot)
                {
                    int dow = (int)now.DayOfWeek; // 0=Sun
                    if (!alarm.DaysOfWeek[dow]) continue;
                }

                _firedThisMinute.Add(alarm.Id);
                AlarmFired?.Invoke(this, new AlarmFiredEventArgs(alarm));

                // Auto-disable one-shot alarms after firing
                if (alarm.IsOneShot)
                {
                    alarm.IsEnabled = false;
                    Save();
                }
            }
        }

        // ── CRUD ──────────────────────────────────────────────────────
        public void Add(AlarmModel alarm)
        {
            Alarms.Add(alarm);
            Save();
        }

        public void Remove(Guid id)
        {
            Alarms.RemoveAll(a => a.Id == id);
            Save();
        }

        public void Update(AlarmModel alarm)
        {
            var idx = Alarms.FindIndex(a => a.Id == alarm.Id);
            if (idx >= 0) Alarms[idx] = alarm;
            Save();
        }

        // ── Persistence ───────────────────────────────────────────────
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

        // ── Summary text for main widget ──────────────────────────────
        public string GetSummaryText()
        {
            var enabled = Alarms.Where(a => a.IsEnabled).OrderBy(a => a.TimeOfDay).ToList();
            if (enabled.Count == 0) return "No alarms set";
            if (enabled.Count == 1)
                return $"⏰  {enabled[0].Hour:D2}:{enabled[0].Minute:D2}  {enabled[0].Label}";
            return $"⏰  {enabled[0].Hour:D2}:{enabled[0].Minute:D2}  +{enabled.Count - 1} more";
        }
    }
}
