using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Scheduling;
using NpcTrackerMod.Tracking;
using NpcTrackerMod.UI;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Menus;
using StardewValley.Monsters;

namespace NpcTrackerMod
{
    /// <summary>Отложенное построение маршрутов: очередь, бюджет на тик и замеры времени.</summary>
    public partial class ModEntry : Mod
    {
        /// <summary>Ставит построение маршрутов в очередь: она разбирается по несколько миллисекунд за тик.</summary>
        private void StartRouteBuild(Action onCompleted)
        {
            _routeBuildOnCompleted = onCompleted;
            _routeBuildQueue.Clear();
            _routeBuildPauseTicks = 0;
            _routeBuildRunning = true;

            // Условия When проверяются под сегодняшний день: наборы расписаний меняются день ото дня.
            _lastTransfer = _scheduleLoader.TransferToProcessor(ScheduleWhenContext.FromGame());

            // Сменившиеся условия When: старые глобальные тайлы этих NPC больше не актуальны.
            foreach (string changed in _lastTransfer.ChangedNpcs)
            {
                _pathStore.RemoveGlobalPath(changed);
                _globalRoutesQueued.Remove(changed);
            }

            QueueRoutesForNeededNpcs();

            if (_routeBuildQueue.Count == 0) CompleteRouteBuild();
        }

        /// <summary>Ставит в очередь маршруты только для NPC текущей локации, выбранных и требуемых режимом.</summary>
        private void QueueRoutesForNeededNpcs()
        {
            // При выключенном трекере маршруты не нужны: их достроит включение режима.
            if (!_state.EnableDisplay || _registry.GameNpcs == null) return;

            bool buildGlobal = _state.SwitchGlobalNpcPath;

            // Выбранные вручную NPC ограничивают работу: остальные не рисуются.
            bool selectedOnly = _state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0;

            List<string> globalNames = null;

            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name == null) continue;

                bool selected = _state.SelectedNpcNames.Contains(npc.Name);
                bool inCurrent = npc.currentLocation == Game1.currentLocation;
                bool needDayRoute = selectedOnly
                    ? selected
                    : (inCurrent || selected || _state.SwitchTargetLocations);

                if (needDayRoute && _dayRoutesQueued.Add(npc.Name))
                {
                    NPC target = npc;
                    _routeBuildQueue.Enqueue(() => _scheduleProcessor.BuildDayRoutes(target));
                }

                // Глобальные маршруты нужны только рисуемым NPC: остальные — чистая потеря времени.
                if (!buildGlobal || !needDayRoute) continue;
                if (!_globalRoutesQueued.Add(npc.Name)) continue;

                (globalNames ??= new List<string>()).Add(npc.Name);
            }

            if (globalNames != null) QueueGlobalRoutes(globalNames);
        }

        /// <summary>Догружает дневные маршруты всех NPC в фоне: к включению «все локации» они уже готовы.</summary>
        private void QueueAllDayRoutes()
        {
            // При выключенном трекере маршруты не рисуются: их достроит включение режима.
            if (!_dayActive || !_state.EnableDisplay || _registry.GameNpcs == null) return;

            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name == null) continue;
                if (!_registry.TotalNpcList.Contains(npc.Name)) continue;
                if (!_dayRoutesQueued.Add(npc.Name)) continue;

                NPC target = npc;
                _routeBuildQueue.Enqueue(() => _scheduleProcessor.BuildDayRoutes(target));
            }
        }

        /// <summary>Догружает глобальные маршруты всех NPC в фоне: режим «весь файл» открывается без ожидания.</summary>
        private void QueueAllGlobalRoutes()
        {
            if (!_dayActive || !_state.EnableDisplay || _registry.GameNpcs == null) return;

            var names = new List<string>();

            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name == null) continue;
                if (!_registry.TotalNpcList.Contains(npc.Name)) continue;
                if (!_globalRoutesQueued.Add(npc.Name)) continue;

                names.Add(npc.Name);
            }

            if (names.Count > 0) QueueGlobalRoutes(names);
        }

        /// <summary>Ставит глобальные маршруты в очередь по всему файлу расписаний, а не по вариантам на сегодня.</summary>
        private void QueueGlobalRoutes(List<string> names)
        {
            var allVariants = _scheduleLoader.GetAllVariants();

            foreach (string name in names)
            {
                string npcName = name;

                // Запись за записью: кадр получает один ключ расписания, а не весь файл NPC.
                if (allVariants.TryGetValue(name, out var entries) && entries?.Count > 0)
                {
                    for (int i = 0; i < entries.Count; i++)
                    {
                        string entryKey = entries[i].Key + "#" + i;
                        string entryRaw = entries[i].Raw;
                        _routeBuildQueue.Enqueue(
                            () => _scheduleProcessor.BuildGlobalRouteEntry(npcName, entryKey, entryRaw));
                    }
                    continue;
                }

                var prepared = _scheduleProcessor.PrepareGlobalEntries(name);
                if (prepared == null) continue;

                foreach (var entry in prepared)
                {
                    string entryKey = entry.Key;
                    string entryRaw = entry.Value;
                    _routeBuildQueue.Enqueue(
                        () => _scheduleProcessor.BuildGlobalRouteEntry(npcName, entryKey, entryRaw));
                }
            }
        }

        /// <summary>Заполняет список NPC из игровых данных, без pathfind — маршруты строятся позже.</summary>
        private void SeedTrackedNpcList()
        {
            if (_registry.GameNpcs == null) return;

            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name == null) continue;

                // Монстры и питомцы не имеют расписаний — в списке NPC им не место.
                if (npc is Monster || npc is Pet || npc is Horse) continue;

                if (!string.IsNullOrWhiteSpace(npc.Name))
                    _registry.TotalNpcList.Add(npc.Name);
            }

            PopulateModSources();
            RefreshCurrentNpcList(_state);
        }

        /// <summary>Разбирает очередь с бюджетом на тик и паузой после тяжёлого NPC, чтобы не было рывков.</summary>
        private void ProcessRouteBuildQueue()
        {
            if (!_routeBuildRunning) return;

            // Один тяжёлый NPC не должен вызывать рывок на каждом следующем кадре.
            if (_routeBuildPauseTicks > 0)
            {
                _routeBuildPauseTicks--;
                return;
            }

            var slice = Stopwatch.StartNew();
            double slowestMs = 0;

            while (_routeBuildQueue.Count > 0)
            {
                Action work = _routeBuildQueue.Dequeue();
                var item = Stopwatch.StartNew();
                try { work(); }
                catch (Exception ex)
                { Monitor.Log($"Ошибка построения маршрута: {ex.Message}", LogLevel.Warn); }

                if (item.Elapsed.TotalMilliseconds > slowestMs)
                    slowestMs = item.Elapsed.TotalMilliseconds;

                if (slice.Elapsed.TotalMilliseconds >= RouteBuildBudgetMs) break;
            }

            _perfBuildMs += slice.Elapsed.TotalMilliseconds;
            _perfBuildCount++;
            if (slowestMs > _perfBuildMaxItemMs) _perfBuildMaxItemMs = slowestMs;

            if (slowestMs > RouteBuildHitchMs)
                _routeBuildPauseTicks = 2;

            if (_routeBuildQueue.Count > 0) return;

            CompleteRouteBuild();
        }

        /// <summary>Завершает построение дня: обновляет источники и сообщает хосту о готовности снапшота.</summary>
        private void CompleteRouteBuild()
        {
            _routeBuildRunning = false;
            PopulateModSources();
            _tileRenderer.Clear();
            _state.SwitchGetNpcPath = true;
            RefreshCurrentNpcList(_state);
            _tracker.InvalidateNpcCache();

            var onCompleted = _routeBuildOnCompleted;
            _routeBuildOnCompleted = null;
            onCompleted?.Invoke();

            // Снапшот хоста уже ушёл: остальные маршруты дня догружаются следом, не задерживая подписку.
            QueueAllDayRoutes();

            // Глобальные маршруты идут последними: без них кнопка «весь файл» ждёт первого нажатия.
            if (_routeBuildQueue.Count == 0) QueueAllGlobalRoutes();

            if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;
        }

        /// <summary>Пишет в лог агрегированные замеры кадра и построения маршрутов.</summary>
        private void LogPerf()
        {
            if (!_config.PerfDiagnostics || _perfDrawFrames == 0) return;

            Monitor.Log(
                $"[Perf] кадров: {_perfDrawFrames}, отрисовка средняя {_perfDrawMs / _perfDrawFrames:F2} мс, " +
                $"худший кадр {_perfDrawMaxMs:F2} мс; построение маршрутов {_perfBuildMs:F1} мс " +
                $"за {_perfBuildCount} тиков, худший NPC {_perfBuildMaxItemMs:F1} мс, " +
                $"в очереди {_routeBuildQueue.Count}",
                LogLevel.Info);

            _perfDrawMs = 0;
            _perfDrawMaxMs = 0;
            _perfDrawFrames = 0;
            _perfBuildMs = 0;
            _perfBuildCount = 0;
            _perfBuildMaxItemMs = 0;
        }
    }
}
