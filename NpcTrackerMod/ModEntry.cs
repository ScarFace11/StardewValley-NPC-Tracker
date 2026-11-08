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
    /// <summary>Точка входа мода. Создаёт все сервисы, подписывается на события SMAPI. Не хранит публичного состояния — всё через ModState.</summary>
    public class ModEntry : Mod
    {
        // ── Сервисы, общие для всех экранов ──────────────────────────────────────
        private NpcPathStore _pathStore;
        private LocationMapper _locationMapper;
        private NpcRegistry _registry;
        private ScheduleProcessor _scheduleProcessor;
        private CustomScheduleLoader _scheduleLoader;
        private ModConfig _config;

        // ── Экранные сервисы: в сплитскрине у каждого игрока свои ─────────────────
        private sealed class ScreenRuntime
        {
            public ModState State;
            public TileRenderer Tiles;
            public RouteRenderer Routes;
            public TooltipRenderer Tooltip;
            public NpcTracker Tracker;
        }

        private readonly PerScreen<ScreenRuntime> _runtimes = new PerScreen<ScreenRuntime>();

        private ScreenRuntime Runtime
        {
            get
            {
                var runtime = _runtimes.Value;
                if (runtime != null) return runtime;

                var state  = new ModState();
                var tiles  = new TileRenderer(Game1.graphics.GraphicsDevice);
                var routes = new RouteRenderer(Monitor, state, _pathStore, tiles, _config, Helper.Translation);

                runtime = new ScreenRuntime
                {
                    State   = state,
                    Tiles   = tiles,
                    Routes  = routes,
                    Tooltip = new TooltipRenderer(tiles, _registry, _config, Helper.Translation, Monitor),
                    Tracker = new NpcTracker(state, _registry, routes, tiles)
                };

                _runtimes.Value = runtime;
                return runtime;
            }
        }

        private ModState _state => Runtime.State;
        private TileRenderer _tileRenderer => Runtime.Tiles;
        private RouteRenderer _routeRenderer => Runtime.Routes;
        private TooltipRenderer _tooltipRenderer => Runtime.Tooltip;
        private NpcTracker _tracker => Runtime.Tracker;

        // ── Служебное состояние ───────────────────────────────────────────────────
        private bool _dayActive;
        private RouteSync _routeSync;

        // Отложенное построение маршрутов: небольшой бюджет на тик вместо длинного прохода на DayStarted.
        private const double RouteBuildBudgetMs = 2.0;
        private const double RouteBuildHitchMs  = 8.0;
        private readonly Queue<Action> _routeBuildQueue = new Queue<Action>();
        private bool   _routeBuildRunning;
        private Action _routeBuildOnCompleted;
        private int    _routeBuildPauseTicks;

        // Построенные сегодня маршруты: считаем только для нужных локаций, остальное — по требованию.
        private readonly HashSet<string> _dayRoutesQueued = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _globalRoutesQueued = new HashSet<string>(StringComparer.Ordinal);
        private ScheduleTransferResult _lastTransfer;

        // Замеры для диагностики лагов (включаются флагом PerfDiagnostics в config.json).
        private double _perfDrawMs;
        private double _perfDrawMaxMs;
        private int    _perfDrawFrames;
        private double _perfBuildMs;
        private int    _perfBuildCount;
        private double _perfBuildMaxItemMs;

        // ── Entry ─────────────────────────────────────────────────────────────────

        public override void Entry(IModHelper helper)
        {
            _config = helper.ReadConfig<ModConfig>();
            LogSettings.Verbose = _config.PerfDiagnostics;

            // Core
            _pathStore = new NpcPathStore(Monitor);

            // Scheduling
            _locationMapper = new LocationMapper(Monitor);
            _registry = new NpcRegistry(Monitor, _pathStore);
            _scheduleProcessor = new ScheduleProcessor(Monitor, _pathStore, _registry, _locationMapper);
            _scheduleLoader = new CustomScheduleLoader(Monitor, helper, _scheduleProcessor, _registry);

            // Подписки на события, не требующие графики
            helper.Events.GameLoop.GameLaunched += OnGameLaunched;
            helper.Events.GameLoop.DayStarted += OnDayStarted;
            helper.Events.GameLoop.DayEnding += OnDayEnding;
            helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
            helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;

            // Загружаем JSON-расписания модов заранее, чтобы они были готовы к DayStarted
            _scheduleLoader.LoadAll();
        }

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
            Helper.Events.Display.RenderedWorld += OnRenderedWorld;
            Helper.Events.Player.Warped += OnPlayerWarped;
            Helper.Events.Multiplayer.ModMessageReceived += OnModMessageReceived;
            Helper.Events.Multiplayer.PeerConnected += OnPeerConnected;
        }

        // ── SMAPI Events ──────────────────────────────────────────────────────────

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

        private void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (!Context.IsWorldReady) return;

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
                        onShowOnMap: CenterOnTile);

                    Helper.Input.Suppress(e.Button);
                    Game1.playSound("smallSelect");
                }
            }
        }

        /// <summary>Центрирует камеру на тайле (кнопка «На карте» в инспекторе).</summary>
        private void CenterOnTile(Point tile)
        {
            try
            {
                int dx = tile.X * Game1.tileSize + Game1.tileSize / 2
                         - Game1.viewport.Width / 2 - Game1.viewport.X;
                int dy = tile.Y * Game1.tileSize + Game1.tileSize / 2
                         - Game1.viewport.Height / 2 - Game1.viewport.Y;

                Game1.panScreen(dx, dy);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Не удалось показать тайл на карте: {ex.Message}", LogLevel.Warn);
            }
        }

        private void OnRenderedWorld(object sender, RenderedWorldEventArgs e)
        {
            if (!_state.EnableDisplay) return;

            try
            {
                long perfStart = _config.PerfDiagnostics ? Stopwatch.GetTimestamp() : 0;

                var batch = e.SpriteBatch;
                var camera = new Vector2(Game1.viewport.X, Game1.viewport.Y);

                _tracker.DrawPaths(batch, camera);

                if (_state.DisplayGrid)
                    _tileRenderer.DrawGrid(batch, camera);

                // Тултип при наведении на тайл маршрута (логика в TooltipRenderer)
                _tooltipRenderer.Draw(batch);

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

        private void OnUpdateTicked(object sender, UpdateTickedEventArgs e)
        {
            if (!_dayActive) return;

            bool worldScreen = Context.ScreenId == 0;

            // Фолбэк для фарм-хэндов: локальное построение, если снапшот хоста не пришёл.
            if (worldScreen) _routeSync.Tick();

            // Режимы включаются позже старта дня: достраиваем маршруты под новый набор NPC.
            if (_state.EnableDisplay != _state.LastEnableDisplay)
            {
                _state.LastEnableDisplay = _state.EnableDisplay;
                if (_state.EnableDisplay) QueueRoutesForNeededNpcs();
            }

            if (_state.SwitchGlobalNpcPath != _state.LastGlobalMode)
            {
                _state.LastGlobalMode = _state.SwitchGlobalNpcPath;
                QueueRoutesForNeededNpcs();
            }

            if (_state.SwitchTargetLocations != _state.LastAllLocations)
            {
                _state.LastAllLocations = _state.SwitchTargetLocations;
                QueueRoutesForNeededNpcs();
            }

            if (worldScreen)
            {
                if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;

                // Отложенное построение маршрутов: небольшой бюджет на тик вместо фриза на старте дня.
                ProcessRouteBuildQueue();

                if (e.IsMultipleOf(600)) LogPerf();
            }

            // Обработка запроса на построение маршрута выбранного варианта расписания.
            if (_state.SwitchBuildVariant)
            {
                _state.SwitchBuildVariant = false;
                BuildSelectedVariantRoute();
            }

            // Остальное — только каждые 60 тиков (~1 сек).
            if (!e.IsMultipleOf(60)) return;
            if (!_state.EnableDisplay || _state.SwitchGlobalNpcPath || _state.SwitchTargetLocations) return;

            int npcCount = Game1.player.currentLocation.characters.Count();
            if (npcCount == _state.NpcCount) return;

            _tileRenderer.Clear();
            _state.SwitchGetNpcPath = true;
            _state.NpcCount = npcCount;
            _tracker.InvalidateNpcCache();

            RefreshCurrentNpcList(_state);

            // Появившиеся NPC получают маршрут без повторного прохода по всем остальным.
            QueueRoutesForNeededNpcs();
            if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;
        }

        /// <summary>Строит тайминговые пути для текущего SelectedVariantKey и выбранного NPC. Вызывается из OnUpdateTicked при SwitchBuildVariant == true.</summary>
        private void BuildSelectedVariantRoute()
        {
            if (string.IsNullOrEmpty(_state.SelectedVariantKey)) return;

            var npc = _registry.GameNpcs?.FirstOrDefault(
                n => n?.Name == _state.CurrentNpcName);

            if (npc == null)
            {
                Monitor.Log(
                    $"[BuildVariantRoute] NPC '{_state.CurrentNpcName}' не найден.",
                    LogLevel.Warn);
                return;
            }

            try
            {
                _scheduleProcessor.BuildVariantTimedRoute(npc, _state.SelectedVariantKey);
                _tileRenderer.Clear();
                _state.RouteStepIndex = 0;
                _state.SwitchGetNpcPath = true;
            }
            catch (Exception ex)
            {
                Monitor.Log(
                    $"Ошибка построения варианта '{_state.SelectedVariantKey}' для {npc.Name}: {ex.Message}",
                    LogLevel.Error);
            }
        }

        // ── Управление выбором NPC ────────────────────────────────────────────────

        /// <summary>Переключает NPC в множестве выбранных и обновляет состояние для перерисовки.</summary>
        private void ToggleNpc(string npcName)
        {
            if (_state.SelectedNpcNames.Contains(npcName))
                _state.SelectedNpcNames.Remove(npcName);
            else
            {
                _state.SelectedNpcNames.Add(npcName);
                _state.CurrentNpcName = npcName;
            }

            _state.SwitchTargetNPC  = _state.SelectedNpcNames.Count > 0;
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
            _state.SwitchListFull   = false;
        }

        /// <summary>Закрывает инспектор и открывает главное меню с выбранным NPC. Вызывается из TileInspectMenu кнопкой «Меню».</summary>
        private void OpenInspectorNpcInMenu(string npcName)
        {
            if (!_state.SelectedNpcNames.Contains(npcName))
            {
                _state.SelectedNpcNames.Add(npcName);
                _state.CurrentNpcName = npcName;
            }

            _state.SwitchTargetNPC = _state.SelectedNpcNames.Count > 0;
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
            _state.SwitchListFull   = false;

            Game1.activeClickableMenu?.exitThisMenu();
            OpenMenu();
        }

        // ── Утилиты ───────────────────────────────────────────────────────────────

        private void PopulateModSources()
        {
            _registry.NpcModSource.Clear();
            foreach (string name in _registry.TotalNpcList)
            {
                _registry.NpcModSource[name] = _scheduleLoader.NpcModNames.TryGetValue(name, out string mod)
                    ? mod
                    : Helper.Translation.Get("source.vanilla").ToString();
            }
        }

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

        private void OpenMenu()
        {
            // Список NPC мог устареть, пока меню было закрыто.
            RefreshCurrentNpcList(_state);

            Game1.activeClickableMenu = new TrackingMenu(
                Monitor, _state, _registry, _tileRenderer, _config,
                () => Helper.WriteConfig(_config),
                Helper.Translation);
        }

        /// <summary>Обновляет список NPC текущей локации для экрана игрока.</summary>
        private void RefreshCurrentNpcList(ModState state)
        {
            state.CurrentNpcList.Clear();

            var characters = Game1.currentLocation?.characters;
            if (characters == null || characters.Count == 0)
            {
                state.CurrentNpcName = null;
                return;
            }

            var inLocation = new HashSet<string>(StringComparer.Ordinal);
            foreach (var npc in characters)
            {
                if (npc?.Name != null) inLocation.Add(npc.Name);
            }

            foreach (string name in _registry.TotalNpcList)
            {
                if (inLocation.Contains(name)) state.CurrentNpcList.Add(name);
            }
            state.CurrentNpcList.Sort(StringComparer.Ordinal);

            if (state.CurrentNpcName == null || !state.CurrentNpcList.Contains(state.CurrentNpcName))
                state.CurrentNpcName = state.CurrentNpcList.Count > 0 ? state.CurrentNpcList[0] : null;
        }

        /// <summary>Сбрасывает флаги дня экрана, не трогая выбор игрока.</summary>
        private static void ResetScreenState(ModState state)
        {
            state.SelectedVariantKey = null;
            state.SwitchBuildVariant = false;
            state.SwitchGetNpcPath = true;
            state.NpcPreviousPositions.Clear();
            state.LastEnableDisplay = state.EnableDisplay;
            state.LastGlobalMode = state.SwitchGlobalNpcPath;
            state.LastAllLocations = state.SwitchTargetLocations;
        }

        /// <summary>Сбрасывает кеши всех экранов после общего изменения маршрутов.</summary>
        private void RefreshAllScreens()
        {
            foreach (var pair in _runtimes.GetActiveValues())
            {
                var runtime = pair.Value;
                if (runtime == null) continue;

                runtime.Tiles.Clear();
                runtime.State.SwitchGetNpcPath = true;
                runtime.Tracker.InvalidateNpcCache();
                RefreshCurrentNpcList(runtime.State);
            }
        }

        private void LogCurrentLocationWarps()
        {
            Monitor.Log(Game1.currentLocation.Name, LogLevel.Info);
            foreach (var w in Game1.currentLocation.warps)
                Monitor.Log($" warp: X={w.X} Y={w.Y} → {w.TargetName}", LogLevel.Debug);
            foreach (var d in Game1.currentLocation.doors.Pairs)
                Monitor.Log($" door: {d}", LogLevel.Debug);
        }

        private void ClearDay()
        {
            // Экранные кеши и флаги дня чистим у каждого игрока сплитскрина.
            foreach (var pair in _runtimes.GetActiveValues())
            {
                var runtime = pair.Value;
                if (runtime == null) continue;

                runtime.Tiles.Clear();
                runtime.Tiles.NpcPositionColors.Clear();

                var state = runtime.State;
                state.NpcPreviousPositions.Clear();
                state.SwitchGetNpcPath = false;
                state.NpcCount = 0;
                state.RouteStepIndex = 0;
                state.RouteStepTime = 0;
                state.RouteStepTotal = 0;
                state.RouteStepScheduleKey = null;
                state.CurrentNpcList.Clear();
                state.CurrentNpcName = null;

                // Сбрасываем выбранный вариант — данные варианта будут перестроены в новый день.
                state.SelectedVariantKey = null;
                state.SwitchBuildVariant = false;

                // Текущие режимы запоминаем, чтобы отловить их включение позже.
                state.LastEnableDisplay = state.EnableDisplay;
                state.LastGlobalMode = state.SwitchGlobalNpcPath;
                state.LastAllLocations = state.SwitchTargetLocations;
            }

            _registry.ClearDay();
            _pathStore.ClearDay();

            _routeBuildQueue.Clear();
            _dayRoutesQueued.Clear();
            _globalRoutesQueued.Clear();
            _routeBuildRunning = false;
            _routeBuildOnCompleted = null;
            _routeBuildPauseTicks = 0;
            _lastTransfer = null;
        }
    }
}
