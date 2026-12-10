using System;

namespace NpcTrackerMod.Core
{
    /// <summary>Оставшееся время до оценки прихода: прошедшая оценка не превращается в почти сутки.</summary>
    public static class ArrivalForecast
    {
        /// <summary>Минуты до прихода по часам расписания; оценка в прошлом даёт 0.</summary>
        public static int MinutesLeft(int now, int arrival)
        {
            int left = ScheduleClock.Normalize(arrival) - ScheduleClock.Normalize(now);
            return left > 0 ? left : 0;
        }

        /// <summary>Время прихода: прошедшую оценку заменяет «сейчас плюс остаток пути».</summary>
        public static int ArrivalAt(int now, int arrival, int remainingMinutes)
        {
            if (MinutesLeft(now, arrival) > 0) return arrival;

            return ScheduleTime.FromMinutes(
                ScheduleTime.ToMinutes(now) + Math.Max(0, remainingMinutes));
        }
    }
}
