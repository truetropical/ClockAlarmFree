using System;

namespace ClockAlarmWidget.App
{
    public class AlarmModel
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Label { get; set; } = "Alarm";

        public int Hour { get; set; }
        public int Minute { get; set; }

        // 0=Sun … 6=Sat; all false = one-shot
        public bool[] DaysOfWeek { get; set; } = new bool[7];

        public bool IsEnabled { get; set; } = true;

        // Volume 0.0 – 1.0
        public double Volume { get; set; } = 1.0;

        // Full path to the chosen .wav file; null = default (Windows Alarm.wav)
        public string? SoundFile { get; set; }

        public TimeSpan TimeOfDay => new(Hour, Minute, 0);
        public bool IsOneShot => Array.TrueForAll(DaysOfWeek, d => !d);
    }
}
