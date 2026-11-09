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
    /// <summary>События SMAPI: смена дня, сохранение, ввод, отрисовка мира и варп.</summary>
    public partial class ModEntry : Mod
    {
        private void OnGameLaunched(object sender, GameLaunchedEventArgs e)
        {
            // Рендереры экрана создаются лениво: GraphicsDevice гарантированно готов к первому кадру.
            _ = _state;

            // Синхронизация маршрутов в мультиплеере: хост рассылает снапшот дня, фарм-хэнды применяют его вместо локального построения.
            _routeSync = new RouteSync(
                Monitor, Helper, ModManifest.UniqueID,
                _pathStore, _registry,
                RefreshAllScreens,
                PopulateModSources);

            // Подписки на события, требующие инициализированного рендерера
            Helper.Events.Input.ButtonPressed += OnButtonPressed;
            Helper.Events.Input.MouseWheelScrolled += OnMouseWheelScrolled;
            Helper.Events.Display.RenderedWorld += OnRenderedWorld;
            Helper.Events.Player.Warped += OnPlayerWarped;
            Helper.Events.Multiplayer.ModMessageReceived += OnModMessageReceived;
            Helper.Events.Multiplayer.PeerConnected += OnPeerConnected;
        }

        private void OnDayStarted(object sender, DayStartedEventArgs e)
        {
            if (!Context.IsWorldReady) return;

            // Мир и маршруты общие: строим их один раз, на первом экране.
            if (Context.ScreenId != 0)
            {
                ResetScreenState(_state);
                return;
            }

            ClearDay();
            _dayActive = true;

            if (!_state.LocationSet)
            {
                _locationMapper.BuildFromGame();
                _state.LocationSet = true;
            }

            // Собираем GameNpcs из всех локаций
            _registry.RefreshGameNpcs();

            // Список NPC для вкладки заполняем без pathfind — маршруты строятся позже и по требованию.
            SeedTrackedNpcList();

            // Маршруты авторитетны у хоста: фарм-хэнды получают готовый снапшот
            if (_routeSync.ShouldSkipLocalBuild)
            {
                // Фолбэк: локальное построение с тем же refresh-танцем, что и ApplySnapshot.
                _routeSync.WaitForHostRoutes(() => StartRouteBuild(null));
            }
            else
            {
                StartRouteBuild(() => _routeSync.BroadcastDayRoutes());
            }
        }

        private void OnDayEnding(object sender, DayEndingEventArgs e)
        {
            if (Context.ScreenId != 0) return;

            _dayActive = false;
            _routeSync.OnDayEnding();
        }

        /// <summary>Сброс данных, построенных «раз за сессию», при загрузке сохранения.</summary>
        private void OnSaveLoaded(object sender, SaveLoadedEventArgs e)
        {
            if (Context.ScreenId != 0) return;

            _dayRoutesQueued.Clear();
            _globalRoutesQueued.Clear();
            _dayActive = false;
            _state.LocationSet = false;

            _routeSync?.OnDayEnding();
            _pathStore.ClearAll();
            _registry.ClearDay();

            // Кеши тайлов и флаги дня у каждого экрана свои.
            foreach (var pair in _runtimes.GetActiveValues())
            {
                var runtime = pair.Value;
                if (runtime == null) continue;

                runtime.Tiles.Clear();
                runtime.Tiles.NpcPositionColors.Clear();
                ResetScreenState(runtime.State);
            }
        }

        /// <summary>Receives the complete route snapshot sent by the host.</summary>
        private void OnModMessageReceived(object sender, ModMessageReceivedEventArgs e)
            => _routeSync.HandleModMessageReceived(e);

        /// <summary>Sends the current full route snapshot to a player joining mid-day.</summary>
        private void OnPeerConnected(object sender, PeerConnectedEventArgs e)
        {
            if (Context.IsMainPlayer && _dayActive)
                _routeSync.SendSnapshotToPeer(e.Peer.PlayerID);
        }

        /// <summary>Колесо над плашкой тултипа листает список NPC; в остальных случаях жест остаётся игре.</summary>
        private void OnMouseWheelScrolled(object sender, MouseWheelScrolledEventArgs e)
        {
            if (!Context.IsWorldReady || Game1.activeClickableMenu != null) return;

            _tooltipRenderer.HandleWheel((int)e.Position.ScreenPixels.X, (int)e.Position.ScreenPixels.Y, e.Delta);
        }

        private void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (!Context.IsWorldReady) return;

            // Dev-меню не зависит от состояния трекера и открытого меню.
            HandleDevKey(e.Button);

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

            if (Game1.activeClickableMenu != null || !Context.IsPlayerFree) return;

            if (e.Button == _config.MenuKey)
            {
                OpenMenu();
            }
            else if (e.Button == _config.DebugKey)
            {
                LogCurrentLocationWarps();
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
                        showLocationCard: _config.ShowMapPreview);

                    Helper.Input.Suppress(e.Button);
                    Game1.playSound("smallSelect");
                }
            }
        }

        private void OnRenderedWorld(object sender, RenderedWorldEventArgs e)
        {
            if (!_state.EnableDisplay)
            {
                DrawDevOverlay(e.SpriteBatch);
                return;
            }

            try
            {
                long perfStart = _config.PerfDiagnostics ? Stopwatch.GetTimestamp() : 0;

                var batch = e.SpriteBatch;
                var camera = new Vector2(Game1.viewport.X, Game1.viewport.Y);

                _tracker.DrawPaths(batch, camera);

                if (_state.DisplayGrid)
                    _tileRenderer.DrawGrid(batch, camera);

                // Тултип — только в мире: поверх открытого меню его быть не должно.
                if (Game1.activeClickableMenu == null)
                    _tooltipRenderer.Draw(batch);

                DrawDevOverlay(batch);

                if (perfStart != 0)
                {
                    double ms = (Stopwatch.GetTimestamp() - perfStart) * 1000.0 / Stopwatch.Frequency;
                    _perfDrawMs += ms;
                    if (ms > _perfDrawMaxMs) _perfDrawMaxMs = ms;
                    _perfDrawFrames++;
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ошибка в OnRenderedWorld: {ex.Message}\n{ex.StackTrace}", LogLevel.Error);
            }
        }

        private void OnPlayerWarped(object sender, WarpedEventArgs e)
        {
            var location = Game1.player.currentLocation;
            if (location == null || location.Name == _state.PreviousLocationName) return;

            _tileRenderer.Clear();
            _state.PreviousLocationName = location.Name;
            _state.SwitchGetNpcPath = true;
            _state.NpcCount = location.characters.Count();
            _tracker.InvalidateNpcCache();
            RefreshCurrentNpcList(_state);

            // Маршруты строятся по требованию: достраиваем NPC новой локации.
            QueueRoutesForNeededNpcs();
            if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;
        }
    }
}
