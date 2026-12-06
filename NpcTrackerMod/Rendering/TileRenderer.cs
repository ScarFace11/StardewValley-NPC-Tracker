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
            if (!TileStates.TryGetValue(tile, out var cur) || cur.Priority < priority)
                TileStates[tile] = (cur.Original, color, priority);
        }

        /// <summary>Помечает стрелку направления на тайле текущего шага.</summary>
        public void MarkStepArrow(Point tile, int direction)
        {
            EnsureLocation();
            StepArrows[tile] = direction;
        }

        /// <summary>Помечает тайл как позицию NPC: рисуется поверх маршрута.</summary>
        public void MarkNpcPosition(Point tile, Color color)
        {
            EnsureLocation();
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
            NpcPositionColors.Remove(tile);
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

            foreach (var kvp in TileStates)
            {
                int tx = kvp.Key.X;
                int ty = kvp.Key.Y;
                if (tx < vpLeft || tx > vpRight || ty < vpTop || ty > vpBottom) continue;

                var pos = new Vector2(tx * TileSize, ty * TileSize) - cameraOffset;
                DrawFilledTile(batch, pos, kvp.Value.Current);
            }

            DrawNpcPositions(batch, cameraOffset, vpLeft, vpTop, vpRight, vpBottom);
            DrawStepArrows(batch, cameraOffset, vpLeft, vpTop, vpRight, vpBottom);
        }

        /// <summary>Рисует позиции NPC отдельным слоем поверх маршрута.</summary>
        private void DrawNpcPositions(SpriteBatch batch, Vector2 cameraOffset,
            int vpLeft, int vpTop, int vpRight, int vpBottom)
        {
            foreach (var kvp in NpcPositionColors)
            {
                int tx = kvp.Key.X;
                int ty = kvp.Key.Y;
                if (tx < vpLeft || tx > vpRight || ty < vpTop || ty > vpBottom) continue;

                var pos = new Vector2(tx * TileSize, ty * TileSize) - cameraOffset;
                DrawFilledTile(batch, pos, kvp.Value);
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

            foreach (var kvp in StepArrows)
            {
                int tx = kvp.Key.X;
                int ty = kvp.Key.Y;
                if (tx < vpLeft || tx > vpRight || ty < vpTop || ty > vpBottom) continue;

                var center = new Vector2(tx * TileSize + TileSize / 2f,
                    ty * TileSize + TileSize / 2f) - cameraOffset;
                float rotation = kvp.Value == 0 ? -MathHelper.PiOver2
                    : kvp.Value == 1 ? 0f
                    : kvp.Value == 2 ? MathHelper.PiOver2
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
            TileStates.Clear();
            TileOwners.Clear();
            StepArrows.Clear();
            NpcPositionColors.Clear();
            _cachedGridLocation = null;
            _tileLocation = null;
        }

        /// <summary>Сбрасывает тайлы при смене локации, даже если событие варпа не пришло.</summary>
        private void EnsureLocation()
        {
            string location = Game1.currentLocation?.Name;
            if (string.Equals(location, _tileLocation, StringComparison.Ordinal)) return;

            _tileLocation = location;
            TileStates.Clear();
            TileOwners.Clear();
            StepArrows.Clear();
            NpcPositionColors.Clear();
            _cachedGridLocation = null;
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
