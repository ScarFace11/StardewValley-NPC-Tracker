using System;
using System.Collections.Generic;
using StardewValley;

namespace NpcTrackerMod.Core
{
    /// <summary>Кратчайший путь между локациями по варпам и дверям, плюс примерные времена переходов.</summary>
    public static class LocationTravel
    {
        private static Dictionary<string, List<string>> _edges;
        private static int _builtDay = -1;
        private static int _signature;

        /// <summary>Кратчайший путь из from в to включительно; пустой список, если пути нет.</summary>
        public static List<string> FindPath(string from, string to)
        {
            EnsureGraph();
            return LocationPath.ShortestPath(_edges, from, to);
        }

        /// <summary>Времена на каждом шаге пути — арифметика живёт в ScheduleTime и покрыта тестами.</summary>
        public static List<int> EstimateTimes(int fromTime, int toTime, int hops) =>
            ScheduleTime.EstimateTimes(fromTime, toTime, hops);

        /// <summary>Оценка времени прибытия в промежуточные локации с учётом числа переходов.</summary>
        public static List<int> EstimateTravelTimes(int fromTime, int toTime, int hops) =>
            ScheduleTime.EstimateTravelTimes(fromTime, toTime, hops);

        /// <summary>Сбрасывает граф локаций при загрузке другого сохранения.</summary>
        public static void ClearCache()
        {
            _edges = null;
            _builtDay = -1;
            _signature = 0;
        }

        private static void EnsureGraph()
        {
            int signature = ComputeSignature();
            if (_edges != null && _builtDay == Game1.dayOfMonth && _signature == signature)
                return;

            _edges = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (Game1.locations == null) { _signature = signature; return; }

            foreach (var location in Game1.locations)
            {
                if (location == null || string.IsNullOrEmpty(location.Name)
                    || location.warps == null || location.doors == null)
                    continue;

                if (!_edges.TryGetValue(location.Name, out var targets))
                    _edges[location.Name] = targets = new List<string>();

                foreach (var warp in location.warps)
                {
                    if (warp != null)
                        AddEdge(location.Name, targets, warp.TargetName);
                }

                foreach (var door in location.doors.Pairs)
                    AddEdge(location.Name, targets, door.Value);
            }

            _builtDay = Game1.dayOfMonth;
            _signature = signature;
        }

        private static int ComputeSignature()
        {
            unchecked
            {
                int hash = 17;
                if (Game1.locations == null) return hash;

                foreach (var location in Game1.locations)
                {
                    if (location == null || string.IsNullOrEmpty(location.Name)
                        || location.warps == null || location.doors == null)
                        continue;

                    hash = hash * 31 + location.Name.GetHashCode();
                    foreach (var warp in location.warps)
                    {
                        if (warp == null) continue;
                        hash = hash * 31 + warp.X;
                        hash = hash * 31 + warp.Y;
                        hash = hash * 31 + (warp.TargetName?.GetHashCode() ?? 0);
                    }

                    foreach (var door in location.doors.Pairs)
                    {
                        hash = hash * 31 + door.Key.X;
                        hash = hash * 31 + door.Key.Y;
                        hash = hash * 31 + (door.Value?.GetHashCode() ?? 0);
                    }
                }

                return hash;
            }
        }

        private static void AddEdge(string from, List<string> targets, string to)
        {
            if (string.IsNullOrEmpty(to)
                || string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
                return;

            if (!targets.Contains(to))
                targets.Add(to);
        }
    }
}
