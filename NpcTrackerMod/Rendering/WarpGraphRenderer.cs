using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Scheduling;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Отладочный граф варпов: все варпы или только варпы выбранного маршрута.</summary>
    internal static class WarpGraphRenderer
    {
        private const float LineThickness = 3f;
        private const int ArrowLength = 10;
        private const int ArrowHalfWidth = 5;
        private static readonly Color LineColor = new Color(230, 110, 30, 220);
        private static readonly Color ActiveColor = new Color(220, 70, 40, 240);

        public static void Draw(
            SpriteBatch batch,
            LocationMapper mapper,
            string locationName,
            IReadOnlyCollection<Point> routeTiles,
            bool routeOnly,
            string legend,
            ITranslationHelper i18n)
        {
            if (batch == null || mapper == null || string.IsNullOrEmpty(locationName))
                return;

            if (!mapper.TeleportCoords.TryGetValue(locationName, out var entries) || entries == null)
                return;

            int tileSize = Game1.tileSize;
            var playerTile = Game1.player?.TilePoint ?? new Point(0, 0);
            var playerCenter = new Vector2(
                playerTile.X * tileSize - Game1.viewport.X + tileSize / 2f,
                playerTile.Y * tileSize - Game1.viewport.Y + tileSize / 2f);

            foreach (var entry in entries)
            {
                bool active = IsOnRoute(entry.Tile, routeTiles);
                if (routeOnly && !active) continue;

                var from = new Vector2(
                    entry.Tile.X * tileSize - Game1.viewport.X + tileSize / 2f,
                    entry.Tile.Y * tileSize - Game1.viewport.Y + tileSize / 2f);

                // Стрелка показывает путь от игрока к варпу, а не абстрактное направление в центр экрана.
                DrawArrow(batch, playerCenter, from, active ? ActiveColor : LineColor);

                string target = DisplayText.Location(entry.Target, i18n);
                if (string.IsNullOrEmpty(target)) target = entry.Target;
                DrawLabel(batch, from, target, active);
            }

            if (!string.IsNullOrEmpty(legend))
                DrawLegend(batch, legend);
        }

        private static bool IsOnRoute(Point warpTile, IReadOnlyCollection<Point> routeTiles)
        {
            if (routeTiles == null) return false;

            foreach (var tile in routeTiles)
            {
                int dx = Math.Abs(tile.X - warpTile.X);
                int dy = Math.Abs(tile.Y - warpTile.Y);
                if (dx <= 1 && dy <= 1) return true;
            }

            return false;
        }

        private static void DrawArrow(SpriteBatch batch, Vector2 from, Vector2 to, Color color)
        {
            var delta = to - from;
            if (delta.LengthSquared() < 1f) return;

            DrawLine(batch, from, to, color);

            var direction = Vector2.Normalize(delta);
            var side = new Vector2(-direction.Y, direction.X);
            var basePoint = to - direction * ArrowLength;

            DrawLine(batch, basePoint + side * ArrowHalfWidth, to, color);
            DrawLine(batch, basePoint - side * ArrowHalfWidth, to, color);
        }

        private static void DrawLine(SpriteBatch batch, Vector2 from, Vector2 to, Color color)
        {
            var delta = to - from;
            float length = delta.Length();
            if (length <= 0.1f) return;

            batch.Draw(Game1.staminaRect, from, null, color,
                (float)Math.Atan2(delta.Y, delta.X), Vector2.Zero,
                new Vector2(length, LineThickness), SpriteEffects.None, 0.9f);
        }

        private static void DrawLabel(SpriteBatch batch, Vector2 warpPosition, string text, bool active)
        {
            if (string.IsNullOrEmpty(text)) return;

            float x = MathHelper.Clamp(warpPosition.X + 10f, 4f,
                Math.Max(4f, Game1.viewport.Width - 200f));
            float y = MathHelper.Clamp(warpPosition.Y - 20f, 4f,
                Math.Max(4f, Game1.viewport.Height - 24f));
            batch.DrawString(Game1.smallFont, active ? "★ " + text : text,
                new Vector2(x, y), active ? Color.Gold : Color.White,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.91f);
        }

        private static void DrawLegend(SpriteBatch batch, string text)
        {
            var size = Game1.smallFont.MeasureString(text);
            int width = (int)size.X + 20;
            int height = (int)size.Y + 12;

            batch.Draw(Game1.staminaRect,
                new Rectangle(8, 8, width, height),
                new Color(45, 32, 22, 220));

            batch.DrawString(Game1.smallFont, text, new Vector2(18, 14),
                Color.White, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.92f);
        }
    }
}
