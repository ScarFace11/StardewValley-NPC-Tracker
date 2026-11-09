using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Выбор ближайшей будущей записи расписания: пустые цели пропускаются, а не обрывают поиск.</summary>
    public static class NextSchedulePicker
    {
        /// <summary>Конец текущего пребывания: время первой смены локации или последней записи, если смены нет.</summary>
        public static bool TryGetStayUntil(IEnumerable<(int Time, string Location)> entries,
            int currentTime, string currentLocation, out int until)
        {
            until = 0;
            if (entries == null || string.IsNullOrWhiteSpace(currentLocation)) return false;

            var future = new List<(int Time, string Location)>();
            foreach (var entry in entries)
            {
                if (entry.Time <= currentTime || string.IsNullOrEmpty(entry.Location)) continue;
                future.Add(entry);
            }

            if (future.Count == 0) return false;
            future.Sort((a, b) => a.Time.CompareTo(b.Time));

            // Первая запись уже другая — это переход, а не пребывание.
            if (!Same(future[0].Location, currentLocation)) return false;

            foreach (var entry in future)
            {
                until = entry.Time;
                if (!Same(entry.Location, currentLocation)) break;
            }

            return true;
        }

        /// <summary>Ближайшая будущая запись с локацией, отличной от текущей.</summary>
        public static bool TryPickDifferent(IEnumerable<(int Time, string Location)> entries,
            int currentTime, string currentLocation, out int time, out string location)
        {
            time     = 0;
            location = null;

            if (entries == null) return false;

            int best = int.MaxValue;
            foreach (var entry in entries)
            {
                if (entry.Time <= currentTime || entry.Time >= best) continue;
                if (string.IsNullOrEmpty(entry.Location)) continue;
                if (!string.IsNullOrWhiteSpace(currentLocation)
                    && Same(entry.Location, currentLocation)) continue;

                best     = entry.Time;
                location = entry.Location;
            }

            if (location == null) return false;

            time = best;
            return true;
        }

        private static bool Same(string a, string b) =>
            string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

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
