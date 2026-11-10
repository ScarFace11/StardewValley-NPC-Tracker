using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using NpcTrackerMod.Core;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Визуализирует маршруты и позиции NPC через TileRenderer. Не хранит данных — только читает NpcPathStore и пишет в TileRenderer.</summary>
    public class RouteRenderer
    {
        private readonly IMonitor _monitor;
        private readonly ModState _state;
        private readonly NpcPathStore _store;
        private readonly TileRenderer _tiles;
        private readonly ModConfig _config;
        private readonly ITranslationHelper _i18n;

        // Переиспользуемый буфер для TimeFilter — не создаётся каждый кадр
        private readonly Dictionary<string, HashSet<TilePoint>> _timedPathBuffer
            = new Dictionary<string, HashSet<TilePoint>>();

        // Цвета стартового и конечного тайла пошагового маршрута.
        private static readonly Color StepStartColor = new Color(30, 185, 215);  // холодный — откуда стартует
        private static readonly Color StepEndColor   = new Color(215, 100, 0);   // тёплый — куда придёт
        private static readonly Color BreakColor     = new Color(220, 50, 40);   // обрыв маршрута в отладке

        // Кеш распарсенных цветов из конфига — пересчитывается только при смене строки конфига, а не при каждом вызове ParseColor() на каждый тайл…
        private string _cachedRouteColorName;
        private Color  _cachedRouteColor = Color.Green;
        private string _cachedPositionColorName;
        private Color  _cachedPositionColor = Color.Blue;

        // Кеш строки локализации — не нужно обращаться к i18n каждый кадр на каждого NPC.
        private string _hereNowLabel;

        // Кеш подписи «до времени»: одна и та же строка повторяется для всех NPC с тем же слотом.
        private int    _cachedUpToTime = int.MinValue;
        private string _cachedUpToLabel;

        public RouteRenderer(
            IMonitor monitor,
            ModState state,
            NpcPathStore store,
            TileRenderer tiles,
            ModConfig config,
            ITranslationHelper i18n = null)
        {
            _monitor = monitor;
            _state = state;
            _store = store;
            _tiles = tiles;
            _config = config;
            _i18n = i18n;
        }

        // ── Локализация ───────────────────────────────────────────────────────────

        /// <summary>Возвращает перевод по ключу с необязательными токенами.</summary>
        private string T(string key, object tokens = null) =>
            LocalizationHelper.Get(_i18n, key, tokens);

        // ── Кеш цветов ────────────────────────────────────────────────────────────

        /// <summary>Возвращает кешированный цвет маршрута. Перепарсивает только если строка конфига изменилась.</summary>
        private Color RouteColor
        {
            get
            {
                if (_config.RouteColor != _cachedRouteColorName)
                {
                    _cachedRouteColorName = _config.RouteColor;
                    _cachedRouteColor     = ModConfig.ParseColor(_config.RouteColor, Color.Green);
                }
                return _cachedRouteColor;
            }
        }

        /// <summary>Возвращает кешированный цвет позиции NPC. Перепарсивает только если строка конфига изменилась.</summary>
        private Color PositionColor
        {
            get
            {
                if (_config.PositionColor != _cachedPositionColorName)
                {
                    _cachedPositionColorName = _config.PositionColor;
                    _cachedPositionColor     = ModConfig.ParseColor(_config.PositionColor, Color.Blue);
                }
                return _cachedPositionColor;
            }
        }

        /// <summary>Возвращает кешированную строку "здесь сейчас". Инициализируется один раз — i18n не меняется во время сессии.</summary>
        private string HereNowLabel => _hereNowLabel ?? (_hereNowLabel = T("route.hereNow"));

        // ── Публичный API ────────────────────────────────────────────────────────

        /// <summary>Регистрирует в TileRenderer зелёные тайлы маршрута NPC. Учитывает SwitchGlobalNpcPath и TimeFilter.</summary>
        public void DrawRoute(NPC npc)
        {
            try
            {
                if (!_state.SwitchGetNpcPath || npc == null) return;

                // Пошаговый режим перехватывает управление до стандартной логики.
                if (_state.RouteStepMode && !_state.SwitchGlobalNpcPath)
                {
                    DrawStepRoute(npc);
                    return;
                }

                string timeLabel = null;
                Dictionary<string, HashSet<TilePoint>> pathData = null;

                if (_state.SwitchGlobalNpcPath)
                {
                    // Маршрут мог ещё не построиться: рисуем то, что есть, без спама в лог.
                    if (!_store.GlobalPaths.TryGetValue(npc.Name, out pathData) || pathData == null)
                        return;
                }
                else if (_state.TimeFilter >= 0 &&
                         _store.TimedDayPaths.TryGetValue(npc.Name, out var timedPath) &&
                         timedPath.Count > 0)
                {
                    _timedPathBuffer.Clear();
                    int lastTime = -1;
                    // Обычный цикл вместо LINQ-Where — нет аллокаций каждый кадр.
                    foreach (var kvp in timedPath)
                    {
                        if (kvp.Key > _state.TimeFilter) continue;
                        foreach (var loc in kvp.Value)
                        {
                            if (!_timedPathBuffer.TryGetValue(loc.Key, out var pts))
                                _timedPathBuffer[loc.Key] = new HashSet<TilePoint>(loc.Value);
                            else
                                pts.UnionWith(loc.Value);
                        }
                        lastTime = kvp.Key;
                    }
                    if (_timedPathBuffer.Count == 0) return;

                    if (lastTime != _cachedUpToTime)
                    {
                        _cachedUpToTime  = lastTime;
                        _cachedUpToLabel = T("route.upTo", new { time = FormatTime(lastTime) });
                    }
                    timeLabel = _cachedUpToLabel;
                    pathData = _timedPathBuffer;
                }
                else
                {
                    if (!_store.DayPaths.TryGetValue(npc.Name, out pathData) || pathData == null)
                        _store.GlobalPaths.TryGetValue(npc.Name, out pathData);
                }

                if (pathData == null) return;

                var routeColor = RouteColor;

                // Определяем локацию для отрисовки тайлов:
                string drawLocation = Game1.currentLocation?.Name ?? string.Empty;
                if (pathData.TryGetValue(drawLocation, out var tileSet))
                {
                    foreach (var coord in tileSet)
                    {
                        var tile = new Point(coord.X, coord.Y);
                        _tiles.MarkTile(tile, routeColor, 2);
                        _tiles.RegisterOwner(tile, npc.Name, timeLabel);
                    }
                }

                if (_config.DebugRouteBreaks)
                    DrawBreaks(npc, drawLocation);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка отрисовки маршрута {npc?.Name}: {ex.Message}", LogLevel.Error);
            }
        }

        /// <summary>Красные кресты там, где дневной маршрут обрывается без перехода: видно, где расписание ломается.</summary>
        private void DrawBreaks(NPC npc, string location)
        {
            if (!_store.Breaks.TryGetValue(npc.Name, out var breaks) || breaks == null) return;

            foreach (var (loc, from, to, noWarp) in breaks)
            {
                if (!string.Equals(loc, location, StringComparison.Ordinal)) continue;

                MarkBreak(from, npc.Name, T("route.break"));

                // Варп не найден — показываем линию до следующей точки, а не один крест.
                if (!noWarp || (from.X == to.X && from.Y == to.Y)) continue;

                int dx = Math.Abs(to.X - from.X), sx = from.X < to.X ? 1 : -1;
                int dy = -Math.Abs(to.Y - from.Y), sy = from.Y < to.Y ? 1 : -1;
                int err = dx + dy;
                int x = from.X, y = from.Y;

                for (int guard = 0; guard < 512; guard++)
                {
                    MarkBreak(new TilePoint(x, y), npc.Name, T("route.gap"));
                    if (x == to.X && y == to.Y) break;

                    int e2 = 2 * err;
                    if (e2 >= dy) { err += dy; x += sx; }
                    if (e2 <= dx) { err += dx; y += sy; }
                }
            }
        }

        /// <summary>Помечает тайл обрыва и подписывает его для тултипа.</summary>
        private void MarkBreak(TilePoint tile, string npcName, string label)
        {
            var point = new Point(tile.X, tile.Y);
            _tiles.MarkTile(point, BreakColor, 3);
            _tiles.RegisterOwner(point, npcName, label);
        }

        /// <summary>Рисует синий тайл на текущей позиции NPC и убирает его с предыдущей.</summary>
        public void DrawPositionTile(NPC npc)
        {
            if (Game1.currentLocation != npc.currentLocation) return;

            int half = _tiles.TileSize / 2;
            var currentTile = new Point(
                (int)Math.Floor((npc.Position.X + half) / _tiles.TileSize),
                (int)Math.Floor((npc.Position.Y + half) / _tiles.TileSize));

            string name = npc.Name ?? "unknown";

            if (_state.NpcPreviousPositions.TryGetValue(name, out var prev) && prev != currentTile)
                _tiles.RestorePosition(prev);

            _state.NpcPreviousPositions[name] = currentTile;
            _tiles.MarkNpcPosition(currentTile, PositionColor, 1);
            _tiles.RegisterOwner(currentTile, name, HereNowLabel);
        }

        // ── Утилита ───────────────────────────────────────────────────────────────

        /// <summary>Форматирует игровое время: 930 → "09:30".</summary>
        public static string FormatTime(int gameTime)
        {
            int display = gameTime >= 2400 ? gameTime - 2400 : gameTime;
            return $"{display / 100:D2}:{display % 100:D2}";
        }

        // ── Пошаговый режим ───────────────────────────────────────────────────────

        /// <summary>Отображает один временной слот маршрута NPC. Если выбран вариант расписания — использует VariantTimedPaths.</summary>
        private void DrawStepRoute(NPC npc)
        {
            // Шаги считает RouteStepInfo: навигатор в меню не должен зависеть от того, включена ли отрисовка.
            bool useVariant = RouteStepInfo.UseVariant(_store, _state, npc.Name);
            List<int> keys  = RouteStepInfo.GetKeys(_store, _state, npc.Name, useVariant);

            // Состояние навигатора пишет только NPC из CurrentNpcName, иначе при нескольких выбранных шаг прыгал бы между ними.
            if (npc.Name == _state.CurrentNpcName)
                RouteStepInfo.Refresh(_store, _state, npc.Name, keys);

            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timedPath;

            if (useVariant)
                _store.VariantTimedPaths[npc.Name].TryGetValue(_state.SelectedVariantKey, out timedPath);
            else
                _store.TimedDayPaths.TryGetValue(npc.Name, out timedPath);

            if (keys.Count == 0)
            {
                // Тайминговых данных нет — для варианта просто ждём построения;
                if (useVariant) return;

                if (!_store.DayPaths.TryGetValue(npc.Name, out var fallback) || fallback == null)
                    return;

                string targetLoc = _state.SwitchTargetLocations
                    ? (Game1.player.currentLocation?.Name ?? string.Empty)
                    : (npc.currentLocation?.Name ?? string.Empty);

                if (fallback.TryGetValue(targetLoc, out var fallbackTiles))
                {
                    var routeColor = RouteColor;
                    foreach (var coord in fallbackTiles)
                    {
                        var tile = new Point(coord.X, coord.Y);
                        _tiles.MarkTile(tile, routeColor, 2);
                        _tiles.RegisterOwner(tile, npc.Name, null);
                    }
                }
                return;
            }

            // Шаг берём по индексу навигатора, но зажат он в диапазон ключей именно этого NPC.
            int idx     = Math.Max(0, Math.Min(_state.RouteStepIndex, keys.Count - 1));
            int timeKey = keys[idx];

            if (timedPath == null || !timedPath.TryGetValue(timeKey, out var stepPath))
                return;

            string targetLocation = _state.SwitchTargetLocations
                ? (Game1.player.currentLocation?.Name ?? string.Empty)
                : (npc.currentLocation?.Name ?? string.Empty);

            if (!stepPath.TryGetValue(targetLocation, out var tileSet))
                return;

            // Метка для тултипа: время и порядковый номер шага.
            string label = $"{FormatTime(timeKey)}  ({idx + 1}/{keys.Count})";
            var stepRouteColor = RouteColor;
            foreach (var coord in tileSet)
            {
                var tile = new Point(coord.X, coord.Y);
                _tiles.MarkTile(tile, stepRouteColor, 2);
                _tiles.RegisterOwner(tile, npc.Name, label);
            }

            // Стрелки направления: порядок тайлов сохранён при построении шага.
            if (_state.ShowStepArrows
                && TryGetOrderedStep(useVariant, npc.Name, timeKey, targetLocation, out var ordered))
                DrawStepArrows(ordered);

            // Стартовый/конечный тайлы только для активного дневного расписания
            if (!useVariant)
                DrawStepEndpoints(npc, keys, idx, timeKey, targetLocation, label);
        }

        /// <summary>Берёт упорядоченный путь шага для текущей локации.</summary>
        private bool TryGetOrderedStep(bool useVariant, string npcName, int timeKey,
            string location, out List<TilePoint> ordered)
        {
            ordered = null;
            if (string.IsNullOrEmpty(npcName) || string.IsNullOrEmpty(location)) return false;

            if (useVariant)
            {
                return _store.VariantTimedSteps.TryGetValue(npcName, out var variants)
                    && variants.TryGetValue(_state.SelectedVariantKey, out var steps)
                    && steps.TryGetValue(timeKey, out var byLocation)
                    && byLocation.TryGetValue(location, out ordered);
            }

            return _store.TimedDaySteps.TryGetValue(npcName, out var daySteps)
                && daySteps.TryGetValue(timeKey, out var dayByLocation)
                && dayByLocation.TryGetValue(location, out ordered);
        }

        /// <summary>Ставит стрелку на каждый тайл шага; последний тайл держит направление предыдущего.</summary>
        private void DrawStepArrows(List<TilePoint> ordered)
        {
            if (ordered == null || ordered.Count < 2) return;

            int previousDirection = -1;
            for (int i = 0; i < ordered.Count; i++)
            {
                var from = ordered[i];
                int direction = previousDirection;

                if (i + 1 < ordered.Count)
                {
                    var to = ordered[i + 1];
                    int dx = to.X - from.X;
                    int dy = to.Y - from.Y;

                    // Разрыв между локациями не превращаем в стрелку через полкарты.
                    if (Math.Abs(dx) <= 1 && Math.Abs(dy) <= 1)
                    {
                        direction = dx > 0 ? 1 : dx < 0 ? 3 : dy < 0 ? 0 : 2;
                        previousDirection = direction;
                    }
                }

                if (direction >= 0)
                    _tiles.MarkStepArrow(new Point(from.X, from.Y), direction);
            }
        }

        /// <summary>Отмечает стартовый и конечный тайлы текущего шага маршрута особыми цветами.</summary>
        private void DrawStepEndpoints(
            NPC npc, List<int> keys, int idx, int timeKey,
            string targetLocation, string label)
        {
            if (npc.Schedule == null) return;

            // Конечный тайл: куда NPC придёт в конце этого шага.
            if (npc.Schedule.TryGetValue(timeKey, out var entry)
                && entry.targetLocationName == targetLocation)
            {
                _tiles.MarkTile(entry.targetTile, StepEndColor, 3);
                _tiles.RegisterOwner(entry.targetTile, npc.Name, label);
            }

            // Стартовый тайл: конечная точка предыдущего шага.
            if (idx <= 0) return;

            int prevKey = keys[idx - 1];
            if (npc.Schedule.TryGetValue(prevKey, out var prevEntry)
                && prevEntry.targetLocationName == targetLocation)
            {
                _tiles.MarkTile(prevEntry.targetTile, StepStartColor, 3);
                _tiles.RegisterOwner(prevEntry.targetTile, npc.Name, label);
            }
        }
    }
}
