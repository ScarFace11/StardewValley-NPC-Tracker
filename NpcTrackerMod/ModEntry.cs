using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HarmonyLib;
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
        private static ModEntry _instance;
        private Harmony _harmony;

        internal static ModEntry Instance => _instance;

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
            public WorldMapRouteRenderer WorldMap;
            public NpcCompassRenderer Compass;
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
                    Tooltip = new TooltipRenderer(tiles, _registry, _config, state, Helper.Translation, Monitor),
                    Tracker = new NpcTracker(state, _registry, routes, tiles),
                    WorldMap = new WorldMapRouteRenderer(_pathStore, _registry, state, _config),
                    Compass = new NpcCompassRenderer(_registry, state, _config)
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
        private WorldMapRouteRenderer _worldMapRouteRenderer => Runtime.WorldMap;
        private NpcCompassRenderer _npcCompass => Runtime.Compass;

        // ── Служебное состояние ───────────────────────────────────────────────────
        private bool _dayActive;
        // Инспектор открыт из вкладки NPC: после закрытия вернуть в меню, а не в мир.
        private bool _reopenMenuAfterInspector;
        private bool _clockSampleValid;
        private int _clockSampleMinute;
        private double _clockSampleRealMs;
        private double _observedGameMinuteMs = NpcTravelTime.RealMillisecondsPerGameMinute;
#if DEV_BUILD
        private bool _debugWarpGraph;
        private bool _debugWarpGraphRouteOnly;
#endif
        private RouteSync _routeSync;
        private RouteCacheService _routeCache;

        // Отложенное построение маршрутов: небольшой бюджет на тик вместо длинного прохода на DayStarted.
        private const double RouteBuildBudgetMs = 2.0;
        private const double RouteBuildHitchMs  = 8.0;
        private readonly Queue<RouteBuildTask> _routeBuildQueue = new Queue<RouteBuildTask>();
        private bool   _routeBuildRunning;
        private Action _routeBuildOnCompleted;
        private int    _routeBuildPauseTicks;
        private bool   _broadcastAfterRoutePreload;
        // Фарм-хэнд строит локально только в fallback; после снапшота хоста фоновые достройки запрещены.
        private bool   _localFallbackBuild;
        private bool   _routeCacheSaved;

        // Построенные сегодня маршруты: считаем только для нужных локаций, остальное — по требованию.
        private readonly HashSet<string> _dayRoutesQueued = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _globalRoutesQueued = new HashSet<string>(StringComparer.Ordinal);

        // Один HUD-алерт на NPC и конкретный переход; сбрасывается в начале дня.
        private readonly AlertHistory _departureAlertsShown = new AlertHistory();
        // Время прошлой проверки: по нему видно прыжок, перешагнувший уход.
        private readonly AlertClock _alertClock = new AlertClock();
        // Уведомления о следующей остановке: свой угол и своё время жизни.
        private readonly HudNotice _hudNotice = new HudNotice();
        private ScheduleTransferResult _lastTransfer;

        // Dev-меню компилируется только при DeveloperBuild=true.
        partial void HandleDevKey(SButton button);
        partial void DrawDevOverlay(SpriteBatch batch);

#if DEBUG
        // Замеры для диагностики лагов (включаются флагом PerfDiagnostics в config.json).
        private double _perfDrawMs;
        private double _perfDrawMaxMs;
        private int    _perfDrawFrames;
        private double _perfBuildMs;
        private int    _perfBuildCount;
        private double _perfBuildMaxItemMs;
#endif

        /// <summary>Ставит Harmony-патч карты; повторный вызов после выхода в меню безопасен.</summary>
        private void EnsureMapPatch()
        {
            if (_harmony != null) return;

            _harmony = new Harmony(ModManifest.UniqueID);
            try
            {
                _harmony.PatchAll(typeof(ModEntry).Assembly);
            }
            catch (Exception ex)
            {
                try { _harmony.UnpatchAll(ModManifest.UniqueID); } catch { }
                _harmony = null;
                Monitor.Log($"Не удалось применить Harmony-патч карты: {ex.Message}", LogLevel.Error);
            }
        }

        /// <summary>Читает config.json по полям: неверный тип или null одного поля не сбрасывает остальные.</summary>
        private ModConfig TryReadConfig(IModHelper helper)
        {
            string path = Path.Combine(helper.DirectoryPath, "config.json");
            try
            {
                if (!File.Exists(path)) return new ModConfig();

                if (!ConfigRead.TryDeserialize(File.ReadAllText(path), out ModConfig config,
                        out int skipped))
                {
                    Monitor.Log("config.json не JSON-объект: взяты настройки по умолчанию.",
                        LogLevel.Warn);
                    return new ModConfig();
                }

                if (skipped > 0)
                    Monitor.Log($"config.json: полей с неверным типом пропущено — {skipped}.",
                        LogLevel.Warn);

                LogFixedAlertMinutes(config);
                return config;
            }
            catch (Exception ex)
            {
                Monitor.Log($"config.json не прочитан, взяты настройки по умолчанию: {ex.Message}",
                    LogLevel.Warn);
                return new ModConfig();
            }
        }

        /// <summary>Пороги NPC вне 30–120 сводятся к диапазону; значение ≤ 0 означает «как у всех». </summary>
        private void LogFixedAlertMinutes(ModConfig config)
        {
            int fixedCount = config.NormalizeAlertMinutes();
            if (fixedCount > 0)
                Monitor.Log($"config.json: личных порогов уведомлений исправлено — {fixedCount}.",
                    LogLevel.Warn);
        }

        // ── Entry ─────────────────────────────────────────────────────────────────

        public override void Entry(IModHelper helper)
        {
            _instance = this;
            // Терпимое чтение config.json: поле с неверным типом не должно мешать загрузке мода.
            _config = TryReadConfig(helper);
#if DEBUG
            LogSettings.Verbose = _config.PerfDiagnostics;
#endif
            DisplayText.ShowTechnicalNames = _config.ShowTechnicalNames;

            // Ручное значение сводим к шагу 30/60/90/120: старые 5/10/15 станут 30.
            _config.DepartureAlertMinutes = ModConfig.NearestAlertMinutes(_config.DepartureAlertMinutes);

            // Порядок карты: маршруты вставляются после текстуры и до подсказок локаций.
            EnsureMapPatch();

            // Core
            _pathStore = new NpcPathStore();

            LocalizationHelper.Init(Monitor);

            // Scheduling
            _locationMapper = new LocationMapper(Monitor);
            _registry = new NpcRegistry(Monitor, _pathStore);
            _scheduleProcessor = new ScheduleProcessor(Monitor, _pathStore, _registry, _locationMapper);
            _scheduleLoader = new CustomScheduleLoader(Monitor, helper, _scheduleProcessor, _registry);
            _routeCache = new RouteCacheService(helper, Monitor);

            // Подписки на события, не требующие графики
            helper.Events.GameLoop.GameLaunched += OnGameLaunched;
            helper.Events.GameLoop.DayStarted += OnDayStarted;
            helper.Events.GameLoop.DayEnding += OnDayEnding;
            helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
            helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
            helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
            // Изменения мира поднимают версию превью: обход предметов в тик не нужен.
            helper.Events.World.ObjectListChanged += OnObjectListChanged;
            helper.Events.World.TerrainFeatureListChanged += OnTerrainFeatureListChanged;
            helper.Events.World.BuildingListChanged += OnBuildingListChanged;

            // Загружаем JSON-расписания модов заранее, чтобы они были готовы к DayStarted
            _scheduleLoader.LoadAll();

            // Перечитка config.json на ходу: подбор цветов и сдвигов без перезапуска игры.
            Helper.ConsoleCommands.Add(
                "npctracker_reload",
                "Re-read config.json and rebuild the screens: npctracker_reload",
                ReloadConfigCommand);

            #if DEBUG
            Helper.ConsoleCommands.Add(
                "npctracker_report",
                "Log a schedule diagnostic report: npctracker_report [NPC]",
                LogScheduleReport);
#endif
        }

        /// <summary>SMAPI вызывает Dispose при выгрузке мода: патчи не должны пережить сборку.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                var harmony = _harmony;
                _harmony = null;

                if (harmony != null)
                {
                    try { harmony.UnpatchAll(ModManifest.UniqueID); }
                    catch (Exception ex)
                    {
                        Monitor?.Log(
                            $"Не удалось снять Harmony-патч при выгрузке мода: {ex.Message}",
                            LogLevel.Warn);
                    }
                }

                if (ReferenceEquals(_instance, this)) _instance = null;
            }

            base.Dispose(disposing);
        }

#if DEBUG
        /// <summary>Печатает в лог отчёт для выбранного или указанного NPC.</summary>
        private void LogScheduleReport(string command, string[] args)
        {
            if (!Context.IsWorldReady)
            {
                Monitor.Log("NPC Tracker: world is not ready.", LogLevel.Warn);
                return;
            }

            string npcName = args != null && args.Length > 0
                ? string.Join(" ", args)
                : _state.CurrentNpcName ?? _state.SelectedNpcNames.FirstOrDefault();

            if (string.IsNullOrEmpty(npcName))
            {
                Monitor.Log("NPC Tracker: select an NPC or pass its name.", LogLevel.Warn);
                return;
            }

            Monitor.Log(ScheduleDiagnosticReport.Build(_registry, npcName), LogLevel.Info);
        }
#endif


    }
}
