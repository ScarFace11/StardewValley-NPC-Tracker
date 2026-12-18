using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Pathfinding;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Строит маршруты NPC из расписаний игры и кастомных модов.</summary>
    public partial class ScheduleProcessor
    {
        private readonly IMonitor _monitor;
        private readonly NpcPathStore _store;
        private readonly NpcRegistry _registry;
        private readonly LocationMapper _mapper;

        /// <summary>Кастомные расписания из JSON-файлов модов: NPC → ключ → список строк маршрутов.</summary>
        private readonly Dictionary<string, Dictionary<string, List<string>>> _customSchedules
            = new Dictionary<string, Dictionary<string, List<string>>>();

        // Все варианты кастомных расписаний без отбора по When: имя → ключ → сырой вариант.
        private readonly Dictionary<string, Dictionary<string, string>> _allCustomVariants
            = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Показывать фестивальные расписания в глобальном маршруте и шагах вне дня фестиваля.</summary>
        public bool ShowFestivalRoutesGlobally { get; set; } = true;

        /// <summary>ID праздников из данных игры и модов для распознавания их ключей.</summary>
        public IReadOnlyCollection<string> KnownFestivalIds { get; set; } = Array.Empty<string>();

        public ScheduleProcessor(
            IMonitor monitor,
            NpcPathStore store,
            NpcRegistry registry,
            LocationMapper mapper)
        {
            _monitor = monitor;
            _store = store;
            _registry = registry;
            _mapper = mapper;
        }

        // ── Публичный API ────────────────────────────────────────────────────────

        /// <summary>Строит дневной маршрут NPC из game.Schedule (предвычисленного движком); при пустом — из модов или rawData.</summary>
        public void BuildDayRoutes(NPC npc)
        {
            if (npc == null || string.IsNullOrEmpty(npc.Name)) return;

            // Повторная сборка не должна оставлять сегменты прошлого расписания.
            _store.ClearDayForNpc(npc.Name);

            if (npc.Schedule?.Any() != true)
            {
                // Для кастомных NPC расписание может быть ещё не загружено
                if (_customSchedules.TryGetValue(npc.Name, out var custom)
                    && custom.Count > 0)
                {
                    BuildDayRoutesFromCustom(npc, custom);
                }
                else
                {
                    BuildDayRoutesFromRawData(npc);
                }
                return;
            }

            var totalPath = new Dictionary<string, HashSet<TilePoint>>();
            var timedPath = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>();

            // lastLocationName — локальная переменная, передаётся по ref в FilterRouteByLocation.
            string lastLocationName = null;

            foreach (var entry in npc.Schedule)
            {
                var segments = FilterRouteByLocation(
                    lastLocationName ?? npc.currentLocation?.Name, entry.Value.route,
                    ref lastLocationName, npc.Name, out var split);
                NpcPathStore.MergeSegments(totalPath, segments);
                if (segments.Count > 0)
                {
                    timedPath[entry.Key] = segments;
                    StoreDayStep(npc.Name, entry.Key, split);
                }
            }

            // Дневного маршрута нет: используем глобальный, чтобы NPC не остался без пути.
            if (totalPath.Count == 0)
            {
                BuildGlobalRoute(npc, npc.Name, null, null);
                return;
            }

            if (_registry.TotalNpcList.Add(npc.Name))
                _registry.NotifyTotalNpcListChanged();
            _store.TimedDayPaths[npc.Name] = timedPath;
            _store.InvalidateStepKeys(npc.Name);

            // Сохраняем ключ активного расписания (например, "spring_Mon", "marriage").
            string activeKey = ScheduleVariantResolver.GetActiveKey(npc, _monitor);
            if (!string.IsNullOrEmpty(activeKey))
                _store.ActiveScheduleKeys[npc.Name] = activeKey;
            else
                _store.ActiveScheduleKeys.Remove(npc.Name);

            // Сохраняем все доступные ключи вариантов расписания.
            PopulateVariantKeys(npc);

            _store.AddPath(npc.Name, _store.DayPaths, totalPath);
        }

        /// <summary>Строит дневной маршрут кастомного NPC (SVE, SpaceCore и т.д.) из зарегистрированных расписаний модов.</summary>
        private void BuildDayRoutesFromCustom(NPC npc, Dictionary<string, List<string>> custom)
        {
            var keys = new List<string>(custom.Keys);
            string activeKey = ScheduleVariantResolver.GetActiveKeyFromKeys(npc, _monitor, keys);

            // Устанавливаем активный ключ ДО BuildTimedRoute, чтобы его внутренняя проверка ActiveScheduleKeys не разрешала ключ повторно.
            if (!string.IsNullOrEmpty(activeKey))
                _store.ActiveScheduleKeys[npc.Name] = activeKey;
            else
                _store.ActiveScheduleKeys.Remove(npc.Name);

            bool builtAny = false;

            // Тайминговые пути — только активный ключ сегодня (как npc.Schedule у ванильных).
            if (!string.IsNullOrEmpty(activeKey)
                && custom.TryGetValue(activeKey, out var activePaths)
                && activePaths != null)
            {
                foreach (var path in activePaths)
                {
                    string resolved = ScheduleGotoResolver.Resolve(custom, path);
                    if (!string.IsNullOrEmpty(resolved))
                        builtAny |= BuildTimedRoute(npc, activeKey, resolved);
                }
            }

            // Если активный вариант не дал пути, пробуем глобальный маршрут.
            if (!builtAny && !npc.isMarried()) BuildGlobalRoute(npc, npc.Name, null, null);

            // Ключи вариантов для чипов пошагового режима.
            PopulateVariantKeys(npc);
        }

        /// <summary>Строит дневной маршрут из rawData для NPC, у которых npc.Schedule пуст.</summary>
        private void BuildDayRoutesFromRawData(NPC npc)
        {
            if (npc == null) return;

            var rawData = npc.getMasterScheduleRawData();
            if (rawData == null || rawData.Count == 0)
            {
                PopulateVariantKeys(npc);
                return;
            }

            // Активный ключ выбирает тот же resolver, что и для обычного расписания.
            string activeKey = ScheduleVariantResolver.GetActiveKey(npc, _monitor);
            if (string.IsNullOrEmpty(activeKey)
                || !rawData.TryGetValue(activeKey, out string rawValue))
            {
                PopulateVariantKeys(npc);
                _store.ActiveScheduleKeys.Remove(npc.Name);
                if (!npc.isMarried()) BuildGlobalRoute(npc, npc.Name, null, null);
                return;
            }

            rawValue = ResolveGoto(rawData, rawValue);
            if (string.IsNullOrEmpty(rawValue))
            {
                PopulateVariantKeys(npc);
                BuildGlobalRoute(npc, npc.Name, null, null);
                return;
            }

            // Один разбор слотов на все источники: без копии pathfind-логики.
            bool built = BuildTimedRoute(npc, activeKey, rawValue);
            if (!built) BuildGlobalRoute(npc, npc.Name, null, null);
            PopulateVariantKeys(npc);
        }

        /// <summary>Строит тайминговые пути для конкретного варианта расписания NPC. Результат сохраняется в VariantTimedPaths для использования в пошаговом режиме.</summary>
        public void BuildVariantTimedRoute(NPC npc, string variantKey)
        {
            if (npc == null || string.IsNullOrEmpty(variantKey)) return;

            // Пропускаем только непустой вариант; пустой результат можно перестроить.
            if (_store.VariantTimedPaths.TryGetValue(npc.Name, out var existingVariants)
                && existingVariants.TryGetValue(variantKey, out var existingPath)
                && existingPath != null && existingPath.Count > 0)
                return;

            // Источник: сначала игровой rawData (ванильные NPC), затем зарегистрированные кастомные расписания (моды).
            var rawData = npc.getMasterScheduleRawData();
            if (!TryGetVariantValue(npc.Name, variantKey, rawData, out string rawValue))
            {
                _monitor.Log($"[VariantRoute] {npc.Name}: ключ '{variantKey}' не найден.", LogLevel.Warn);
                return;
            }

            // Разрешаем GOTO-редиректы верхнего уровня.
            string value = rawValue;
            int redirects = 0;
            while (value != null && ScheduleGotoResolver.TryGetTarget(value, out string targetKey)
                && redirects < 10)
            {
                if (!TryGetVariantValue(npc.Name, targetKey, rawData, out value))
                {
                    _monitor.Log($"[VariantRoute] {npc.Name}: GOTO цель '{targetKey}' не найдена.", LogLevel.Warn);
                    return;
                }
                redirects++;
            }

            if (string.IsNullOrEmpty(value) || ScheduleGotoResolver.IsGoto(value))
            {
                _monitor.Log($"[VariantRoute] {npc.Name}: не удалось разрешить вариант '{variantKey}'.", LogLevel.Warn);
                return;
            }

            // Пустой/перестроенный вариант не должен показывать старые стрелки шагов.
            if (_store.VariantTimedSteps.TryGetValue(npc.Name, out var oldSteps))
                oldSteps.Remove(variantKey);
            _store.InvalidateVariantStepKeys(npc.Name, variantKey);

            // Сырая строка нужна карточке инспектора: только она знает цель каждого слота.
            _store.SetVariantRawSchedule(npc.Name, variantKey, value);

            var timedPath = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>();

            WalkScheduleSlots(
                npc, value, npc.currentLocation?.Name, npc.Name,
                pathfindBed: false, validateStart: false, advanceOnEmptyPath: true,
                logLevel: LogLevel.Error,
                onPath: (time, segments, split) =>
                {
                    if (time < 0 || segments.Count == 0) return;
                    timedPath[time] = segments;
                    StoreVariantStep(npc.Name, variantKey, time, split);
                },
                out _);

            if (timedPath.Count == 0)
            {
                _store.InvalidateVariantStepKeys(npc.Name, variantKey);
                if (_store.VariantTimedPaths.TryGetValue(npc.Name, out var emptyPaths))
                    emptyPaths.Remove(variantKey);

                _monitor.Log(
                    $"[VariantRoute] {npc.Name}: вариант '{variantKey}' не дал тайлов.",
                    LogLevel.Warn);
                return;
            }

            // Сохраняем в VariantTimedPaths.
            if (!_store.VariantTimedPaths.TryGetValue(npc.Name, out var variantPaths))
            {
                variantPaths = new Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>();
                _store.VariantTimedPaths[npc.Name] = variantPaths;
            }
            variantPaths[variantKey] = timedPath;
            _store.InvalidateVariantStepKeys(npc.Name, variantKey);

            _monitor.Log(
                $"[VariantRoute] {npc.Name}: вариант '{variantKey}' построен, {timedPath.Count} шагов.",
                LogLevel.Debug);
        }

        /// <summary>Ищет сырое значение варианта: сначала в игровом rawData, затем в кастомных расписаниях.</summary>
        private bool TryGetVariantValue(
            string npcName, string key,
            Dictionary<string, string> rawData, out string value)
        {
            if (rawData != null && rawData.TryGetValue(key, out value))
                return true;

            if (_customSchedules.TryGetValue(npcName, out var dict)
                && dict.TryGetValue(key, out var list)
                && list != null && list.Count > 0)
            {
                value = list[list.Count - 1]; // последний зарегистрированный патч
                return true;
            }

            // Вариант вне сегодняшнего When (например, фестиваль): берём из полного набора.
            if (_allCustomVariants.TryGetValue(npcName, out var all)
                && all.TryGetValue(key, out value))
                return true;

            value = null;
            return false;
        }

        // ── Внутренняя обработка ─────────────────────────────────────────────────

        /// <summary>Обрабатывает один ключ мастер-расписания (например, "spring_Mon").</summary>
        private void ProcessMasterScheduleEntry(
            NPC npc,
            string key,
            string rawData,
            Dictionary<string, HashSet<TilePoint>> totalPath,
            ref string endLocationName)
        {
            string startLocation = endLocationName ?? npc.currentLocation?.Name;
            endLocationName = null;

            WalkScheduleSlots(
                npc, rawData, startLocation, breakNpcName: null,
                pathfindBed: true, validateStart: true, advanceOnEmptyPath: false,
                logLevel: LogLevel.Error,
                onPath: (_, segments, __) => NpcPathStore.MergeSegments(totalPath, segments),
                out string end);

            endLocationName = end;
        }

        /// <summary>Разбивает стек точек маршрута на сегменты по локациям. Сама логика — в RouteSegmenter.</summary>
        public Dictionary<string, HashSet<TilePoint>> FilterRouteByLocation(
            string startLocation, Stack<Point> points, ref string lastLocationName, string npcName = null)
            => FilterRouteByLocation(startLocation, points, ref lastLocationName, npcName, out _);

        /// <summary>То же, но с упорядоченными сегментами для стрелок пошагового просмотра.</summary>
        public Dictionary<string, HashSet<TilePoint>> FilterRouteByLocation(
            string startLocation, Stack<Point> points, ref string lastLocationName,
            string npcName, out RouteSplit split)
        {
            var empty = new Dictionary<string, HashSet<TilePoint>>();
            split = null;

            if (string.IsNullOrEmpty(startLocation) || points == null || !points.Any())
            {
                if (LogSettings.Verbose)
                    _monitor.Log(
                        $"FilterRoute: пустой маршрут для '{startLocation}' ({points?.Count ?? 0} точек)",
                        LogLevel.Trace);
                return empty;
            }

            split = RouteSegmenter.Split(
                ToTiles(points),
                lastLocationName ?? startLocation,
                (location, from) => _mapper.GetDestination(location, new Point(from.X, from.Y)));

            foreach (var jump in split.Jumps)
                _store.AddBreak(npcName, jump.Location, jump.From, jump.To, jump.Destination,
                    jump.NoWarp);

            if (split.EndLocation != null)
                lastLocationName = split.EndLocation;

            return split.Segments;
        }

        /// <summary>Сохраняет упорядоченные сегменты шага для стрелок направления.</summary>
        private void StoreDayStep(string npcName, int time, RouteSplit split)
        {
            if (string.IsNullOrEmpty(npcName) || split == null
                || split.OrderedSegments.Count == 0) return;

            if (!_store.TimedDaySteps.TryGetValue(npcName, out var steps))
                _store.TimedDaySteps[npcName] = steps =
                    new Dictionary<int, Dictionary<string, List<TilePoint>>>();

            var copy = new Dictionary<string, List<TilePoint>>(StringComparer.Ordinal);
            foreach (var kvp in split.OrderedSegments)
                copy[kvp.Key] = new List<TilePoint>(kvp.Value);
            steps[time] = copy;

            // Где шаг кончается по проходу: карта сегментов порядок локаций не хранит.
            _store.SetDayDestination(npcName, time, split.EndLocation);
        }

        /// <summary>Сохраняет упорядоченные сегменты варианта для стрелок направления.</summary>
        private void StoreVariantStep(string npcName, string variantKey, int time, RouteSplit split)
        {
            if (string.IsNullOrEmpty(npcName) || string.IsNullOrEmpty(variantKey)
                || split == null || split.OrderedSegments.Count == 0) return;

            if (!_store.VariantTimedSteps.TryGetValue(npcName, out var variants))
                _store.VariantTimedSteps[npcName] = variants =
                    new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>();

            if (!variants.TryGetValue(variantKey, out var steps))
                variants[variantKey] = steps =
                    new Dictionary<int, Dictionary<string, List<TilePoint>>>();

            var copy = new Dictionary<string, List<TilePoint>>(StringComparer.Ordinal);
            foreach (var kvp in split.OrderedSegments)
                copy[kvp.Key] = new List<TilePoint>(kvp.Value);
            steps[time] = copy;
        }

        private static IEnumerable<(int X, int Y)> ToTiles(IEnumerable<Point> points)
        {
            foreach (var pt in points)
                yield return (pt.X, pt.Y);
        }

        // ── Вспомогательные ──────────────────────────────────────────────────────

        /// <summary>Заполняет NpcVariantKeys всеми доступными ключами: rawData, сегодняшние и полные кастомные варианты.</summary>
        private void PopulateVariantKeys(NPC npc)
        {
            var keySet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var rawData = npc.getMasterScheduleRawData();
            if (rawData != null)
            {
                foreach (string key in rawData.Keys) keySet.Add(key);
            }
            if (_customSchedules.TryGetValue(npc.Name, out var custom))
            {
                foreach (string key in custom.Keys) keySet.Add(key);
            }
            if (_allCustomVariants.TryGetValue(npc.Name, out var all))
            {
                foreach (string key in all.Keys) keySet.Add(key);
            }

            if (keySet.Count == 0) return;

            bool festivalAllowed = FestivalVariantsAllowed;
            var keys = keySet.Where(key => FestivalRouteRules.KeyAllowed(key, festivalAllowed, KnownFestivalIds)).ToList();
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            _registry.NpcVariantKeys[npc.Name] = keys;
        }

        /// <summary>Запоминает полный набор кастомных вариантов (включая фестивальные вне их дня).</summary>
        public void SetAllCustomVariants(Dictionary<string, List<(string Key, string Raw)>> variants)
        {
            _allCustomVariants.Clear();
            if (variants == null) return;

            foreach (var npcEntry in variants)
            {
                if (npcEntry.Value == null) continue;
                var perKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var (key, raw) in npcEntry.Value)
                {
                    if (!string.IsNullOrEmpty(key) && raw != null)
                        perKey[key] = raw; // последний патч важнее
                }
                if (perKey.Count > 0) _allCustomVariants[npcEntry.Key] = perKey;
            }
        }

        private bool FestivalVariantsAllowed =>
            FestivalRouteRules.FestivalAllowed(ShowFestivalRoutesGlobally,
                ScheduleVariantResolver.HasFestivalToday());

        /// <summary>Возвращает true, если имя локации является анимационным ключом SpaceCore (формат: буква 'a' + цифры, например a1000, a1200).</summary>
        private static bool IsAnimationLocation(string locationName)
        {
            if (string.IsNullOrEmpty(locationName) || locationName.Length < 2)
                return false;
            if (locationName[0] != 'a')
                return false;
            for (int i = 1; i < locationName.Length; i++)
                if (!char.IsDigit(locationName[i]))
                    return false;
            return true;
        }

        private NPC FindNpcByName(string name) => _registry.FindNpc(name);


    }
}
