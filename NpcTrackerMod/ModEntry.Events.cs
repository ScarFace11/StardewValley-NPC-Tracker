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
using StardewValley.Mods;

namespace NpcTrackerMod
{
    /// <summary>События SMAPI: смена дня, сохранение, ввод, отрисовка мира и варп.</summary>
    public partial class ModEntry : Mod
    {
        private void OnGameLaunched(object sender, GameLaunchedEventArgs e)
        {
            // Рендереры экрана создаются лениво: GraphicsDevice гарантированно готов к первому кадру.
            _ = _state;

            // Синхронизация маршрутов в мультиплеере: хост рассылает снапшот дня, фарм-хэнды применяют его вместо локального построения.
            _routeSync = new RouteSync(
                Monitor, Helper, ModManifest.UniqueID, ModManifest.Version.ToString(),
                _pathStore, _registry,
                RefreshAllScreens,
                PopulateModSources,
                CancelLocalRouteBuild,
                SanitizeIncomingSnapshot);

            // Подписки на события, требующие инициализированного рендерера
            Helper.Events.Input.ButtonPressed += OnButtonPressed;
            Helper.Events.Input.MouseWheelScrolled += OnMouseWheelScrolled;
            Helper.Events.Display.RenderedStep += OnRenderedStep;
            Helper.Events.Display.RenderedWorld += OnRenderedWorld;
            Helper.Events.Display.RenderedHud += OnRenderedHud;
            Helper.Events.Display.RenderedActiveMenu += OnRenderedActiveMenu;
            Helper.Events.Player.Warped += OnPlayerWarped;
            Helper.Events.Multiplayer.ModMessageReceived += OnModMessageReceived;
            Helper.Events.Multiplayer.PeerConnected += OnPeerConnected;
        }

        private void OnDayStarted(object sender, DayStartedEventArgs e)
        {
            if (!Context.IsWorldReady) return;

            _departureAlertsShown.Clear();
            _alertClock.Reset();
            _hudNotice.Clear();
            // Ночь меняет стадию деревьев и дни стройки: превью карты пересобирается.
            LocationMapPreview.MarkChanged();
            _state.QuietToday = false;

            // Мир и маршруты общие: строим их один раз, на первом экране.
            if (Context.ScreenId != 0)
            {
                ResetScreenState(_state);
                return;
            }

            ClearDay();
            _dayActive = true;
            _clockSampleValid = false;
            _observedGameMinuteMs = NpcTravelTime.RealMillisecondsPerGameMinute;
            _state.RealMillisecondsPerGameMinute = _observedGameMinuteMs;

            if (!_state.LocationSet)
            {
                _locationMapper.BuildFromGame();
                _state.LocationSet = true;
            }
            else
            {
                _locationMapper.RefreshIfChanged();
            }

            // Собираем GameNpcs из всех локаций
            _registry.RefreshGameNpcs();

            // Список NPC для вкладки заполняем без pathfind — маршруты строятся позже и по требованию.
            SeedTrackedNpcList();

            // Маршруты авторитетны у хоста: фарм-хэнды получают готовый снапшот
            if (_routeSync.ShouldSkipLocalBuild)
            {
                // Фолбэк: локальное построение с тем же refresh-танцем, что и ApplySnapshot.
                _routeSync.WaitForHostRoutes(() => StartRouteBuild(null, localFallback: true));
            }
            else if (!Context.IsMultiplayer && TryApplyRouteCache())
            {
                PrepareCustomSchedules();
                _registry.BuildStatus.Begin();
                _registry.BuildStatus.Finish();
                PopulateModSources();
                // Неполный кэш достраивается, а не считается готовым на весь день.
                QueueRoutesForNeededNpcs();
                QueueAllDayRoutes();
                QueueAllGlobalRoutes();
                if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;
                RefreshAllScreens();
            }
            else
            {
                StartRouteBuild(() => _routeSync.BroadcastDayRoutes());
            }
        }

        /// <summary>Выход в главное меню: мир уже выгружен, поэтому дневные данные и очереди не должны пережить его.</summary>
        private void OnReturnedToTitle(object sender, ReturnedToTitleEventArgs e)
        {
            _dayActive = false;
            _state.NpcCount = 0;
            _state.NpcRosterHash = 0;
            _routeBuildQueue.Clear();
            _dayRoutesQueued.Clear();
            _globalRoutesQueued.Clear();
            _localFallbackBuild = false;
            _routeBuildRunning = false;
            _routeBuildOnCompleted = null;
            _routeBuildPauseTicks = 0;
            _broadcastAfterRoutePreload = false;
            _routeCacheSaved = false;
            _lastTransfer = null;
            _festivalRoutesRebuildPending = false;
            _registry.BuildStatus.Clear();
            _routeSync?.OnDayEnding();
            _pathStore.ClearAll();
            _registry.ClearDay();
            _alertClock.Reset();
            _hudNotice.Clear();
            LocationMapPreview.ClearCache();
            LocationTravel.ClearCache();

            // Мир выгружен: патч карты не должен переживать возврат в меню.
            var harmony = _harmony;
            _harmony = null;
            try { harmony?.UnpatchAll(ModManifest.UniqueID); }
            catch (Exception ex) { Monitor.Log($"Не удалось снять Harmony-патч карты: {ex.Message}", LogLevel.Warn); }
        }

        private void OnDayEnding(object sender, DayEndingEventArgs e)
        {
            if (Context.ScreenId != 0) return;

            _dayActive = false;

            // Задачи текущего дня не должны доживать до следующего; глобальные пути остаются до загрузки сохранения.
            _routeBuildQueue.Clear();
            _dayRoutesQueued.Clear();
            _localFallbackBuild = false;
            _routeBuildRunning = false;
            _routeBuildOnCompleted = null;
            _routeBuildPauseTicks = 0;
            _broadcastAfterRoutePreload = false;
            _lastTransfer = null;
            _festivalRoutesRebuildPending = false;
            _registry.BuildStatus.Clear();

            _routeSync.OnDayEnding();
        }

        /// <summary>Имена NPC, которые есть в мире сейчас: по ним чистится кэш маршрутов.</summary>
        private HashSet<string> KnownNpcNames()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_registry.GameNpcs == null) return names;

            foreach (var npc in _registry.GameNpcs)
            {
                if (!string.IsNullOrEmpty(npc?.Name)) names.Add(npc.Name);
            }

            return names;
        }

        /// <summary>Имена локаций, которые есть в мире сейчас: по ним чистится кэш маршрутов.</summary>
        private HashSet<string> KnownLocationNames()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Game1.locations == null) return names;

            foreach (var location in Game1.locations)
            {
                if (location != null && !string.IsNullOrEmpty(location.Name)) names.Add(location.Name);
            }

            return names;
        }

        // Снимок хоста мог собраться с другим набором модов: чужие NPC и локации отбрасываются до применения.
        private void SanitizeIncomingSnapshot(RouteSnapshot snapshot)
        {
            var known = KnownNpcNames();
            if (known.Count > 0) snapshot.Sanitize(known, KnownLocationNames());
        }

        private bool TryApplyRouteCache()
        {
            if (!_config.EnableRouteCache || _routeCache == null) return false;

            if (!_routeCache.TryLoad(ScheduleWhenContext.FromGame(), RouteModSignature(), out var snapshot))
                return false;

            try
            {
                // NPC и локация, снятые другим модом, не должны тянуть строку и маршрут из кэша прошлой сборки.
                var known = KnownNpcNames();
                var knownLocations = KnownLocationNames();
                if (known.Count > 0) snapshot.Sanitize(known, knownLocations);

                snapshot.ApplyTo(_pathStore, _registry);
                // Отмечаем только то, что реально пришло в снимке: остальное достроится.
                foreach (string name in _registry.TotalNpcList)
                {
                    if (_pathStore.HasDayRoute(name))
                        _dayRoutesQueued.Add(name);
                    if (_pathStore.HasGlobalRoute(name))
                        _globalRoutesQueued.Add(name);
                }

                Monitor.Log("Маршруты загружены из кэша.", LogLevel.Trace);
                return true;
            }
            catch (Exception ex)
            {
                Monitor.Log($"Кэш маршрутов не применён: {ex.Message}", LogLevel.Trace);
                return false;
            }
        }

        /// <summary>Сброс данных, построенных «раз за сессию», при загрузке сохранения.</summary>
        private void OnSaveLoaded(object sender, SaveLoadedEventArgs e)
        {
            _departureAlertsShown.Clear();
            _alertClock.Reset();
            _hudNotice.Clear();
            // Новое сохранение не должно взять карту прошлого, даже если сезон и локация совпали.
            LocationMapPreview.ClearCache();
            EnsureMapPatch();

            // Кеши тайлов и выбор NPC у каждого экрана свои: сбрасываем их до общей проверки экрана.
            foreach (var pair in _runtimes.GetActiveValues())
            {
                var runtime = pair.Value;
                if (runtime == null) continue;

                runtime.Tiles.Clear();
                ResetScreenStateForSave(runtime.State);
            }

            if (Context.ScreenId != 0) return;

            _dayRoutesQueued.Clear();
            _globalRoutesQueued.Clear();
            _state.NpcCount = 0;
            _state.NpcRosterHash = 0;
            _routeCacheSaved = false;
            _dayActive = false;
            _clockSampleValid = false;
            _observedGameMinuteMs = NpcTravelTime.RealMillisecondsPerGameMinute;
            _state.RealMillisecondsPerGameMinute = _observedGameMinuteMs;
            _state.LocationSet = false;

            // Задачи старого сохранения не должны переживать загрузку нового.
            _routeBuildQueue.Clear();
            _routeBuildRunning = false;
            _localFallbackBuild = false;
            _routeBuildOnCompleted = null;
            _routeBuildPauseTicks = 0;
            _broadcastAfterRoutePreload = false;
            _lastTransfer = null;

            _routeSync?.OnDayEnding();
            _pathStore.ClearAll();
            _registry.ClearDay();
            PortraitDraw.ClearCache();
            LocationTravel.ClearCache();
        }

        // Карта локации изменилась: предмет, дерево или здание добавили, убрали или сдвинули.
        private void OnObjectListChanged(object sender, ObjectListChangedEventArgs e) =>
            LocationMapPreview.MarkChanged();

        private void OnTerrainFeatureListChanged(object sender, TerrainFeatureListChangedEventArgs e) =>
            LocationMapPreview.MarkChanged();

        private void OnBuildingListChanged(object sender, BuildingListChangedEventArgs e) =>
            LocationMapPreview.MarkChanged();

        /// <summary>Receives the complete route snapshot sent by the host.</summary>
        private void OnModMessageReceived(object sender, ModMessageReceivedEventArgs e)
            => _routeSync?.HandleModMessageReceived(e);

        /// <summary>Sends the current full route snapshot to a player joining mid-day.</summary>
        private void OnPeerConnected(object sender, PeerConnectedEventArgs e)
        {
            if (Context.IsMainPlayer && _dayActive)
                _routeSync.SendSnapshotToPeer(e.Peer.PlayerID);
        }

        /// <summary>Колесо над легендой карты или плашкой тултипа листает список; иначе жест остаётся игре.</summary>
        private void OnMouseWheelScrolled(object sender, MouseWheelScrolledEventArgs e)
        {
            if (!Context.IsWorldReady) return;
            if (TryScrollMapPanel(e)) return;
            if (Game1.activeClickableMenu != null) return;

            _tooltipRenderer.HandleWheel((int)e.Position.ScreenPixels.X, (int)e.Position.ScreenPixels.Y, e.Delta);
        }

        /// <summary>Клики остаются карте: ими игрок убирает фокус с поиска или выбирает NPC.</summary>
        private static bool IsMouseButton(SButton button) =>
            button == SButton.MouseLeft || button == SButton.MouseRight
            || button == SButton.MouseMiddle || button == SButton.MouseX1
            || button == SButton.MouseX2;

        private void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (!Context.IsWorldReady) return;

            // Первый Escape снимает фокус с поиска на карте, а не закрывает GameMenu.
            if (e.Button == SButton.Escape && _mapPanelSearchFocused)
            {
                _mapPanelSearchFocused = false;
                Helper.Input.Suppress(e.Button);
                return;
            }

            // Пока поиск на карте в фокусе, буквы не должны открывать меню, инвентарь и dev-меню.
            if (_mapPanelSearchFocused && GetVisibleMapPage() != null && !IsMouseButton(e.Button))
            {
                Helper.Input.Suppress(e.Button);
                return;
            }

            // Dev-меню не зависит от состояния трекера и открытого меню.
            HandleDevKey(e.Button);

            // Клавиша открытия трекера закрывает уже открытое меню, если не идёт ввод.
            if (Game1.activeClickableMenu is TrackingMenu openMenu
                && e.Button == _config.MenuKey
                && !openMenu.IsSearchFocused
                && !openMenu.IsRebinding)
            {
                openMenu.exitThisMenu();
                Helper.Input.Suppress(e.Button);
                return;
            }

            // Пока поиск NPC в фокусе — подавляем только игровые горячие клавиши, но не системные (Escape) и не клики мыши
            if (Game1.activeClickableMenu is TrackingMenu tm && tm.IsSearchFocused)
            {
                // Пропускаем системные кнопки и мышь
                if (e.Button == SButton.Escape ||
                    e.Button == SButton.MouseLeft ||
                    e.Button == SButton.MouseRight ||
                    e.Button == SButton.Enter ||
                    e.Button == SButton.Back )
                {
                    return;
                }

                // Подавляем только буквенно-цифровые и специальные клавиши, которые могут открыть чат, инвентарь и т.д.
                Helper.Input.Suppress(e.Button);
                return;
            }

            // Клик по маршруту на карте обрабатывает мод; остальные клики остаются ванильной карте.
            if (TryHandleMapSelection(e.Button)) return;

            if (Game1.activeClickableMenu != null || !Context.IsPlayerFree) return;

            if (e.Button == _config.MenuKey)
            {
                OpenMenu();
            }
            #if DEV_BUILD
            else if (e.Button == _config.DebugKey)
            {
                _debugWarpGraph = !_debugWarpGraph;
                _debugWarpGraphRouteOnly = false;
                LogCurrentLocationWarps();
            }
            #endif
            #if DEV_BUILD
            // Отдельная клавиша в debug-режиме: все варпы / только варпы текущего маршрута.
            else if (_debugWarpGraph && e.Button == SButton.LeftShift)
            {
                _debugWarpGraphRouteOnly = !_debugWarpGraphRouteOnly;
                Game1.addHUDMessage(new HUDMessage(
                    LocalizationHelper.Get(Helper.Translation,
                        _debugWarpGraphRouteOnly ? "debug.routeOnly.on" : "debug.routeOnly.off"), 2));
            }
            #endif
            // NPC под курсором важнее тайла: инспектор открывает его карточку, а не всех владельцев клетки.
            else if (e.Button == _config.SelectNpcKey && _state.EnableDisplay
                && NpcUnderCursor() is NPC hoveredNpc)
            {
                OpenInspectorForNpc(hoveredNpc.Name, reopenMenu: false);
                Helper.Input.Suppress(e.Button);
            }
            // Клик по тайлу маршрута — открыть инспектор тайла
            else if (e.Button == _config.SelectNpcKey && _state.EnableDisplay)
            {
                int tx = (int)((Game1.viewport.X + Game1.getMouseX()) / Game1.tileSize);
                int ty = (int)((Game1.viewport.Y + Game1.getMouseY()) / Game1.tileSize);
                var tile = new Point(tx, ty);

                if (_tileRenderer.TileOwners.TryGetValue(tile, out var owners) && owners.Count > 0)
                {
                    Game1.activeClickableMenu = new TileInspectMenu(
                        Monitor, _state, _registry,
                        tile, owners, _registry.GameNpcs, Helper.Translation,
                        ToggleNpc,
                        locationName: Game1.currentLocation?.Name,
                        onOpenInMenu: OpenInspectorNpcInMenu,
                        onOpenSteps: OpenInspectorNpcInSteps,
                        useGameFaces: _config.ShowGameFaces,
                        refreshOwners: GetTileOwners,
                        routeColor: _config.RouteColor,
                        pinnedNpc: PinOwnerFor(owners),
                        config: _config,
                        saveConfig: () => Helper.WriteConfig(_config),
                        onRouteStyleChanged: () =>
                        {
                            // Цвет и скрытие видны сразу: старые клетки без очистки не перекрасятся.
                            _tileRenderer.Clear();
                            _state.SwitchGetNpcPath = true;
                        },
                        onResetSelection: ResetNpcSelection);

                    Helper.Input.Suppress(e.Button);
                    Game1.playSound("smallSelect");
                }
            }
            // ЛКМ по видимому маршруту выделяет всех NPC, проходящих через этот тайл.
            else if (e.Button == SButton.MouseLeft && _state.EnableDisplay)
            {
                int tx = (int)((Game1.viewport.X + Game1.getMouseX()) / Game1.tileSize);
                int ty = (int)((Game1.viewport.Y + Game1.getMouseY()) / Game1.tileSize);
                var tile = new Point(tx, ty);

                if (_tileRenderer.TileOwners.TryGetValue(tile, out var owners) && owners.Count > 0)
                {
                    SelectNpcsOnTile(tile);
                    Helper.Input.Suppress(e.Button);
                    Game1.playSound("smallSelect");
                }
            }
        }

        // Клик по тайлу: карточка жителя, по чьему маршруту открыли инспектор, не исчезает после снятия выбора.
        private string PinOwnerFor(List<(string NpcName, string TimeInfo)> owners)
        {
            if (owners == null || owners.Count == 0) return null;

            if (_state.RouteStepMode && !string.IsNullOrEmpty(_state.StepNpcName)
                && owners.Exists(o => o.NpcName == _state.StepNpcName))
                return _state.StepNpcName;

            // На клетке один житель: его карточка тоже не должна зависеть от выбора.
            return owners.Count == 1 ? owners[0].NpcName : null;
        }

        // Курсор в мировых координатах против рамки NPC; нужен модулю раньше тайла.
        private static NPC NpcUnderCursor()
        {
            var characters = Game1.currentLocation?.characters;
            if (characters == null) return null;

            int x = Game1.viewport.X + Game1.getMouseX();
            int y = Game1.viewport.Y + Game1.getMouseY();
            foreach (NPC npc in characters)
            {
                if (npc != null && npc.GetBoundingBox().Contains(x, y)) return npc;
            }

            return null;
        }

        // Фон мира уже нарисован, сортированные NPC — ещё нет: клетки лягут как плитка пола.
        private void OnRenderedStep(object sender, RenderedStepEventArgs e)
        {
            if (e.Step != RenderSteps.World_Background) return;
            if (!_state.EnableDisplay || _config.DrawRoutesOnTop) return;

            try
            {
                var camera = new Vector2(Game1.viewport.X, Game1.viewport.Y);
                _tracker.PreparePaths();
                _tracker.DrawTiles(e.SpriteBatch, camera);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ошибка отрисовки маршрутов под миром: {ex.Message}\n{ex.StackTrace}", LogLevel.Error);
            }
        }

        private void OnRenderedHud(object sender, RenderedHudEventArgs e)
        {
            if (!Context.IsWorldReady || !Context.IsPlayerFree) return;
            if (Game1.activeClickableMenu != null || Game1.CurrentEvent != null) return;

            try
            {
                _npcCompass.Draw(e.SpriteBatch);
                _hudNotice.Draw(e.SpriteBatch);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ошибка отрисовки компаса NPC: {ex.Message}", LogLevel.Error);
            }
        }

        private void OnRenderedWorld(object sender, RenderedWorldEventArgs e)
        {
            if (!_state.EnableDisplay)
            {
                DrawDevOverlay(e.SpriteBatch);
                DrawWarpGraph(e.SpriteBatch);
                return;
            }

            try
            {
#if DEBUG
                long perfStart = _config.PerfDiagnostics ? Stopwatch.GetTimestamp() : 0;
#endif

                var batch = e.SpriteBatch;
                var camera = new Vector2(Game1.viewport.X, Game1.viewport.Y);

                if (_config.DrawRoutesOnTop)
                    _tracker.DrawPaths(batch, camera);

                if (_state.DisplayGrid)
                    _tileRenderer.DrawGrid(batch, camera);

                // Тултип — только в мире: поверх открытого меню его быть не должно.
                if (Game1.activeClickableMenu == null)
                    _tooltipRenderer.Draw(batch);

                DrawDevOverlay(batch);
                DrawWarpGraph(batch);

#if DEBUG
                if (perfStart != 0)
                {
                    double ms = (Stopwatch.GetTimestamp() - perfStart) * 1000.0 / Stopwatch.Frequency;
                    _perfDrawMs += ms;
                    if (ms > _perfDrawMaxMs) _perfDrawMaxMs = ms;
                    _perfDrawFrames++;
                }
#endif
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ошибка отрисовки маршрутов в мире: {ex.Message}\n{ex.StackTrace}", LogLevel.Error);
            }
        }

        private void OnPlayerWarped(object sender, WarpedEventArgs e)
        {
            if (!Context.IsWorldReady) return;

            var location = Game1.player?.currentLocation;
            if (location == null || location.Name == _state.PreviousLocationName) return;

            _tileRenderer.Clear();
            _state.PreviousLocationName = location.Name;
            _state.SwitchGetNpcPath = true;
            _state.NpcCount = location.characters?.Count ?? 0;
            _state.NpcRosterHash = 0;
            _tracker.InvalidateNpcCache();
            RefreshCurrentNpcList(_state);

            // Маршруты строятся по требованию: достраиваем NPC новой локации.
            QueueRoutesForNeededNpcs();
            if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;
        }
    }
}
