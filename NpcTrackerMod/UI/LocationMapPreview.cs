using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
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

        private static IMonitor _monitor;

        // Листы каждой локации пишутся в лог один раз: по нему видно, какой лист не совпал с текстурой.
        private static readonly HashSet<string> LoggedLocations
            = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Даёт превью доступ к логу SMAPI для разового разбора листов.</summary>
        public static void Init(IMonitor monitor) => _monitor = monitor;

        // Слои самой карты: остальное (AlwaysFront) — наложения поверх игрока, в превью они лишние.
        private static readonly HashSet<string> WorldLayers
            = new HashSet<string>(StringComparer.Ordinal) { "Back", "Buildings", "Paths", "Front" };

        private static RenderTarget2D _target;
        private static string _key;
        private static int _width;
        private static int _height;

        /// <summary>Готовая текстура превью (null, пока карта не построена).</summary>
        public static Texture2D Texture => _target;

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

            try
            {
                var device = Game1.graphics.GraphicsDevice;
                var target = new RenderTarget2D(device, pixelW, pixelH, false,
                    SurfaceFormat.Color, DepthFormat.None);

                var previous = device.GetRenderTargets();
                device.SetRenderTarget(target);
                device.Clear(new Color(24, 18, 12));

                var sheets  = new List<TileSheet>();
                var skipped = new Dictionary<TileSheet, int>();

                using (var batch = new SpriteBatch(device))
                {
                    batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
                    DrawLayers(batch, map, sheets, skipped);
                    batch.End();
                }

                device.SetRenderTarget(previous.Length > 0
                    ? previous[0].RenderTarget as RenderTarget2D
                    : null);

                _target?.Dispose();
                _target        = target;
                _key           = key;
                BuiltLocation  = locationName;
                _width  = pixelW;
                _height = pixelH;

                LogSheets(locationName, sheets, skipped);
            }
            catch
            {
                // Превью необязательно: при ошибке остаётся прежняя карта или пустое окно.
            }
        }

        private static void DrawLayers(SpriteBatch batch, xTile.Map map,
            List<TileSheet> sheets, Dictionary<TileSheet, int> skipped)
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

                        if (!sheets.Contains(sheet)) sheets.Add(sheet);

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
                        {
                            skipped[sheet] = skipped.TryGetValue(sheet, out int n) ? n + 1 : 1;
                            continue;
                        }

                        // Карта рисуется по одному тайл-пикселю сетки, как в игре.
                        batch.Draw(texture,
                            new Rectangle(x * TilePixels, y * TilePixels, tileW, tileH),
                            source, Color.White);
                    }
                }
            }
        }

        /// <summary>Пишет в лог листы локации один раз: id, ассет, размеры листа и загруженной текстуры.</summary>
        private static void LogSheets(string locationName, List<TileSheet> sheets, Dictionary<TileSheet, int> skipped)
        {
            if (_monitor == null || !LoggedLocations.Add(locationName)) return;

            _monitor.Log($"[MapPreview] '{locationName}': листов {sheets.Count}", LogLevel.Info);

            foreach (var sheet in sheets)
            {
                var texture = GetSheetTexture(sheet);
                skipped.TryGetValue(sheet, out int skippedTiles);

                string textureInfo = texture == null
                    ? "текстура не загрузилась"
                    : $"{texture.Width}x{texture.Height}";

                _monitor.Log(
                    $"[MapPreview]   '{sheet.Id}' → '{sheet.ImageSource}': "
                    + $"сетка {sheet.SheetWidth}x{sheet.SheetHeight}, тайл {sheet.TileSize.Width}x{sheet.TileSize.Height}, "
                    + $"текстура {textureInfo}, spacing {sheet.Spacing.Width}x{sheet.Spacing.Height}, "
                    + $"margin {sheet.Margin.Width}x{sheet.Margin.Height}, пропущено тайлов {skippedTiles}",
                    LogLevel.Info);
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

            SheetCache[assetName] = texture;
            return texture;
        }
    }
}
