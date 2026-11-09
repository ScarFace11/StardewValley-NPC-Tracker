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

        /// <summary>Кратчайший путь из from в to включительно; пустой список, если пути нет.</summary>
        public static List<string> FindPath(string from, string to)
        {
            var path = new List<string>();
            if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to))
                return path;

            if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            {
                path.Add(from);
                return path;
            }

            EnsureGraph();
            if (_edges == null || !_edges.ContainsKey(from) || !_edges.ContainsKey(to))
                return path;

            var previous = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var queue    = new Queue<string>();
            queue.Enqueue(from);
            previous[from] = null;

            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                if (string.Equals(current, to, StringComparison.OrdinalIgnoreCase))
                    break;

                if (!_edges.TryGetValue(current, out var nexts))
                    continue;

                foreach (string next in nexts)
                {
                    if (previous.ContainsKey(next)) continue;
                    previous[next] = current;
                    queue.Enqueue(next);
                }
            }

            if (!previous.ContainsKey(to))
                return path;

            string node = to;
            while (node != null)
            {
                path.Add(node);
                node = previous[node];
            }

            path.Reverse();
            return path;
        }

        /// <summary>Времена на каждом шаге пути — арифметика живёт в ScheduleTime и покрыта тестами.</summary>
        public static List<int> EstimateTimes(int fromTime, int toTime, int hops) =>
            ScheduleTime.EstimateTimes(fromTime, toTime, hops);

        private static void EnsureGraph()
        {
            if (_edges != null && _builtDay == Game1.dayOfMonth)
                return;

            _edges = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            foreach (var location in Game1.locations)
            {
                if (location == null || string.IsNullOrEmpty(location.Name))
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
