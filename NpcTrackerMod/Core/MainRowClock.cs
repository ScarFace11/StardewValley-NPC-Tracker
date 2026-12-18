using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Время для кеша строк «Главного»: шаг в десять минут и точный остаток до события.</summary>
    public static class MainRowClock
    {
        /// <summary>Шаг расписания: игровое время и записи расписания меняются на десять минут.</summary>
        public const int StepMinutes = 10;

        /// <summary>Ключ кеша строк: десятиминутный шаг в минутах от начала суток расписания.</summary>
        public static int StepKey(int gameTime) =>
            ScheduleClock.Normalize(gameTime) / StepMinutes * StepMinutes;

        /// <summary>true — событие хотя бы одной строки уже прошло и кеш шага пора пересобрать.</summary>
        public static bool HasPastStop(IReadOnlyList<MainPresenceRow> rows, int now)
        {
            if (rows == null) return false;

            int nowMinutes = ScheduleClock.Normalize(now);
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].LeaveTime > 0
                    && ScheduleClock.Normalize(rows[i].LeaveTime) < nowMinutes)
                    return true;
            }

            return false;
        }

        /// <summary>Остаток до события от точного времени; null — время уже прошло.</summary>
        public static int? Countdown(int leaveTime, int? minutesLeft, int now)
        {
            if (leaveTime <= 0 || !minutesLeft.HasValue) return minutesLeft;

            int left = ScheduleClock.Normalize(leaveTime) - ScheduleClock.Normalize(now);
            return left < 0 ? null : left;
        }

        /// <summary>Копия строки с остатком, посчитанным от текущего времени.</summary>
        public static MainPresenceRow WithCountdown(MainPresenceRow row, int now)
        {
            if (row.LeaveTime <= 0 || !row.MinutesLeft.HasValue) return row;

            return new MainPresenceRow(row.NpcName,
                Countdown(row.LeaveTime, row.MinutesLeft, now),
                row.LeaveTime, row.Destination, row.Kind, row.Location, row.ScheduleElsewhere);
        }
    }
}
