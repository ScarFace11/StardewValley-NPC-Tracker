using System.Collections.Generic;
using System.Linq;

namespace NpcTrackerMod.Core
{
    /// <summary>Чистое хранилище путей NPC. Никакой игровой логики — только данные и merge-операции.</summary>
    public class NpcPathStore
    {

        /// <summary>Поколение данных маршрутов: UI обновляет открытый инспектор по нему.</summary>
        public int Revision { get; private set; }

        /// <summary>Дневные пути: NPC → локация → набор тайлов.</summary>
        public Dictionary<string, Dictionary<string, HashSet<TilePoint>>> DayPaths { get; }
            = new Dictionary<string, Dictionary<string, HashSet<TilePoint>>>();

        /// <summary>Глобальные пути по всему сырому расписанию: NPC → локация → тайлы.</summary>
        public Dictionary<string, Dictionary<string, HashSet<TilePoint>>> GlobalPaths { get; }
            = new Dictionary<string, Dictionary<string, HashSet<TilePoint>>>();

        /// <summary>Дневные пути по временным слотам: NPC → время → локация → тайлы.</summary>
        public Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>> TimedDayPaths { get; }
            = new Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>();

        /// <summary>Упорядоченные дневные сегменты шага: NPC → время → локация → тайлы по порядку.</summary>
        public Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> TimedDaySteps { get; }
            = new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>();

        /// <summary>Ключ активного расписания для каждого NPC (например, "spring_Mon", "marriage", "rain").</summary>
        public Dictionary<string, string> ActiveScheduleKeys { get; }
            = new Dictionary<string, string>();

        /// <summary>Тайминговые пути по конкретным вариантам расписания: NPC → ключ варианта → время → локация → тайлы.</summary>
        public Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>> VariantTimedPaths { get; }
            = new Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>>();

        /// <summary>Упорядоченные вариантные сегменты шага: NPC → вариант → время → локация → тайлы по порядку.</summary>
        public Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>> VariantTimedSteps { get; }
            = new Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>();

        /// <summary>Где заканчивается шаг по порядку прохода: NPC → время → локация.</summary>
        public Dictionary<string, Dictionary<int, string>> TimedDayDestinations { get; }
            = new Dictionary<string, Dictionary<int, string>>();

        /// <summary>Сырые строки вариантов: NPC → ключ варианта → расписание без GOTO.</summary>
        public Dictionary<string, Dictionary<string, string>> VariantRawSchedules { get; }
            = new Dictionary<string, Dictionary<string, string>>();

        // Кеш отсортированных временных ключей для пошагового режима.
        private readonly Dictionary<string, List<int>> _sortedStepKeyCache
            = new Dictionary<string, List<int>>();

        // Кеш отсортированных временных ключей для вариантных маршрутов.
        private readonly Dictionary<string, Dictionary<string, List<int>>> _variantStepKeyCache
            = new Dictionary<string, Dictionary<string, List<int>>>();

        // ── Запись ───────────────────────────────────────────────────────────────

        /// <summary>Добавляет маршрут NPC в указанный словарь. Если NPC или локация уже есть — тайлы объединяются (UnionWith).</summary>
        public void AddPath(string npcName,
            Dictionary<string, Dictionary<string, HashSet<TilePoint>>> target,
            Dictionary<string, HashSet<TilePoint>> route)
        {
            if (string.IsNullOrEmpty(npcName) || target == null || !HasTiles(route)) return;

            Revision++;
            if (!target.TryGetValue(npcName, out var npcPaths))
            {
                npcPaths = new Dictionary<string, HashSet<TilePoint>>();
                target[npcName] = npcPaths;
            }

            foreach (var kvp in route)
            {
                if (string.IsNullOrEmpty(kvp.Key) || kvp.Value == null || kvp.Value.Count == 0)
                    continue;

                if (!npcPaths.TryGetValue(kvp.Key, out var existing))
                {
                    npcPaths[kvp.Key] = new HashSet<TilePoint>(kvp.Value);
                }
                else
                {
                    existing.UnionWith(kvp.Value);
                }
            }
        }

        /// <summary>Есть ли у NPC непустой дневной или тайминговый маршрут.</summary>
        public bool HasDayRoute(string npcName) =>
            !string.IsNullOrEmpty(npcName)
            && (HasTiles(GetValueOrDefault(DayPaths, npcName))
                || HasTiles(GetValueOrDefault(TimedDayPaths, npcName)));

        /// <summary>Есть ли у NPC непустой глобальный маршрут.</summary>
        public bool HasGlobalRoute(string npcName) =>
            !string.IsNullOrEmpty(npcName)
            && HasTiles(GetValueOrDefault(GlobalPaths, npcName));

        /// <summary>Есть ли у NPC непустой дневной, тайминговый или глобальный маршрут.</summary>
        public bool HasRoute(string npcName) => HasDayRoute(npcName) || HasGlobalRoute(npcName);

        private static bool HasTiles(Dictionary<string, HashSet<TilePoint>> route) =>
            route != null && route.Values.Any(v => v?.Count > 0);

        private static bool HasTiles(Dictionary<int, Dictionary<string, HashSet<TilePoint>>> route) =>
            route != null && route.Values.Any(HasTiles);

        private static T GetValueOrDefault<T>(Dictionary<string, T> map, string key) =>
            map != null && map.TryGetValue(key, out var value) ? value : default;

        /// <summary>Удаляет дневные данные одного NPC перед повторной сборкой, сохраняя глобальный маршрут.</summary>
        public void ClearDayForNpc(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return;

            DayPaths.Remove(npcName);
            TimedDayPaths.Remove(npcName);
            TimedDaySteps.Remove(npcName);
            ActiveScheduleKeys.Remove(npcName);
            VariantTimedPaths.Remove(npcName);
            VariantTimedSteps.Remove(npcName);
            VariantRawSchedules.Remove(npcName);
            TimedDayDestinations.Remove(npcName);
            Breaks.Remove(npcName);
            _breakKeys.Remove(npcName);
            _sortedStepKeyCache.Remove(npcName);
            _variantStepKeyCache.Remove(npcName);
            Revision++;
        }

        /// <summary>Запоминает, куда NPC приходит в конце шага: последний сегмент, а не порядок словаря.</summary>
        public void SetDayDestination(string npcName, int time, string location)
        {
            if (string.IsNullOrEmpty(npcName) || string.IsNullOrEmpty(location)) return;

            if (!TimedDayDestinations.TryGetValue(npcName, out var steps))
                TimedDayDestinations[npcName] = steps = new Dictionary<int, string>();

            steps[time] = location;
        }

        /// <summary>Удаляет глобальный маршрут одного NPC: набор расписаний изменился между днями.</summary>
        public void RemoveGlobalPath(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return;
            if (GlobalPaths.Remove(npcName))
                Revision++;
        }

        /// <summary>Обрывы дневного маршрута: локация, точки до и после прыжка, варп-цель и признак «варп не найден».</summary>
        public Dictionary<string, List<(string Location, TilePoint From, TilePoint To, string Destination, bool NoWarp)>> Breaks { get; }
            = new Dictionary<string, List<(string Location, TilePoint From, TilePoint To, string Destination, bool NoWarp)>>();

        // Ключи уже записанных переходов: слоты и варианты не должны копить один и тот же варп.
        private readonly Dictionary<string, HashSet<(string, TilePoint, string, TilePoint)>> _breakKeys
            = new Dictionary<string, HashSet<(string, TilePoint, string, TilePoint)>>();

        /// <summary>Запоминает обрыв маршрута NPC, чтобы карта и отладочный режим могли его показать.</summary>
        public void AddBreak(string npcName, string location, TilePoint from, TilePoint to,
            string destination, bool noWarp)
        {
            if (string.IsNullOrEmpty(npcName) || string.IsNullOrEmpty(location)) return;

            if (!_breakKeys.TryGetValue(npcName, out var seen))
                _breakKeys[npcName] = seen = new HashSet<(string, TilePoint, string, TilePoint)>();

            // Один переход = выход в локации, его цель и тайл входа; повтор из другого слота пропускаем.
            if (!seen.Add((location, from, destination ?? string.Empty, to))) return;

            if (!Breaks.TryGetValue(npcName, out var list))
                Breaks[npcName] = list = new List<(string, TilePoint, TilePoint, string, bool)>();

            list.Add((location, from, to, destination, noWarp));
            Revision++;
        }

        /// <summary>Сохраняет сырую строку варианта для карточки расписания.</summary>
        public void SetVariantRawSchedule(string npcName, string variantKey, string raw)
        {
            if (string.IsNullOrEmpty(npcName) || string.IsNullOrEmpty(variantKey)
                || string.IsNullOrEmpty(raw)) return;

            Revision++;
            if (!VariantRawSchedules.TryGetValue(npcName, out var variants))
            {
                variants = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
                VariantRawSchedules[npcName] = variants;
            }

            variants[variantKey] = raw;
        }

        /// <summary>Объединяет сегменты source в target (без дубликатов тайлов).</summary>
        public static void MergeSegments(
            Dictionary<string, HashSet<TilePoint>> target,
            Dictionary<string, HashSet<TilePoint>> source)
        {
            foreach (var kvp in source)
            {
                if (string.IsNullOrEmpty(kvp.Key) || kvp.Value == null || kvp.Value.Count == 0)
                    continue;

                if (!target.TryGetValue(kvp.Key, out var pts))
                    target[kvp.Key] = new HashSet<TilePoint>(kvp.Value);
                else
                    pts.UnionWith(kvp.Value);
            }
        }

        // ── Очистка ───────────────────────────────────────────────────────────────

        /// <summary>Сбрасывает дневные данные (вызывается в начале каждого дня).</summary>
        public void ClearDay()
        {
            DayPaths.Clear();
            TimedDayPaths.Clear();
            TimedDaySteps.Clear();
            ActiveScheduleKeys.Clear();
            VariantTimedPaths.Clear();
            VariantTimedSteps.Clear();
            VariantRawSchedules.Clear();
            TimedDayDestinations.Clear();
            Breaks.Clear();
            _breakKeys.Clear();
            _sortedStepKeyCache.Clear();
            _variantStepKeyCache.Clear();
            Revision++;
        }

        /// <summary>Сбрасывает кэш временных ключей после изменения дневного маршрута.</summary>
        public void InvalidateStepKeys(string npcName)
        {
            if (!string.IsNullOrEmpty(npcName))
                _sortedStepKeyCache.Remove(npcName);
        }

        /// <summary>Сбрасывает кэш временных ключей конкретного варианта.</summary>
        public void InvalidateVariantStepKeys(string npcName, string variantKey)
        {
            if (string.IsNullOrEmpty(npcName) || string.IsNullOrEmpty(variantKey)) return;
            if (!_variantStepKeyCache.TryGetValue(npcName, out var cache)) return;

            cache.Remove(variantKey);
            if (cache.Count == 0)
                _variantStepKeyCache.Remove(npcName);
        }

        /// <summary>Полная очистка всех данных.</summary>
        public void ClearAll()
        {
            DayPaths.Clear();
            GlobalPaths.Clear();
            Breaks.Clear();
            _breakKeys.Clear();
            TimedDayPaths.Clear();
            TimedDaySteps.Clear();
            ActiveScheduleKeys.Clear();
            VariantTimedPaths.Clear();
            VariantTimedSteps.Clear();
            VariantRawSchedules.Clear();
            TimedDayDestinations.Clear();
            _sortedStepKeyCache.Clear();
            _variantStepKeyCache.Clear();
            Revision++;
        }

        // ── Пошаговый доступ ─────────────────────────────────────────────────────

        /// <summary>Возвращает отсортированный список временных ключей дневного маршрута NPC. Результат кешируется на весь день — создаётся не более одного раза на NPC.</summary>
        public List<int> GetStepKeys(string npcName)
        {
            if (string.IsNullOrEmpty(npcName) ||
                !TimedDayPaths.TryGetValue(npcName, out var timedPath) ||
                timedPath == null)
                return new List<int>();

            if (_sortedStepKeyCache.TryGetValue(npcName, out var cached))
                return cached;

            var keys = new List<int>(timedPath.Keys);
            keys.Sort(ScheduleClock.Compare);
            _sortedStepKeyCache[npcName] = keys;
            return keys;
        }

        /// <summary>Возвращает отсортированный список временных ключей для конкретного варианта расписания. Результат кешируется.</summary>
        public List<int> GetVariantStepKeys(string npcName, string variantKey)
        {
            if (string.IsNullOrEmpty(npcName) || string.IsNullOrEmpty(variantKey))
                return new List<int>();

            if (!VariantTimedPaths.TryGetValue(npcName, out var variantPaths) ||
                !variantPaths.TryGetValue(variantKey, out var timedPath) ||
                timedPath == null)
                return new List<int>();

            if (!_variantStepKeyCache.TryGetValue(npcName, out var npcCache))
            {
                npcCache = new Dictionary<string, List<int>>();
                _variantStepKeyCache[npcName] = npcCache;
            }

            if (npcCache.TryGetValue(variantKey, out var cached))
                return cached;

            var keys = new List<int>(timedPath.Keys);
            keys.Sort(ScheduleClock.Compare);
            npcCache[variantKey] = keys;
            return keys;
        }
    }
}
