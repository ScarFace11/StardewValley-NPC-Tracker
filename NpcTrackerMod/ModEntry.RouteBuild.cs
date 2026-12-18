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
        /// <summary>Работа очереди с именем NPC — для статуса и причин в UI.</summary>
        private bool _lastFestivalRoutesGlobal;
        private bool _festivalRoutesRebuildPending;

        private sealed class RouteBuildTask
        {
            public RouteBuildTask(string npcName, Action work)
            {
                NpcName = npcName;
                Work = work;
            }

            public string NpcName { get; }
            public Action Work { get; }
        }

        /// <summary>Добавляет задачу в очередь и обновляет общий статус без блокировки игры.</summary>
        private void EnqueueRouteBuild(string npcName, Action work)
        {
            if (work == null) return;

            if (!_registry.BuildStatus.IsRunning)
                _registry.BuildStatus.Resume();

            _registry.BuildStatus.Queue(npcName);
            _routeBuildQueue.Enqueue(new RouteBuildTask(npcName, work));
        }

        /// <summary>Подпись активных модов-источников: кэш не должен пережить смену набора.</summary>
        private string RouteModSignature() => string.Join("|",
            _scheduleLoader.NpcModNames
                .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kvp => kvp.Key + "=" + kvp.Value)
                .Concat(Helper.ModRegistry.GetAll()
                    .OrderBy(mod => mod.Manifest.UniqueID, StringComparer.OrdinalIgnoreCase)
                    .Select(mod => mod.Manifest.UniqueID + "@" + mod.Manifest.Version))
                .Concat(FriendshipSignature())
                .Append("festivalRoutesGlobal=" + (_config.FestivalRoutesGlobal ? "1" : "0")));

        // Дружба меняет расписания внутри дня, поэтому кэш должен знать её состояние.
        private IEnumerable<string> FriendshipSignature()
        {
            if (Game1.player == null || _registry?.GameNpcs == null) yield break;

            foreach (string name in _registry.GameNpcs
                .Where(npc => !string.IsNullOrEmpty(npc?.Name))
                .Select(npc => npc.Name)
                .OrderBy(name => name, StringComparer.Ordinal))
                yield return name + "=" + Game1.player.getFriendshipHeartLevelForNPC(name);
        }

        /// <summary>Есть ли у NPC хотя бы один построенный маршрут.</summary>
        private bool HasAnyRoute(string npcName) => _pathStore.HasRoute(npcName);

        /// <summary>Ставит построение маршрутов в очередь: она разбирается по несколько миллисекунд за тик.</summary>
        private void StartRouteBuild(Action onCompleted, bool localFallback = false)
        {
            _localFallbackBuild = localFallback;
            _routeBuildOnCompleted = onCompleted;
            _broadcastAfterRoutePreload = onCompleted != null;
            _routeBuildQueue.Clear();
            _routeBuildPauseTicks = 0;
            _routeBuildRunning = true;
            _registry.BuildStatus.Begin();

            PrepareCustomSchedules();

            // Сменившиеся условия When: старые глобальные тайлы этих NPC больше не актуальны.
            foreach (string changed in _lastTransfer.ChangedNpcs)
            {
                _pathStore.RemoveGlobalPath(changed);
                _dayRoutesQueued.Remove(changed);
                _globalRoutesQueued.Remove(changed);
            }

            QueueRoutesForNeededNpcs();

            if (_routeBuildQueue.Count == 0) CompleteRouteBuild();
        }

        /// <summary>Готовит кастомные расписания и настройку фестивальных маршрутов под текущий день.</summary>
        private void PrepareCustomSchedules()
        {
            // Условия When проверяются под сегодняшний день: наборы расписаний меняются день ото дня.
            var today = ScheduleWhenContext.FromGame();
            _lastTransfer = _scheduleLoader.TransferToProcessor(today);
            _scheduleProcessor.ShowFestivalRoutesGlobally = _config.FestivalRoutesGlobal;
            _scheduleProcessor.KnownFestivalIds = ScheduleVariantResolver.GetKnownFestivalIds();
            _scheduleProcessor.SetAllCustomVariants(_scheduleLoader.GetAllVariants(today));
            _lastFestivalRoutesGlobal = _config.FestivalRoutesGlobal;
            _festivalRoutesRebuildPending = false;
        }

        /// <summary>Ставит в очередь маршруты только для NPC текущей локации, выбранных и требуемых режимом.</summary>
        private void QueueRoutesForNeededNpcs()
        {
            // В мультиплеере фарм-хэнд не перезаписывает авторитетные маршруты хоста вне fallback.
            if (_routeSync != null && _routeSync.ShouldSkipLocalBuild && !_localFallbackBuild) return;

            if (_registry.GameNpcs == null) return;

            // Мосты и двери могли измениться после постройки таблицы варпов.
            _locationMapper.RefreshIfChanged();
            _locationMapper.ClearReachabilityCache();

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
                    EnqueueRouteBuild(npc.Name, () => _scheduleProcessor.BuildDayRoutes(target));
                }

                // Глобальные маршруты нужны только рисуемым NPC: остальные — чистая потеря времени.
                if (!buildGlobal || !needDayRoute) continue;
                if (!_globalRoutesQueued.Add(npc.Name)) continue;

                (globalNames ??= new List<string>()).Add(npc.Name);
            }

            if (globalNames != null) QueueGlobalRoutes(globalNames);
        }

        /// <summary>Догружает маршруты после выбора NPC в пошаговом списке.</summary>
        private void RequestRoutesForStepNpc()
        {
            if (!_dayActive) return;

            QueueRoutesForNeededNpcs();
            if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;
        }

        /// <summary>Догружает дневные маршруты всех NPC в фоне: к включению «все локации» они уже готовы.</summary>
        private void QueueAllDayRoutes()
        {
            if (_routeSync != null && _routeSync.ShouldSkipLocalBuild && !_localFallbackBuild) return;

            if (!_dayActive || _registry.GameNpcs == null) return;

            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name == null) continue;
                if (!_registry.TotalNpcList.Contains(npc.Name)) continue;
                if (!_dayRoutesQueued.Add(npc.Name)) continue;

                NPC target = npc;
                EnqueueRouteBuild(npc.Name, () => _scheduleProcessor.BuildDayRoutes(target));
            }
        }

        /// <summary>Догружает глобальные маршруты всех NPC в фоне: режим «весь файл» открывается без ожидания.</summary>
        private void QueueAllGlobalRoutes()
        {
            if (_routeSync != null && _routeSync.ShouldSkipLocalBuild && !_localFallbackBuild) return;

            if (!_dayActive || _registry.GameNpcs == null) return;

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
            var allVariants = _scheduleLoader.GetAllVariants(ScheduleWhenContext.FromGame());
            bool hasFestival = ScheduleVariantResolver.HasFestivalToday();
            var knownFestivalIds = _scheduleProcessor.KnownFestivalIds;

            foreach (string name in names)
            {
                string npcName = name;

                // Запись за записью: кадр получает один ключ расписания, а не весь файл NPC.
                bool hasCustom = allVariants.TryGetValue(name, out var entries) && entries?.Count > 0;
                if (hasCustom)
                {
                    var allowedEntries = FestivalRouteRules.FilterVariants(
                        entries, _config.FestivalRoutesGlobal, hasFestival, knownFestivalIds);
                    for (int i = 0; i < allowedEntries.Count; i++)
                    {
                        string entryKey = allowedEntries[i].Key + "#" + i;
                        string entryRaw = allowedEntries[i].Raw;
                        EnqueueRouteBuild(npcName,
                            () => _scheduleProcessor.BuildGlobalRouteEntry(npcName, entryKey, entryRaw));
                    }
                }

                // Кастомные варианты дополняют rawData, а не заменяют его фестивальные ключи.
                bool hasRaw = _registry.FindNpc(name)?.getMasterScheduleRawData()?.Count > 0;
                if (hasCustom && !hasRaw) continue;

                var prepared = _scheduleProcessor.PrepareGlobalEntries(name);
                if (prepared == null) continue;

                foreach (var entry in prepared)
                {
                    string entryKey = entry.Key;
                    string entryRaw = entry.Value;
                    EnqueueRouteBuild(npcName,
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
                if (!NpcRegistry.IsVillager(npc)) continue;

                if (!string.IsNullOrWhiteSpace(npc.Name)
                    && _registry.TotalNpcList.Add(npc.Name))
                    _registry.NotifyTotalNpcListChanged();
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
                RouteBuildTask task = _routeBuildQueue.Dequeue();
                var item = Stopwatch.StartNew();
                try
                {
                    task.Work();
                    _registry.BuildStatus.Complete(task.NpcName, HasAnyRoute(task.NpcName));
                }
                catch (Exception ex)
                {
                    // Неудачный маршрут должен попробовать снова, а не считаться готовым.
                    _dayRoutesQueued.Remove(task.NpcName);
                    _globalRoutesQueued.Remove(task.NpcName);
                    _registry.BuildStatus.Fail(task.NpcName, ex.Message);
                    Monitor.Log($"Ошибка построения маршрута: {ex.Message}", LogLevel.Warn);
                }

                if (item.Elapsed.TotalMilliseconds > slowestMs)
                    slowestMs = item.Elapsed.TotalMilliseconds;

                if (slice.Elapsed.TotalMilliseconds >= RouteBuildBudgetMs) break;
            }

#if DEBUG
            _perfBuildMs += slice.Elapsed.TotalMilliseconds;
            _perfBuildCount++;
            if (slowestMs > _perfBuildMaxItemMs) _perfBuildMaxItemMs = slowestMs;
#endif

            if (slowestMs > RouteBuildHitchMs)
                _routeBuildPauseTicks = 2;

            if (_routeBuildQueue.Count > 0) return;

            CompleteRouteBuild();
        }

        /// <summary>Ручная пересборка: снимает отметки дня и старые маршруты, иначе NPC не встанут в очередь.</summary>
        private void RebuildAllRoutes() => RebuildRoutes(enableDisplay: true);

        /// <summary>Пересборка после смены настройки: не включает отображение маршрутов сама.</summary>
        private void RebuildFestivalRoutes() => RebuildRoutes(enableDisplay: false);

        private void RebuildRoutes(bool enableDisplay)
        {
            _routeBuildQueue.Clear();
            _routeBuildRunning = false;
            _routeBuildOnCompleted = null;
            _routeBuildPauseTicks = 0;
            _broadcastAfterRoutePreload = false;
            _routeCacheSaved = false;

            RouteRebuildPlan.Reset(_dayRoutesQueued, _globalRoutesQueued, _pathStore,
                _registry.BuildStatus);
            _tileRenderer.Clear();

            if (enableDisplay) _state.EnableDisplay = true;
            StartRouteBuild(() => _routeSync?.BroadcastDayRoutes());
        }

        /// <summary>Останавливает локальное построение, когда пришёл авторитетный снапшот хоста.</summary>
        private void CancelLocalRouteBuild()
        {
            _localFallbackBuild = false;
            _routeBuildQueue.Clear();
            _dayRoutesQueued.Clear();
            _globalRoutesQueued.Clear();
            _routeBuildRunning = false;
            _routeBuildOnCompleted = null;
            _routeBuildPauseTicks = 0;
            _broadcastAfterRoutePreload = false;
            _registry.BuildStatus.Clear();
        }

        /// <summary>Завершает построение дня: обновляет источники и сообщает хосту о готовности снапшота.</summary>
        private void CompleteRouteBuild()
        {
            _routeBuildRunning = false;
            _registry.BuildStatus.Finish();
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

            if (_routeBuildQueue.Count > 0)
            {
                _routeBuildRunning = true;
                return;
            }

            // Кэш сохраняется только после дневных и глобальных маршрутов: иначе он неполный.
            if (!Context.IsMultiplayer && _config.EnableRouteCache && _routeCache != null
                && !_routeCacheSaved)
            {
                _routeCacheSaved = true;
                _routeCache.Save(ScheduleWhenContext.FromGame(), RouteModSignature(),
                    RouteSnapshot.Capture(_pathStore, _registry));
            }

            // После полной предзагрузки отправляем глобальные пути и метаданные ещё раз.
            if (_broadcastAfterRoutePreload)
            {
                _broadcastAfterRoutePreload = false;
                _routeSync.BroadcastDayRoutes(includeGlobalPaths: true);
            }
        }

#if DEBUG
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
#endif
    }
}
