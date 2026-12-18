using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.TerrainFeatures;
using xTile.Display;
using xTile.Layers;

namespace NpcTrackerMod.UI
{
    /// <summary>Собирает превью локации: слои карты и постройки рисуются в текстуру один раз.</summary>
    internal static class LocationMapPreview
    {
        private const int TilePixels     = 16;
        // Большие уличные карты (город, пляж) шире 2048 px: прежний предел обрезал их края.
        private const int MaxTextureSize = 4096;

        // Текстура здания нарисована в 4 раза крупнее тайла карты: 64 px на клетку.
        private const int BuildingPixelZoom = 4;

        /// <summary>Слои карты для превью: «Paths» — служебные иконки, их игра не рисует; «AlwaysFront» в превью лишний.</summary>
        private static bool IsWorldLayer(Layer layer) =>
            layer.Id == "Back" || layer.Id == "Buildings" || layer.Id == "Front";

        private static RenderTarget2D _target;
        private static readonly RebuildGate _gate = new RebuildGate();
        // Версию поднимают события изменения мира: полный обход предметов в тик не нужен.
        private static readonly MapPreviewRevision _revision = new MapPreviewRevision();
        // Отпечаток содержимого считается один раз на наведение; в тике читаются только счётчики.
        private static long _content;
        private static string _contentLocation;
        private static bool _verifyContent = true;
        private static readonly List<(int X, int Y, int State)> _contentBuffer
            = new List<(int X, int Y, int State)>();
        // Ошибка одного сломанного спрайта пишется в лог один раз, а не на каждый кадр.
        private static readonly HashSet<string> _spriteFailureKeys = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Готовая текстура превью (null, пока карта не построена).</summary>
        public static Texture2D Texture => _target;

        /// <summary>Освобождает RenderTarget при смене сохранения.</summary>
        public static void ClearCache()
        {
            _target?.Dispose();
            _target = null;
            _gate.Reset();
            _revision.MarkChanged();
            _spriteFailureKeys.Clear();
            _content = 0;
            _contentLocation = null;
            _verifyContent = true;
            BuiltLocation = null;
        }

        /// <summary>Предметы, деревья или здания изменились: следующая проверка пересоберёт превью.</summary>
        public static void MarkChanged() => _revision.MarkChanged();

        /// <summary>Курсор вошёл на портрет: при следующей проверке содержимое пересчитается один раз.</summary>
        public static void BeginHover() => _verifyContent = true;

        /// <summary>Локация, чья карта лежит в текстуре: по ней проверяется, что рисуется нужный участок.</summary>
        public static string BuiltLocation { get; private set; }

        /// <summary>Ширина карты в пикселях текстуры.</summary>
        public static int MapWidth => _target?.Width ?? 0;

        /// <summary>Высота карты в пикселях текстуры.</summary>
        public static int MapHeight => _target?.Height ?? 0;

        /// <summary>Строит превью при первом наведении; вызывается из update, пока SpriteBatch не активен.</summary>
        public static void Ensure(string locationName, IMonitor monitor)
        {
            var location = Game1.getLocationFromName(locationName);
            var map = location?.map;
            if (map == null) return;

            // Другой мод может менять коллекции напрямую, без событий SMAPI: отпечаток читаем на входе на портрет.
            if (_verifyContent || !string.Equals(_contentLocation, locationName, StringComparison.Ordinal))
            {
                _content = ContentStamp(location);
                _contentLocation = locationName;
                _verifyContent = false;
            }

            // Счётчики читаются за O(1) каждый кадр: добавление и удаление видны и без событий.
            long counts = MapPreviewKey.Counts(location.objects?.Length ?? 0,
                location.terrainFeatures?.Length ?? 0, location.buildings?.Count ?? 0);

            // Ключ: локация, карта, сезон, версия мира, счётчики и отпечаток. День не нужен.
            string key = MapPreviewKey.Build(locationName, map.GetHashCode(), Game1.currentSeason,
                _revision.Value, counts, _content);
            // Сборка только при смене ключа; неудачный ключ не повторяем каждый кадр.
            if (!_gate.NeedsRebuild(key)) return;

            int columns = 0, rows = 0;
            foreach (Layer layer in map.Layers)
            {
                columns = Math.Max(columns, layer.LayerWidth);
                rows    = Math.Max(rows, layer.LayerHeight);
            }
            if (columns <= 0 || rows <= 0) return;

            int pixelW = Math.Min(MaxTextureSize, columns * TilePixels);
            int pixelH = Math.Min(MaxTextureSize, rows * TilePixels);

            var display = Game1.mapDisplayDevice;
            if (display == null)
            {
                Fail(key, monitor, locationName, "нет устройства карты");
                return;
            }

            var device = Game1.graphics.GraphicsDevice;
            RenderTarget2D target = null;
            RenderTargetBinding[] previous = null;
            bool bound = false;
            try
            {
                target = new RenderTarget2D(device, pixelW, pixelH, false,
                    SurfaceFormat.Color, DepthFormat.None);

                previous = device.GetRenderTargets();
                device.SetRenderTarget(target);
                bound = true;
                device.Clear(new Color(24, 18, 12));

                using (var batch = new SpriteBatch(device))
                {
                    batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
                        SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);

                    // Устройство карты грузит листы само: у чужих локаций их текстуры ещё не загружены.
                    map.LoadTileSheets(display);
                    DrawLayers(display, batch, location, pixelW, pixelH);
                    DrawBuildings(batch, location);
                    DrawSprites(batch, location, monitor);

                    batch.End();
                }

                _target?.Dispose();
                _target        = target;
                target         = null;
                _gate.MarkBuilt(key);
                BuiltLocation  = locationName;
            }
            catch (Exception ex)
            {
                Fail(key, monitor, locationName, ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                if (bound)
                {
                    try
                    {
                        device.SetRenderTarget(previous?.Length > 0
                            ? previous[0].RenderTarget as RenderTarget2D
                            : null);
                    }
                    catch
                    {
                        // Восстановление цели не должно скрывать исходную ошибку построения.
                    }
                }
                target?.Dispose();
            }
        }

        /// <summary>Отпечаток предметов, деревьев и зданий локации: клетка и состояние, без сеток и тайлов.</summary>
        private static long ContentStamp(GameLocation location)
        {
            _contentBuffer.Clear();

            if (location.objects != null)
            {
                foreach (var pair in location.objects.Pairs)
                    _contentBuffer.Add(((int)pair.Key.X, (int)pair.Key.Y, pair.Value?.ParentSheetIndex ?? 0));
            }

            if (location.terrainFeatures != null)
            {
                foreach (var pair in location.terrainFeatures.Pairs)
                {
                    int state = pair.Value switch
                    {
                        Tree tree => tree.growthStage.Value
                            + (tree.stump.Value ? 100 : 0)
                            + (tree.tapped.Value ? 1000 : 0),
                        _ => 0,
                    };
                    _contentBuffer.Add(((int)pair.Key.X, (int)pair.Key.Y, state));
                }
            }

            if (location.buildings != null)
            {
                foreach (Building building in location.buildings)
                {
                    if (building == null) continue;
                    _contentBuffer.Add((building.tileX.Value, building.tileY.Value,
                        building.daysOfConstructionLeft.Value));
                }
            }

            return MapPreviewKey.ContentStamp(_contentBuffer);
        }

        /// <summary>Запоминает неудачную карту, чтобы ошибка попала в лог один раз.</summary>
        private static void Fail(string key, IMonitor monitor, string locationName, string reason)
        {
            _gate.MarkFailed(key);
            monitor.Log($"Превью «{locationName}»: карта не построена ({reason}).", LogLevel.Debug);
        }

        /// <summary>Рисует слои карты тем же устройством, что и мир: сетка листа, блендинг и сезонные листы совпадают с игрой.</summary>
        private static void DrawLayers(IDisplayDevice display, SpriteBatch batch, GameLocation location,
            int pixelW, int pixelH)
        {
            var viewport = new xTile.Dimensions.Rectangle(0, 0, pixelW, pixelH);

            // Масштаб мира (4) превью не нужен: тайл остаётся 16 px, поэтому его сбрасываем на время рисования.
            int savedZoom = Layer.zoom;
            Layer.zoom = 1;
            display.BeginScene(batch);
            try
            {
                foreach (Layer layer in location.map.Layers)
                {
                    if (!IsWorldLayer(layer)) continue;
                    layer.Draw(display, viewport, xTile.Dimensions.Location.Origin, false, 1, 0f);
                }
            }
            finally
            {
                display.EndScene();
                Layer.zoom = savedZoom;
            }
        }

        /// <summary>Деревья и предметы: их рисует сама игра, в слоях карты их нет.</summary>
        private static void DrawSprites(SpriteBatch batch, GameLocation location, IMonitor monitor)
        {
            bool anyTree = false;
            if (location.terrainFeatures != null)
            {
                foreach (var pair in location.terrainFeatures.Pairs)
                {
                    if (pair.Value is Tree) { anyTree = true; break; }
                }
            }

            bool anyObject = location.objects != null;
            if (!anyTree && !anyObject) return;

            // Свой расчёт кадра спрайта разошёлся бы с игрой: рисуем её же draw в масштабе 1/4.
            batch.End();
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone, null,
                Matrix.CreateScale(1f / BuildingPixelZoom));

            // draw спрайтов считает камеру через Game1.GlobalToLocal: без сброса они уезжают за кадр.
            int viewX = Game1.viewport.X;
            int viewY = Game1.viewport.Y;
            try
            {
                Game1.viewport.X = 0;
                Game1.viewport.Y = 0;

                if (anyObject)
                {
                    foreach (var pair in location.objects.Pairs)
                    {
                        try { pair.Value?.draw(batch, (int)pair.Key.X, (int)pair.Key.Y, 1f); }
                        catch (Exception ex) { ReportSpriteFailure(monitor, location, ex); }
                    }
                }

                if (anyTree)
                {
                    foreach (var pair in location.terrainFeatures.Pairs)
                    {
                        if (pair.Value is not Tree tree) continue;
                        try { tree.draw(batch); }
                        catch (Exception ex) { ReportSpriteFailure(monitor, location, ex); }
                    }
                }
            }
            finally
            {
                Game1.viewport.X = viewX;
                Game1.viewport.Y = viewY;
                batch.End();
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                    DepthStencilState.None, RasterizerState.CullNone);
            }
        }

        /// <summary>Один спрайт может быть сломан модом: его пропускаем, причину пишем один раз.</summary>
        private static void ReportSpriteFailure(IMonitor monitor, GameLocation location, Exception ex)
        {
            string key = location.NameOrUniqueName + "|" + ex.GetType().Name + "|" + ex.Message;
            if (!_spriteFailureKeys.Add(key)) return;

            monitor.Log($"Превью «{location.NameOrUniqueName}»: спрайт пропущен ({ex.GetType().Name}: {ex.Message}).",
                LogLevel.Debug);
        }

        /// <summary>Дома и постройки локации: низ текстуры прижат к низу их клеток, как в мире.</summary>
        private static void DrawBuildings(SpriteBatch batch, GameLocation location)
        {
            if (location.buildings == null) return;

            foreach (Building building in location.buildings)
            {
                Texture2D texture = building?.texture?.Value;
                if (texture == null) continue;

                Rectangle source = building.getSourceRect();
                if (source.Width <= 0 || source.Height <= 0
                    || source.X < 0 || source.Y < 0
                    || source.Right > texture.Width || source.Bottom > texture.Height)
                    continue;

                Rectangle bounds = building.GetBoundingBox();
                if (bounds.Width <= 0 || bounds.Height <= 0) continue;

                int width = Math.Max(1, source.Width / BuildingPixelZoom);
                int height = Math.Max(1, source.Height / BuildingPixelZoom);
                // GetBoundingBox отдаёт пиксели мира (64 на клетку), а превью — 16.
                int left = bounds.X / BuildingPixelZoom;
                int bottom = (bounds.Y + bounds.Height) / BuildingPixelZoom;

                batch.Draw(texture,
                    new Rectangle(left, bottom - height, width, height),
                    source, Color.White);
            }
        }
    }
}
