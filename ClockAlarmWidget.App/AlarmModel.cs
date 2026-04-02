using System;

namespace ClockAlarmWidget.App
{
    public enum AlarmRepeatMode { Once = 0, DaysOfWeek = 1, DateOfMonth = 2, EveryXDays = 3, NthWeekday = 4 }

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

        // Mode: DateOfMonth
        public int DateOfMonth { get; set; } = 1;

        // Mode: EveryXDays
        public int IntervalDays { get; set; } = 2;
        public DateTime StartDate { get; set; } = DateTime.Today;

        // Mode: NthWeekday
        public int NthWeekday_N { get; set; } = 1; // 1-4, 5 = Last
        public DayOfWeek NthWeekday_Day { get; set; } = DayOfWeek.Monday;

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

                case AlarmRepeatMode.DateOfMonth:
                    for (int i = 0; i < 120; i++) // Search forward max 10 years
                    {
                        var targetMonth = after.Date.AddMonths(i);
                        int daysInMonth = DateTime.DaysInMonth(targetMonth.Year, targetMonth.Month);
                        int clampedDate = Math.Min(DateOfMonth, daysInMonth); // e.g. Feb 31 -> Feb 28

                        candidate = new DateTime(targetMonth.Year, targetMonth.Month, clampedDate) + time;
                        if (candidate > after) return candidate;
                    }
                    break;

                case AlarmRepeatMode.EveryXDays:
                    if (IntervalDays < 1) return null;
                    int daysElapsed = (after.Date - StartDate.Date).Days;

                    if (daysElapsed < 0) return StartDate.Date + time; // Start Date is still in the future

                    // Calculate strictly by days elapsed to remain immune to daylight savings time leaps
                    int daysToNext = IntervalDays - (daysElapsed % IntervalDays);
                    if (daysToNext == IntervalDays && time > after.TimeOfDay)
                        daysToNext = 0; // Firing later today

                    candidate = StartDate.Date.AddDays(daysElapsed + daysToNext) + time;
                    if (candidate <= after) candidate = candidate.AddDays(IntervalDays);
                    return candidate;

                case AlarmRepeatMode.NthWeekday:
                    for (int i = 0; i < 120; i++)
                    {
                        var targetMonth = after.Date.AddMonths(i);
                        candidate = FindNthWeekday(targetMonth.Year, targetMonth.Month, NthWeekday_Day, NthWeekday_N) + time;
                        if (candidate > after) return candidate;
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

        private static DateTime FindNthWeekday(int year, int month, DayOfWeek targetDay, int n)
        {
            var firstOfMonth = new DateTime(year, month, 1);
            int offset = (int)targetDay - (int)firstOfMonth.DayOfWeek;
            if (offset < 0) offset += 7;

            var firstOccurrence = firstOfMonth.AddDays(offset);
            if (n == 5) // Last
            {
                var lastOccurrence = firstOccurrence;
                while (lastOccurrence.AddDays(7).Month == month)
                    lastOccurrence = lastOccurrence.AddDays(7);
                return lastOccurrence;
            }

            var exactOccurrence = firstOccurrence.AddDays((n - 1) * 7);
            if (exactOccurrence.Month != month)
                return exactOccurrence.AddDays(-7); // Fallback to last available if month is short

            return exactOccurrence;
        }
    }
}