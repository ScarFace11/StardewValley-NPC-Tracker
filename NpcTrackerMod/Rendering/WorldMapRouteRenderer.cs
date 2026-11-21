using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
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

        private readonly NpcPathStore _store;
        private readonly NpcRegistry _registry;
        private readonly ModState _state;
        private readonly ModConfig _config;

        private readonly List<Point> _points = new List<Point>();
        private readonly HashSet<Point> _seen = new HashSet<Point>();
        private readonly Dictionary<Point, HashSet<string>> _pointOwners
            = new Dictionary<Point, HashSet<string>>();
        private readonly Dictionary<string, Color> _npcColors
            = new Dictionary<string, Color>(StringComparer.Ordinal);
        private readonly List<LegendEntry> _legend = new List<LegendEntry>();

        private string _cacheKey;
        private Texture2D _overlay;

        public WorldMapRouteRenderer(NpcPathStore store, NpcRegistry registry,
            ModState state, ModConfig config)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        /// <summary>Строка компактной легенды: NPC и его цвет на карте.</summary>
        public readonly struct LegendEntry
        {
            public LegendEntry(string npcName, Color color)
            {
                NpcName = npcName;
                Color = color;
            }

            public string NpcName { get; }
            public Color Color { get; }
        }

        /// <summary>Видимые NPC с маршрутами на текущей карте.</summary>
        public IReadOnlyList<LegendEntry> Legend => _legend;

        /// <summary>Границы нарисованной легенды; клики по ней не выбирают скрытый маршрут.</summary>
        public Rectangle LegendBounds { get; set; } = Rectangle.Empty;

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
            }

            if (_points.Count == 0 || _overlay == null)
            {
                LegendBounds = Rectangle.Empty;
                return false;
            }

            // Точки запечены в одну текстуру: один Draw вместо тысяч прямоугольников в кадре.
            batch.Draw(_overlay, new Vector2(page.mapBounds.X, page.mapBounds.Y), Color.White);
            return true;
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
                _config.MapRoutesSingleColor,
                _config.RouteColor);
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
            _npcColors.Clear();
            _legend.Clear();
            LegendBounds = Rectangle.Empty;

            var names = DisplayedNpcNames().ToList();
            if (_config.MapRoutesSingleColor)
            {
                Color shared = ModConfig.ParseColor(_config.RouteColor, Color.Green);
                foreach (string name in names)
                    _npcColors[name] = shared;
            }
            else
            {
                foreach (var pair in MapRoutePalette.Assign(names))
                {
                    MapRouteColor color = MapRoutePalette.ColorAt(pair.Value);
                    _npcColors[pair.Key] = new Color(color.R, color.G, color.B);
                }
            }

            var locations = new Dictionary<string, GameLocation>(StringComparer.Ordinal);
            var timeFilterBuffer = new Dictionary<string, HashSet<TilePoint>>(StringComparer.Ordinal);

            foreach (string npcName in names)
            {
                RouteTileSelection selection = RouteTileSelector.Select(
                    _store, _state, npcName, timeFilterBuffer);
                if (selection.HasSegments)
                    AddSegments(page, npcName, selection.Segments, locations);
            }

            BuildLegend();
        }

        /// <summary>Собирает легенду только из NPC, у которых есть точки на карте.</summary>
        private void BuildLegend()
        {
            var owners = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pointOwners in _pointOwners.Values)
                owners.UnionWith(pointOwners);

            foreach (string npcName in owners.OrderBy(name => name, StringComparer.Ordinal))
            {
                if (_npcColors.TryGetValue(npcName, out Color color))
                    _legend.Add(new LegendEntry(npcName, color));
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
            if (location == null)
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
            if (!WorldMapProjection.TryProject(mapPixel.X, mapPixel.Y,
                page.mapBounds.X, page.mapBounds.Y, page.mapBounds.Width, page.mapBounds.Height,
                out int screenX, out int screenY))
                return;

            var screen = new Point(screenX, screenY);
            if (_seen.Add(screen)) _points.Add(screen);

            if (!_pointOwners.TryGetValue(screen, out var owners))
                _pointOwners[screen] = owners = new HashSet<string>(StringComparer.Ordinal);
            owners.Add(npcName);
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

            foreach (var point in _points)
            {
                Color routeColor = PointColor(point);
                var dotColor = new Color((int)routeColor.R, (int)routeColor.G,
                    (int)routeColor.B, 190);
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

            return npcName != null && _npcColors.TryGetValue(npcName, out Color color)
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
