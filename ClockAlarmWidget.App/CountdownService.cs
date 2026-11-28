using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ClockAlarmWidget.App
{
    public class CountdownFiredEventArgs : EventArgs
    {
        public CountdownEvent Event { get; }
        public CountdownFiredEventArgs(CountdownEvent ev) => Event = ev;
    }

    public class CountdownService
    {

        // ── Fired notification ────────────────────────────────────────
        public event EventHandler<CountdownFiredEventArgs>? CountdownFired;

        // ── Storage ───────────────────────────────────────────────────
        private static readonly string _appDir =
            EditionConfig.AppDataDir;

        private static readonly string _path =
            Path.Combine(_appDir, "countdowns.json");

        private static readonly JsonSerializerOptions _json =
            new() { WriteIndented = true };

        // ── State ─────────────────────────────────────────────────────
        public List<CountdownEvent> Events { get; private set; } = new();

        private readonly HashSet<Guid> _fired = new();

        // ── Lifecycle ─────────────────────────────────────────────────
        public void Load()
        {
            try
            {
                if (!File.Exists(_path)) return;
                var json = File.ReadAllText(_path);
                Events = JsonSerializer.Deserialize<List<CountdownEvent>>(json, _json)
                         ?? new List<CountdownEvent>();
            }
            catch { Events = new List<CountdownEvent>(); }

            // ── FIX: Pre-populate _fired with events that are already
            //    expired at load time so they never fire on first Tick().
            //    Without this, any past-due event fires immediately on startup.
            foreach (var ev in Events.Where(e => e.IsExpired))
                _fired.Add(ev.Id);
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(_appDir);
                var tmp = _path + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(Events, _json));
                File.Move(tmp, _path, overwrite: true);
            }
            catch { }
        }

        // ── CRUD ──────────────────────────────────────────────────────
        public const int MaxEvents = 1;
        public void Add(CountdownEvent ev)
        {
            if (Events.Count >= MaxEvents)
            {
                System.Windows.MessageBox.Show("The free edition supports one event.");
                return;
            }
            Events.Add(ev); Save();
        }
        public void Remove(Guid id)           { Events.RemoveAll(e => e.Id == id); _fired.Remove(id); Save(); }
        public void Update(CountdownEvent ev)
        {
            var idx = Events.FindIndex(e => e.Id == ev.Id);
            if (idx >= 0) Events[idx] = ev;
            if (ev.Target > DateTime.Now) _fired.Remove(ev.Id);
            Save();
        }

        // ── Next upcoming enabled event ───────────────────────────────
        public CountdownEvent? NextEvent() =>
            Events
                .Where(e => e.IsEnabled && !e.IsExpired)
                .OrderBy(e => e.Target)
                .FirstOrDefault();

        // ── Called every second from MainWindow clock tick ────────────
        public void Tick()
        {
            foreach (var ev in Events.Where(e => e.IsEnabled))
            {
                if (ev.IsExpired && !_fired.Contains(ev.Id))
                {
                    _fired.Add(ev.Id);
                    CountdownFired?.Invoke(this, new CountdownFiredEventArgs(ev));
                }
            }
        }

        // ── Allow re-arm (e.g. after Stop Notification) ───────────────
        public void AcknowledgeFired(Guid id) => _fired.Add(id);
    }
}
