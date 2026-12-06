using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Единое время расписания: «100» и «2500» — одна и та же 01:00 одного дня.</summary>
    public static class ScheduleClock
    {
        /// <summary>Начало суток расписания — 06:00; всё раньше относится к следующему дню.</summary>
        public const int DayStartMinutes = 6 * 60;

        /// <summary>Сквозные минуты: 0 и 2400 → полночь, 100 и 2500 → 1500, 600 → 360.</summary>
        public static int Normalize(int gameTime)
        {
            int minutes = ScheduleTime.ToMinutes(gameTime);
            return minutes < DayStartMinutes ? minutes + 1440 : minutes;
        }

        /// <summary>Запись ещё впереди; равное время считается уже наступившим.</summary>
        public static bool IsFuture(int time, int currentTime) =>
            Normalize(time) > Normalize(currentTime);

        /// <summary>Порядок записей: по сквозному времени, равные мгновения — по исходному числу.</summary>
        public static int Compare(int left, int right)
        {
            int byClock = Normalize(left).CompareTo(Normalize(right));
            return byClock != 0 ? byClock : left.CompareTo(right);
        }

        /// <summary>Есть ли запись позже текущего времени; пустой или null-список — false.</summary>
        public static bool HasUpcoming(IEnumerable<int> times, int currentTime)
        {
            if (times == null) return false;

            int current = Normalize(currentTime);
            foreach (int time in times)
                if (Normalize(time) > current) return true;

            return false;
        }
    }
}
