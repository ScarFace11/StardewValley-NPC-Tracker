using System;
using System.Collections.Generic;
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
        private const int HintGap = 12;
        private const int CornerArrowW = 22;
        private const int CornerArrowH = 24;

        private static readonly Color ArrowColor = new Color(122, 116, 108);

        private readonly TileRenderer       _tiles;
        private readonly NpcRegistry        _registry;
        private readonly ModConfig          _config;
        private readonly ModState           _state;
        private readonly ITranslationHelper _i18n;
        private readonly IMonitor           _monitor;

        // Строки страницы и отдельные подсказки об инспекторе и выборе NPC.
        private readonly List<string> _lines = new List<string>();
        private string _hint;
        private string _selectHint;
        private string _selectedMark;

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
            ModState           state,
            ITranslationHelper i18n,
            IMonitor           monitor)
        {
            _tiles    = tiles    ?? throw new ArgumentNullException(nameof(tiles));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _config   = config   ?? throw new ArgumentNullException(nameof(config));
            _state    = state    ?? throw new ArgumentNullException(nameof(state));
            _i18n     = i18n;
            _monitor  = monitor  ?? throw new ArgumentNullException(nameof(monitor));
        }

        /// <summary>Колесо над тайлом листает страницы: плашка смещена от курсора, поэтому её границы не проверяются.</summary>
        public bool HandleWheel(int x, int y, int delta)
        {
            if (delta == 0 || !_hoveringTile || _ownerCount <= MaxRows) return false;

            _page = TooltipPaging.ClampPage(_page - Math.Sign(delta), _ownerCount, MaxRows);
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
            int pages = TooltipPaging.PageCount(_ownerCount, MaxRows);
            _page = TooltipPaging.ClampPage(_page, _ownerCount, MaxRows);

            // Плашка листается страницами по три NPC: в счётчике страница, а не индекс NPC.
            int start = TooltipPaging.Start(_page, MaxRows);
            int last  = TooltipPaging.End(_page, _ownerCount, MaxRows);

            _lines.Clear();
            _selectedMark = LocalizationHelper.Get(_i18n, "tooltip.selected");

            if (pages > 1)
                _lines.Add($"({_page + 1}/{pages})");

            for (int i = start; i < last; i++)
            {
                var o = owners[i];

                // Выбранный NPC помечается сразу после имени: клик по тайлу виден в подсказке.
                string mark = _state.SelectedNpcNames.Contains(o.NpcName)
                    ? $" {_selectedMark}"
                    : string.Empty;

                _lines.Add(string.IsNullOrEmpty(o.TimeInfo)
                    ? o.NpcName + mark
                    : $"{o.NpcName}{mark} ({o.TimeInfo})");

                // Сначала где NPC сейчас, затем ближайшая смена локации — маршрут виден целиком.
                string nowHint = GetScheduleLabel(o.NpcName, current: true);
                if (nowHint != null)
                    _lines.Add(nowHint);

                // Текстовая стрелка как в ванильных подсказках: глиф уже внутри строки локализации.
                string nextHint = GetScheduleLabel(o.NpcName, current: false);
                if (nextHint != null)
                    _lines.Add(nextHint);
            }

            _hint = LocalizationHelper.Get(_i18n, "tooltip.inspector",
                new { key = _config.SelectNpcKey });
            _selectHint = _config.SelectNpcKey == SButton.MouseLeft
                ? null
                : LocalizationHelper.Get(_i18n, "tooltip.selectAll");

            DrawPlate(batch);
        }

        /// <summary>Ванильная плашка: деревянная рамка, нативный шрифт и стрелки страниц в правых углах.</summary>
        private void DrawPlate(SpriteBatch batch)
        {
            float capH  = Game1.smallFont.MeasureString("A").Y;
            int   lineH = (int)Math.Ceiling(capH) + LineGap;

            int pages    = TooltipPaging.PageCount(_ownerCount, MaxRows);
            int arrowCol = pages > 1 ? CornerArrowW + 6 : 0;

            float textW = Game1.smallFont.MeasureString(_hint ?? string.Empty).X;
            textW = Math.Max(textW, Game1.smallFont.MeasureString(_selectHint ?? string.Empty).X);
            foreach (string line in _lines)
                textW = Math.Max(textW, Game1.smallFont.MeasureString(line).X);

            int hintLines = string.IsNullOrEmpty(_selectHint) ? 1 : 2;
            int w = (int)Math.Ceiling(textW) + Padding * 2 + arrowCol;
            int h = _lines.Count * lineH + HintGap
                + (int)Math.Ceiling(capH) + (hintLines - 1) * lineH + Padding * 2;

            int x = Math.Max(8, Math.Min(Game1.getMouseX() + 32,
                Game1.uiViewport.Width - w - 8));
            int y = Math.Max(8, Math.Min(Game1.getMouseY() - 12,
                Game1.uiViewport.Height - h - 8));

            IClickableMenu.drawTextureBox(batch, Game1.menuTexture,
                new Rectangle(0, 256, 60, 60), x, y, w, h, Color.White);

            float ty = y + Padding;
            foreach (string line in _lines)
            {
                batch.DrawString(Game1.smallFont, line,
                    new Vector2(x + Padding, ty), Game1.textColor);
                ty += lineH;
            }

            // Подсказка отделена отступом, без плашки: плашка читалась как полоса прокрутки.
            batch.DrawString(Game1.smallFont, _hint ?? string.Empty,
                new Vector2(x + Padding, ty + HintGap), Game1.textColor);
            if (!string.IsNullOrEmpty(_selectHint))
                batch.DrawString(Game1.smallFont, _selectHint,
                    new Vector2(x + Padding, ty + HintGap + lineH), Game1.textColor);

            if (pages > 1)
                DrawPageArrows(batch, x, y, w, h);
        }

        /// <summary>Две стрелки прокрутки: сверху и снизу справа, в правом столбце плашки.</summary>
        private void DrawPageArrows(SpriteBatch batch, int x, int y, int w, int h)
        {
            int arrowX = x + w - Padding - CornerArrowW;

            if (_page > 0)
            {
                batch.Draw(Game1.mouseCursors,
                    new Rectangle(arrowX, y + Padding - 4, CornerArrowW, CornerArrowH),
                    new Rectangle(421, 459, 11, 12), ArrowColor);
            }

            if ((_page + 1) * MaxRows < _ownerCount)
            {
                batch.Draw(Game1.mouseCursors,
                    new Rectangle(arrowX, y + h - Padding - CornerArrowH + 4,
                        CornerArrowW, CornerArrowH),
                    new Rectangle(421, 472, 11, 12), ArrowColor);
            }
        }

        private bool TryGetOwners(out Point hovered,
            out List<(string NpcName, string TimeInfo)> owners)
        {
            int tx = (int)((Game1.viewport.X + Game1.getMouseX()) / Game1.tileSize);
            int ty = (int)((Game1.viewport.Y + Game1.getMouseY()) / Game1.tileSize);
            hovered = new Point(tx, ty);

            return _tiles.TileOwners.TryGetValue(hovered, out owners) && owners.Count > 0;
        }

        /// <summary>Строка «Сейчас: Saloon до 16:50» или «→ Saloon в 17:00» для одного NPC.</summary>
        private string GetScheduleLabel(string npcName, bool current)
        {
            try
            {
                NPC npc = _registry.FindNpc(npcName);
                return current
                    ? ScheduleDisplayHelper.GetCurrentStopLabel(npc, _i18n)
                    : ScheduleDisplayHelper.GetNextChangeLabel(npc, _i18n);
            }
            catch (Exception ex)
            {
                _monitor.Log(
                    $"Не удалось получить расписание для {npcName}: {ex.Message}",
                    LogLevel.Trace);
                return null;
            }
        }
    }
}
