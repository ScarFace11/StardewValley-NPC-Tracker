using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Кандидат на вход: варп или дверь текущей локации и точка прибытия, если известна.</summary>
    public readonly struct CompassCandidate
    {
        public CompassCandidate(string next, int entranceX, int entranceY,
            int arrivalX = 0, int arrivalY = 0)
        {
            Next = next;
            EntranceX = entranceX;
            EntranceY = entranceY;
            ArrivalX = arrivalX;
            ArrivalY = arrivalY;
        }

        /// <summary>Локация за входом.</summary>
        public string Next { get; }

        /// <summary>Клетка входа в текущей локации.</summary>
        public int EntranceX { get; }
        public int EntranceY { get; }

        /// <summary>Клетка прибытия в целевой локации; 0,0 — неизвестна.</summary>
        public int ArrivalX { get; }
        public int ArrivalY { get; }
    }

    /// <summary>Выбранный вход и оценка дороги до NPC.</summary>
    public readonly struct CompassPick
    {
        public CompassPick(int tileX, int tileY, int entranceDistance, int restDistance, int hops)
        {
            TileX = tileX;
            TileY = tileY;
            EntranceDistance = entranceDistance;
            RestDistance = restDistance;
            Hops = hops;
        }

        public int TileX { get; }
        public int TileY { get; }

        /// <summary>Игрок → вход: считается каждый кадр от текущей клетки игрока.</summary>
        public int EntranceDistance { get; }

        /// <summary>Вход → NPC: зависит от клетки NPC, поэтому обновляется редко.</summary>
        public int RestDistance { get; }

        /// <summary>Вся дорога до NPC: она же печатается на маркере.</summary>
        public int Distance => EntranceDistance + RestDistance;

        public int Hops { get; }
    }

    /// <summary>Выбор самого короткого входа к NPC без Stardew и XNA.</summary>
    public static class CompassRoute
    {
        /// <summary>Цена одного перехода между локациями в клетках, если пройти его нечем измерить.</summary>
        public const int HopCostTiles = 20;

        /// <summary>
        /// Самый короткий маршрут: ходьба до входа, дорога внутри каждой локации по пути, переходы и последний отрезок.
        /// При равной стоимости предпочитается вход с меньшим числом переходов.
        /// </summary>
        /// <param name="getPortals">Входы локации с точками прибытия; без них переход считается целой ценой <see cref="HopCostTiles"/>.</param>
        public static bool Choose(string current, string target,
            int playerX, int playerY, int npcX, int npcY,
            IEnumerable<CompassCandidate> candidates,
            Func<string, string, IReadOnlyList<string>> findPath,
            out CompassPick pick,
            Func<string, IReadOnlyList<CompassCandidate>> getPortals = null)
        {
            pick = default;
            if (candidates == null || findPath == null) return false;

            bool found = false;
            int bestCost = int.MaxValue;
            int bestHops = int.MaxValue;
            int bestX = 0;
            int bestY = 0;
            int bestEntrance = 0;
            int bestRest = 0;

            foreach (var candidate in candidates)
            {
                if (string.IsNullOrEmpty(candidate.Next)) continue;

                var path = findPath(candidate.Next, target);
                if (path == null || path.Count == 0) continue;
                // Путь не должен проходить через локацию игрока, включая варп в неё же.
                if (ReturnsHome(path, current)) continue;

                int hops = path.Count - 1;
                int entrance = TileDistance(candidate.EntranceX, candidate.EntranceY, playerX, playerY);
                int rest = RouteDistance(path, candidate.ArrivalX, candidate.ArrivalY, npcX, npcY, getPortals);
                int cost = entrance + rest;

                if (cost > bestCost || (cost == bestCost && hops >= bestHops)) continue;

                bestCost = cost;
                bestHops = hops;
                bestX = candidate.EntranceX;
                bestY = candidate.EntranceY;
                bestEntrance = entrance;
                bestRest = rest;
                found = true;
            }

            if (!found) return false;

            pick = new CompassPick(bestX, bestY, bestEntrance, bestRest, bestHops);
            return true;
        }

        // Дорога от точки прибытия первого входа до NPC: ходьба внутри каждой локации плюс сами переходы.
        private static int RouteDistance(IReadOnlyList<string> path, int arrivalX, int arrivalY,
            int npcX, int npcY, Func<string, IReadOnlyList<CompassCandidate>> getPortals)
        {
            int cost = 0;

            for (int i = 0; i < path.Count - 1; i++)
            {
                cost += HopCostTiles;
                // Без точки прибытия мерить нечего: остаётся только цена перехода.
                if (arrivalX <= 0 && arrivalY <= 0) continue;

                if (TryBestPortal(path[i], path[i + 1], arrivalX, arrivalY, getPortals,
                        out int walk, out int nextX, out int nextY))
                {
                    cost += walk;
                    arrivalX = nextX;
                    arrivalY = nextY;
                }
                else
                {
                    arrivalX = 0;
                    arrivalY = 0;
                }
            }

            return cost + (arrivalX > 0 || arrivalY > 0
                ? TileDistance(arrivalX, arrivalY, npcX, npcY)
                : HopCostTiles);
        }

        // Самый близкий вход в следующую локацию от клетки прибытия; дверь точки прибытия не сообщает.
        private static bool TryBestPortal(string location, string next,
            int fromX, int fromY, Func<string, IReadOnlyList<CompassCandidate>> getPortals,
            out int walk, out int arrivalX, out int arrivalY)
        {
            walk = 0;
            arrivalX = 0;
            arrivalY = 0;
            if (getPortals == null || string.IsNullOrEmpty(location)) return false;

            var portals = getPortals(location);
            if (portals == null) return false;

            bool found = false;
            int best = int.MaxValue;
            foreach (var portal in portals)
            {
                if (!string.Equals(portal.Next?.Trim(), next?.Trim(), StringComparison.OrdinalIgnoreCase))
                    continue;

                int distance = TileDistance(fromX, fromY, portal.EntranceX, portal.EntranceY);
                if (distance >= best) continue;

                best = distance;
                walk = distance;
                arrivalX = portal.ArrivalX;
                arrivalY = portal.ArrivalY;
                found = true;
            }

            return found;
        }

        private static bool ReturnsHome(IReadOnlyList<string> path, string current)
        {
            for (int i = 0; i < path.Count; i++)
                if (string.Equals(path[i]?.Trim(), current?.Trim(), StringComparison.OrdinalIgnoreCase))
                    return true;

            return false;
        }

        private static int TileDistance(int leftX, int leftY, int rightX, int rightY)
        {
            int dx = leftX - rightX;
            int dy = leftY - rightY;
            return (int)Math.Round(Math.Sqrt(dx * dx + dy * dy));
        }
    }
}
