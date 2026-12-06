using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using xTile.Layers;
using xTile.Tiles;

namespace NpcTrackerMod.UI
{
    /// <summary>Собирает превью локации из её карты: слои Back/Buildings/Front рисуются в текстуру один раз.</summary>
    internal static class LocationMapPreview
    {
        private const int TilePixels      = 16;
        private const int MaxTextureSize  = 2048;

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
            var map = Game1.getLocationFromName(locationName)?.map;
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
                    DrawLayers(batch, map);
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

        private static void DrawLayers(SpriteBatch batch, xTile.Map map)
        {
            foreach (Layer layer in map.Layers)
            {
                if (!WorldLayers.Contains(layer.Id)) continue;

                for (int x = 0; x < layer.LayerWidth; x++)
                {
                    for (int y = 0; y < layer.LayerHeight; y++)
                    {
                        if (!(layer.Tiles[x, y] is StaticTile tile)) continue;

                        var sheet = tile.TileSheet;
                        if (sheet == null) continue;

                        var texture = GetSheetTexture(sheet);
                        if (texture == null) continue;

                        int index = tile.TileIndex;
                        if (index < 0) continue;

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
                            continue;

                        // Карта рисуется по одному тайл-пикселю сетки, как в игре.
                        batch.Draw(texture,
                            new Rectangle(x * TilePixels, y * TilePixels, tileW, tileH),
                            source, Color.White);
                    }
                }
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
