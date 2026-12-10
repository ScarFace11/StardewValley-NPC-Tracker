using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Buildings;
using xTile.Layers;
using xTile.Tiles;

namespace NpcTrackerMod.UI
{
    /// <summary>Собирает превью локации: слои карты и постройки рисуются в текстуру один раз.</summary>
    internal static class LocationMapPreview
    {
        private const int TilePixels      = 16;
        private const int MaxTextureSize  = 2048;

        // Текстура здания нарисована в 4 раза крупнее тайла карты: 64 px на клетку.
        private const int BuildingPixelZoom = 4;

        private static readonly Dictionary<string, Texture2D> SheetCache
            = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        // Слои самой карты: остальное (AlwaysFront) — наложения поверх игрока, в превью они лишние.
        private static readonly HashSet<string> WorldLayers
            = new HashSet<string>(StringComparer.Ordinal) { "Back", "Buildings", "Paths", "Front" };

        private static RenderTarget2D _target;
        private static string _key;
        private static int _width;
        private static int _height;

        /// <summary>Готовая текстура превью (null, пока карта не построена).</summary>
        public static Texture2D Texture => _target;

        /// <summary>Освобождает RenderTarget и ссылки на листы при смене сохранения.</summary>
        public static void ClearCache()
        {
            _target?.Dispose();
            _target = null;
            _key = null;
            BuiltLocation = null;
            _width = 0;
            _height = 0;
            SheetCache.Clear();
        }

        /// <summary>Локация, чья карта лежит в текстуре: по ней проверяется, что рисуется нужный участок.</summary>
        public static string BuiltLocation { get; private set; }

        /// <summary>Ширина карты в пикселях текстуры.</summary>
        public static int MapWidth => _width;

        /// <summary>Высота карты в пикселях текстуры.</summary>
        public static int MapHeight => _height;

        /// <summary>Строит превью при первом наведении; вызывается из update, пока SpriteBatch не активен.</summary>
        public static void Ensure(string locationName)
        {
            var location = Game1.getLocationFromName(locationName);
            var map = location?.map;
            if (map == null) return;

            string key = locationName + "|" + map.GetHashCode();
            if (_target != null && _key == key) return;

            int columns = 0, rows = 0;
            foreach (Layer layer in map.Layers)
            {
                columns = Math.Max(columns, layer.LayerWidth);
                rows    = Math.Max(rows, layer.LayerHeight);
            }
            if (columns <= 0 || rows <= 0) return;

            int pixelW = Math.Min(MaxTextureSize, columns * TilePixels);
            int pixelH = Math.Min(MaxTextureSize, rows * TilePixels);

            RenderTarget2D target = null;
            RenderTargetBinding[] previous = null;
            bool bound = false;
            try
            {
                var device = Game1.graphics.GraphicsDevice;
                target = new RenderTarget2D(device, pixelW, pixelH, false,
                    SurfaceFormat.Color, DepthFormat.None);

                previous = device.GetRenderTargets();
                device.SetRenderTarget(target);
                bound = true;
                device.Clear(new Color(24, 18, 12));

                using (var batch = new SpriteBatch(device))
                {
                    batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
                    DrawLayers(batch, location);
                    batch.End();
                }

                _target?.Dispose();
                _target        = target;
                target         = null;
                _key           = key;
                BuiltLocation  = locationName;
                _width  = pixelW;
                _height = pixelH;
            }
            catch
            {
                // Превью необязательно: при ошибке остаётся прежняя карта или пустое окно.
            }
            finally
            {
                try
                {
                    if (bound && Game1.graphics != null)
                        Game1.graphics.GraphicsDevice.SetRenderTarget(previous != null && previous.Length > 0
                            ? previous[0].RenderTarget as RenderTarget2D
                            : null);
                }
                catch
                {
                    // Восстановление цели не должно скрывать исходную ошибку построения.
                }
                target?.Dispose();
            }
        }

        private static void DrawLayers(SpriteBatch batch, GameLocation location)
        {
            foreach (Layer layer in location.map.Layers)
            {
                if (!WorldLayers.Contains(layer.Id)) continue;

                for (int x = 0; x < layer.LayerWidth; x++)
                {
                    for (int y = 0; y < layer.LayerHeight; y++)
                        DrawTile(batch, layer.Tiles[x, y], x, y);
                }
            }

            // Постройки лежат вне слоёв карты: без них в городе видны только дороги.
            DrawBuildings(batch, location);
        }

        /// <summary>Рисует тайл карты; у анимированного берётся первый кадр, иначе клетка пропадала.</summary>
        private static void DrawTile(SpriteBatch batch, Tile tile, int x, int y)
        {
            if (tile is AnimatedTile animated)
            {
                StaticTile[] frames = animated.TileFrames;
                if (frames == null || frames.Length == 0) return;
                tile = frames[0];
            }

            if (!(tile is StaticTile staticTile)) return;

            var sheet = staticTile.TileSheet;
            if (sheet == null) return;

            var texture = GetSheetTexture(sheet);
            if (texture == null) return;

            int index = staticTile.TileIndex;
            if (index < 0) return;

            int sheetWidth = Math.Max(1, sheet.SheetWidth);
            int tileW = Math.Max(1, sheet.TileSize.Width);
            int tileH = Math.Max(1, sheet.TileSize.Height);

            // Промежутки и поля листа учитываются так же, как в самом xTile: без них тайлы съезжают по листу.
            int spacingX = Math.Max(0, sheet.Spacing.Width);
            int spacingY = Math.Max(0, sheet.Spacing.Height);
            int marginX  = Math.Max(0, sheet.Margin.Width);
            int marginY  = Math.Max(0, sheet.Margin.Height);

            int sourceX = marginX + index % sheetWidth * (tileW + spacingX);
            int sourceY = marginY + index / sheetWidth * (tileH + spacingY);
            var source = new Rectangle(sourceX, sourceY, tileW, tileH);
            // Тайл за пределами текстуры — верный признак, что лист не совпал с её описанием.
            if (source.X < 0 || source.Y < 0
                || source.Right > texture.Width || source.Bottom > texture.Height)
                return;

            // Карта рисуется по одному тайл-пикселю сетки, как в игре.
            batch.Draw(texture,
                new Rectangle(x * TilePixels, y * TilePixels, tileW, tileH),
                source, Color.White);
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
                int bottom = (bounds.Y + bounds.Height) * TilePixels;

                batch.Draw(texture,
                    new Rectangle(bounds.X * TilePixels, bottom - height, width, height),
                    source, Color.White);
            }
        }

        /// <summary>Текстура листа по имени ассета: SMAPI уже приводит пути листов модовых карт к формату контента.</summary>
        private static Texture2D GetSheetTexture(TileSheet sheet)
        {
            if (sheet == null) return null;

            string assetName = sheet.ImageSource;
            if (string.IsNullOrEmpty(assetName)) return null;
            if (SheetCache.TryGetValue(assetName, out var texture)) return texture;

            try
            {
                texture = Game1.content.Load<Texture2D>(assetName);
            }
            catch
            {
                texture = null;
            }

            // Ошибку загрузки не кешируем: контент может стать доступен позже.
            if (texture != null)
                SheetCache[assetName] = texture;
            return texture;
        }
    }
}
