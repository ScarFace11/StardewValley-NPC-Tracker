using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Отрисовывает цветные тайлы и сетку на игровом мире. Не содержит логики NPC — только примитивы рисования.</summary>
    public class TileRenderer : IDisposable
    {
        /// <summary>Состояние тайлов: тайл → (исходный цвет, текущий цвет, приоритет).</summary>
        public Dictionary<Point, (Color Original, Color Current, int Priority)> TileStates { get; }
            = new Dictionary<Point, (Color, Color, int)>();

        /// <summary>Временные цвета NPC (позиция персонажа — синий тайл).</summary>
        public Dictionary<Point, Color> NpcPositionColors { get; }
            = new Dictionary<Point, Color>();

        /// <summary>Владельцы тайлов: тайл → список (имя NPC, метка времени). Используется для тултипа при наведении.</summary>
        public Dictionary<Point, List<(string NpcName, string TimeInfo)>> TileOwners { get; }
            = new Dictionary<Point, List<(string, string)>>();

        /// <summary>Стрелки направления шага: тайл → направление (0 вверх, 1 вправо, 2 вниз, 3 влево).</summary>
        public Dictionary<Point, int> StepArrows { get; } = new Dictionary<Point, int>();

        public readonly int TileSize = Game1.tileSize;
        private readonly Texture2D _lineTexture;

        /// <summary>Прозрачность заливки тайлов маршрута. Не настраивается — значение фиксировано.</summary>
        private const float RouteAlpha = 0.1f;

        // Кеш тайловой сетки: хранит размеры карты, пересчитывается только при смене локации.
        private string _cachedGridLocation;
        private int    _cachedGridWidth;
        private int    _cachedGridHeight;
        private string _tileLocation;

        // Вёдра тайлов: кадр обходит только вёдра вьюпорта, а не всю карту.
        private readonly Dictionary<long, List<Point>> _tileBuckets = new Dictionary<long, List<Point>>();
        private readonly Dictionary<long, List<Point>> _npcBuckets = new Dictionary<long, List<Point>>();
        private readonly Dictionary<long, List<Point>> _arrowBuckets = new Dictionary<long, List<Point>>();
        // Общий буфер кадра: тайлы одного слоя, собранные из видимых вёдер.
        private readonly List<Point> _visibleTiles = new List<Point>();

        public TileRenderer(GraphicsDevice graphicsDevice)
        {
            _lineTexture = new Texture2D(graphicsDevice, 1, 1);
            _lineTexture.SetData(new[] { Color.White });
        }

        // ── Регистрация ───────────────────────────────────────────────────────────

        /// <summary>Помечает тайл для отрисовки с заданным приоритетом. Тайл с более высоким приоритетом перекрывает предыдущий цвет.</summary>
        public void MarkTile(Point tile, Color color, int priority)
        {
            EnsureLocation();
            bool added = !TileStates.TryGetValue(tile, out var cur);
            if (!added && cur.Priority >= priority) return;

            TileStates[tile] = (cur.Original, color, priority);
            if (added) AddTile(_tileBuckets, tile);
        }

        /// <summary>Помечает стрелку направления на тайле текущего шага.</summary>
        public void MarkStepArrow(Point tile, int direction)
        {
            EnsureLocation();
            if (!StepArrows.ContainsKey(tile)) AddTile(_arrowBuckets, tile);
            StepArrows[tile] = direction;
        }

        /// <summary>Помечает тайл как позицию NPC: рисуется поверх маршрута.</summary>
        public void MarkNpcPosition(Point tile, Color color)
        {
            EnsureLocation();
            if (!NpcPositionColors.ContainsKey(tile)) AddTile(_npcBuckets, tile);
            NpcPositionColors[tile] = color;
        }

        /// <summary>Регистрирует NPC как владельца тайла (для тултипа). Дубликаты одного NPC на том же тайле игнорируются.</summary>
        public void RegisterOwner(Point tile, string npcName, string timeInfo = null)
        {
            EnsureLocation();
            if (!TileOwners.TryGetValue(tile, out var list))
            {
                list = new List<(string, string)>();
                TileOwners[tile] = list;
            }
            foreach (var e in list)
                if (e.NpcName == npcName) return;
            list.Add((npcName, timeInfo));
        }

        /// <summary>Убирает временный цвет NPC с тайла (при движении персонажа).</summary>
        public void RestorePosition(Point tile)
        {
            if (NpcPositionColors.Remove(tile)) RemoveTile(_npcBuckets, tile);
        }

        // ── Отрисовка ────────────────────────────────────────────────────────────

        /// <summary>Рисует зарегистрированные цветные тайлы, видимые в текущем вьюпорте.</summary>
        public void DrawAll(SpriteBatch batch, Vector2 cameraOffset)
        {
            EnsureLocation();
            // Границы вьюпорта в тайловых координатах (+1 запас по краям).
            int vpLeft   = (int)(cameraOffset.X / TileSize) - 1;
            int vpTop    = (int)(cameraOffset.Y / TileSize) - 1;
            int vpRight  = (int)((cameraOffset.X + Game1.viewport.Width)  / TileSize) + 1;
            int vpBottom = (int)((cameraOffset.Y + Game1.viewport.Height) / TileSize) + 1;

            CollectVisible(_tileBuckets, vpLeft, vpTop, vpRight, vpBottom);
            for (int i = 0; i < _visibleTiles.Count; i++)
            {
                Point tile = _visibleTiles[i];
                if (!TileStates.TryGetValue(tile, out var state)) continue;
                if (!InViewport(tile, vpLeft, vpTop, vpRight, vpBottom)) continue;

                var pos = new Vector2(tile.X * TileSize, tile.Y * TileSize) - cameraOffset;
                DrawFilledTile(batch, pos, state.Current);
            }

            DrawNpcPositions(batch, cameraOffset, vpLeft, vpTop, vpRight, vpBottom);
            DrawStepArrows(batch, cameraOffset, vpLeft, vpTop, vpRight, vpBottom);
        }

        /// <summary>Рисует позиции NPC отдельным слоем поверх маршрута.</summary>
        private void DrawNpcPositions(SpriteBatch batch, Vector2 cameraOffset,
            int vpLeft, int vpTop, int vpRight, int vpBottom)
        {
            CollectVisible(_npcBuckets, vpLeft, vpTop, vpRight, vpBottom);
            for (int i = 0; i < _visibleTiles.Count; i++)
            {
                Point tile = _visibleTiles[i];
                if (!NpcPositionColors.TryGetValue(tile, out var color)) continue;
                if (!InViewport(tile, vpLeft, vpTop, vpRight, vpBottom)) continue;

                var pos = new Vector2(tile.X * TileSize, tile.Y * TileSize) - cameraOffset;
                DrawFilledTile(batch, pos, color);
            }
        }

        /// <summary>Рисует ванильные стрелки в размер тайла поверх маршрута текущего шага.</summary>
        private void DrawStepArrows(SpriteBatch batch, Vector2 cameraOffset,
            int vpLeft, int vpTop, int vpRight, int vpBottom)
        {
            if (StepArrows.Count == 0) return;

            var texture = Game1.mouseCursors;
            var source  = new Rectangle(365, 495, 12, 11);
            var origin  = new Vector2(source.Width / 2f, source.Height / 2f);
            var scale   = new Vector2(TileSize / (float)source.Width,
                                      TileSize / (float)source.Height);
            var tint    = new Color(120, 82, 32, 235);

            CollectVisible(_arrowBuckets, vpLeft, vpTop, vpRight, vpBottom);
            for (int i = 0; i < _visibleTiles.Count; i++)
            {
                Point tile = _visibleTiles[i];
                if (!StepArrows.TryGetValue(tile, out int arrow)) continue;
                if (!InViewport(tile, vpLeft, vpTop, vpRight, vpBottom)) continue;

                var center = new Vector2(tile.X * TileSize + TileSize / 2f,
                    tile.Y * TileSize + TileSize / 2f) - cameraOffset;
                float rotation = arrow == 0 ? -MathHelper.PiOver2
                    : arrow == 1 ? 0f
                    : arrow == 2 ? MathHelper.PiOver2
                    : MathHelper.Pi;

                batch.Draw(texture, center, source, tint, rotation, origin,
                    scale, SpriteEffects.None, 0.9f);
            }
        }

        /// <summary>Рисует тайловую сетку для текущей локации. Рисуются только тайлы в пределах видимого вьюпорта — O(видимые тайлы), а не O(все тайлы карты).</summary>
        public void DrawGrid(SpriteBatch batch, Vector2 cameraOffset)
        {
            EnsureLocation();
            string locName = Game1.currentLocation?.Name;
            if (locName != _cachedGridLocation)
            {
                _cachedGridLocation = locName;
                var layers = Game1.currentLocation?.Map?.Layers;
                int layerIndex = layers == null
                    ? -1 : GridLayerSelection.FirstLayerIndex(layers.Count);
                if (layerIndex >= 0)
                {
                    var map = layers[layerIndex];
                    _cachedGridWidth  = map.LayerWidth;
                    _cachedGridHeight = map.LayerHeight;
                }
                else
                {
                    _cachedGridWidth  = 0;
                    _cachedGridHeight = 0;
                }
            }

            if (_cachedGridWidth == 0) return;

            // Вычисляем диапазон видимых тайлов прямо из вьюпорта.
            int vpLeft   = Math.Max(0, (int)(cameraOffset.X / TileSize));
            int vpTop    = Math.Max(0, (int)(cameraOffset.Y / TileSize));
            int vpRight  = Math.Min(_cachedGridWidth  - 1, (int)((cameraOffset.X + Game1.viewport.Width)  / TileSize) + 1);
            int vpBottom = Math.Min(_cachedGridHeight - 1, (int)((cameraOffset.Y + Game1.viewport.Height) / TileSize) + 1);

            // Линии сетки рисуем на ряд/колонку, а не 4 прямоугольника на каждый тайл.
            int left   = (int)(vpLeft * TileSize - cameraOffset.X);
            int top    = (int)(vpTop * TileSize - cameraOffset.Y);
            int width  = (vpRight - vpLeft + 1) * TileSize;
            int height = (vpBottom - vpTop + 1) * TileSize;

            for (int y = vpTop; y <= vpBottom; y++)
            {
                int py = (int)(y * TileSize - cameraOffset.Y);
                batch.Draw(_lineTexture, new Rectangle(left, py, width, 1), Color.Black);
                batch.Draw(_lineTexture, new Rectangle(left, py + TileSize - 1, width, 1), Color.Black);
            }

            for (int x = vpLeft; x <= vpRight; x++)
            {
                int px = (int)(x * TileSize - cameraOffset.X);
                batch.Draw(_lineTexture, new Rectangle(px, top, 1, height), Color.Black);
                batch.Draw(_lineTexture, new Rectangle(px + TileSize - 1, top, 1, height), Color.Black);
            }
        }

        // ── Сброс ────────────────────────────────────────────────────────────────

        /// <summary>Очищает состояние тайлов, владельцев и кеш сетки (смена локации / начало дня).</summary>
        public void Clear()
        {
            ClearState();
            _tileLocation = null;
        }

        /// <summary>Сбрасывает тайлы при смене локации, даже если событие варпа не пришло.</summary>
        private void EnsureLocation()
        {
            string location = Game1.currentLocation?.Name;
            if (string.Equals(location, _tileLocation, StringComparison.Ordinal)) return;

            _tileLocation = location;
            ClearState();
        }

        private void ClearState()
        {
            TileStates.Clear();
            TileOwners.Clear();
            StepArrows.Clear();
            NpcPositionColors.Clear();
            _tileBuckets.Clear();
            _npcBuckets.Clear();
            _arrowBuckets.Clear();
            _visibleTiles.Clear();
            _cachedGridLocation = null;
        }

        // Собирает тайлы только из вёдер, пересекающих вьюпорт.
        private void CollectVisible(Dictionary<long, List<Point>> buckets,
            int tileLeft, int tileTop, int tileRight, int tileBottom)
        {
            _visibleTiles.Clear();
            int leftBucket   = TileBuckets.Bucket(tileLeft);
            int rightBucket  = TileBuckets.Bucket(tileRight);
            int topBucket    = TileBuckets.Bucket(tileTop);
            int bottomBucket = TileBuckets.Bucket(tileBottom);

            for (int by = topBucket; by <= bottomBucket; by++)
            {
                for (int bx = leftBucket; bx <= rightBucket; bx++)
                {
                    if (!buckets.TryGetValue(TileBuckets.Key(bx, by), out var tiles)) continue;
                    for (int i = 0; i < tiles.Count; i++) _visibleTiles.Add(tiles[i]);
                }
            }
        }

        // Ведро может торчать за вьюпорт до 7 тайлов: лишние не рисуем, как и раньше.
        private static bool InViewport(Point tile, int left, int top, int right, int bottom) =>
            tile.X >= left && tile.X <= right && tile.Y >= top && tile.Y <= bottom;

        private static void AddTile(Dictionary<long, List<Point>> buckets, Point tile)
        {
            long key = TileBuckets.KeyOfTile(tile.X, tile.Y);
            if (!buckets.TryGetValue(key, out var tiles))
                buckets[key] = tiles = new List<Point>();
            // Повторная пометка того же тайла не должна дублировать его в ведре.
            if (!tiles.Contains(tile)) tiles.Add(tile);
        }

        private static void RemoveTile(Dictionary<long, List<Point>> buckets, Point tile)
        {
            long key = TileBuckets.KeyOfTile(tile.X, tile.Y);
            if (!buckets.TryGetValue(key, out var tiles)) return;

            tiles.Remove(tile);
            if (tiles.Count == 0) buckets.Remove(key);
        }

        // ── Приватные хелперы ─────────────────────────────────────────────────────

        private void DrawFilledTile(SpriteBatch batch, Vector2 pos, Color color)
        {
            var rect = new Rectangle((int)pos.X, (int)pos.Y, TileSize, TileSize);
            batch.Draw(_lineTexture, rect, new Color(color, RouteAlpha));
        }

        /// <summary>Освобождает служебную текстуру; вызывается при завершении экранного runtime.</summary>
        public void Dispose() => _lineTexture?.Dispose();

    }
}
