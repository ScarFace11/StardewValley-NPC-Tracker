using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Pathfinding;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Хранит и разрешает варп-переходы между локациями. Ключ: имя локации → список (координата варпа, имя целевой локации).</summary>
    public class LocationMapper
    {
        private readonly IMonitor _monitor;

        /// <summary>Все варп-точки игры: локация → [(тайл, цель)].</summary>
        public Dictionary<string, List<(Point Tile, string Target)>> TeleportCoords { get; }
            = new Dictionary<string, List<(Point, string)>>();

        // Индекс по точному тайлу: GetDestination не должен перебирать варпы на каждом разрыве.
        private readonly Dictionary<(string Location, Point Tile), string> _teleportByTile
            = new Dictionary<(string, Point), string>();

        // Кеш достижимости: проверка не должна повторяться для каждого слота расписания.
        private readonly Dictionary<(string Start, string End), bool> _reachable
            = new Dictionary<(string, string), bool>();

        private int _graphSignature;

        /// <summary>Поколение графа: меняется при пересборке локаций, варпов или дверей.</summary>
        public int Version { get; private set; }

        public LocationMapper(IMonitor monitor)
        {
            _monitor = monitor;
        }

        /// <summary>Обходит все локации игры и заполняет TeleportCoords варпами и дверями. Вызывается один раз в начале первого дня.</summary>
        public void BuildFromGame()
        {
            TeleportCoords.Clear();
            _teleportByTile.Clear();
            _reachable.Clear();

            if (Game1.locations == null)
            {
                _graphSignature = 0;
                Version++;
                return;
            }

            foreach (var location in Game1.locations)
            {
                if (location == null || string.IsNullOrEmpty(location.Name)
                    || location.warps == null || location.doors == null)
                    continue;

                var list = new List<(Point, string)>();

                // Мод с битым варпом может положить null или пустое имя: такое ребро в граф не идёт.
                foreach (var (x, y, target) in Core.WarpEdges.Collect(
                    location.warps, warp => (warp.X, warp.Y, warp.TargetName)))
                {
                    list.Add((new Point(x, y), target));
                }

                list.AddRange(
                    location.doors.Pairs.Select(d => (d.Key, d.Value)));

                TeleportCoords[location.Name] = list;

                foreach (var entry in list)
                    _teleportByTile.TryAdd((location.Name, entry.Item1), entry.Item2);
            }

            _graphSignature = ComputeSignature();
            Version++;
        }

        /// <summary>Пересобирает граф, если изменился список локаций, варпов или дверей.</summary>
        public bool RefreshIfChanged()
        {
            int signature = ComputeSignature();
            if (signature == _graphSignature && TeleportCoords.Count > 0) return false;

            BuildFromGame();
            return true;
        }

        private static int ComputeSignature()
        {
            unchecked
            {
                int hash = 17;
                if (Game1.locations == null) return hash;

                foreach (var location in Game1.locations)
                {
                    if (location == null || string.IsNullOrEmpty(location.Name)) continue;
                    hash = hash * 31 + location.Name.GetHashCode();

                    if (location.warps == null || location.doors == null) continue;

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

        /// <summary>Сбрасывает кеш достижимости при смене дня или условий мира.</summary>
        public void ClearReachabilityCache() => _reachable.Clear();

        /// <summary>Проверяет, существует ли путь между локациями без вызова pathfind и его WARN-логов.</summary>
        public bool CanReach(string start, string end)
        {
            string from = ResolvePathLocation(start);
            string to   = ResolvePathLocation(end);
            if (from == null || to == null) return false;
            if (from == to) return TeleportCoords.ContainsKey(from);

            var key = (from, to);
            if (_reachable.TryGetValue(key, out bool cached)) return cached;

            // Граф уже собран в BuildFromGame: не трогаем Game1.getLocationFromName на каждом узле.
            if (TeleportCoords.Count == 0) return false;

            var queue   = new Queue<string>();
            var visited = new HashSet<string> { from };
            queue.Enqueue(from);
            bool found = false;

            while (queue.Count > 0 && !found)
            {
                string current = queue.Dequeue();
                if (!TeleportCoords.TryGetValue(current, out var entries)) continue;

                foreach (var entry in entries)
                {
                    string target = ResolvePathLocation(entry.Target);
                    if (target == null || !visited.Add(target)) continue;
                    if (target == to) { found = true; break; }
                    queue.Enqueue(target);
                }
            }

            _reachable[key] = found;
            return found;
        }

        /// <summary>Разрешает имя локации и отсекает карты, исключённые из планировщика.</summary>
        private static string ResolvePathLocation(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var overrides = WarpPathfindingCache.OverrideTargetNames;
            if (overrides != null && overrides.TryGetValue(name, out string target))
                name = target;

            var ignored = WarpPathfindingCache.IgnoreLocationNames;
            if (ignored != null && ignored.Contains(name)) return null;
            if (VolcanoDungeon.IsGeneratedLevel(name, out _) || MineShaft.IsGeneratedLevel(name, out _))
                return null;
            return name;
        }

        /// <summary>Возвращает имя локации, куда телепортируется NPC из с позиции . Возвращает null если переход не найден.</summary>
        public string GetDestination(string fromLocation, Point position)
        {
            // Не логируем: отсутствие варпа — нормальная ситуация
            // (разрыв смежности не означает переход между локациями).
            return _teleportByTile.TryGetValue((fromLocation, position), out string target)
                ? target
                : null;
        }
    }
}