using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Пошаговый просмотр: отрисовка полей NPC, списков и иконок вариантов.</summary>
    public partial class TrackingMenu
    {
        /// <summary>Рисует набор иконок варианта и сдвигает начало подписи вправо.</summary>
        private static void DrawVariantIcons(SpriteBatch b, VariantIcon[] icons,
            ref int textX, Rectangle area)
        {
            if (icons == null || icons.Length == 0) return;

            foreach (var icon in icons)
            {
                int iconW = (int)(icon.Source.Width * icon.Scale);
                int iconH = (int)(icon.Source.Height * icon.Scale);
                DrawVariantIcon(b, icon,
                    new Rectangle(textX, area.Y + (area.Height - iconH) / 2, iconW, iconH));
                textX += iconW + 4;
            }

            textX += 2;
        }

        /// <summary>Поле выбора маршрута: короткая подпись и игровые иконки варианта.</summary>
        private void DrawStepNpcField(SpriteBatch b, Rectangle bounds)
        {
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                bounds.X, bounds.Y, bounds.Width - 48, bounds.Height, Color.White, 4f, false);

            if (_stepNpcDropdownValues.Count == 0) return;

            int index = MathHelper.Clamp(_stepNpcDropdownSelected, 0,
                _stepNpcDropdownValues.Count - 1);
            string shortLabel = index >= 0 && index < _stepNpcDropdownShort.Count
                ? _stepNpcDropdownShort[index] : string.Empty;

            int textX = bounds.X + 8;
            if (index < _stepNpcDropdownIcons.Count)
                DrawVariantIcons(b, _stepNpcDropdownIcons[index], ref textX,
                    new Rectangle(bounds.X + 8, bounds.Y, bounds.Width - 56, bounds.Height));

            string shown = UiText.Fit(Game1.smallFont, shortLabel,
                Math.Max(20, bounds.Right - 52 - textX));
            b.DrawString(Game1.smallFont, shown,
                new Vector2(textX, bounds.Y + (bounds.Height - Game1.smallFont.MeasureString("A").Y) / 2f),
                Game1.textColor, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);

            b.Draw(Game1.mouseCursors,
                new Vector2(bounds.X + bounds.Width - 48, bounds.Y),
                OptionsDropDown.dropDownButtonSource, Color.White,
                0f, Vector2.Zero, 4f, SpriteEffects.None, 0.88f);
        }

        /// <summary>Поле без иконок: имя выбранного пункта и ванильная стрелка списка.</summary>
        /// <summary>Поле NPC для шагов и его раскрытый список выбранных NPC.</summary>
        private void DrawStepNpcPick(SpriteBatch b)
        {
            if (!StepNpcPickVisible()) return;

            StepNpcCandidates();

            var field = StepNpcPickField();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            DropdownLayout.DrawField(b, field,
                _registry.DisplayNameOf(_state.StepNpc) ?? string.Empty);

            if (field.Contains(mouse)) _hoverText = T("main.stepNpc.pick.tip");

            if (!_stepNpcPickOpen) return;

            var list = StepNpcPickListRect();
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = StepNpcPickVisibleRows();
            _stepNpcPickScroll = UiMath.ClampScroll(_stepNpcPickScroll,
                _stepNpcPickValues.Count, rows);

            for (int row = 0; row < rows; row++)
            {
                int index = _stepNpcPickScroll + row;
                if (index >= _stepNpcPickValues.Count) break;

                var rect = DropdownLayout.RowRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;

                bool hover = rect.Contains(mouse);
                if (_stepNpcPickValues[index] == _state.StepNpc)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (hover)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                UiText.Draw(b, Game1.smallFont,
                    _registry.DisplayNameOf(_stepNpcPickValues[index]), rect,
                    UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);
            }

            int maxScroll = StepNpcPickMaxScroll;
            if (maxScroll <= 0) return;

            var track = DropdownLayout.ScrollTrack(list);
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height, _stepNpcPickValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _stepNpcPickScroll, maxScroll);
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
        }

        /// <summary>Поле и раскрытый список маршрутов поверх остальных элементов вкладки.</summary>
        private void DrawStepNpcDropdown(SpriteBatch b)
        {
            if (!StepNpcDropdownVisible()) return;

            var field = StepNpcDropdownRect();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            DrawStepNpcField(b, field);

            if (!_stepNpcDropdownOpen)
            {
                if (field.Contains(mouse))
                {
                    int index = _stepNpcDropdownSelected;
                    _hoverText = VariantTooltip(index);
                }
                return;
            }

            var list = StepNpcDropdownListRect();
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = StepNpcDropdownVisibleRows();
            for (int row = 0; row < rows; row++)
            {
                int index = _stepNpcDropdownScroll + row;
                if (index >= _stepNpcDropdownValues.Count) break;

                var rect = DropdownLayout.RowRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;
                bool hover = rect.Contains(mouse);

                if (index == _stepNpcDropdownSelected)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (hover)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                int textX = rect.X + 8;
                if (index < _stepNpcDropdownIcons.Count)
                    DrawVariantIcons(b, _stepNpcDropdownIcons[index], ref textX,
                        new Rectangle(rect.X + 8, rect.Y, rect.Width - 12, rect.Height));

                string full = index < _stepNpcDropdownFull.Count
                    ? _stepNpcDropdownFull[index] : string.Empty;
                string shown = UiText.Fit(Game1.smallFont,
                    index < _stepNpcDropdownShort.Count ? _stepNpcDropdownShort[index] : full,
                    Math.Max(20, rect.Right - 8 - textX));

                b.DrawString(Game1.smallFont, shown,
                    new Vector2(textX, rect.Y + (rect.Height - Game1.smallFont.MeasureString("A").Y) / 2f),
                    UiColors.Ink, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);

                if (hover) _hoverText = VariantTooltip(index);
            }

            int maxScroll = StepNpcDropdownMaxScroll;
            if (maxScroll <= 0) return;

            var track = DropdownLayout.ScrollTrack(list);
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height,
                _stepNpcDropdownValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _stepNpcDropdownScroll, maxScroll);
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
    }
    }
}
