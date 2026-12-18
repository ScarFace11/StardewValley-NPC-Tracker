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
    /// <summary>Глобальные маршруты и кастомные расписания ScheduleProcessor.</summary>
    public partial class ScheduleProcessor
    {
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

            bool hasTodayCustom = _customSchedules.TryGetValue(npc.Name, out var custom)
                && custom.Count > 0;
            bool hasAllCustom = _allCustomVariants.TryGetValue(npc.Name, out _)
                && _allCustomVariants[npc.Name].Count > 0;
            bool hasCustom = hasTodayCustom || hasAllCustom;

            // У кастомного NPC без npc.Schedule модовые расписания важнее возможного rawData.
            if (hasCustom && npc.Schedule?.Any() != true)
            {
                BuildGlobalRouteFromCustom(npc, custom);
                return;
            }

            var rawData = npc.getMasterScheduleRawData();
            if (rawData == null || rawData.Count == 0)
            {
                if (hasCustom) BuildGlobalRouteFromCustom(npc, custom);
                return;
            }

            // Все записи файла, а не только активный вариант сегодняшнего дня.
            var masterSchedule = new Dictionary<string, string>(rawData.Count);
            bool festivalAllowed = FestivalVariantsAllowed;
            foreach (var kvp in rawData)
            {
                if (!FestivalRouteRules.KeyAllowed(kvp.Key, festivalAllowed, KnownFestivalIds)) continue;
                string val = ResolveGoto(rawData, kvp.Value);
                if (val != null)
                    masterSchedule[kvp.Key] = val;
            }

            BuildGlobalRouteCore(npc, masterSchedule);
        }

        /// <summary>Строит глобальный маршрут только из кастомных расписаний NPC.</summary>
        private void BuildGlobalRouteFromCustom(NPC npc, Dictionary<string, List<string>> custom)
        {
            var allRaw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (custom != null)
            {
                foreach (var key in custom.Keys)
                {
                    var values = custom[key];
                    if (values != null && values.Count > 0) allRaw[key] = values[values.Count - 1];
                }
            }
            if (_allCustomVariants.TryGetValue(npc.Name, out var all))
            {
                foreach (var kvp in all) allRaw[kvp.Key] = kvp.Value;
            }

            bool festivalAllowed = FestivalVariantsAllowed;
            var fallback = new Dictionary<string, string>();
            foreach (var kvp in allRaw)
            {
                if (!FestivalRouteRules.KeyAllowed(kvp.Key, festivalAllowed, KnownFestivalIds)) continue;
                string resolved = ScheduleGotoResolver.Resolve(allRaw, kvp.Value);
                if (!string.IsNullOrEmpty(resolved))
                    fallback[kvp.Key] = resolved;
            }

            BuildGlobalRouteCore(npc, fallback);
        }

        /// <summary>Готовит записи файла расписания по одной, чтобы очередь не строила весь файл за кадр.</summary>
        public List<KeyValuePair<string, string>> PrepareGlobalEntries(string npcName)
        {
            NPC npc = FindNpcByName(npcName);
            if (npc == null) return null;

            bool festivalAllowed = FestivalVariantsAllowed;
            var rawData = npc.getMasterScheduleRawData();
            if (rawData != null && rawData.Count > 0)
            {
                var entries = new List<KeyValuePair<string, string>>(rawData.Count);
                foreach (var kvp in rawData)
                {
                    if (!FestivalRouteRules.KeyAllowed(kvp.Key, festivalAllowed, KnownFestivalIds)) continue;
                    string val = ResolveGoto(rawData, kvp.Value);
                    if (val != null)
                        entries.Add(new KeyValuePair<string, string>(kvp.Key, val));
                }
                return entries;
            }

            // Кастомный NPC без rawData: берём все варианты модов, включая фестивальные.
            if (_allCustomVariants.TryGetValue(npc.Name, out var all) && all.Count > 0)
            {
                var entries = new List<KeyValuePair<string, string>>(all.Count);
                foreach (var kvp in all)
                {
                    if (!FestivalRouteRules.KeyAllowed(kvp.Key, festivalAllowed, KnownFestivalIds)) continue;
                    entries.Add(new KeyValuePair<string, string>(kvp.Key, kvp.Value));
                }
                if (entries.Count > 0) return entries;
            }

            if (!_customSchedules.TryGetValue(npc.Name, out var custom) || custom.Count == 0)
                return null;

            var fallback = new List<KeyValuePair<string, string>>();
            foreach (var key in custom.Keys)
            {
                if (!FestivalRouteRules.KeyAllowed(key, festivalAllowed, KnownFestivalIds)) continue;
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

            // Кастомные расписания могут содержать GOTO в самом значении патча.
            if (ScheduleGotoResolver.IsGoto(raw))
            {
                raw = ResolveGotoForNpc(npc, raw);
                if (string.IsNullOrEmpty(raw)) return;
            }

            if (!ScheduleEntryParser.IsValid(key, raw)) return;

            var totalPath = new Dictionary<string, HashSet<TilePoint>>();
            string endLocationName  = null;

            try
            {
                ProcessMasterScheduleEntry(npc, key, raw, totalPath,
                    ref endLocationName);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка обработки ключа '{key}' для '{npc.Name}': {ex.Message}", LogLevel.Error);
                return;
            }

            if (_registry.TotalNpcList.Add(npc.Name))
                _registry.NotifyTotalNpcListChanged();
            _store.AddPath(npc.Name, _store.GlobalPaths, totalPath);
        }

        /// <summary>Разрешает цепочку GOTO до реального значения расписания.</summary>
        private static string ResolveGoto(Dictionary<string, string> rawData, string value) =>
            ScheduleGotoResolver.Resolve(rawData, value);

        /// <summary>Разрешает GOTO с учётом ванильного и кастомного источника NPC.</summary>
        private string ResolveGotoForNpc(NPC npc, string value)
        {
            var rawData = npc.getMasterScheduleRawData();
            if (rawData != null)
            {
                string resolved = ScheduleGotoResolver.Resolve(rawData, value);
                if (resolved != null) return resolved;
            }

            if (_customSchedules.TryGetValue(npc.Name, out var custom))
            {
                string resolved = ScheduleGotoResolver.Resolve(custom, value);
                if (resolved != null) return resolved;
            }

            return _allCustomVariants.TryGetValue(npc.Name, out var all)
                ? ScheduleGotoResolver.Resolve(all, value)
                : null;
        }

        /// <summary>Объединяет маршруты всех переданных записей расписания в один глобальный маршрут.</summary>
        private void BuildGlobalRouteCore(NPC npc, Dictionary<string, string> masterSchedule)
        {
            if (masterSchedule == null || masterSchedule.Count == 0) return;

            if (_registry.TotalNpcList.Add(npc.Name))
                _registry.NotifyTotalNpcListChanged();

            var totalPath = new Dictionary<string, HashSet<TilePoint>>();

            // Состояние прохода по маршруту — локальные переменные, передаются по ref.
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
                            ref endLocationName);
                    }
                    catch (Exception ex)
                    {
                        _monitor.Log($"Ошибка обработки ключа '{kvp.Key}' для '{npc.Name}': {ex.Message}", LogLevel.Error);
                        // Сбрасываем состояние прохода, чтобы следующий ключ начался чисто.
                        endLocationName  = null;
                    }
                }
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка глобального маршрута '{npc.Name}': {ex.Message}", LogLevel.Error);
            }

            _store.AddPath(npc.Name, _store.GlobalPaths, totalPath);

            if (LogSettings.Verbose)
                _monitor.Log(
                    $"[GlobalRoute] {npc.Name}: ключей {masterSchedule.Count}, локаций {totalPath.Count}",
                    LogLevel.Trace);
        }

        /// <summary>Сбрасывает зарегистрированные кастомные расписания: они пересобираются каждый день с учётом условий When.</summary>
        public void ClearCustomSchedules()
        {
            _customSchedules.Clear();
            _allCustomVariants.Clear();
            _mapper.ClearReachabilityCache();
        }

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
    }
}
