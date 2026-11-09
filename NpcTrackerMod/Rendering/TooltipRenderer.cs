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
        private const int Padding = 16;
        private const int LineGap = 4;
        private const int ArrowW  = 11;
        private const int ArrowH  = 12;

        // Серая стрелка следующей остановки и метка строки, где она рисуется отдельно.
        private const string NextArrow = "→";
        private const char   ArrowMark = '';

        private static readonly Color ArrowColor = new Color(122, 116, 108);

        private readonly TileRenderer       _tiles;
        private readonly NpcRegistry        _registry;
        private readonly ModConfig          _config;
        private readonly ITranslationHelper _i18n;
        private readonly IMonitor           _monitor;

        // Строки тултипа: метка в начале означает «здесь стрелка и следующая остановка».
        private readonly List<string> _lines = new List<string>();

        // Окно списка: сбрасывается при переходе на другой тайл.
        private Point _hovered = new Point(int.MinValue, int.MinValue);
        private int   _scrollOffset;
        private int   _ownerCount;

        // Тултип виден только пока курсор на тайле — по этому признаку работает колесо.
        private bool _hoveringTile;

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

        /// <summary>Колесо над тайлом листает список: плашка смещена от курсора, поэтому её границы не проверяются.</summary>
        public bool HandleWheel(int x, int y, int delta)
        {
            if (delta == 0 || !_hoveringTile || _ownerCount <= MaxRows) return false;

            int max = _ownerCount - MaxRows;
            _scrollOffset = Math.Max(0, Math.Min(max, _scrollOffset - Math.Sign(delta)));
            return true;
        }

        /// <summary>Рисует тултип при наведении курсора на тайл маршрута. Вызывается каждый кадр из OnRenderedWorld.</summary>
        public void Draw(SpriteBatch batch)
        {
            if (!TryGetOwners(out var hovered, out var owners))
            {
                _hoveringTile = false;
                _ownerCount   = 0;
                return;
            }

            _hoveringTile = true;

            if (hovered != _hovered)
            {
                _hovered      = hovered;
                _scrollOffset = 0;
            }

            _ownerCount = owners.Count;
            int max = Math.Max(0, owners.Count - MaxRows);
            _scrollOffset = Math.Max(0, Math.Min(max, _scrollOffset));

            bool truncated = owners.Count > MaxRows;
            _lines.Clear();

            // Сверху видно, какой это NPC по списку и сколько всего на тайле.
            if (truncated)
                _lines.Add($"({_scrollOffset + 1}/{owners.Count})");

            int last = Math.Min(_scrollOffset + MaxRows, owners.Count);
            for (int i = _scrollOffset; i < last; i++)
            {
                var o = owners[i];
                _lines.Add(string.IsNullOrEmpty(o.TimeInfo)
                    ? o.NpcName
                    : $"{o.NpcName} ({o.TimeInfo})");

                // Следующая точка расписания: стрелка рисуется отдельно.
                string nextHint = GetNextScheduleLabel(o.NpcName);
                if (nextHint != null)
                    _lines.Add(ArrowMark + StripArrow(nextHint));
            }

            // Многоточие: в плашку влезли не все NPC.
            if (truncated)
                _lines.Add("...");

            // Подсказка: клик открывает инспектор
            _lines.Add(LocalizationHelper.Get(_i18n, "tooltip.inspector",
                new { key = _config.SelectNpcKey }));

            DrawPlate(batch, truncated);
        }

        /// <summary>Плашка как у ванильных подсказок: рамка, тень текста, серая стрелка у следующей остановки.</summary>
        private void DrawPlate(SpriteBatch batch, bool truncated)
        {
            float capH  = Game1.smallFont.MeasureString("A").Y;
            int   lineH = (int)Math.Ceiling(capH) + LineGap;

            float textW = 0f;
            foreach (string line in _lines)
            {
                bool arrow  = line.Length > 0 && line[0] == ArrowMark;
                string body = arrow ? line.Substring(1) : line;
                float wLine = Game1.smallFont.MeasureString(body).X;

                if (arrow) wLine += ArrowGlyphWidth(capH) + 4f;
                if (wLine > textW) textW = wLine;
            }

            int w = (int)Math.Ceiling(textW) + Padding * 2;
            int h = _lines.Count * lineH + Padding * 2;

            int x = Math.Max(8, Math.Min(Game1.getMouseX() + 32,
                Game1.uiViewport.Width - w - 8));
            int y = Math.Max(8, Math.Min(Game1.getMouseY() - 12,
                Game1.uiViewport.Height - h - 8));

            IClickableMenu.drawTextureBox(batch, Game1.menuTexture,
                new Rectangle(0, 256, 60, 60), x, y, w, h, Color.White);

            float ty = y + Padding;
            foreach (string line in _lines)
            {
                bool arrow  = line.Length > 0 && line[0] == ArrowMark;
                string body = arrow ? line.Substring(1) : line;
                float  tx   = x + Padding;

                if (arrow)
                {
                    DrawNextArrow(batch, tx, ty, capH);
                    tx += ArrowGlyphWidth(capH) + 4f;
                }

                var at = new Vector2(tx, ty);
                batch.DrawString(Game1.smallFont, body, at + new Vector2(2f, 2f), Color.Black * 0.35f);
                batch.DrawString(Game1.smallFont, body, at, Game1.textColor);
                ty += lineH;
            }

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

        }

        /// <summary>Ширина стрелки, растянутой до высоты заглавной буквы.</summary>
        private static float ArrowGlyphWidth(float capH)
        {
            Vector2 size = Game1.smallFont.MeasureString(NextArrow);
            return size.Y > 0f ? size.X * (capH / size.Y) : size.X;
        }

        /// <summary>Серая стрелка высотой с заглавную букву: обычный глиф шрифта слишком мелкий.</summary>
        private static void DrawNextArrow(SpriteBatch batch, float x, float y, float capH)
        {
            Vector2 size = Game1.smallFont.MeasureString(NextArrow);
            float scale  = size.Y > 0f ? capH / size.Y : 1f;
            float offset = (capH - size.Y * scale) / 2f;

            batch.DrawString(Game1.smallFont, NextArrow, new Vector2(x, y + offset),
                ArrowColor, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.9f);
        }

        /// <summary>Убирает стрелку из локализованной строки: её рисуем сами, крупнее и серой.</summary>
        private static string StripArrow(string text)
        {
            string trimmed = text?.TrimStart() ?? string.Empty;
            return trimmed.StartsWith(NextArrow)
                ? trimmed.Substring(NextArrow.Length).TrimStart()
                : trimmed;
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
