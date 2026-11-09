using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Выбор ближайшей будущей записи расписания: пустые цели пропускаются, а не обрывают поиск.</summary>
    public static class NextSchedulePicker
    {
        /// <summary>Возвращает ближайшее время после currentTime, у которого есть локация.</summary>
        public static bool TryPick(IEnumerable<(int Time, string Location)> entries,
            int currentTime, out int time, out string location)
        {
            time     = 0;
            location = null;

            if (entries == null) return false;

            int best = int.MaxValue;
            foreach (var entry in entries)
            {
                if (entry.Time <= currentTime || entry.Time >= best) continue;
                if (string.IsNullOrEmpty(entry.Location)) continue;

                best     = entry.Time;
                location = entry.Location;
            }

            if (location == null) return false;

            time = best;
            return true;
        }
    }
}
