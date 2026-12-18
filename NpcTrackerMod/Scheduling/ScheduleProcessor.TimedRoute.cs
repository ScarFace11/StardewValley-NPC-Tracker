using System;
using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Core;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Partial-класс ScheduleProcessor: метод для построения таймовых путей из кастомных строк расписания (моды: SVE, SpaceCore и т.д.).</summary>
    public partial class ScheduleProcessor
    {
        /// <summary>Строит TimedDayPaths и DayPaths из одной строки кастомного расписания.</summary>
        public bool BuildTimedRoute(NPC npc, string scheduleKey, string rawValue)
        {
            if (npc == null || string.IsNullOrEmpty(rawValue)) return false;

            // Результат: timeInt → location → tiles
            var timedPath = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>();
            var totalPath = new Dictionary<string, HashSet<TilePoint>>();

            WalkScheduleSlots(
                npc, rawValue, npc.currentLocation?.Name, npc.Name,
                pathfindBed: true, validateStart: false, advanceOnEmptyPath: true,
                logLevel: LogLevel.Debug,
                onPath: (time, segments, split) =>
                {
                    NpcPathStore.MergeSegments(totalPath, segments);
                    if (time >= 0 && segments.Count > 0 && !timedPath.ContainsKey(time))
                    {
                        timedPath[time] = segments;
                        StoreDayStep(npc.Name, time, split);
                    }
                },
                out _);

            if (totalPath.Count == 0) return false;

            // Объединяем с существующими данными (может быть несколько ключей расписания).
            if (_registry.TotalNpcList.Add(npc.Name))
                _registry.NotifyTotalNpcListChanged();

            if (timedPath.Count > 0)
            {
                if (_store.TimedDayPaths.TryGetValue(npc.Name, out var existing))
                {
                    foreach (var kvp in timedPath)
                    {
                        if (!existing.TryGetValue(kvp.Key, out var existSeg))
                            existing[kvp.Key] = kvp.Value;
                        else
                            NpcPathStore.MergeSegments(existSeg, kvp.Value);
                    }
                }
                else
                {
                    _store.TimedDayPaths[npc.Name] = timedPath;
                }

                _store.InvalidateStepKeys(npc.Name);
            }

            _store.AddPath(npc.Name, _store.DayPaths, totalPath);

            // Сохраняем ключ активного расписания.
            if (string.IsNullOrEmpty(_store.ActiveScheduleKeys.GetValueOrDefault(npc.Name)))
            {
                string activeKey = ScheduleVariantResolver.GetActiveKey(npc, _monitor);
                if (!string.IsNullOrEmpty(activeKey))
                    _store.ActiveScheduleKeys[npc.Name] = activeKey;
            }

            return true;
        }

        /// <summary>Проходит слоты расписания и отдаёт найденные сегменты одному обработчику.</summary>
        private void WalkScheduleSlots(
            NPC npc,
            string rawData,
            string startLocation,
            string breakNpcName,
            bool pathfindBed,
            bool validateStart,
            bool advanceOnEmptyPath,
            LogLevel logLevel,
            Action<int, Dictionary<string, HashSet<TilePoint>>, RouteSplit> onPath,
            out string endLocation)
        {
            endLocation = null;
            if (npc == null || string.IsNullOrEmpty(rawData)) return;

            if (validateStart
                && (string.IsNullOrEmpty(startLocation)
                    || Game1.getLocationFromName(startLocation) == null))
            {
                _monitor.Log($"Не найдена локация '{startLocation}' для '{npc.Name}'", LogLevel.Warn);
                return;
            }

            string lastLocation     = startLocation;
            int    npcX             = npc.TilePoint.X;
            int    npcY             = npc.TilePoint.Y;
            string lastLocationName = null;

            foreach (string slot in rawData.Split('/'))
            {
                if (ScheduleEntryParser.ShouldSkip(slot)) continue;
                // Пустые куски от лишних пробелов ломали слот «TIME bed» и время слота.
                var parts = ScheduleEntryParser.SplitSlot(slot);

                // Слот "TIME bed": NPC возвращается домой спать.
                if (ScheduleEntryParser.IsBedSlot(parts))
                {
                    string homeMap = npc.DefaultMap;
                    if (string.IsNullOrEmpty(homeMap)) continue;

                    var homeLoc = Game1.getLocationFromName(homeMap);
                    int bedX = homeLoc?.warps?.Count > 0 ? homeLoc.warps[0].X : 1;
                    int bedY = homeLoc?.warps?.Count > 0 ? homeLoc.warps[0].Y : 1;

                    if (!pathfindBed)
                    {
                        lastLocation = homeMap;
                        lastLocationName = homeMap;
                        npcX = bedX;
                        npcY = bedY;
                        continue;
                    }

                    if (!_mapper.CanReach(lastLocation, homeMap))
                    {
                        lastLocation = homeMap;
                        lastLocationName = homeMap;
                        npcX = bedX;
                        npcY = bedY;
                        continue;
                    }

                    try
                    {
                        var pathDesc = npc.pathfindToNextScheduleLocation(
                            parts[0], lastLocation, npcX, npcY,
                            homeMap, bedX, bedY, 2, null, null);

                        if (pathDesc?.route != null)
                        {
                            var segments = FilterRouteByLocation(
                                lastLocation, pathDesc.route, ref lastLocationName,
                                breakNpcName, out var split);
                            int time = int.TryParse(parts[0], out int bedTime) ? bedTime : -1;
                            if (time >= 0) onPath?.Invoke(time, segments, split);
                        }
                    }
                    catch (Exception ex)
                    {
                        _monitor.Log(
                            $"Не удалось построить путь к кровати для {npc.Name}: " +
                            $"{lastLocation} ({npcX},{npcY}) → дом в {parts[0]}: {ex.Message}",
                            logLevel);
                    }

                    lastLocation = homeMap;
                    lastLocationName = homeMap;
                    npcX = bedX;
                    npcY = bedY;
                    continue;
                }

                if (parts.Length <= 2) continue;

                ScheduleEntryParser.Parse(parts, lastLocationName,
                    out string timeText, out string locationName,
                    out int x, out int y,
                    out int facingDir, out string endBehavior, out string endMessage);

                if (IsAnimationLocation(locationName)) continue;
                if (!int.TryParse(timeText, out int timeInt) || timeInt < 0) continue;

                if (!_mapper.CanReach(lastLocation, locationName))
                {
                    lastLocation = locationName;
                    lastLocationName = locationName;
                    npcX = x;
                    npcY = y;
                    continue;
                }

                try
                {
                    var pathDesc = npc.pathfindToNextScheduleLocation(
                        timeText, lastLocation, npcX, npcY,
                        locationName, x, y, facingDir, endBehavior, endMessage);

                    if (pathDesc?.route != null)
                    {
                        var segments = FilterRouteByLocation(
                            lastLocation, pathDesc.route, ref lastLocationName,
                            breakNpcName, out var split);
                        onPath?.Invoke(timeInt, segments, split);
                    }

                    if (pathDesc?.route != null || advanceOnEmptyPath)
                    {
                        lastLocation = locationName;
                        if (pathDesc?.route == null || pathDesc.route.Count == 0)
                            lastLocationName = locationName;

                        npcX = x;
                        npcY = y;
                    }
                }
                catch (Exception ex)
                {
                    _monitor.Log(
                        $"Не удалось построить участок маршрута {npc.Name}: " +
                        $"{lastLocation} ({npcX},{npcY}) → {locationName} ({x},{y}) в {timeText}: {ex.Message}",
                        logLevel);
                    lastLocation = locationName;
                    lastLocationName = locationName;
                    npcX = x;
                    npcY = y;
                }
            }

            endLocation = lastLocation;
        }
    }
}
