using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
    public partial class ModEntry : Mod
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

        // Локальное dev-меню: реализация лежит в ignored-файле NpcTrackerMod/Dev.
        partial void HandleDevKey(SButton button);
        partial void DrawDevOverlay(SpriteBatch batch);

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

            LocalizationHelper.Init(Monitor);
            LocationMapPreview.Init(Monitor);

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


    }
}
