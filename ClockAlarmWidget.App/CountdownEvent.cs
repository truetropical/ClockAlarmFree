using System;

namespace ClockAlarmWidget.App
{
    public class CountdownEvent
    {
        public Guid     Id        { get; set; } = Guid.NewGuid();
        public string   Label     { get; set; } = "Event";
        public DateTime Target    { get; set; } = DateTime.Now.AddDays(7);
        public bool     IsEnabled { get; set; } = true;

        /// <summary>
        /// Full path to a .wav file from Windows\Media (or any .wav).
        /// Null / empty = first sound in the list (Windows Alarm / Alarm01).
        /// </summary>
        public string? SoundFile { get; set; } = null;

        /// <summary>0–100, maps to NAudio Volume float at playback time.</summary>
        public int Volume { get; set; } = 80;

        public TimeSpan Remaining => Target - DateTime.Now;
        public bool     IsExpired => DateTime.Now >= Target;
    }
}
