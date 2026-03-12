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
        /// Optional path to a .wav/.mp3 file.
        /// Null / empty = use Windows "Exclamation" system sound.
        /// </summary>
        public string? SoundFile  { get; set; } = null;

        public TimeSpan Remaining => Target - DateTime.Now;
        public bool     IsExpired => DateTime.Now >= Target;
    }
}
