using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Отрезок расписания: NPC стоит в одной локации с Start по End.</summary>
    public readonly struct ScheduleSpan
    {
        public ScheduleSpan(int start, int end, string location)
        {
            Start    = start;
            End      = end;
            Location = location;
        }

        public int    Start    { get; }
        public int    End      { get; }
        public string Location { get; }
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
                int last = spans.Count - 1;
                if (last >= 0 && string.Equals(spans[last].Location, location, StringComparison.Ordinal))
                {
                    var previous = spans[last];
                    spans[last] = new ScheduleSpan(previous.Start, time, location);
                    continue;
                }

                // Стоянка заканчивается не последней записью той же локации, а приходом в следующую.
                if (last >= 0)
                {
                    var previous = spans[last];
                    spans[last] = new ScheduleSpan(previous.Start, time, previous.Location);
                }

                spans.Add(new ScheduleSpan(time, time, location));
            }

            return spans;
        }
    }
}
