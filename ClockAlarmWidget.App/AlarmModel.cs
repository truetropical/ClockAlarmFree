using System;

namespace ClockAlarmWidget.App
{
    public enum AlarmRepeatMode { Once = 0, DaysOfWeek = 1,
    }

    public class AlarmModel
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Label { get; set; } = "Alarm";

        public int Hour { get; set; }
        public int Minute { get; set; }

        // Backwards compatibility inferencing
        private AlarmRepeatMode? _repeatMode;
        public AlarmRepeatMode RepeatMode
        {
            get
            {
                if (_repeatMode.HasValue) return _repeatMode.Value;
                return Array.Exists(DaysOfWeek, d => d) ? AlarmRepeatMode.DaysOfWeek : AlarmRepeatMode.Once;
            }
            set => _repeatMode = value;
        }

        // Mode: DaysOfWeek
        public bool[] DaysOfWeek { get; set; } = new bool[7];

        public bool IsEnabled { get; set; } = true;
        public double Volume { get; set; } = 1.0;
        public string? SoundFile { get; set; }
        [System.Text.Json.Serialization.JsonIgnore]
        public TimeSpan TimeOfDay => new(Hour, Minute, 0);

        [System.Text.Json.Serialization.JsonIgnore]
        public bool IsOneShot => RepeatMode == AlarmRepeatMode.Once;

        /// <summary>
        /// Highly resilient calendar math to determine the next exact firing date/time.
        /// </summary>
        public DateTime? GetNextOccurrence(DateTime after)
        {
            var time = TimeOfDay;
            DateTime candidate;

            switch (RepeatMode)
            {
                case AlarmRepeatMode.Once:
                    candidate = after.Date + time;
                    if (candidate <= after) candidate = candidate.AddDays(1);
                    return candidate;

                case AlarmRepeatMode.DaysOfWeek:
                    if (!Array.Exists(DaysOfWeek, d => d)) return null;
                    for (int i = 0; i < 8; i++)
                    {
                        candidate = after.Date.AddDays(i) + time;
                        if (DaysOfWeek[(int)candidate.DayOfWeek] && candidate > after)
                            return candidate;
                    }
                    break;

            }
            return null;
        }

        public bool IsFiringToday(DateTime todayDate)
        {
            // Evaluate exactly 1 second before midnight this morning to see if the next fire hits today
            var next = GetNextOccurrence(todayDate.AddSeconds(-1));
            return next.HasValue && next.Value.Date == todayDate;
        }

    }
}
