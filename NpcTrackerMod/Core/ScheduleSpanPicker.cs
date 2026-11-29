using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Pure selection of the next schedule span: no NPC, SMAPI or game time.</summary>
    public static class ScheduleSpanPicker
    {
        /// <summary>Ближайшее будущее начало отрезка расписания: время и внутреннее имя локации.</summary>
        public static bool TryGetNextSpanStop(IReadOnlyList<ScheduleSpan> spans, int currentTime,
            out int time, out string location) =>
            TryGetNextSpanStart(spans, currentTime, null, out time, out location);

        /// <summary>Ближайшее будущее начало отрезка в другой локации, чем текущая.</summary>
        public static bool TryGetNextSpanChange(IReadOnlyList<ScheduleSpan> spans, int currentTime,
            string currentLocation, out int time, out string location) =>
            TryGetNextSpanStart(spans, currentTime, currentLocation, out time, out location);

        /// <summary>Отрезок, в который попадает выбранное время: последний при варпе в один момент.</summary>
        public static bool TryGetSpanAt(IReadOnlyList<ScheduleSpan> spans, int time,
            out string location) =>
            TryGetSpanAtExact(spans, time, out location)
            || (time >= 2400 && TryGetSpanAtExact(spans, time - 2400, out location));

        /// <summary>Текущий отрезок и его конец: первая будущая другая локация; у последнего отрезка конца нет.</summary>
        public static bool TryGetStay(IReadOnlyList<ScheduleSpan> spans, int time,
            out string location, out int endTime, out string destination)
        {
            endTime     = 0;
            destination = null;
            location    = null;
            if (spans == null || spans.Count == 0) return false;

            // После полуночи отрезки того же дня ищутся по времени без суток.
            int lookup = time;
            if (time >= 2400 && !TryGetSpanAtExact(spans, time, out _)) lookup -= 2400;

            if (!TryGetSpanAtExact(spans, lookup, out location))
            {
                // Открытая последняя запись проверяется по исходному времени: после полуночи 22:00 всё ещё действует.
                if (!TryGetOpenEndedLastSpan(spans, time, out location)
                    && !TryGetOpenEndedLastSpan(spans, lookup, out location))
                    return false;

                return true;
            }

            // Отрезок найден и без следующей смены: тогда конца у пребывания нет.
            if (!TryGetNextSpanChange(spans, lookup, location, out endTime, out destination))
            {
                endTime     = 0;
                destination = null;
            }

            return true;
        }

        // Открытая последняя запись: у неё End не больше Start, поэтому после начала она не заканчивается.
        private static bool TryGetOpenEndedLastSpan(IReadOnlyList<ScheduleSpan> spans, int time,
            out string location)
        {
            location = null;
            for (int i = spans.Count - 1; i >= 0; i--)
            {
                var span = spans[i];
                if (string.IsNullOrEmpty(span.Location)) continue;

                if (span.Start >= span.End && span.Start <= time) location = span.Location;

                return location != null;
            }

            return false;
        }

        private static bool TryGetNextSpanStart(IReadOnlyList<ScheduleSpan> spans, int currentTime,
            string currentLocation, out int time, out string location)
        {
            time     = 0;
            location = null;
            if (spans == null) return false;

            int best = int.MaxValue;
            foreach (var span in spans)
            {
                if (string.IsNullOrEmpty(span.Location) || span.Start <= currentTime
                    || span.Start >= best) continue;
                if (!string.IsNullOrWhiteSpace(currentLocation)
                    && SameLocation(span.Location, currentLocation)) continue;

                best     = span.Start;
                location = span.Location;
            }

            if (location == null) return false;
            time = best;
            return true;
        }

        private static bool TryGetSpanAtExact(IReadOnlyList<ScheduleSpan> spans, int time,
            out string location)
        {
            location = null;
            if (spans == null) return false;

            for (int i = spans.Count - 1; i >= 0; i--)
            {
                var span = spans[i];
                if (span.Start > time || time > span.End
                    || string.IsNullOrEmpty(span.Location)) continue;

                location = span.Location;
                return true;
            }

            return false;
        }

        private static bool SameLocation(string left, string right) =>
            string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
