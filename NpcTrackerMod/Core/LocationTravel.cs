using System;
using System.Collections.Generic;
using StardewValley;

namespace NpcTrackerMod.Core
{
    /// <summary>Кратчайший путь между локациями по варпам и дверям, плюс примерные времена переходов.</summary>
    public static class LocationTravel
    {
        private static Dictionary<string, List<string>> _edges;
        private static Dictionary<string, List<string>> _paths;
        private static Dictionary<string, List<CompassCandidate>> _portals;
        private static int _builtDay = -1;
        // Подпись, с которой собран граф, и подпись, уже посчитанная в текущем тике.
        private static int _signature;
        private static int _tickSignature;
        private static int _tickSignatureTick = -1;

        /// <summary>Кратчайший путь из from в to включительно; пустой список, если пути нет.</summary>
        /// <remarks>Список общий: лежит в кэше путей вместе с графом, его можно только читать.</remarks>
        public static List<string> FindPath(string from, string to)
        {
            EnsureGraph();
            // Результаты BFS кэшируются вместе с графом, поэтому не устаревают.
            if (_paths == null) _paths = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            string key = KeyText.Format(from) + "|" + KeyText.Format(to);
            if (_paths.TryGetValue(key, out var cached)) return cached;

            var path = LocationPath.ShortestPath(_edges, from, to);
            _paths[key] = path;
            return path;
        }

        /// <summary>Входы локации с точкой прибытия, если варп её сообщает; только для чтения.</summary>
        public static IReadOnlyList<CompassCandidate> GetPortals(string location)
        {
            EnsureGraph();
            if (_portals == null || string.IsNullOrEmpty(location)) return Array.Empty<CompassCandidate>();

            return _portals.TryGetValue(location, out var portals)
                ? portals
                : Array.Empty<CompassCandidate>();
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
            _paths = null;
            _portals = null;
            _builtDay = -1;
            _signature = 0;
            _tickSignature = 0;
            _tickSignatureTick = -1;
        }

        // Подпись читает все варпы и двери: за тик её достаточно посчитать один раз.
        private static int Signature()
        {
            int tick = Game1.ticks;
            if (_tickSignatureTick == tick) return _tickSignature;

            _tickSignatureTick = tick;
            _tickSignature = ComputeSignature();
            return _tickSignature;
        }

        private static void EnsureGraph()
        {
            int signature = Signature();
            if (_edges != null && _builtDay == Game1.dayOfMonth && _signature == signature)
                return;

            _edges = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            _paths = null;
            _portals = new Dictionary<string, List<CompassCandidate>>(StringComparer.OrdinalIgnoreCase);
            if (Game1.locations == null) { _signature = signature; return; }

            foreach (var location in Game1.locations)
            {
                if (location == null || string.IsNullOrEmpty(location.Name)
                    || location.warps == null || location.doors == null)
                    continue;

                if (!_edges.TryGetValue(location.Name, out var targets))
                    _edges[location.Name] = targets = new List<string>();

                // Те же переходы с тайлами нужны компасу: длина дороги внутри локации.
                var portals = new List<CompassCandidate>();
                _portals[location.Name] = portals;

                foreach (var warp in location.warps)
                {
                    if (warp == null) continue;
                    AddEdge(location.Name, targets, warp.TargetName);
                    portals.Add(new CompassCandidate(warp.TargetName, warp.X, warp.Y,
                        warp.TargetX, warp.TargetY));
                }

                foreach (var door in location.doors.Pairs)
                {
                    AddEdge(location.Name, targets, door.Value);
                    portals.Add(new CompassCandidate(door.Value, door.Key.X, door.Key.Y));
                }
            }

            _builtDay = Game1.dayOfMonth;
            _signature = signature;
            _tickSignature = signature;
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
