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
            out string location)
        {
            int normalized = ScheduleClock.Normalize(time);
            return TryGetSpanAtNormalized(spans, normalized, out location)
                || TryGetOpenEndedLastSpan(spans, normalized, out location);
        }

        /// <summary>Отрезок идёт сейчас: обе стороны сравниваются по сквозному времени, а не по числу часов.</summary>
        public static bool IsCurrent(ScheduleSpan span, int time)
        {
            int now = ScheduleClock.Normalize(time);
            return ScheduleClock.Normalize(span.Start) <= now
                && (span.IsOpenEnded || now <= ScheduleClock.Normalize(span.End));
        }

        /// <summary>Текущий отрезок и его конец: первая будущая другая локация; у последнего отрезка конца нет.</summary>
        public static bool TryGetStay(IReadOnlyList<ScheduleSpan> spans, int time,
            out string location, out int endTime, out string destination)
        {
            endTime     = 0;
            destination = null;
            location    = null;
            if (spans == null || spans.Count == 0) return false;

            int normalized = ScheduleClock.Normalize(time);
            if (!TryGetSpanAtNormalized(spans, normalized, out location))
            {
                // Открытая последняя запись проверяется по сквозному времени: после полуночи 22:00 всё ещё действует.
                if (!TryGetOpenEndedLastSpan(spans, normalized, out location))
                    return false;

                return true;
            }

            // Отрезок найден и без следующей смены: тогда конца у пребывания нет.
            if (!TryGetNextSpanDestination(spans, normalized, location,
                    out endTime, out destination))
            {
                endTime     = 0;
                destination = null;
            }

            return true;
        }

        // Открытая последняя запись: у неё End не больше Start, поэтому после начала она не заканчивается.
        private static bool TryGetOpenEndedLastSpan(IReadOnlyList<ScheduleSpan> spans,
            int normalizedTime, out string location)
        {
            location = null;
            if (spans == null) return false;
            for (int i = spans.Count - 1; i >= 0; i--)
            {
                var span = spans[i];
                if (string.IsNullOrEmpty(span.Location)) continue;

                if (span.IsOpenEnded
                    && ScheduleClock.Normalize(span.Start) <= normalizedTime)
                    location = span.Location;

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

            int current = ScheduleClock.Normalize(currentTime);
            int best = int.MaxValue;
            foreach (var span in spans)
            {
                if (string.IsNullOrEmpty(span.Location)) continue;
                if (!string.IsNullOrWhiteSpace(currentLocation)
                    && SameLocation(span.Location, currentLocation)) continue;

                int start = ScheduleClock.Normalize(span.Start);
                if (start <= current || start > best) continue;

                best     = start;
                location = span.Location;
                time     = span.Start;
            }

            return location != null;
        }

        /// <summary>Отрезок, содержащий уже нормализованное время.</summary>
        private static bool TryGetSpanAtNormalized(IReadOnlyList<ScheduleSpan> spans,
            int normalizedTime, out string location)
        {
            location = null;
            if (spans == null) return false;

            for (int i = spans.Count - 1; i >= 0; i--)
            {
                var span = spans[i];
                if (string.IsNullOrEmpty(span.Location)) continue;
                if (ScheduleClock.Normalize(span.Start) > normalizedTime) continue;
                if (normalizedTime > ScheduleClock.Normalize(span.End)) continue;

                location = span.Location;
                return true;
            }

            return false;
        }

        /// <summary>Первый будущий отрезок другой локации и его конечная точка.</summary>
        private static bool TryGetNextSpanDestination(IReadOnlyList<ScheduleSpan> spans,
            int normalizedTime, string location, out int time, out string destination)
        {
            time        = 0;
            destination = null;
            int best = int.MaxValue;

            foreach (var span in spans)
            {
                if (string.IsNullOrEmpty(span.Location)
                    || SameLocation(span.Location, location)) continue;

                int start = ScheduleClock.Normalize(span.Start);
                if (start <= normalizedTime || start > best) continue;

                best        = start;
                time        = span.Start;
                destination = span.Location;
            }

            return destination != null;
        }

        private static bool SameLocation(string left, string right) =>
            string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
