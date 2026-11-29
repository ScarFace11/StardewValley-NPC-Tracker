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

        private static bool Same(string a, string b) =>
            string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

        /// <summary>Ближайшая будущая запись, которая действительно меняет точку: повторы той же локации и тайла схлопываются.</summary>
        public static bool TryPickNextPoint(
            IEnumerable<(int Time, string Location, int X, int Y)> entries,
            int currentTime, string currentLocation, (int X, int Y)? currentPoint,
            out int time, out string location)
        {
            time     = 0;
            location = null;
            if (entries == null) return false;

            var all = new List<(int Time, string Location, int X, int Y)>();
            int anchorTime = int.MinValue;
            (int X, int Y)? anchor = null;

            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Location)) continue;

                all.Add(entry);
                if (entry.Time > currentTime) continue;
                if (!string.IsNullOrWhiteSpace(currentLocation)
                    && !Same(entry.Location, currentLocation)) continue;
                if (entry.Time < anchorTime) continue;

                // Последняя прошедшая запись в этой локации — точка, с которой сравниваем.
                anchorTime = entry.Time;
                anchor = (entry.X, entry.Y);
            }

            if (anchor == null) anchor = currentPoint;
            all.Sort((a, b) => a.Time.CompareTo(b.Time));

            foreach (var entry in all)
            {
                if (entry.Time <= currentTime) continue;

                if (!string.IsNullOrWhiteSpace(currentLocation)
                    && !Same(entry.Location, currentLocation))
                {
                    time     = entry.Time;
                    location = entry.Location;
                    return true;
                }

                // Без известной точки смена в той же локации недоказуема — ждём реального перехода.
                if (!anchor.HasValue) continue;
                if (entry.X == anchor.Value.X && entry.Y == anchor.Value.Y) continue;

                time     = entry.Time;
                location = entry.Location;
                return true;
            }

            return false;
        }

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
