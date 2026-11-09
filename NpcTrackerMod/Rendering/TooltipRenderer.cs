using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Тултип над тайлом маршрута: не больше трёх NPC, остальное — колесом мыши.</summary>
    public class TooltipRenderer
    {
        private const int MaxRows = 3;
        private const int Padding = 12;
        private const int ArrowW  = 11;
        private const int ArrowH  = 12;

        // Стрелки намеренно тусклые: они подсказывают направление, а не зовут кликнуть.
        private static readonly Color ArrowColor = new Color(124, 116, 104) * 0.75f;

        private readonly TileRenderer       _tiles;
        private readonly NpcRegistry        _registry;
        private readonly ModConfig          _config;
        private readonly ITranslationHelper _i18n;
        private readonly IMonitor           _monitor;

        // Переиспользуемый буфер — не выделяется заново каждый кадр.
        private readonly StringBuilder _sb = new StringBuilder();

        // Окно списка: сбрасывается при переходе на другой тайл.
        private Point _hovered = new Point(int.MinValue, int.MinValue);
        private int   _scrollOffset;
        private int   _ownerCount;

        // Границы последней плашки — по ним проверяется колесо.
        private Rectangle _bounds;

        public TooltipRenderer(
            TileRenderer       tiles,
            NpcRegistry        registry,
            ModConfig          config,
            ITranslationHelper i18n,
            IMonitor           monitor)
        {
            _tiles    = tiles    ?? throw new ArgumentNullException(nameof(tiles));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _config   = config   ?? throw new ArgumentNullException(nameof(config));
            _i18n     = i18n;
            _monitor  = monitor  ?? throw new ArgumentNullException(nameof(monitor));
        }

        /// <summary>Прокручивает список тултипа, если курсор над плашкой. true — колесо поглощено подсказкой.</summary>
        public bool HandleWheel(int x, int y, int delta)
        {
            if (delta == 0 || _ownerCount <= MaxRows) return false;
            if (!_bounds.Contains(x, y)) return false;

            int max = _ownerCount - MaxRows;
            _scrollOffset = Math.Max(0, Math.Min(max, _scrollOffset - Math.Sign(delta)));
            return true;
        }

        /// <summary>Рисует тултип при наведении курсора на тайл маршрута. Вызывается каждый кадр из OnRenderedWorld.</summary>
        public void Draw(SpriteBatch batch)
        {
            if (!TryGetOwners(out var hovered, out var owners))
            {
                _bounds     = Rectangle.Empty;
                _ownerCount = 0;
                return;
            }

            if (hovered != _hovered)
            {
                _hovered      = hovered;
                _scrollOffset = 0;
            }

            _ownerCount = owners.Count;
            int max = Math.Max(0, owners.Count - MaxRows);
            _scrollOffset = Math.Max(0, Math.Min(max, _scrollOffset));

            _sb.Clear();

            int last = Math.Min(_scrollOffset + MaxRows, owners.Count);
            for (int i = _scrollOffset; i < last; i++)
            {
                var o = owners[i];
                if (_sb.Length > 0) _sb.Append('\n');
                _sb.Append(string.IsNullOrEmpty(o.TimeInfo)
                    ? o.NpcName
                    : $"{o.NpcName} ({o.TimeInfo})");

                // Следующая точка расписания
                string nextHint = GetNextScheduleLabel(o.NpcName);
                if (nextHint != null)
                    _sb.Append($"\n  {nextHint}");
            }

            // Многоточие: в плашку влезли не все NPC.
            if (owners.Count > MaxRows)
                _sb.Append("\n...");

            // Подсказка: клик открывает инспектор
            _sb.Append('\n');
            _sb.Append(LocalizationHelper.Get(_i18n, "tooltip.inspector",
                new { key = _config.SelectNpcKey }));

            DrawPlate(batch, owners.Count > MaxRows);
        }

        /// <summary>Плашка как у ванильных подсказок: рамка, тень текста и стрелки в правых углах.</summary>
        private void DrawPlate(SpriteBatch batch, bool truncated)
        {
            string  text = _sb.ToString();
            Vector2 size = Game1.smallFont.MeasureString(text);

            int arrowCol = truncated ? ArrowW + 6 : 0;
            int w = (int)size.X + Padding * 2 + arrowCol;
            int h = (int)size.Y + Padding * 2 + 4;

            int x = Math.Max(8, Math.Min(Game1.getMouseX() + 32,
                Game1.uiViewport.Width - w - 8));
            int y = Math.Max(8, Math.Min(Game1.getMouseY() - 12,
                Game1.uiViewport.Height - h - 8));

            IClickableMenu.drawTextureBox(batch, Game1.menuTexture,
                new Rectangle(0, 256, 60, 60), x, y, w, h, Color.White);

            var at = new Vector2(x + Padding, y + Padding);
            batch.DrawString(Game1.smallFont, text, at + new Vector2(2f, 2f), Color.Black * 0.35f);
            batch.DrawString(Game1.smallFont, text, at, Game1.textColor);

            if (truncated)
            {
                int arrowX = x + w - Padding - ArrowW;

                if (_scrollOffset > 0)
                {
                    batch.Draw(Game1.mouseCursors,
                        new Rectangle(arrowX, y + Padding - 2, ArrowW, ArrowH),
                        new Rectangle(421, 459, 11, 12), ArrowColor);
                }

                if (_scrollOffset + MaxRows < _ownerCount)
                {
                    batch.Draw(Game1.mouseCursors,
                        new Rectangle(arrowX, y + h - Padding - ArrowH + 2, ArrowW, ArrowH),
                        new Rectangle(421, 472, 11, 12), ArrowColor);
                }
            }

            _bounds = new Rectangle(x, y, w, h);
        }

        private bool TryGetOwners(out Point hovered,
            out List<(string NpcName, string TimeInfo)> owners)
        {
            int tx = (int)((Game1.viewport.X + Game1.getMouseX()) / Game1.tileSize);
            int ty = (int)((Game1.viewport.Y + Game1.getMouseY()) / Game1.tileSize);
            hovered = new Point(tx, ty);

            return _tiles.TileOwners.TryGetValue(hovered, out owners) && owners.Count > 0;
        }

        /// <summary>Возвращает локализованную строку «→ Saloon в 12:00» — следующая запись расписания NPC после текущего игрового времени.</summary>
        private string GetNextScheduleLabel(string npcName)
        {
            try
            {
                NPC npc = null;
                var gameNpcs = _registry.GameNpcs;
                if (gameNpcs != null)
                {
                    foreach (var n in gameNpcs)
                    {
                        if (n?.Name == npcName) { npc = n; break; }
                    }
                }
                return ScheduleDisplayHelper.GetNextDestinationLabel(npc, _i18n);
            }
            catch (Exception ex)
            {
                _monitor.Log($"GetNextScheduleLabel({npcName}): {ex.Message}", LogLevel.Trace);
                return null;
            }
        }
    }
}
