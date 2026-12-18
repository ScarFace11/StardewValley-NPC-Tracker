using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Собирает тайлы маршрута до выбранного времени в переиспользуемый буфер.</summary>
    public static class RouteTimeFilter
    {
        /// <summary>Возвращает true, если до фильтра есть записи и в буфере остались тайлы.</summary>
        public static bool Collect(
            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timedPath,
            int timeFilter,
            Dictionary<string, HashSet<TilePoint>> buffer,
            out int lastTime)
        {
            lastTime = -1;
            if (timedPath == null || buffer == null) return false;

            // Ключи прошлого вызова не должны попадать в маршрут следующего NPC.
            buffer.Clear();

            bool hasSelectedTime = false;
            int lastClock = int.MinValue;

            foreach (var pair in timedPath)
            {
                if (ScheduleClock.IsFuture(pair.Key, timeFilter)) continue;

                hasSelectedTime = true;
                int clock = ScheduleClock.Normalize(pair.Key);
                if (clock > lastClock)
                {
                    lastClock = clock;
                    lastTime = pair.Key;
                }
                if (pair.Value == null) continue;

                foreach (var location in pair.Value)
                {
                    if (string.IsNullOrEmpty(location.Key) || location.Value == null) continue;

                    if (!buffer.TryGetValue(location.Key, out var tiles))
                    {
                        tiles = new HashSet<TilePoint>();
                        buffer[location.Key] = tiles;
                    }
                    tiles.UnionWith(location.Value);
                }
            }

            return hasSelectedTime && buffer.Count > 0;
        }

        /// <summary>Запись позже фильтра: 01:00 после полуночи тоже скрыта фильтром 12:00.</summary>
        public static bool IsAfterFilter(int time, int timeFilter) =>
            timeFilter >= 0 && ScheduleClock.IsFuture(time, timeFilter);

        /// <summary>Последний ключ шага не позже времени: сравнение по сквозному времени, а не по числу.</summary>
        public static int LastKeyUpTo(List<int> keys, int timeFilter)
        {
            if (keys == null) return -1;

            int last = -1;
            foreach (int key in keys)
            {
                if (ScheduleClock.IsFuture(key, timeFilter)) break;
                last = key;
            }

            return last;
        }

        /// <summary>Ключи шагов до фильтра времени; -1 — весь день, исходный список возвращается как есть.</summary>
        public static List<int> KeysUpToTime(List<int> keys, int timeFilter)
        {
            if (keys == null) return new List<int>();
            if (timeFilter < 0) return keys;

            int kept = 0;
            foreach (int key in keys)
                if (!ScheduleClock.IsFuture(key, timeFilter)) kept++;

            // Фильтр ничего не скрыл — копия не нужна: шкала шагов берёт кэш хранилища.
            if (kept == keys.Count) return keys;

            var filtered = new List<int>(kept);
            foreach (int key in keys)
                if (!ScheduleClock.IsFuture(key, timeFilter)) filtered.Add(key);
            return filtered;
        }
    }
}
