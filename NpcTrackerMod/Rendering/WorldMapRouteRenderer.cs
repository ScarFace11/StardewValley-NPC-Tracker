using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.WorldMaps;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Рисует маршруты, которые сейчас показывает мир, на игровой карте из GameMenu.</summary>
    internal sealed class WorldMapRouteRenderer
    {
        private const int MarkerSize = 5;
        private const int MarkerRadius = MarkerSize / 2;

        // Пунктир между варпами: штрих, пробел и толщина в экранных пикселях карты.
        private const int DashLength = 6;
        private const int DashGap    = 5;
        private const int DashSize   = 3;

        private readonly NpcPathStore _store;
        private readonly NpcRegistry _registry;
        private readonly ModState _state;
        private readonly ModConfig _config;
        private readonly IMonitor _monitor;

        private readonly List<Point> _points = new List<Point>();
        private readonly HashSet<Point> _seen = new HashSet<Point>();
        private readonly Dictionary<Point, HashSet<string>> _pointOwners
            = new Dictionary<Point, HashSet<string>>();
        // Цвет каждого NPC из общего списка: он не зависит от текущего выбора.
        private readonly Dictionary<string, Color> _routeColors
            = new Dictionary<string, Color>(StringComparer.Ordinal);

        // Цвет из спрайта считается один раз на NPC; текстура в ключе, чтобы смена спрайта пересчиталась.
        private readonly Dictionary<string, (Texture2D Texture, int[] Colors)> _spriteColors
            = new Dictionary<string, (Texture2D, int[])>(StringComparer.Ordinal);
        private readonly List<Point> _dashPoints = new List<Point>();

        private string _cacheKey;
        private string _loggedSeason;
        private Texture2D _overlay;

        public WorldMapRouteRenderer(NpcPathStore store, NpcRegistry registry,
            ModState state, ModConfig config, IMonitor monitor = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _monitor = monitor;
        }

        /// <summary>true, если дневной или общий маршрут NPC даёт хоть одну точку на этой карте.</summary>
        public bool HasPointOnMap(MapPage page, string npcName)
        {
            if (page?.mapRegion == null || string.IsNullOrEmpty(npcName)) return false;

            if (!_store.DayPaths.TryGetValue(npcName, out var segments) || segments == null)
            {
                if (!_store.GlobalPaths.TryGetValue(npcName, out segments) || segments == null)
                    return false;
            }

            // Ни одного тайла — сразу выход: перебор тысяч клеток на каждую строку панели не нужен.
            if (segments.Count == 0) return false;

            var locations = new Dictionary<string, GameLocation>(StringComparer.Ordinal);
            foreach (var pair in segments)
            {
                if (pair.Value == null) continue;

                foreach (var tile in pair.Value)
                    if (TryGetMapPoint(page, pair.Key, tile, locations, out _)) return true;
            }

            return false;
        }

        /// <summary>Границы нарисованной легенды; клики по ней не выбирают скрытый маршрут.</summary>
        public Rectangle PanelBounds { get; set; } = Rectangle.Empty;

        /// <summary>NPC под курсором в списке: его маршрут виден без добавления в избранное.</summary>
        public string HoverNpc { get; set; }

        /// <summary>Рисует точки маршрута на карте с учётом текущего кэша.</summary>
        /// <returns>true, если поверх карты нарисована хотя бы одна точка.</returns>
        public bool Draw(SpriteBatch batch, MapPage page)
        {
            if (batch == null || page?.mapRegion == null || !_state.EnableDisplay) return false;
            if (string.IsNullOrEmpty(page.mapRegion.Id)) return false;

            string key = CacheKey(page);
            if (!string.Equals(key, _cacheKey, StringComparison.Ordinal))
            {
                _cacheKey = key;
                Rebuild(page);
                BuildOverlay(page, batch.GraphicsDevice);
                LogSeasonIfChanged(page);
            }

            // Наведение приглушает карту сильнее избранного: маршрут одного NPC читается без помех.
            int dim = !string.IsNullOrEmpty(HoverNpc) ? 120
                : _state.SelectedNpcNames.Count > 0 ? 64 : 0;
            if (dim > 0)
            {
                Rectangle mapRect = MapRect(page);
                if (mapRect.Width > 0 && mapRect.Height > 0)
                    batch.Draw(Game1.staminaRect, mapRect, new Color(0, 0, 0, dim));
            }

            if (_points.Count == 0 || _overlay == null)
            {
                PanelBounds = Rectangle.Empty;
                return false;
            }

            // Точки запечены в одну текстуру: один Draw вместо тысяч прямоугольников в кадре.
            batch.Draw(_overlay, new Vector2(page.mapBounds.X, page.mapBounds.Y), Color.White);
            return true;
        }

        /// <summary>Прямоугольник нарисованной карты: базовая текстура в масштабе 4, иначе границы региона.</summary>
        private static Rectangle MapRect(MapPage page)
        {
            MapAreaTexture baseTexture = page.mapRegion.GetBaseTexture();
            if (baseTexture != null)
                return baseTexture.GetOffsetMapPixelArea(page.mapBounds.X, page.mapBounds.Y);

            return new Rectangle(page.mapBounds.X, page.mapBounds.Y,
                page.mapBounds.Width * WorldMapProjection.MapPixelZoom,
                page.mapBounds.Height * WorldMapProjection.MapPixelZoom);
        }

        private bool StepOnlyCurrent =>
            _state.RouteStepMode && !_state.SwitchGlobalNpcPath;

        private string CacheKey(MapPage page)
        {
            var bounds = page.mapBounds;

            return string.Join("|",
                page.mapRegion.Id,
                bounds.X, bounds.Y, bounds.Width, bounds.Height,
                _store.Revision,
                DisplayedNamesKey(),
                _state.SwitchTargetNPC,
                _state.StepNpc ?? string.Empty,
                _state.SwitchGlobalNpcPath,
                _state.RouteStepMode,
                _state.RouteStepIndex,
                _state.TimeFilter,
                _state.SelectedVariantKey ?? string.Empty,
                HoverNpc ?? string.Empty,
                // Цвет общих точек зависит от текущего NPC: без него оверлей держал старый цвет.
                _state.CurrentNpcName ?? string.Empty,
                _config.MapRoutesSingleColor,
                _config.RouteColor,
                _config.NpcRouteStylesVersion,
                _registry.TotalNpcListVersion,
                Game1.currentSeason);
        }

        /// <summary>Одна строка на сезон: по ней видно, что оверлей собран заново после смены сезона.</summary>
        private void LogSeasonIfChanged(MapPage page)
        {
            string season = Game1.currentSeason;
            if (string.Equals(season, _loggedSeason, StringComparison.Ordinal)) return;

            _loggedSeason = season;
            _monitor?.Log(
                $"Карта маршрутов: сезон {season}, регион {page.mapRegion.Id}, точек {_points.Count}.",
                LogLevel.Info);
        }

        /// <summary>Короткий ключ набора NPC: версия меняется только при изменении состава.</summary>
        private string DisplayedNamesKey()
        {
            if (StepOnlyCurrent)
                return _state.StepNpc ?? string.Empty;

            if (!_state.SwitchTargetNPC)
                return "all:" + _registry.TotalNpcListVersion;

            return "selected:" + _state.SelectedNpcVersion;
        }

        /// <summary>NPC, чьи маршруты сейчас отображает мир: шаг, выбранные или все.</summary>
        private IEnumerable<string> DisplayedNpcNames()
        {
            // Наведение показывает только маршрут этого NPC, даже когда никто не выбран.
            if (!string.IsNullOrEmpty(HoverNpc))
            {
                yield return HoverNpc;
                yield break;
            }

            if (StepOnlyCurrent)
            {
                string stepNpc = _state.StepNpc;
                if (!string.IsNullOrEmpty(stepNpc))
                    yield return stepNpc;
                yield break;
            }

            IEnumerable<string> names = _state.SwitchTargetNPC
                ? _state.SelectedNpcNames
                : _registry.TotalNpcList;

            foreach (string name in names)
            {
                if (!string.IsNullOrEmpty(name))
                    yield return name;
            }
        }

        /// <summary>Назначает цвет каждому NPC из общего списка: спрайт NPC, иначе палитра.</summary>
        private void BuildRouteColors()
        {
            _routeColors.Clear();

            Color shared = ModConfig.ParseColor(_config.RouteColor, Color.Green);
            var names = _registry.TotalNpcList
                .Where(name => !string.IsNullOrEmpty(name))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();

            if (_config.MapRoutesSingleColor)
            {
                foreach (string name in names)
                    _routeColors[name] = RouteStyle.ColorFor(_config, name,
                        _state.SelectedNpcNames.Contains(name), shared);
                return;
            }

            var slots = MapRoutePalette.Assign(names);
            var preferred = new int[names.Count][];
            var fallback = new int[names.Count];
            for (int i = 0; i < names.Count; i++)
            {
                preferred[i] = SpriteColors(names[i]);
                MapRouteColor mapped = MapRoutePalette.ColorAt(slots[names[i]]);
                fallback[i] = mapped.Packed;
            }

            int[] colors = NpcRouteColor.Assign(preferred, fallback);
            for (int i = 0; i < names.Count; i++)
            {
                int packed = colors[i];
                _routeColors[names[i]] = RouteStyle.ColorFor(_config, names[i],
                    _state.SelectedNpcNames.Contains(names[i]),
                    new Color((packed >> 16) & 0xFF, (packed >> 8) & 0xFF, packed & 0xFF));
            }
        }

        /// <summary>Цвета спрайта NPC по уровням; пусто — текстуры нет или пиксели не дали цвета.</summary>
        private int[] SpriteColors(string npcName)
        {
            Texture2D texture = _registry.FindNpc(npcName)?.Sprite?.Texture;
            if (texture == null) return Array.Empty<int>();

            if (_spriteColors.TryGetValue(npcName, out var cached)
                && ReferenceEquals(cached.Texture, texture))
                return cached.Colors;

            int[] colors = Array.Empty<int>();
            try
            {
                var data = new Color[texture.Width * texture.Height];
                texture.GetData(data);
                var pixels = new int[data.Length];
                for (int i = 0; i < data.Length; i++)
                    pixels[i] = data[i].A << 24 | data[i].R << 16 | data[i].G << 8 | data[i].B;
                colors = NpcRouteColor.Candidates(pixels, texture.Width);
            }
            catch
            {
                // Текстура могла выгрузиться между тиками: пустой цвет не кешируем, повторим позже.
                return Array.Empty<int>();
            }

            _spriteColors[npcName] = (texture, colors);
            return colors;
        }

        /// <summary>Цвет маршрута NPC для панели; false — маршрута нет или он скрыт.</summary>
        public bool TryGetColor(string npcName, out Color color)
        {
            color = default;
            if (string.IsNullOrEmpty(npcName)
                || RouteStyle.IsHidden(_config, npcName, _state.SelectedNpcNames.Contains(npcName)))
                return false;

            return _store.HasRoute(npcName) && _routeColors.TryGetValue(npcName, out color);
        }

        /// <summary>Возвращает NPC, чьи маршруты попадают под экранную точку.</summary>
        public bool TryGetOwnersAt(int screenX, int screenY, out List<string> names)
        {
            names = null;
            if (_pointOwners.Count == 0) return false;

            var found = new HashSet<string>(StringComparer.Ordinal);
            for (int y = screenY - MarkerRadius; y <= screenY + MarkerRadius; y++)
            {
                for (int x = screenX - MarkerRadius; x <= screenX + MarkerRadius; x++)
                {
                    if (_pointOwners.TryGetValue(new Point(x, y), out var owners))
                        found.UnionWith(owners);
                }
            }

            if (found.Count == 0) return false;

            names = found.OrderBy(n => n, StringComparer.Ordinal).ToList();
            return true;
        }

        private void Rebuild(MapPage page)
        {
            _points.Clear();
            _seen.Clear();
            _pointOwners.Clear();
            _dashPoints.Clear();
            PanelBounds = Rectangle.Empty;

            var names = DisplayedNpcNames().ToList();
            BuildRouteColors();

            var locations = new Dictionary<string, GameLocation>(StringComparer.Ordinal);
            var timeFilterBuffer = new Dictionary<string, HashSet<TilePoint>>(StringComparer.Ordinal);

            foreach (string npcName in names)
            {
                // Скрытый маршрут не попадает на карту; скрытие действует только в избранном.
                if (RouteStyle.IsHidden(_config, npcName, _state.SelectedNpcNames.Contains(npcName)))
                    continue;

                RouteTileSelection selection = RouteTileSelector.Select(
                    _store, _state, npcName, timeFilterBuffer);
                if (!selection.HasSegments) continue;

                AddSegments(page, npcName, selection.Segments, locations);

                // Правило одно для всех режимов: линия только между двумя показанными концами варпа.
                AddWarpLinks(page, npcName, selection.Segments, locations);
            }
        }

        private void AddSegments(MapPage page, string npcName,
            Dictionary<string, HashSet<TilePoint>> segments,
            Dictionary<string, GameLocation> locations)
        {
            if (segments == null) return;

            foreach (var pair in segments)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value == null) continue;

                GameLocation location = GetLocation(pair.Key, locations);
                if (location == null) continue;

                foreach (var tile in pair.Value)
                    AddPoint(page, npcName, location, tile);
            }
        }

        private static GameLocation GetLocation(string name, Dictionary<string, GameLocation> cache)
        {
            if (cache.TryGetValue(name, out var cached)) return cached;

            var location = Game1.getLocationFromName(name);
            if (location == null && Game1.locations != null)
            {
                location = Game1.locations.FirstOrDefault(l =>
                    string.Equals(l?.Name, name, StringComparison.Ordinal)
                    || string.Equals(l?.NameOrUniqueName, name, StringComparison.Ordinal));
            }

            if (location != null) cache[name] = location;
            return location;
        }

        private static bool TryGetMapPixel(MapPage page, GameLocation location, Point tilePoint,
            out Vector2 mapPixel)
        {
            MapAreaPosition position = page.mapRegion.GetPositionData(location, tilePoint);
            if (position != null)
            {
                mapPixel = position.GetMapPixelPosition(location, tilePoint);
                return true;
            }

            // MapPage так же переносит позицию здания на его родительскую локацию.
            var building = location.ParentBuilding;
            GameLocation parent = building?.GetParentLocation();
            if (parent == null)
            {
                mapPixel = default;
                return false;
            }

            var center = new Point(
                building.tileX.Value + building.tilesWide.Value / 2,
                building.tileY.Value + building.tilesHigh.Value / 2);
            position = page.mapRegion.GetPositionData(parent, center);
            if (position == null)
            {
                mapPixel = default;
                return false;
            }

            mapPixel = position.GetMapPixelPosition(parent, center);
            return true;
        }

        private void AddPoint(MapPage page, string npcName, GameLocation location, TilePoint tile)
        {
            var tilePoint = new Point(tile.X, tile.Y);
            if (!TryGetMapPixel(page, location, tilePoint, out var mapPixel)) return;
            mapPixel = CenterMapPixel(mapPixel);
            if (!WorldMapProjection.TryProject(mapPixel.X, mapPixel.Y,
                page.mapBounds.X, page.mapBounds.Y, page.mapBounds.Width, page.mapBounds.Height,
                out int screenX, out int screenY))
                return;

            var screen = new Point(screenX, screenY);
            if (_seen.Add(screen)) _points.Add(screen);

            AddOwner(screen, npcName);
        }

        private void AddOwner(Point screen, string npcName)
        {
            if (!_pointOwners.TryGetValue(screen, out var owners))
                _pointOwners[screen] = owners = new HashSet<string>(StringComparer.Ordinal);
            owners.Add(npcName);
        }

        /// <summary>Пунктир между выходом и входом варпа, когда оба конца есть среди показанных тайлов.</summary>
        private void AddWarpLinks(MapPage page, string npcName,
            Dictionary<string, HashSet<TilePoint>> segments,
            Dictionary<string, GameLocation> locations)
        {
            if (!_store.Breaks.TryGetValue(npcName, out var breaks) || breaks == null) return;

            foreach (var (location, from, to, destination, noWarp) in breaks)
            {
                // Без найденного варпа прыжок не связан с дверью — пунктир был бы выдумкой.
                if (noWarp || string.IsNullOrEmpty(destination)) continue;

                // Обе точки должны быть в показанных сегментах: иначе пунктир ведёт к скрытой части маршрута.
                if (!Contains(segments, location, from)) continue;
                if (!Contains(segments, destination, to)) continue;

                if (!TryGetMapPoint(page, location, from, locations, out var exit)) continue;
                if (!TryGetMapPoint(page, destination, to, locations, out var entry)) continue;

                // Дверь внутри одного здания даёт почти нулевой пунктир — он только мажет карту.
                int dx = entry.X - exit.X, dy = entry.Y - exit.Y;
                if (dx * dx + dy * dy < 18 * 18) continue;

                AddDash(exit, entry, npcName);
            }
        }

        private static bool Contains(Dictionary<string, HashSet<TilePoint>> segments,
            string location, TilePoint tile) =>
            segments.TryGetValue(location, out var tiles) && tiles != null && tiles.Contains(tile);

        /// <summary>Тайл локации в экранной точке карты; false — локация или тайл вне этой карты.</summary>
        private static bool TryGetMapPoint(MapPage page, string locationName, TilePoint tile,
            Dictionary<string, GameLocation> locations, out Point screen)
        {
            screen = default;

            GameLocation location = GetLocation(locationName, locations);
            if (location == null) return false;

            if (!TryGetMapPixel(page, location, new Point(tile.X, tile.Y), out var mapPixel))
                return false;

            mapPixel = CenterMapPixel(mapPixel);
            if (!WorldMapProjection.TryProject(mapPixel.X, mapPixel.Y,
                page.mapBounds.X, page.mapBounds.Y, page.mapBounds.Width, page.mapBounds.Height,
                out int screenX, out int screenY))
                return false;

            screen = new Point(screenX, screenY);
            return true;
        }

        /// <summary>Позиция из xTile — левый верхний угол пикселя карты; сдвиг на полпикселя ставит точку на дорогу.</summary>
        private static Vector2 CenterMapPixel(Vector2 pixel) => new Vector2(
            pixel.X + WorldMapProjection.MapPixelZoom / 2f,
            pixel.Y + WorldMapProjection.MapPixelZoom / 2f);

        /// <summary>Раскладывает линию на штрихи и отдаёт их буферу, а не отдельным Draw на кадр.</summary>
        private void AddDash(Point from, Point to, string npcName)
        {
            int dx = to.X - from.X;
            int dy = to.Y - from.Y;
            int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (steps <= 0) return;

            for (int i = 0; i <= steps; i++)
            {
                if (i % (DashLength + DashGap) >= DashLength) continue;

                var point = new Point(from.X + dx * i / steps, from.Y + dy * i / steps);
                _dashPoints.Add(point);
                AddOwner(point, npcName);
            }
        }

        /// <summary>Запекает все точки в одну текстуру карты; пересобирается только при смене маршрута.</summary>
        private void BuildOverlay(MapPage page, GraphicsDevice device)
        {
            if (device == null || _points.Count == 0)
            {
                DisposeOverlay();
                return;
            }

            int width = Math.Max(1, page.mapBounds.Width * WorldMapProjection.MapPixelZoom);
            int height = Math.Max(1, page.mapBounds.Height * WorldMapProjection.MapPixelZoom);

            if (_overlay == null || _overlay.Width != width || _overlay.Height != height)
            {
                DisposeOverlay();
                _overlay = new Texture2D(device, width, height);
            }

            var pixels = new Color[width * height];

            // Штрихи идут первыми: точки маршрута перекрывают их там, где совпадают.
            foreach (var point in _dashPoints)
            {
                Color routeColor = PointColor(point);
                var dashColor = new Color((int)routeColor.R, (int)routeColor.G,
                    (int)routeColor.B, 200);
                int dashX = point.X - page.mapBounds.X - DashSize / 2;
                int dashY = point.Y - page.mapBounds.Y - DashSize / 2;

                for (int y = dashY; y < dashY + DashSize; y++)
                {
                    if (y < 0 || y >= height) continue;
                    for (int x = dashX; x < dashX + DashSize; x++)
                    {
                        if (x < 0 || x >= width) continue;
                        pixels[y * width + x] = dashColor;
                    }
                }
            }

            foreach (var point in _points)
            {
                Color routeColor = PointColor(point);
                var dotColor = new Color((int)routeColor.R, (int)routeColor.G,
                    (int)routeColor.B, 220);
                int startX = point.X - page.mapBounds.X - MarkerRadius;
                int startY = point.Y - page.mapBounds.Y - MarkerRadius;

                for (int y = startY; y < startY + MarkerSize; y++)
                {
                    if (y < 0 || y >= height) continue;
                    for (int x = startX; x < startX + MarkerSize; x++)
                    {
                        if (x < 0 || x >= width) continue;
                        pixels[y * width + x] = dotColor;
                    }
                }
            }

            _overlay.SetData(pixels);
        }

        /// <summary>Общий маркер окрашивается текущим NPC, иначе первым владельцем по имени.</summary>
        private Color PointColor(Point point)
        {
            if (!_pointOwners.TryGetValue(point, out var owners) || owners.Count == 0)
                return Color.White;

            string npcName = null;
            if (_state.SwitchTargetNPC && !string.IsNullOrEmpty(_state.CurrentNpcName)
                && owners.Contains(_state.CurrentNpcName))
                npcName = _state.CurrentNpcName;
            else
                npcName = owners.OrderBy(name => name, StringComparer.Ordinal).FirstOrDefault();

            return npcName != null && _routeColors.TryGetValue(npcName, out Color color)
                ? color
                : Color.White;
        }

        private void DisposeOverlay()
        {
            _overlay?.Dispose();
            _overlay = null;
        }
    }
}
