using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Достаёт из сырой строки расписания только время и цель, без pathfinding.</summary>
    public static class ScheduleTargetParser
    {
        /// <summary>Разбирает слоты варианта; bed уходит в домашнюю локацию, анимации пропускаются.</summary>
        public static List<(int Time, string Location)> Parse(string raw, string bedLocation)
        {
            var result = new List<(int Time, string Location)>();
            if (string.IsNullOrEmpty(raw)) return result;

            string lastLocationName = null;

            foreach (var slot in raw.Split('/'))
            {
                if (string.IsNullOrWhiteSpace(slot)
                    || ScheduleEntryParser.ShouldSkip(slot))
                    continue;

                var parts = slot.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                if (parts.Length == 2 && parts[1] == "bed")
                {
                    if (int.TryParse(parts[0], out int bedTime) && bedTime >= 0
                        && !string.IsNullOrEmpty(bedLocation))
                    {
                        result.Add((bedTime, bedLocation));
                        lastLocationName = bedLocation;
                    }
                    continue;
                }

                if (parts.Length <= 2) continue;

                ScheduleEntryParser.Parse(parts, lastLocationName,
                    out string time, out string locationName,
                    out _, out _, out _, out _, out _);

                if (!int.TryParse(time, out int timeInt) || timeInt < 0) continue;
                if (IsAnimationLocation(locationName)) continue;
                if (string.IsNullOrEmpty(locationName)) continue;

                result.Add((timeInt, locationName));
                lastLocationName = locationName;
            }

            return result;
        }

        private static bool IsAnimationLocation(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length < 2 || name[0] != 'a')
                return false;

            for (int i = 1; i < name.Length; i++)
            {
                if (!char.IsDigit(name[i])) return false;
            }
            return true;
        }
    }
}
