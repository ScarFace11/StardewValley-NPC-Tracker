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

            var ordered = new List<(int Time, string Location)>();
            foreach (var entry in entries)
                if (!string.IsNullOrEmpty(entry.Location)) ordered.Add(entry);
            if (ordered.Count == 0) return false;

            // Сортировка и сравнения — по сквозному времени, чтобы 100 шло после 2200.
            int current = ScheduleClock.Normalize(currentTime);
            ordered.Sort((a, b) => ScheduleClock.Compare(a.Time, b.Time));

            // Уже начавшееся пребывание заканчивается первой будущей сменой локации.
            int lastPast = -1;
            for (int i = 0; i < ordered.Count
                && ScheduleClock.Normalize(ordered[i].Time) <= current; i++)
                lastPast = i;

            if (lastPast >= 0 && Same(ordered[lastPast].Location, currentLocation))
            {
                if (lastPast == ordered.Count - 1) return false;

                for (int i = lastPast + 1; i < ordered.Count; i++)
                {
                    until = ordered[i].Time;
                    if (!Same(ordered[i].Location, currentLocation)) return true;
                }

                until = ordered[ordered.Count - 1].Time;
                return true;
            }

            int firstFuture = -1;
            for (int i = 0; i < ordered.Count; i++)
            {
                if (ScheduleClock.Normalize(ordered[i].Time) <= current) continue;
                if (!Same(ordered[i].Location, currentLocation)) return false;
                firstFuture = i;
                break;
            }
            if (firstFuture < 0) return false;

            for (int i = firstFuture + 1; i < ordered.Count; i++)
            {
                until = ordered[i].Time;
                if (!Same(ordered[i].Location, currentLocation)) return true;
            }

            until = ordered[ordered.Count - 1].Time;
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
            int current = ScheduleClock.Normalize(currentTime);
            int anchorTime = int.MinValue;
            (int X, int Y)? anchor = null;

            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Location)) continue;

                all.Add(entry);
                int key = ScheduleClock.Normalize(entry.Time);
                if (key > current) continue;
                if (!string.IsNullOrWhiteSpace(currentLocation)
                    && !Same(entry.Location, currentLocation)) continue;
                if (key < anchorTime) continue;

                // Последняя прошедшая запись в этой локации — точка, с которой сравниваем.
                anchorTime = key;
                anchor = (entry.X, entry.Y);
            }

            if (anchor == null) anchor = currentPoint;
            all.Sort((a, b) => ScheduleClock.Compare(a.Time, b.Time));

            foreach (var entry in all)
            {
                if (ScheduleClock.Normalize(entry.Time) <= current) continue;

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

            int current = ScheduleClock.Normalize(currentTime);
            int best = int.MaxValue;
            int bestTime = 0;
            foreach (var entry in entries)
            {
                if (string.IsNullOrEmpty(entry.Location)) continue;

                int key = ScheduleClock.Normalize(entry.Time);
                if (key <= current || key >= best) continue;

                best     = key;
                bestTime = entry.Time;
                location = entry.Location;
            }

            if (location == null) return false;

            time = bestTime;
            return true;
        }
    }
}
