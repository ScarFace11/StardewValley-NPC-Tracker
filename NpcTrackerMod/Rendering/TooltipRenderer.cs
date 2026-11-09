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

        // Подсказка об инспекторе рисуется после деревянной плашки.
        private string _hint;

        // Окно списка: сбрасывается при переходе на другой тайл.
        private Point _hovered = new Point(int.MinValue, int.MinValue);
        private int   _page;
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

        /// <summary>Колесо над тайлом листает страницы: плашка смещена от курсора, поэтому её границы не проверяются.</summary>
        public bool HandleWheel(int x, int y, int delta)
        {
            if (delta == 0 || !_hoveringTile || _ownerCount <= MaxRows) return false;

            int pages = (_ownerCount + MaxRows - 1) / MaxRows;
            _page = Math.Max(0, Math.Min(pages - 1, _page - Math.Sign(delta)));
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
                _hovered = hovered;
                _page    = 0;
            }

            _ownerCount = owners.Count;
            int pages = (_ownerCount + MaxRows - 1) / MaxRows;
            _page = Math.Max(0, Math.Min(pages - 1, _page));

            // Плашка листается страницами по три NPC: в счётчике страница, а не индекс NPC.
            int start = _page * MaxRows;
            int last  = Math.Min(start + MaxRows, _ownerCount);

            _lines.Clear();

            if (pages > 1)
                _lines.Add($"({_page + 1}/{pages})");

            for (int i = start; i < last; i++)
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

            // Многоточие только если ниже есть ещё страница.
            if (last < _ownerCount)
                _lines.Add("...");

            _hint = LocalizationHelper.Get(_i18n, "tooltip.inspector",
                new { key = _config.SelectNpcKey });

            DrawPlate(batch);
        }

        /// <summary>Плашка как у ванильных подсказок: деревянная рамка, нативный шрифт без тени и серая стрелка.</summary>
        private void DrawPlate(SpriteBatch batch)
        {
            float capH   = Game1.smallFont.MeasureString("A").Y;
            int   lineH  = (int)Math.Ceiling(capH) + LineGap;
            int   arrowW = (int)Math.Ceiling(capH * 1.35f) + 4;
            const int DividerH = 16;
            const int DividerGap = 8;

            float textW = Game1.smallFont.MeasureString(_hint ?? string.Empty).X;
            foreach (string line in _lines)
            {
                bool arrow  = line.Length > 0 && line[0] == ArrowMark;
                string body = arrow ? line.Substring(1) : line;
                float wLine = Game1.smallFont.MeasureString(body).X;

                if (arrow) wLine += arrowW;
                if (wLine > textW) textW = wLine;
            }

            int w = (int)Math.Ceiling(textW) + Padding * 2;
            int h = _lines.Count * lineH + DividerGap + DividerH + DividerGap
                    + (int)Math.Ceiling(capH) + Padding * 2;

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
                    DrawArrow(batch, tx, ty + capH / 2f, capH);
                    tx += arrowW;
                }

                batch.DrawString(Game1.smallFont, body, new Vector2(tx, ty), Game1.textColor);
                ty += lineH;
            }

            // Подсказка об инспекторе отделена деревянной плашкой, а не текстовой строкой.
            int dividerY = (int)ty + DividerGap;
            IClickableMenu.drawTextureBox(batch, Game1.menuTexture,
                new Rectangle(0, 256, 60, 60), x + Padding, dividerY,
                Math.Max(8, w - Padding * 2), DividerH, Color.White);

            batch.DrawString(Game1.smallFont, _hint ?? string.Empty,
                new Vector2(x + Padding, dividerY + DividerH + DividerGap), Game1.textColor);
        }

        /// <summary>Стрелка рисуется из полос: глиф шрифта слишком мал, а масштабировать шрифт нельзя.</summary>
        private static void DrawArrow(SpriteBatch batch, float x, float centerY, float height)
        {
            int h     = Math.Max(8, (int)Math.Round(height));
            int headW = Math.Max(6, h / 2 + 2);
            int shaft = Math.Max(4, h / 3);
            int midY  = (int)Math.Round(centerY);
            int baseX = (int)x + shaft;

            batch.Draw(Game1.staminaRect,
                new Rectangle((int)x, midY - 1, shaft + 2, 2), ArrowColor);

            int half = Math.Max(1, h / 2);
            for (int i = 0; i <= h; i++)
            {
                double k = 1.0 - Math.Abs(i - half) / (double)half;
                if (k <= 0.05) continue;

                int rowW = Math.Max(1, (int)Math.Round(headW * k));
                batch.Draw(Game1.staminaRect,
                    new Rectangle(baseX, midY - half + i, rowW, 1), ArrowColor);
            }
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
