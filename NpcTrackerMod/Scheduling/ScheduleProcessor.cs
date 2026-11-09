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

        /// <summary>Строит дневной маршрут NPC из game.Schedule (предвычисленного движком). Если расписание пустое — делегирует в BuildGlobalRoute.</summary>
        public void BuildDayRoutes(NPC npc)
        {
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
                var segments = FilterRouteByLocation(npc.currentLocation.Name, entry.Value.route,
                    ref lastLocationName, npc.Name, out var split);
                NpcPathStore.MergeSegments(totalPath, segments);
                if (segments.Count > 0)
                {
                    timedPath[entry.Key] = segments;
                    StoreDayStep(npc.Name, entry.Key, split);
                }
            }

            // Дневного маршрута нет: глобальный строится отдельно, без тяжёлого фолбэка здесь.
            if (totalPath.Count == 0) return;

            _registry.TotalNpcList.Add(npc.Name);
            _store.TimedDayPaths[npc.Name] = timedPath;

            // Сохраняем ключ активного расписания (например, "spring_Mon", "marriage").
            string activeKey = ScheduleVariantResolver.GetActiveKey(npc, _monitor);
            if (!string.IsNullOrEmpty(activeKey))
                _store.ActiveScheduleKeys[npc.Name] = activeKey;

            // Сохраняем все доступные ключи вариантов расписания.
            PopulateVariantKeys(npc);

            _store.AddPath(npc, _store.DayPaths, totalPath);
        }

        /// <summary>Строит дневной маршрут кастомного NPC (SVE, SpaceCore и т.д.) из зарегистрированных расписаний модов.</summary>
        private void BuildDayRoutesFromCustom(NPC npc, Dictionary<string, List<string>> custom)
        {
            var keys = new List<string>(custom.Keys);
            string activeKey = ScheduleVariantResolver.GetActiveKeyFromKeys(npc, _monitor, keys);

            // Устанавливаем активный ключ ДО BuildTimedRoute, чтобы его внутренняя проверка ActiveScheduleKeys не разрешала ключ повторно.
            if (!string.IsNullOrEmpty(activeKey))
                _store.ActiveScheduleKeys[npc.Name] = activeKey;

            // Тайминговые пути — только активный ключ сегодня (как npc.Schedule у ванильных).
            if (!string.IsNullOrEmpty(activeKey)
                && custom.TryGetValue(activeKey, out var activePaths)
                && activePaths != null)
            {
                foreach (var path in activePaths)
                    BuildTimedRoute(npc, activeKey, path);
            }

            // Ключи вариантов для чипов пошагового режима.
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            _registry.NpcVariantKeys[npc.Name] = keys;
        }

        /// <summary>Строит дневной маршрут из rawData для NPC, у которых npc.Schedule пуст.</summary>
        private void BuildDayRoutesFromRawData(NPC npc)
        {
            if (npc == null) return;

            var rawData = npc.getMasterScheduleRawData();
            if (rawData == null || rawData.Count == 0)
                return;

            var schedule = BuildMasterSchedule(npc, null, null);
            if (schedule.Count == 0) return;

            var totalPath = new Dictionary<string, HashSet<TilePoint>>();
            var timedPath = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>();
            string lastLocationName = null;

            foreach (var kvp in schedule)
            {
                if (!ScheduleEntryParser.IsValid(kvp.Key, kvp.Value)) continue;

                if (!int.TryParse(kvp.Key, out int timeInt)) continue;

                try
                {
                    var slots = kvp.Value.Split('/');
                    string lastLocation = npc.currentLocation?.Name;
                    int npcX = npc.TilePoint.X;
                    int npcY = npc.TilePoint.Y;

                    foreach (var slot in slots)
                    {
                        if (ScheduleEntryParser.ShouldSkip(slot)) continue;
                        var parts = slot.Split(' ');

                        if (parts.Length == 2 && parts[1] == "bed")
                        {
                            string homeMap = npc.DefaultMap;
                            if (!string.IsNullOrEmpty(homeMap))
                            {
                                var homeLoc = Game1.getLocationFromName(homeMap);
                                int bedX = homeLoc?.warps?.Count > 0 ? homeLoc.warps[0].X : 1;
                                int bedY = homeLoc?.warps?.Count > 0 ? homeLoc.warps[0].Y : 1;
                                var pathDesc = npc.pathfindToNextScheduleLocation(
                                    parts[0], lastLocation, npcX, npcY,
                                    homeMap, bedX, bedY, 2, null, null);
                                if (pathDesc?.route != null)
                                {
                                    var seg = FilterRouteByLocation(
                                        npc.currentLocation?.Name, pathDesc.route, ref lastLocationName,
                                        npc.Name, out var split);
                                    NpcPathStore.MergeSegments(totalPath, seg);
                                    if (seg.Count > 0 && !timedPath.ContainsKey(timeInt))
                                    {
                                        timedPath[timeInt] = seg;
                                        StoreDayStep(npc.Name, timeInt, split);
                                    }
                                }
                                lastLocation = homeMap;
                                npcX = bedX;
                                npcY = bedY;
                            }
                            continue;
                        }

                        if (parts.Length <= 2) continue;

                        ScheduleEntryParser.Parse(parts, lastLocationName,
                            out string time, out string locationName,
                            out int x, out int y,
                            out int facingDir, out string endBehavior, out string endMessage);

                        if (IsAnimationLocation(locationName)) continue;

                        var pd = npc.pathfindToNextScheduleLocation(
                            time, lastLocation, npcX, npcY,
                            locationName, x, y, facingDir, endBehavior, endMessage);

                        if (pd?.route != null)
                        {
                            var seg = FilterRouteByLocation(
                                npc.currentLocation?.Name, pd.route, ref lastLocationName,
                                npc.Name, out var split);
                            NpcPathStore.MergeSegments(totalPath, seg);
                            if (seg.Count > 0 && !timedPath.ContainsKey(timeInt))
                            {
                                timedPath[timeInt] = seg;
                                StoreDayStep(npc.Name, timeInt, split);
                            }
                        }
                        lastLocation = locationName;
                        npcX = x;
                        npcY = y;
                    }
                }
                catch (Exception ex)
                {
                    _monitor.Log($"[DayRoutesFromRaw] {npc.Name} @ {kvp.Key}: {ex.Message}", LogLevel.Debug);
                }
            }

            if (totalPath.Count == 0) return;

            _registry.TotalNpcList.Add(npc.Name);
            _store.TimedDayPaths[npc.Name] = timedPath;
            _store.AddPath(npc, _store.DayPaths, totalPath);

            string activeKey = ScheduleVariantResolver.GetActiveKey(npc, _monitor);
            if (!string.IsNullOrEmpty(activeKey))
                _store.ActiveScheduleKeys[npc.Name] = activeKey;

            PopulateVariantKeys(npc);
        }

        /// <summary>Строит глобальный маршрут NPC по всему файлу расписания: все дни, сезоны и варианты.</summary>
        public void BuildGlobalRoute(NPC currentNpc, string npcName, string customPath, string customPathKey)
        {
            NPC npc = currentNpc ?? FindNpcByName(npcName);

            if (npc == null)
            {
                _monitor.Log($"NPC '{npcName}' не найден при построении глобального маршрута.", LogLevel.Warn);
                return;
            }

            if (customPath != null)
            {
                BuildGlobalRouteCore(npc,
                    new Dictionary<string, string> { [customPathKey] = customPath });
                return;
            }

            var rawData = npc.getMasterScheduleRawData();
            if (rawData == null || rawData.Count == 0)
            {
                // Кастомный NPC без rawData: берём всё, что зарегистрировали моды.
                if (!_customSchedules.TryGetValue(npc.Name, out var custom) || custom.Count == 0)
                    return;

                var fallback = new Dictionary<string, string>();
                foreach (var key in custom.Keys)
                {
                    var values = custom[key];
                    if (values == null) continue;

                    for (int i = 0; i < values.Count; i++)
                        fallback[key + "#" + i] = values[i];
                }

                BuildGlobalRouteCore(npc, fallback);
                return;
            }

            // Все записи файла, а не только активный вариант сегодняшнего дня.
            var masterSchedule = new Dictionary<string, string>(rawData.Count);
            foreach (var kvp in rawData)
            {
                string val = ResolveGoto(rawData, kvp.Value);
                if (val != null)
                    masterSchedule[kvp.Key] = val;
            }

            BuildGlobalRouteCore(npc, masterSchedule);
        }

        /// <summary>Строит глобальный маршрут из всех вариантов расписания файла, включая не действующие сегодня.</summary>
        public void BuildGlobalRouteFromVariants(string npcName, List<(string Key, string Raw)> entries)
        {
            NPC npc = FindNpcByName(npcName);
            if (npc == null || entries == null || entries.Count == 0) return;

            var masterSchedule = new Dictionary<string, string>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
                masterSchedule[entries[i].Key + "#" + i] = entries[i].Raw;

            BuildGlobalRouteCore(npc, masterSchedule);
        }

        /// <summary>Готовит записи файла расписания по одной, чтобы очередь не строила весь файл за кадр.</summary>
        public List<KeyValuePair<string, string>> PrepareGlobalEntries(string npcName)
        {
            NPC npc = FindNpcByName(npcName);
            if (npc == null) return null;

            var rawData = npc.getMasterScheduleRawData();
            if (rawData != null && rawData.Count > 0)
            {
                var entries = new List<KeyValuePair<string, string>>(rawData.Count);
                foreach (var kvp in rawData)
                {
                    string val = ResolveGoto(rawData, kvp.Value);
                    if (val != null)
                        entries.Add(new KeyValuePair<string, string>(kvp.Key, val));
                }
                return entries;
            }

            // Кастомный NPC без rawData: берём всё, что зарегистрировали моды.
            if (!_customSchedules.TryGetValue(npc.Name, out var custom) || custom.Count == 0)
                return null;

            var fallback = new List<KeyValuePair<string, string>>();
            foreach (var key in custom.Keys)
            {
                var values = custom[key];
                if (values == null) continue;
                for (int i = 0; i < values.Count; i++)
                    fallback.Add(new KeyValuePair<string, string>(key + "#" + i, values[i]));
            }
            return fallback;
        }

        /// <summary>Строит одну запись глобального маршрута и добавляет её к маршруту NPC.</summary>
        public void BuildGlobalRouteEntry(string npcName, string key, string raw)
        {
            NPC npc = FindNpcByName(npcName);
            if (npc == null || string.IsNullOrEmpty(key) || string.IsNullOrEmpty(raw)) return;
            if (!ScheduleEntryParser.IsValid(key, raw)) return;

            var totalPath = new Dictionary<string, HashSet<TilePoint>>();
            string lastLocationName = null;
            string endLocationName  = null;

            try
            {
                ProcessMasterScheduleEntry(npc, key, raw, totalPath,
                    ref lastLocationName, ref endLocationName);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка обработки ключа '{key}' для '{npc.Name}': {ex.Message}", LogLevel.Error);
                return;
            }

            _registry.TotalNpcList.Add(npc.Name);
            _store.AddPath(npc, _store.GlobalPaths, totalPath);
        }

        /// <summary>Разрешает цепочку GOTO до реального значения расписания.</summary>
        private static string ResolveGoto(Dictionary<string, string> rawData, string value)
        {
            int redirects = 0;
            while (value != null && value.StartsWith("GOTO ") && redirects < 10)
            {
                string target = value.Substring(5).Trim();
                if (!rawData.TryGetValue(target, out value))
                    value = null;
                redirects++;
            }

            return string.IsNullOrEmpty(value) || value.StartsWith("GOTO ") ? null : value;
        }

        /// <summary>Объединяет маршруты всех переданных записей расписания в один глобальный маршрут.</summary>
        private void BuildGlobalRouteCore(NPC npc, Dictionary<string, string> masterSchedule)
        {
            if (masterSchedule == null || masterSchedule.Count == 0) return;

            _registry.TotalNpcList.Add(npc.Name);

            var totalPath = new Dictionary<string, HashSet<TilePoint>>();

            // Состояние прохода по маршруту — локальные переменные, передаются по ref.
            string lastLocationName = null;
            string endLocationName  = null;

            try
            {
                foreach (var kvp in masterSchedule)
                {
                    if (!ScheduleEntryParser.IsValid(kvp.Key, kvp.Value))
                    {
                        if (LogSettings.Verbose)
                            _monitor.Log($"NPC {npc.Name}: пропуск невалидного ключа '{kvp.Key}'", LogLevel.Trace);
                        continue;
                    }

                    try
                    {
                        ProcessMasterScheduleEntry(npc, kvp.Key, kvp.Value, totalPath,
                            ref lastLocationName, ref endLocationName);
                    }
                    catch (Exception ex)
                    {
                        _monitor.Log($"Ошибка обработки ключа '{kvp.Key}' для '{npc.Name}': {ex.Message}", LogLevel.Error);
                        // Сбрасываем состояние прохода, чтобы следующий ключ начался чисто.
                        lastLocationName = null;
                        endLocationName  = null;
                    }
                }
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка глобального маршрута '{npc.Name}': {ex.Message}", LogLevel.Error);
            }

            _store.AddPath(npc, _store.GlobalPaths, totalPath);

            if (LogSettings.Verbose)
                _monitor.Log(
                    $"[GlobalRoute] {npc.Name}: ключей {masterSchedule.Count}, локаций {totalPath.Count}",
                    LogLevel.Trace);
        }

        /// <summary>Сбрасывает зарегистрированные кастомные расписания: они пересобираются каждый день с учётом условий When.</summary>
        public void ClearCustomSchedules() => _customSchedules.Clear();

        /// <summary>Регистрирует кастомное расписание NPC из JSON-файла мода. Вызывается CustomScheduleLoader для каждого ключа каждого кастомного NPC.</summary>
        public void RegisterCustomSchedule(string npcName, string key, string rawValue)
        {
            if (string.IsNullOrEmpty(npcName) || string.IsNullOrEmpty(key)) return;

            if (!_customSchedules.TryGetValue(npcName, out var dict))
            {
                dict = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                _customSchedules[npcName] = dict;
            }

            if (!dict.TryGetValue(key, out var list))
            {
                list = new List<string>();
                dict[key] = list;
            }
            // TransferToProcessor может вызываться повторно (после загрузки сохранения).
            if (!list.Contains(rawValue))
                list.Add(rawValue);
        }

        /// <summary>Строит тайминговые пути для конкретного варианта расписания NPC. Результат сохраняется в VariantTimedPaths для использования в пошаговом режиме.</summary>
        public void BuildVariantTimedRoute(NPC npc, string variantKey)
        {
            if (npc == null || string.IsNullOrEmpty(variantKey)) return;

            // Пропускаем, если вариант уже построен (защита от повторных кликов по чипам).
            if (_store.VariantTimedPaths.TryGetValue(npc.Name, out var existingVariants)
                && existingVariants.ContainsKey(variantKey))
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
            while (value != null && value.StartsWith("GOTO ") && redirects < 10)
            {
                string targetKey = value.Substring(5).Trim();
                if (!TryGetVariantValue(npc.Name, targetKey, rawData, out value))
                {
                    _monitor.Log($"[VariantRoute] {npc.Name}: GOTO цель '{targetKey}' не найдена.", LogLevel.Warn);
                    return;
                }
                redirects++;
            }

            if (string.IsNullOrEmpty(value) || value.StartsWith("GOTO "))
            {
                _monitor.Log($"[VariantRoute] {npc.Name}: не удалось разрешить вариант '{variantKey}'.", LogLevel.Warn);
                return;
            }

            // Сырая строка нужна карточке инспектора: только она знает цель каждого слота.
            _store.SetVariantRawSchedule(npc.Name, variantKey, value);

            var timedPath = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>();

            string lastLocationName = null;
            string lastLocation     = npc.currentLocation?.Name;
            int    npcX             = npc.TilePoint.X;
            int    npcY             = npc.TilePoint.Y;

            var slots = value.Split('/');
            foreach (var slot in slots)
            {
                if (ScheduleEntryParser.ShouldSkip(slot)) continue;

                var parts = slot.Split(' ');

                // Специальный слот "TIME bed": NPC возвращается домой спать.
                if (parts.Length == 2 && parts[1] == "bed")
                {
                    string homeMap = npc.DefaultMap;
                    if (!string.IsNullOrEmpty(homeMap))
                    {
                        var homeLoc = Game1.getLocationFromName(homeMap);
                        int bedX = homeLoc?.warps?.Count > 0 ? homeLoc.warps[0].X : 1;
                        int bedY = homeLoc?.warps?.Count > 0 ? homeLoc.warps[0].Y : 1;
                        lastLocation = homeMap;
                        npcX = bedX;
                        npcY = bedY;
                    }
                    continue;
                }

                if (parts.Length <= 2) continue;

                ScheduleEntryParser.Parse(parts, lastLocationName,
                    out string time, out string locationName,
                    out int x, out int y,
                    out int facingDir, out string endBehavior, out string endMessage);

                if (IsAnimationLocation(locationName)) continue;

                if (!int.TryParse(time, out int timeInt)) continue;

                try
                {
                    var pathDesc = npc.pathfindToNextScheduleLocation(
                        time, lastLocation, npcX, npcY,
                        locationName, x, y,
                        facingDir, endBehavior, endMessage);

                    if (pathDesc?.route != null)
                    {
                        var segments = FilterRouteByLocation(
                            npc.currentLocation?.Name, pathDesc.route, ref lastLocationName,
                            npc.Name, out var split);

                        if (segments.Count > 0)
                        {
                            timedPath[timeInt] = segments;
                            StoreVariantStep(npc.Name, variantKey, timeInt, split);
                        }
                    }

                    lastLocation = locationName;
                    npcX = x;
                    npcY = y;
                }
                catch (Exception ex)
                {
                    _monitor.Log(
                        $"[VariantRoute] Pathfind: {npc.Name} → {locationName}({x},{y}) @ {time}: {ex.Message}",
                        LogLevel.Error);
                    lastLocation = locationName;
                    npcX = x;
                    npcY = y;
                }
            }

            // Сохраняем в VariantTimedPaths.
            if (!_store.VariantTimedPaths.TryGetValue(npc.Name, out var variantPaths))
            {
                variantPaths = new Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>();
                _store.VariantTimedPaths[npc.Name] = variantPaths;
            }
            variantPaths[variantKey] = timedPath;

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
            ref string lastLocationName,
            ref string endLocationName)
        {
            var slots = rawData.Split('/');

            // Используем TilePoint самого NPC — он всегда валиден, в отличие от поиска
            string startLocName = endLocationName ?? npc.currentLocation?.Name;
            endLocationName = null;

            if (!Game1.locations.Any(loc => loc.Name == startLocName))
            {
                _monitor.Log($"Не найдена локация '{startLocName}' для '{npc.Name}'", LogLevel.Warn);
                return;
            }

            string lastLocation = startLocName;
            int npcX = npc.TilePoint.X;
            int npcY = npc.TilePoint.Y;

            lastLocationName = null;

            foreach (var slot in slots)
            {
                if (ScheduleEntryParser.ShouldSkip(slot)) continue;
                var parts = slot.Split(' ');

                // Специальный слот "TIME bed": NPC возвращается домой спать.
                if (parts.Length == 2 && parts[1] == "bed")
                {
                    string homeMap = npc.DefaultMap;
                    if (!string.IsNullOrEmpty(homeMap))
                    {
                        // Warp-тайл у двери — ближайшая разумная точка внутри дома.
                        var homeLoc = Game1.getLocationFromName(homeMap);
                        int bedX = homeLoc?.warps?.Count > 0 ? homeLoc.warps[0].X : 1;
                        int bedY = homeLoc?.warps?.Count > 0 ? homeLoc.warps[0].Y : 1;
                        try
                        {
                            var pathDesc = npc.pathfindToNextScheduleLocation(
                                parts[0], lastLocation, npcX, npcY,
                                homeMap, bedX, bedY, 2, null, null);

                            if (pathDesc?.route != null)
                            {
                                NpcPathStore.MergeSegments(totalPath,
                                    FilterRouteByLocation(npc.currentLocation?.Name, pathDesc.route, ref lastLocationName));
                            }

                            lastLocation = homeMap;
                            npcX = bedX;
                            npcY = bedY;
                        }
                        catch (Exception ex)
                        {
                            _monitor.Log(
                                $"Bed pathfind error: {npc.Name} {lastLocation}({npcX},{npcY}) → bed @ {parts[0]}: {ex.Message}",
                                LogLevel.Error);
                            lastLocation = homeMap;
                            npcX = bedX;
                            npcY = bedY;
                        }
                    }
                    continue;
                }

                if (parts.Length <= 2) continue;

                ScheduleEntryParser.Parse(parts, lastLocationName,
                    out string time, out string locationName,
                    out int x, out int y,
                    out int facingDir, out string endBehavior, out string endMessage);

                // Анимационные локации SpaceCore вида "a1000", "a1200" и т.д. — NPC не перемещается, просто играет анимацию на месте. Пропускаем.
                if (IsAnimationLocation(locationName))
                    continue;

                try
                {
                    var pathDesc = npc.pathfindToNextScheduleLocation(
                        time, lastLocation, npcX, npcY,
                        locationName, x, y,
                        facingDir, endBehavior, endMessage);

                    if (pathDesc?.route != null)
                    {
                        NpcPathStore.MergeSegments(totalPath,
                            FilterRouteByLocation(npc.currentLocation?.Name, pathDesc.route, ref lastLocationName));
                        lastLocation = locationName;
                        npcX = x;
                        npcY = y;
                    }
                }
                catch (Exception ex)
                {
                    _monitor.Log(
                        $"Pathfind error: {npc.Name} {lastLocation}({npcX},{npcY}) → {locationName}({x},{y}) @ {time}: {ex.Message}",
                        LogLevel.Error);
                    lastLocation = locationName;
                    npcX = x;
                    npcY = y;
                }
            }

            // Сохраняем конечную локацию — следующий вызов ProcessMasterScheduleEntry
            endLocationName = lastLocation;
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
                _store.AddBreak(npcName, jump.Location, jump.From, jump.To, jump.NoWarp);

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

        /// <summary>Заполняет NpcVariantKeys для данного NPC списком всех ключей его сырого расписания.</summary>
        private void PopulateVariantKeys(NPC npc)
        {
            var rawData = npc.getMasterScheduleRawData();

            List<string> keys;
            if (rawData != null && rawData.Count > 0)
            {
                keys = new List<string>(rawData.Keys);
            }
            else if (_customSchedules.TryGetValue(npc.Name, out var custom))
            {
                keys = new List<string>(custom.Keys);
            }
            else
            {
                return;
            }

            keys.Sort(StringComparer.OrdinalIgnoreCase);
            _registry.NpcVariantKeys[npc.Name] = keys;
        }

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

        private NPC FindNpcByName(string name)
            => _registry.GameNpcs?.FirstOrDefault(
                n => string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase));

        private Dictionary<string, string> BuildMasterSchedule(NPC npc, string customPath, string customKey)
        {
            if (customPath != null)
                return new Dictionary<string, string> { [customKey] = customPath };

            if (npc.Schedule == null || !npc.Schedule.Any())
                return new Dictionary<string, string>();

            // Используем ScheduleVariantResolver для выбора активного варианта расписания.
            var activeSchedule = ScheduleVariantResolver.GetActiveSchedule(npc, _monitor);

            // Разрешаем GOTO-редиректы верхнего уровня.
            var rawData = npc.getMasterScheduleRawData();
            if (rawData == null || rawData.Count == 0)
                return activeSchedule;

            var resolved = new Dictionary<string, string>(activeSchedule.Count);
            foreach (var kvp in activeSchedule)
            {
                string value = kvp.Value;
                int redirects = 0;
                while (value != null && value.StartsWith("GOTO ") && redirects < 10)
                {
                    string targetKey = value.Substring(5).Trim();
                    if (!rawData.TryGetValue(targetKey, out value))
                    {
                        _monitor.Log(
                            $"[BuildMasterSchedule] {npc.Name}: GOTO цель '{targetKey}' не найдена.",
                            LogLevel.Warn);
                        value = null;
                    }
                    redirects++;
                }

                if (!string.IsNullOrEmpty(value) && !value.StartsWith("GOTO "))
                    resolved[kvp.Key] = value;
                else
                    _monitor.Log(
                        $"[BuildMasterSchedule] {npc.Name}: ключ '{kvp.Key}' пропущен после разрешения GOTO.",
                        LogLevel.Debug);
            }
            return resolved;
        }

    }
}
