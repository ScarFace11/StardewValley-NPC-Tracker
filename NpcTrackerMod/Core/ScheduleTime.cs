using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Арифметика игрового времени без XNA и StardewValley: используется и модом, и тестами.</summary>
    public static class ScheduleTime
    {
        /// <summary>Времена на каждом шаге пути: fromTime, промежуточные и toTime пропорционально числу переходов.</summary>
        public static List<int> EstimateTimes(int fromTime, int toTime, int hops)
        {
            var times = new List<int>();
            if (hops <= 0) return times;

            // «100» и «2500» — одна и та же 01:00: промежуток считается по часам расписания.
            int fromMinutes = ScheduleClock.Normalize(fromTime);
            int toMinutes   = ScheduleClock.Normalize(toTime);
            // Переход через полночь: 23:00 → 02:00 — это плюс сутки, а не отрицательный промежуток.
            if (toMinutes < fromMinutes) toMinutes += 1440;
            int span        = toMinutes - fromMinutes;

            for (int i = 0; i <= hops; i++)
            {
                int minutes = span <= 0
                    ? fromMinutes
                    : fromMinutes + (int)Math.Round(span * i / (double)hops);
                times.Add(FromMinutes(RoundToStep(minutes, 5)));
            }

            return times;
        }

        /// <summary>Оценка прибытия: не больше 10 минут на переход, но и не дольше окна расписания.</summary>
        public static List<int> EstimateTravelTimes(int fromTime, int toTime, int hops,
            int minutesPerHop = 10)
        {
            var times = new List<int>();
            if (hops <= 0) return times;

            int fromMinutes = ScheduleClock.Normalize(fromTime);
            int toMinutes   = ScheduleClock.Normalize(toTime);
            if (toMinutes < fromMinutes) toMinutes += 1440;

            int available = toMinutes - fromMinutes;
            int travel = Math.Max(0, minutesPerHop) * hops;
            if (available > 0 && available < travel) travel = available;

            for (int i = 0; i <= hops; i++)
            {
                int minutes = fromMinutes + (int)Math.Round(travel * i / (double)hops);
                times.Add(FromMinutes(RoundToStep(minutes, 5)));
            }

            return times;
        }

        /// <summary>Время для UI: всегда 24-часовой формат; значения после полуночи сворачиваются.</summary>
        public static string Format(int gameTime)
        {
            int display = gameTime >= 2400 ? gameTime - 2400 : gameTime;
            return $"{display / 100:D2}:{display % 100:D2}";
        }

        /// <summary>Время для фильтра без сворачивания после полуночи: 24:00–26:00.</summary>
        public static string FormatOfDay(int gameTime)
        {
            return $"{gameTime / 100:D2}:{gameTime % 100:D2}";
        }

        /// <summary>Игровое время (16:00 → 1600) в минуты от полуночи.</summary>
        public static int ToMinutes(int gameTime) => (gameTime / 100) * 60 + gameTime % 100;

        /// <summary>Минуты до следующего такого времени: 23:30 → 1:00 — 90, а не отрицательное число.</summary>
        public static int MinutesUntil(int fromTime, int toTime)
        {
            int from = ScheduleClock.Normalize(fromTime);
            int to = ScheduleClock.Normalize(toTime);
            if (to < from) to += 1440;
            return to - from;
        }

        /// <summary>Минуты от полуночи обратно в игровое время; значения после полуночи сворачиваются в 00:xx.</summary>
        public static int FromMinutes(int minutes)
        {
            int wrapped = minutes % 1440;
            if (wrapped < 0) wrapped += 1440;
            return (wrapped / 60) * 100 + wrapped % 60;
        }

        /// <summary>Минуты от полуночи в игровое время без сворачивания: 1500 → 2500, 1560 → 2600.</summary>
        public static int FromMinutesOfDay(int minutes)
        {
            if (minutes < 0) minutes = 0;
            return (minutes / 60) * 100 + minutes % 60;
        }

        private static int RoundToStep(int minutes, int step) =>
            (int)Math.Round(minutes / (double)step) * step;
    }
}
