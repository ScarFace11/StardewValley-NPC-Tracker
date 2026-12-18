using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Одна остановка для компактной строки инспектора.</summary>
    public readonly struct ScheduleStop
    {
        public ScheduleStop(int start, int end, string location,
            bool untilOnly, bool nowOnly, bool isCurrent, bool isPast)
        {
            Start = start;
            End = end;
            Location = location;
            UntilOnly = untilOnly;
            NowOnly = nowOnly;
            IsCurrent = isCurrent;
            IsPast = isPast;
        }

        public int Start { get; }
        public int End { get; }
        public string Location { get; }

        /// <summary>Показывать «до HH:mm» вместо интервала.</summary>
        public bool UntilOnly { get; }

        /// <summary>Показывать «сейчас»: времени в расписании ещё нет.</summary>
        public bool NowOnly { get; }

        public bool IsCurrent { get; }
        public bool IsPast { get; }
    }

    /// <summary>Компактное представление расписания: что сейчас, что дальше и сколько строк скрыто.</summary>
    public sealed class ScheduleView
    {
        private ScheduleView(IReadOnlyList<ScheduleSpan> spans, ScheduleStop? current,
            ScheduleStop? next, int currentSpanIndex, int nextSpanIndex, int hiddenRows)
        {
            Spans = spans;
            Current = current;
            Next = next;
            CurrentSpanIndex = currentSpanIndex;
            NextSpanIndex = nextSpanIndex;
            HiddenRows = hiddenRows;
        }

        public IReadOnlyList<ScheduleSpan> Spans { get; }
        public ScheduleStop? Current { get; }
        public ScheduleStop? Next { get; }
        public int CurrentSpanIndex { get; }
        public int NextSpanIndex { get; }
        public int HiddenRows { get; }
        public bool HasHiddenRows => HiddenRows > 0;
        public int QuickVisibleCount => (Current.HasValue ? 1 : 0) + (Next.HasValue ? 1 : 0);

        /// <summary>Строит вид по склеенным отрезкам; первый аргумент — текущее игровое время.</summary>
        public static ScheduleView Create(IReadOnlyList<ScheduleSpan> spans,
            int currentTime, string currentLocation)
        {
            spans ??= Array.Empty<ScheduleSpan>();

            int currentIndex = -1;
            for (int i = spans.Count - 1; i >= 0; i--)
            {
                var span = spans[i];
                if (Contains(span, currentTime))
                {
                    currentIndex = i;
                    break;
                }
            }

            ScheduleStop? current = null;

            if (currentIndex >= 0)
            {
                var span = spans[currentIndex];
                current = new ScheduleStop(span.Start, span.End, span.Location,
                    untilOnly: false, nowOnly: false, isCurrent: true, isPast: false);
            }
            else if (!string.IsNullOrEmpty(currentLocation))
            {
                int stayIndex = FirstFutureIndex(spans, currentTime);
                if (stayIndex >= 0 && Same(spans[stayIndex].Location, currentLocation))
                {
                    current = new ScheduleStop(currentTime, spans[stayIndex].End,
                        currentLocation, untilOnly: true, nowOnly: false,
                        isCurrent: true, isPast: false);
                }
                else
                {
                    currentIndex = LastMatchingSpan(spans, currentTime, currentLocation);
                    if (currentIndex >= 0)
                    {
                        var span = spans[currentIndex];
                        current = new ScheduleStop(span.Start, span.End, span.Location,
                            untilOnly: false, nowOnly: false, isCurrent: false, isPast: true);
                    }
                    else
                    {
                        current = new ScheduleStop(currentTime, currentTime, currentLocation,
                            untilOnly: false, nowOnly: true, isCurrent: true, isPast: false);
                    }
                }
            }

            int nextIndex = -1;
            int nextStart = int.MaxValue;
            for (int i = 0; i < spans.Count; i++)
            {
                var span = spans[i];
                if (!ScheduleClock.IsFuture(span.Start, currentTime)) continue;
                if (!string.IsNullOrEmpty(currentLocation)
                    && Same(span.Location, currentLocation)) continue;

                int start = ScheduleClock.Normalize(span.Start);
                if (start > nextStart) continue;

                // При равном времени (варп) побеждает последний отрезок момента.
                nextStart = start;
                nextIndex = i;
            }

            // Без текущей локации первая будущая запись остаётся одной строкой, а не прочерком.
            if (current == null && nextIndex >= 0)
            {
                var span = spans[nextIndex];
                currentIndex = nextIndex;
                nextIndex = -1;
                current = new ScheduleStop(span.Start, span.End, span.Location,
                    untilOnly: false, nowOnly: false, isCurrent: true, isPast: false);
            }

            // Если после последней записи локация неизвестна, показываем последний отрезок.
            if (current == null && nextIndex < 0 && spans.Count > 0)
            {
                currentIndex = spans.Count - 1;
                var span = spans[currentIndex];
                current = new ScheduleStop(span.Start, span.End, span.Location,
                    untilOnly: false, nowOnly: false, isCurrent: span.IsOpenEnded,
                    isPast: !span.IsOpenEnded);
            }

            ScheduleStop? next = nextIndex >= 0
                ? new ScheduleStop(spans[nextIndex].Start, spans[nextIndex].End,
                    spans[nextIndex].Location, untilOnly: false, nowOnly: false,
                    isCurrent: false, isPast: false)
                : (ScheduleStop?)null;

            int visible = 0;
            if (currentIndex >= 0) visible++;
            else if (current.HasValue && current.Value.UntilOnly) visible++;
            if (nextIndex >= 0 && nextIndex != currentIndex) visible++;

            return new ScheduleView(spans, current, next, currentIndex, nextIndex,
                Math.Max(0, spans.Count - visible));
        }

        private static int FirstFutureIndex(IReadOnlyList<ScheduleSpan> spans, int currentTime)
        {
            for (int i = 0; i < spans.Count; i++)
                if (ScheduleClock.IsFuture(spans[i].Start, currentTime)) return i;
            return -1;
        }

        private static int LastMatchingSpan(IReadOnlyList<ScheduleSpan> spans,
            int currentTime, string currentLocation)
        {
            for (int i = spans.Count - 1; i >= 0; i--)
            {
                if (!ScheduleClock.IsFuture(spans[i].Start, currentTime)
                    && (!ScheduleClock.IsFuture(spans[i].End, currentTime)
                        || spans[i].IsOpenEnded)
                    && Same(spans[i].Location, currentLocation))
                    return i;
            }
            return -1;
        }

        private static bool Contains(ScheduleSpan span, int time) =>
            ScheduleSpanPicker.IsCurrent(span, time);

        private static bool Same(string a, string b) =>
            string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
