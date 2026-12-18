using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Отрезок расписания: NPC стоит в одной локации с Start по End.</summary>
    public readonly struct ScheduleSpan
    {
        public ScheduleSpan(int start, int end, string location)
            : this(start, end, location, end <= start)
        {
        }

        public ScheduleSpan(int start, int end, string location, bool openEnded)
        {
            Start      = start;
            End        = end;
            Location   = location;
            IsOpenEnded = openEnded;
        }

        public int    Start       { get; }
        public int    End         { get; }
        public string Location    { get; }

        /// <summary>Последняя запись дня не имеет конца: считается открытой стоянкой.</summary>
        public bool IsOpenEnded { get; }
    }

    /// <summary>Склеивает подряд идущие записи одной локации: иначе один и тот же пункт занимает три строки.</summary>
    public static class ScheduleSpanGrouper
    {
        /// <summary>Группирует записи, отсортированные по времени. Несколько локаций в один момент (варп) остаются отдельными отрезками.</summary>
        public static List<ScheduleSpan> Group(IEnumerable<(int Time, string Location)> entries)
        {
            var spans = new List<ScheduleSpan>();
            if (entries == null) return spans;

            foreach (var (time, location) in entries)
            {
                // Запись без цели не меняет локацию: иначе она разрезает стоянку.
                if (string.IsNullOrEmpty(location)) continue;

                int last = spans.Count - 1;
                if (last >= 0 && string.Equals(spans[last].Location, location, StringComparison.Ordinal))
                {
                    var previous = spans[last];
                    spans[last] = new ScheduleSpan(previous.Start, time, location,
                        time <= previous.Start);
                    continue;
                }

                // Стоянка заканчивается не последней записью той же локации, а приходом в следующую.
                if (last >= 0)
                {
                    var previous = spans[last];
                    // Закрытый следующим приходом отрезок не открытый, даже если время совпало (варп).
                    spans[last] = new ScheduleSpan(previous.Start, time, previous.Location, false);
                }

                spans.Add(new ScheduleSpan(time, time, location, true));
            }

            return spans;
        }

        /// <summary>До первой записи расписания житель стоит дома: неявный отрезок с начала суток.</summary>
        public static List<ScheduleSpan> WithHomeStart(List<ScheduleSpan> spans, string home,
            int dayStart = 600)
        {
            if (spans == null || spans.Count == 0 || string.IsNullOrWhiteSpace(home)) return spans;

            int first = spans[0].Start;
            if (first <= dayStart) return spans;

            // Первая запись уже в доме: продлеваем её до начала суток без дубликата.
            if (string.Equals(spans[0].Location, home, StringComparison.Ordinal))
            {
                var merged = new List<ScheduleSpan>(spans.Count);
                var homeSpan = spans[0];
                merged.Add(homeSpan.IsOpenEnded
                    ? new ScheduleSpan(dayStart, dayStart, homeSpan.Location)
                    : new ScheduleSpan(dayStart, homeSpan.End, homeSpan.Location));
                for (int i = 1; i < spans.Count; i++) merged.Add(spans[i]);
                return merged;
            }

            var result = new List<ScheduleSpan>(spans.Count + 1)
            {
                new ScheduleSpan(dayStart, first, home),
            };
            result.AddRange(spans);
            return result;
        }
    }
}
