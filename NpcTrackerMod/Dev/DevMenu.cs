using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.UI;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Menus;
using StardewValley.Monsters;

namespace NpcTrackerMod
{
    /// <summary>Локальное dev-меню: компилируется только с DeveloperBuild=true.</summary>
    public partial class ModEntry
    {
        private const SButton DevMenuButton = SButton.F8;

        partial void HandleDevKey(SButton button)
        {
            if (button != DevMenuButton) return;

            if (Game1.activeClickableMenu is DevMenu)
            {
                Game1.activeClickableMenu.exitThisMenu();
                Helper.Input.Suppress(button);
                return;
            }

            if (Game1.activeClickableMenu != null || !Context.IsWorldReady) return;

            Game1.activeClickableMenu = new DevMenu(this);
            Game1.playSound("bigSelect");
            Helper.Input.Suppress(button);
        }

        // Питомцы, лошади и монстры не в TotalNpcList: в таблице источников у них своя подпись.
        private string SourceLabelFor(NPC npc)
        {
            if (_registry.NpcModSource.TryGetValue(npc.Name, out string mod)) return mod;

            if (npc is Pet) return Helper.Translation.Get("dev.source.pet").ToString();
            if (npc is Horse) return Helper.Translation.Get("dev.source.horse").ToString();
            if (npc is Monster) return Helper.Translation.Get("dev.source.monster").ToString();
            return "—";
        }

        /// <summary>Полная статистика источников: NPC, годные портреты и буквы-заглушки.</summary>
        private List<(string Source, int Total, int Portraits, int Fallbacks)> BuildSourceStats()
        {
            var rows = new Dictionary<string, (int Total, int Portraits, int Fallbacks)>(
                StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.Ordinal);

            if (_registry.GameNpcs != null)
            {
                foreach (var npc in _registry.GameNpcs)
                {
                    if (npc == null || string.IsNullOrEmpty(npc.Name) || !seen.Add(npc.Name))
                        continue;

                    string source = SourceLabelFor(npc);
                    rows.TryGetValue(source, out var stat);

                    bool hasPortrait = PortraitDraw.GetFallbackReason(npc.Portrait) == null;
                    rows[source] = (
                        stat.Total + 1,
                        stat.Portraits + (hasPortrait ? 1 : 0),
                        stat.Fallbacks + (hasPortrait ? 0 : 1));
                }
            }

            return rows
                .Select(kvp => (
                    Source: kvp.Key,
                    Total: kvp.Value.Total,
                    Portraits: kvp.Value.Portraits,
                    Fallbacks: kvp.Value.Fallbacks))
                .OrderByDescending(row => row.Total)
                .ThenBy(row => row.Source, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>Пишет в лог полную таблицу источников и портретов.</summary>
        private void LogSourceDiagnostics()
        {
            var rows = BuildSourceStats();
            Monitor.Log($"[DevSources] sources={rows.Count}", LogLevel.Info);

            foreach (var row in rows)
            {
                Monitor.Log(
                    $"[DevSources] {row.Source}: total={row.Total}, portraits={row.Portraits}, fallbacks={row.Fallbacks}",
                    LogLevel.Info);
            }
        }

        /// <summary>Пишет в лог портретный статус всех NPC — по нему видно, кто получил букву и почему.</summary>
        private void LogPortraitDiagnostics()
        {
            if (_registry.GameNpcs == null)
            {
                Monitor.Log("[PortraitDiag] NPC list is not ready.", LogLevel.Info);
                return;
            }

            var seen = new HashSet<string>();
            foreach (var npc in _registry.GameNpcs
                         .Where(n => n != null && !string.IsNullOrEmpty(n.Name))
                         .OrderBy(n => n.Name, StringComparer.Ordinal))
            {
                if (!seen.Add(npc.Name)) continue;

                string source = SourceLabelFor(npc);
                string reason = PortraitDraw.GetFallbackReason(npc.Portrait) ?? "ok";
                Monitor.Log($"[PortraitDiag] {npc.Name} | source={source} | {reason}",
                    LogLevel.Info);
            }
        }

        /// <summary>Пишет в лог выбранный маршрут: пути, тайминговые срезы и упорядоченные шаги.</summary>
        private void LogDevRoute()
        {
            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc))
            {
                Monitor.Log("[DevRoute] NPC is not selected.", LogLevel.Warn);
                return;
            }

            var text = new StringBuilder();
            text.AppendLine($"[DevRoute] npc={npc} location={Game1.currentLocation?.Name ?? "—"}");
            text.AppendLine($"  mode={(_state.SwitchGlobalNpcPath ? "file" : "day")} " +
                            $"targets={(_state.SwitchTargetLocations ? "all" : "current")} " +
                            $"step={_state.RouteStepIndex + 1}/{_state.RouteStepTotal} " +
                            $"time={RouteRenderer.FormatTime(_state.RouteStepTime)} " +
                            $"variant={_state.SelectedVariantKey ?? "—"}");

            AppendPaths(text, "day", _pathStore.DayPaths.TryGetValue(npc, out var day) ? day : null);
            AppendTimedPaths(text, "timed",
                _pathStore.TimedDayPaths.TryGetValue(npc, out var timed) ? timed : null);
            AppendSteps(text, "day-step",
                _pathStore.TimedDaySteps.TryGetValue(npc, out var steps) ? steps : null);
            AppendPaths(text, "global",
                _pathStore.GlobalPaths.TryGetValue(npc, out var global) ? global : null);

            if (!string.IsNullOrEmpty(_state.SelectedVariantKey)
                && _pathStore.VariantTimedPaths.TryGetValue(npc, out var variants)
                && variants.TryGetValue(_state.SelectedVariantKey, out var variantPaths))
            {
                AppendTimedPaths(text, "variant", variantPaths);
            }

            if (!string.IsNullOrEmpty(_state.SelectedVariantKey)
                && _pathStore.VariantTimedSteps.TryGetValue(npc, out var variantSteps)
                && variantSteps.TryGetValue(_state.SelectedVariantKey, out var variantStepMap))
            {
                AppendSteps(text, "variant-step", variantStepMap);
            }

            Monitor.Log(text.ToString(), LogLevel.Info);
        }

        private static void AppendPaths(StringBuilder text, string label,
            Dictionary<string, HashSet<TilePoint>> paths)
        {
            if (paths == null) return;

            foreach (var kvp in paths.OrderBy(kvp => kvp.Key, StringComparer.Ordinal))
                text.AppendLine($"  {label} {kvp.Key}: {kvp.Value.Count} tiles");
        }

        private static void AppendTimedPaths(StringBuilder text, string label,
            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> paths)
        {
            if (paths == null) return;

            foreach (var time in paths.OrderBy(kvp => kvp.Key))
            foreach (var location in time.Value.OrderBy(kvp => kvp.Key, StringComparer.Ordinal))
                text.AppendLine($"  {label} {time.Key} {location.Key}: {location.Value.Count} tiles");
        }

        private static void AppendSteps(StringBuilder text, string label,
            Dictionary<int, Dictionary<string, List<TilePoint>>> steps)
        {
            if (steps == null) return;

            foreach (var time in steps.OrderBy(kvp => kvp.Key))
            foreach (var location in time.Value.OrderBy(kvp => kvp.Key, StringComparer.Ordinal))
            {
                string tiles = string.Join(" ", location.Value.Select(tile => $"{tile.X},{tile.Y}"));
                text.AppendLine($"  {label} {time.Key} {location.Key}: [{tiles}]");
            }
        }

        /// <summary>Пишет в лог сводку снимка, который уйдёт фарм-хэндам.</summary>
        private void LogDevSnapshot()
        {
            var snapshot = RouteSnapshot.Capture(_pathStore, _registry);
            Monitor.Log(
                $"[DevSnapshot] version={snapshot.Version} npcs={snapshot.TotalNpcList.Count} " +
                $"dayPaths={snapshot.DayPaths.Count} timed={snapshot.TimedDayPaths.Count} " +
                $"daySteps={snapshot.TimedDaySteps.Count} variantPaths={snapshot.VariantTimedPaths.Count} " +
                $"variantSteps={snapshot.VariantTimedSteps.Count}",
                LogLevel.Info);
        }

        // ── Dev-телепорт ───────────────────────────────────────────────────────────

        private int _devWarpIndex;

        /// <summary>Телепортирует игрока к текущей клетке выбранного NPC.</summary>
        private void TeleportToNpc()
        {
            var npc = _registry.FindNpc(_state.CurrentNpcName);
            if (npc?.currentLocation == null)
            {
                Monitor.Log("[DevTeleport] NPC не выбран или не найден.", LogLevel.Warn);
                return;
            }

            WarpPlayer(npc.currentLocation.Name, npc.TilePoint.X, npc.TilePoint.Y);
        }

        private void TeleportToRouteStart() => TeleportToRouteEndpoint(end: false);

        private void TeleportToRouteEnd() => TeleportToRouteEndpoint(end: true);

        /// <summary>Телепортирует к следующему разрыву маршрута — точке перед варпом.</summary>
        private void TeleportToRouteWarp()
        {
            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc)
                || !_pathStore.Breaks.TryGetValue(npc, out var breaks)
                || breaks.Count == 0)
            {
                Monitor.Log($"[DevTeleport] У '{npc ?? "—"}' нет разрывов маршрута.", LogLevel.Warn);
                return;
            }

            int index = Math.Abs(_devWarpIndex) % breaks.Count;
            var point = breaks[index];
            WarpPlayer(point.Location, point.From.X, point.From.Y);
            Monitor.Log(
                $"[DevTeleport] warp {index + 1}/{breaks.Count}: {point.Location} " +
                $"({point.From.X},{point.From.Y}) → ({point.To.X},{point.To.Y}), noWarp={point.NoWarp}",
                LogLevel.Info);
            _devWarpIndex = (index + 1) % breaks.Count;
        }

        private void TeleportToRouteEndpoint(bool end)
        {
            if (!TryGetDevEndpoint(end, out string location, out TilePoint tile))
            {
                Monitor.Log("[DevTeleport] У выбранного NPC нет данных маршрута.", LogLevel.Warn);
                return;
            }

            WarpPlayer(location, tile.X, tile.Y);
        }

        private void WarpPlayer(string location, int x, int y)
        {
            if (string.IsNullOrEmpty(location))
            {
                Monitor.Log("[DevTeleport] Локация не определена.", LogLevel.Warn);
                return;
            }

            if (Game1.activeClickableMenu is DevMenu)
                Game1.activeClickableMenu.exitThisMenu();

            Game1.warpFarmer(location, x, y, false);
            Monitor.Log($"[DevTeleport] → {location} ({x},{y})", LogLevel.Info);
        }

        private bool TryGetDevEndpoint(bool end, out string location, out TilePoint tile)
        {
            location = null;
            tile = default;

            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc)) return false;

            if (TryGetDevSteps(out var steps) && steps.Count > 0)
            {
                int time = end ? steps.Keys.Max() : steps.Keys.Min();
                var byLocation = steps[time];
                if (byLocation.Count > 0)
                {
                    var entry = end ? byLocation.Last() : byLocation.First();
                    if (entry.Value.Count > 0)
                    {
                        location = entry.Key;
                        tile = end ? entry.Value[entry.Value.Count - 1] : entry.Value[0];
                        return true;
                    }
                }
            }

            if (TryGetDevTimedPaths(out var paths) && paths.Count > 0)
            {
                int time = end ? paths.Keys.Max() : paths.Keys.Min();
                var byLocation = paths[time];
                if (byLocation.Count > 0)
                {
                    var entry = end ? byLocation.Last() : byLocation.First();
                    var ordered = entry.Value.OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
                    if (ordered.Count > 0)
                    {
                        location = entry.Key;
                        tile = end ? ordered[ordered.Count - 1] : ordered[0];
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryGetDevSteps(out Dictionary<int, Dictionary<string, List<TilePoint>>> steps)
        {
            steps = null;
            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc)) return false;

            if (!string.IsNullOrEmpty(_state.SelectedVariantKey)
                && _pathStore.VariantTimedSteps.TryGetValue(npc, out var variants)
                && variants.TryGetValue(_state.SelectedVariantKey, out steps))
                return true;

            return _pathStore.TimedDaySteps.TryGetValue(npc, out steps);
        }

        private bool TryGetDevTimedPaths(
            out Dictionary<int, Dictionary<string, HashSet<TilePoint>>> paths)
        {
            paths = null;
            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc)) return false;

            if (!string.IsNullOrEmpty(_state.SelectedVariantKey)
                && _pathStore.VariantTimedPaths.TryGetValue(npc, out var variants)
                && variants.TryGetValue(_state.SelectedVariantKey, out paths))
                return true;

            return _pathStore.TimedDayPaths.TryGetValue(npc, out paths);
        }

        partial void DrawDevOverlay(SpriteBatch batch)
        {
            if (!Context.IsWorldReady || Game1.activeClickableMenu != null) return;

            const string hint = "F8 — NPC Tracker Dev";
            var font = Game1.smallFont;
            var size = font.MeasureString(hint);
            var plate = new Rectangle(8, 8, (int)size.X + 16, (int)size.Y + 10);
            batch.Draw(Game1.staminaRect, plate, new Color(20, 16, 12) * 0.78f);
            batch.DrawString(font, hint, new Vector2(plate.X + 8, plate.Y + 5), Color.White);
        }

        /// <summary>Компактное dev-меню: обзор, маршруты, источники и инструменты.</summary>
        private sealed class DevMenu : IClickableMenu
        {
            private const int MaxW = 920;
            private const int MaxH = 700;
            private const int Pad = 22;
            private const int TabH = 32;
            private const int ButtonH = 32;
            private const int RowH = 24;
            private const int SourceRowH = 26;
            private const int TabCount = 4;
            private const int TabGap = 6;

            private sealed class DevButton
            {
                public Rectangle Rect;
                public string Label;
                public Action Click;
                public Func<bool> State;
            }

            private readonly ModEntry _owner;
            private readonly List<DevButton> _buttons = new List<DevButton>();
            private int _tab;
            private int _sourceScroll;
            private int _contentTop;
            private int _toolbarTop;

            private int BX => xPositionOnScreen;
            private int BY => yPositionOnScreen;

            public DevMenu(ModEntry owner)
                : base(0, 0, MaxW, MaxH)
            {
                _owner = owner ?? throw new ArgumentNullException(nameof(owner));
                Recalculate();
            }

            private void Recalculate()
            {
                width = Math.Min(MaxW, Math.Max(560, Game1.uiViewport.Width - 32));
                height = Math.Min(MaxH, Math.Max(440, Game1.uiViewport.Height - 32));
                xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
                yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;

                _contentTop = BY + 84;
                _toolbarTop = BY + height - 124;
                BuildButtons();
            }

            private Rectangle TabRect(int index)
            {
                int tabW = Math.Max(120, (width - Pad * 2 - TabGap * (TabCount - 1)) / TabCount);
                return new Rectangle(BX + Pad + index * (tabW + TabGap), BY + 38, tabW, TabH);
            }

            private static string L(string en, string ru) =>
                LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.ru
                    ? ru
                    : en;

            private void SelectTab(int tab)
            {
                if (_tab == tab) return;
                _tab = tab;
                _sourceScroll = 0;
                BuildButtons();
                Game1.playSound("smallSelect");
            }

            private void BuildButtons()
            {
                _buttons.Clear();

                int innerW = width - Pad * 2;
                int gap = 6;
                int actionW = (innerW - gap * 2) / 3;
                int actionY = _toolbarTop + ButtonH + 8;

                if (_tab == 0)
                {
                    AddAction(L("Rebuild routes", "Пересобрать маршруты"), () =>
                    {
                        _owner._state.EnableDisplay = true;
                        _owner.StartRouteBuild(null);
                    }, BX + Pad, _toolbarTop, actionW);
                    AddAction(L("Close", "Закрыть"), Close,
                        BX + Pad + actionW + gap, _toolbarTop, actionW);
                    return;
                }

                if (_tab == 1)
                {
                    int toggleW = (innerW - gap * 4) / 5;
                    AddToggle(L("Display", "Показ"), () => _owner._state.EnableDisplay,
                        () => _owner._state.EnableDisplay = !_owner._state.EnableDisplay,
                        BX + Pad, _toolbarTop, toggleW);
                    AddToggle(L("Grid", "Сетка"), () => _owner._state.DisplayGrid,
                        () => _owner._state.DisplayGrid = !_owner._state.DisplayGrid,
                        BX + Pad + toggleW + gap, _toolbarTop, toggleW);
                    AddToggle(L("Step", "Шаг"), () => _owner._state.RouteStepMode,
                        () => _owner._state.RouteStepMode = !_owner._state.RouteStepMode,
                        BX + Pad + (toggleW + gap) * 2, _toolbarTop, toggleW);
                    AddToggle(L("Arrows", "Стрелки"), () => _owner._state.ShowStepArrows,
                        () => _owner._state.ShowStepArrows = !_owner._state.ShowStepArrows,
                        BX + Pad + (toggleW + gap) * 3, _toolbarTop, toggleW);
                    AddToggle(L("All locations", "Все локации"), () => _owner._state.SwitchTargetLocations,
                        () => _owner._state.SwitchTargetLocations = !_owner._state.SwitchTargetLocations,
                        BX + Pad + (toggleW + gap) * 4, _toolbarTop, toggleW);

                    AddToggle(L("Global route", "Весь файл"), () => _owner._state.SwitchGlobalNpcPath,
                        () => _owner._state.SwitchGlobalNpcPath = !_owner._state.SwitchGlobalNpcPath,
                        BX + Pad, actionY, toggleW);
                    AddToggle(L("Warp graph", "Граф варпов"), () => _owner._debugWarpGraph,
                        () =>
                        {
                            _owner._debugWarpGraph = !_owner._debugWarpGraph;
                            _owner._debugWarpGraphRouteOnly = false;
                            _owner.LogCurrentLocationWarps();
                        },
                        BX + Pad + toggleW + gap, actionY, toggleW);
                    AddToggle(L("Route warps", "Варпы маршрута"), () => _owner._debugWarpGraphRouteOnly,
                        () => _owner._debugWarpGraphRouteOnly = !_owner._debugWarpGraphRouteOnly,
                        BX + Pad + (toggleW + gap) * 2, actionY, toggleW);
#if DEBUG
                    AddToggle(L("Perf", "Производительность"), () => _owner._config.PerfDiagnostics,
                        () =>
                        {
                            _owner._config.PerfDiagnostics = !_owner._config.PerfDiagnostics;
                            LogSettings.Verbose = _owner._config.PerfDiagnostics;
                            _owner.Helper.WriteConfig(_owner._config);
                        },
                        BX + Pad + (toggleW + gap) * 3, actionY, toggleW);
#endif

                    int actionTop = actionY + ButtonH + 8;
                    AddAction(L("Rebuild", "Пересобрать"), () =>
                    {
                        _owner._state.EnableDisplay = true;
                        _owner.StartRouteBuild(null);
                    }, BX + Pad, actionTop, actionW);
                    AddAction(L("Log route", "Лог маршрута"), _owner.LogDevRoute,
                        BX + Pad + actionW + gap, actionTop, actionW);
                    AddAction(L("Dump snapshot", "Дамп снимка"), _owner.LogDevSnapshot,
                        BX + Pad + (actionW + gap) * 2, actionTop, actionW);
                    return;
                }

                if (_tab == 2)
                {
                    AddAction(L("Dump sources", "Дамп источников"), _owner.LogSourceDiagnostics,
                        BX + Pad, _toolbarTop, actionW);
                    AddAction(L("Dump portraits", "Дамп портретов"), _owner.LogPortraitDiagnostics,
                        BX + Pad + actionW + gap, _toolbarTop, actionW);
                    AddAction(L("Close", "Закрыть"), Close,
                        BX + Pad + (actionW + gap) * 2, _toolbarTop, actionW);
                    return;
                }

                int teleportW = (innerW - gap * 3) / 4;
                AddAction(L("Teleport NPC", "К NPC"), _owner.TeleportToNpc,
                    BX + Pad, _toolbarTop, teleportW);
                AddAction(L("Route start", "Начало маршрута"), _owner.TeleportToRouteStart,
                    BX + Pad + teleportW + gap, _toolbarTop, teleportW);
                AddAction(L("Route end", "Конец маршрута"), _owner.TeleportToRouteEnd,
                    BX + Pad + (teleportW + gap) * 2, _toolbarTop, teleportW);
                AddAction(L("Route warp", "К варпу"), _owner.TeleportToRouteWarp,
                    BX + Pad + (teleportW + gap) * 3, _toolbarTop, teleportW);

                AddAction(L("Log warps", "Лог варпов"), _owner.LogCurrentLocationWarps,
                    BX + Pad, actionY, actionW);
                AddAction(L("Close", "Закрыть"), Close,
                    BX + Pad + actionW + gap, actionY, actionW);
            }

            private void AddToggle(string label, Func<bool> state, Action click,
                int x, int y, int w)
            {
                _buttons.Add(new DevButton
                {
                    Rect = new Rectangle(x, y, w, ButtonH),
                    Label = label,
                    Click = click,
                    State = state
                });
            }

            private void AddAction(string label, Action click, int x, int y, int w)
            {
                _buttons.Add(new DevButton
                {
                    Rect = new Rectangle(x, y, w, ButtonH),
                    Label = label,
                    Click = click
                });
            }

            public override void draw(SpriteBatch b)
            {
                try
                {
                    UiTheme.DrawPanel(b, new Rectangle(BX, BY, width, height));
                    UiTheme.DrawTitlePlate(b, new Rectangle(BX, BY, width, height),
                        "NPC Tracker - Dev");

                    string[] tabs =
                    {
                        L("Overview", "Обзор"),
                        L("Routes", "Маршруты"),
                        L("Sources", "Источники"),
                        L("Tools", "Инструменты")
                    };
                    for (int i = 0; i < TabCount; i++)
                        UiTheme.DrawTab(b, TabRect(i), tabs[i], _tab == i);

                    switch (_tab)
                    {
                        case 0: DrawOverview(b); break;
                        case 1: DrawRoutes(b); break;
                        case 2: DrawSources(b); break;
                        default: DrawTools(b); break;
                    }

                    foreach (var button in _buttons)
                    {
                        bool hover = button.Rect.Contains(Game1.getMouseX(), Game1.getMouseY());
                        if (button.State != null)
                            UiTheme.DrawStateButton(b, button.Rect, button.Label,
                                button.State(), hover);
                        else
                            UiTheme.DrawButton(b, button.Rect, button.Label, hover);
                    }

                    drawMouse(b);
                }
                catch (Exception ex)
                {
                    _owner.Monitor.Log($"Ошибка отрисовки dev-меню: {ex.Message}", LogLevel.Error);
                    base.draw(b);
                    drawMouse(b);
                }
            }

            private void DrawOverview(SpriteBatch b)
            {
                int y = _contentTop;
                int maxY = _toolbarTop - 10;
                int x = BX + Pad + 4;
                int lineW = width - Pad * 2 - 8;

                y = DrawSection(b, L("World", "Мир"), y, maxY, x, lineW);
                y = DrawLine(b, L("Location", "Локация") + ": " + (Game1.currentLocation?.Name ?? "—"),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Player tile", "Клетка игрока") + ": " +
                    $"{Game1.player?.TilePoint.X}, {Game1.player?.TilePoint.Y}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Time", "Время") + ": " + RouteRenderer.FormatTime(Game1.timeOfDay),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Selection", "Выбор"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("NPC", "NPC") + ": " + (_owner._state.CurrentNpcName ?? "—") +
                    "   " + L("source", "источник") + ": " + CurrentSource(),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Selected", "Выбрано") + ": " +
                    (_owner._state.SelectedNpcNames.Count == 0
                        ? "—"
                        : string.Join(", ", _owner._state.SelectedNpcNames.OrderBy(n => n))),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Step", "Шаг") + ": " +
                    $"{_owner._state.RouteStepIndex + 1}/{_owner._state.RouteStepTotal} " +
                    L("at", "в") + " " + RouteRenderer.FormatTime(_owner._state.RouteStepTime),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Routes", "Маршруты"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Day paths", "Дневные пути") + ": " +
                    $"{_owner._pathStore.DayPaths.Count}   " +
                    L("Timed", "Тайминги") + ": {_owner._pathStore.TimedDayPaths.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Day steps", "Шаги дня") + ": " +
                    $"{_owner._pathStore.TimedDaySteps.Count}   " +
                    L("Variant steps", "Шаги вариантов") + ": {_owner._pathStore.VariantTimedSteps.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Global", "Глобальные") + ": " +
                    $"{_owner._pathStore.GlobalPaths.Count}   " +
                    L("Breaks", "Разрывы") + ": {_owner._pathStore.Breaks.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Tracked", "Отслеживается") + ": " +
                    $"{_owner._registry.TotalNpcList.Count}   " +
                    L("Game NPCs", "NPC игры") + ": {_owner._registry.GameNpcs?.Count ?? 0}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Arrows on tiles", "Стрелок на тайлах") + ": " +
                    $"{_owner._tileRenderer.StepArrows.Count}   " +
                    L("Portrait fallbacks", "Заглушек портретов") + ": {PortraitFallbacks()}",
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Graph", "Граф"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Graph version", "Версия графа") + ": " +
                    $"{_owner._locationMapper.Version}   " +
                    L("Route warp", "Варп маршрута") + ": {WarpInfo()}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Warp graph", "Граф варпов") + ": " +
                    (_owner._debugWarpGraph
                        ? L("on", "вкл")
                        : L("off", "выкл")) + "   " +
                    L("Route warps", "Варпы маршрута") + ": " +
                    (_owner._debugWarpGraphRouteOnly ? L("on", "вкл") : L("off", "выкл")),
                    x, y, lineW, maxY);
            }

            private void DrawRoutes(SpriteBatch b)
            {
                int y = _contentTop;
                int maxY = _toolbarTop - 10;
                int x = BX + Pad + 4;
                int lineW = width - Pad * 2 - 8;

                y = DrawSection(b, L("Current route", "Текущий маршрут"), y, maxY, x, lineW);
                y = DrawLine(b, L("NPC", "NPC") + ": " + (_owner._state.CurrentNpcName ?? "—"),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Mode", "Режим") + ": " +
                    (_owner._state.SwitchGlobalNpcPath ? L("file", "весь файл") : L("day", "день")) +
                    "   " + L("targets", "цели") + ": " +
                    (_owner._state.SwitchTargetLocations ? L("all", "все") : L("current", "текущая")),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Step", "Шаг") + ": " +
                    $"{_owner._state.RouteStepIndex + 1}/{_owner._state.RouteStepTotal} " +
                    L("at", "в") + " " + RouteRenderer.FormatTime(_owner._state.RouteStepTime) +
                    "   " + L("variant", "вариант") + ": " + (_owner._state.SelectedVariantKey ?? "—"),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Data", "Данные"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Day paths", "Дневные пути") + ": " +
                    $"{_owner._pathStore.DayPaths.Count}   " +
                    L("Timed", "Тайминги") + ": {_owner._pathStore.TimedDayPaths.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Steps", "Шаги") + ": " +
                    $"{_owner._pathStore.TimedDaySteps.Count}   " +
                    L("Variants", "Варианты") + ": {_owner._pathStore.VariantTimedPaths.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Global", "Глобальные") + ": " +
                    $"{_owner._pathStore.GlobalPaths.Count}   " +
                    L("Breaks", "Разрывы") + ": {_owner._pathStore.Breaks.Count}",
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Debug layers", "Отладочные слои"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Grid", "Сетка") + ": " +
                    (_owner._state.DisplayGrid ? L("on", "вкл") : L("off", "выкл")) + "   " +
                    L("Arrows", "Стрелки") + ": " +
                    (_owner._state.ShowStepArrows ? L("on", "вкл") : L("off", "выкл")),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Warp graph", "Граф варпов") + ": " +
                    (_owner._debugWarpGraph ? L("on", "вкл") : L("off", "выкл")) + "   " +
                    L("Route warps", "Варпы маршрута") + ": " +
                    (_owner._debugWarpGraphRouteOnly ? L("on", "вкл") : L("off", "выкл")),
                    x, y, lineW, maxY);
            }

            private void DrawTools(SpriteBatch b)
            {
                int y = _contentTop;
                int maxY = _toolbarTop - 10;
                int x = BX + Pad + 4;
                int lineW = width - Pad * 2 - 8;

                y = DrawSection(b, L("Teleport", "Телепорт"), y, maxY, x, lineW);
                y = DrawLine(b, L("Teleport NPC", "К NPC") + ": " +
                    (_owner._state.CurrentNpcName ?? "—"), x, y, lineW, maxY);
                y = DrawLine(b, L("Route start / end", "Начало / конец маршрута") + ": " +
                    L("requires selected NPC with path data", "нужен выбранный NPC с данными маршрута"),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Route warp", "К варпу") + ": " +
                    L("cycles through route breaks", "переключает разрывы маршрута"),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Warp graph", "Граф варпов"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Toggle", "Переключатель") + ": " +
                    L("Routes tab", "вкладка «Маршруты»"), x, y, lineW, maxY);
                y = DrawLine(b, L("Arrows", "Стрелки") + ": " +
                    L("from player to each warp; labels show target locations",
                        "от игрока к каждому варпу; подписи показывают целевые локации"),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Route warps", "Варпы маршрута") + ": " +
                    L("show only warps near the selected route",
                        "показывать только варпы рядом с выбранным маршрутом"),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Hotkeys", "Клавиши"), y + 8, maxY, x, lineW);
                y = DrawLine(b, "F8 / Esc: " + L("close", "закрыть") +
                    "   Shift: " + L("toggle route-only warps", "переключить только варпы маршрута"),
                    x, y, lineW, maxY);
            }

            private int DrawSection(SpriteBatch b, string text, int y, int maxY, int x, int width)
            {
                if (y > maxY) return y;
                UiTheme.DrawText(b, text, Game1.smallFont,
                    new Vector2(x, y), UiColors.Wood);
                return y + RowH + 6;
            }

            private int DrawLine(SpriteBatch b, string text, int x, int y, int width, int maxY)
            {
                if (y > maxY) return y;
                string shown = UiTextFit.Fit(Game1.smallFont, text, width);
                UiTheme.DrawText(b, shown, Game1.smallFont,
                    new Vector2(x, y), UiColors.InkSoft);
                return y + RowH;
            }

            private void DrawSources(SpriteBatch b)
            {
                var rows = _owner.BuildSourceStats();
                int top = _contentTop;
                int bottom = _toolbarTop - 12;
                int headerY = top;
                int listTop = top + 28;
                int visible = SourceVisibleRows();
                int maxScroll = Math.Max(0, rows.Count - visible);
                _sourceScroll = Math.Clamp(_sourceScroll, 0, maxScroll);

                int nameX = BX + Pad + 4;
                int totalX = BX + width - Pad - 300;
                int portraitX = BX + width - Pad - 210;
                int fallbackX = BX + width - Pad - 100;
                int nameWidth = Math.Max(40, totalX - nameX - 12);

                UiTheme.DrawText(b, L("Source", "Источник"), Game1.smallFont,
                    new Vector2(nameX, headerY), UiColors.Dim);
                UiTheme.DrawText(b, "NPC", Game1.smallFont,
                    new Vector2(totalX, headerY), UiColors.Dim);
                UiTheme.DrawText(b, L("Portraits", "Портреты"), Game1.smallFont,
                    new Vector2(portraitX, headerY), UiColors.Dim);
                UiTheme.DrawText(b, L("Fallbacks", "Заглушки"), Game1.smallFont,
                    new Vector2(fallbackX, headerY), UiColors.Dim);

                int end = Math.Min(rows.Count, _sourceScroll + visible);
                for (int i = _sourceScroll; i < end; i++)
                {
                    var row = rows[i];
                    int y = listTop + (i - _sourceScroll) * SourceRowH;
                    string source = UiTextFit.Fit(Game1.smallFont, row.Source, nameWidth);
                    UiTheme.DrawText(b, source, Game1.smallFont,
                        new Vector2(nameX, y), UiColors.InkSoft);
                    UiTheme.DrawText(b, row.Total.ToString(), Game1.smallFont,
                        new Vector2(totalX, y), UiColors.Ink);
                    UiTheme.DrawText(b, row.Portraits.ToString(), Game1.smallFont,
                        new Vector2(portraitX, y), UiColors.InkSoft);
                    UiTheme.DrawText(b, row.Fallbacks.ToString(), Game1.smallFont,
                        new Vector2(fallbackX, y), row.Fallbacks > 0 ? UiColors.Wood : UiColors.InkSoft);
                }

                if (rows.Count == 0)
                {
                    UiTheme.DrawText(b, L("NPC list is not ready.", "Список NPC ещё не готов."),
                        Game1.smallFont, new Vector2(nameX, listTop), UiColors.Dim);
                }

                if (maxScroll > 0)
                {
                    int trackH = Math.Max(1, visible * SourceRowH);
                    int thumbH = Math.Max(24, trackH * visible / rows.Count);
                    int thumbY = listTop + (trackH - thumbH) * _sourceScroll / maxScroll;
                    UiTheme.DrawScrollbar(b, new Rectangle(BX + width - Pad - 18, listTop, 18, trackH),
                        thumbY, thumbH);
                }

                string footer = rows.Count == 0
                    ? L("Wheel: scroll sources", "Колесо: прокрутка источников")
                    : L($"Rows {_sourceScroll + 1}-{end} of {rows.Count} - wheel: scroll",
                        $"Строки {_sourceScroll + 1}-{end} из {rows.Count} — колесо: прокрутка");
                UiTheme.DrawText(b, footer, Game1.smallFont,
                    new Vector2(nameX, bottom - 20), UiColors.Dim);
            }

            public override void receiveLeftClick(int x, int y, bool playSound = true)
            {
                for (int i = 0; i < TabCount; i++)
                {
                    if (!TabRect(i).Contains(x, y)) continue;
                    SelectTab(i);
                    return;
                }

                foreach (var button in _buttons)
                {
                    if (!button.Rect.Contains(x, y)) continue;

                    button.Click?.Invoke();
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }

                base.receiveLeftClick(x, y, playSound);
            }

            public override void receiveScrollWheelAction(int direction)
            {
                if (_tab != 2)
                {
                    base.receiveScrollWheelAction(direction);
                    return;
                }

                int visible = SourceVisibleRows();
                int maxScroll = Math.Max(0, _owner.BuildSourceStats().Count - visible);
                _sourceScroll = Math.Clamp(_sourceScroll +
                    (direction > 0 ? -3 : 3), 0, maxScroll);
            }

            public override void receiveKeyPress(Keys key)
            {
                if (key == Keys.Escape)
                {
                    Close();
                    return;
                }

                base.receiveKeyPress(key);
            }

            public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
            {
                base.gameWindowSizeChanged(oldBounds, newBounds);
                Recalculate();
            }

            private void Close()
            {
                exitThisMenu();
                Game1.playSound("bigDeSelect");
            }

            private string CurrentSource()
            {
                string npc = _owner._state.CurrentNpcName;
                return !string.IsNullOrEmpty(npc)
                       && _owner._registry.NpcModSource.TryGetValue(npc, out string source)
                    ? source
                    : "—";
            }

            private int PortraitFallbacks() =>
                _owner.BuildSourceStats().Sum(row => row.Fallbacks);

            private int SourceVisibleRows()
            {
                int listTop = _contentTop + 28;
                int bottom = _toolbarTop - 12;
                return Math.Max(1, (bottom - listTop - 22) / SourceRowH);
            }

            private string WarpInfo()
            {
                string npc = _owner._state.CurrentNpcName;
                if (string.IsNullOrEmpty(npc)
                    || !_owner._pathStore.Breaks.TryGetValue(npc, out var breaks)
                    || breaks.Count == 0)
                    return "—";

                int index = Math.Abs(_owner._devWarpIndex) % breaks.Count;
                return $"{index + 1}/{breaks.Count}";
            }
        }
    }
}
