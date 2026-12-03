using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

using NpcTrackerMod.Core;

namespace NpcTrackerMod.UI
{
    /// <summary>Общие примитивы отрисовки, используемые всеми вкладками TrackingMenu.</summary>
    public partial class TrackingMenu
    {
        // ── SDV Color Palette ───────────────────────────────────────────────────────
        private static readonly Color BgDark      = new Color(62, 44, 28);    // Dark brown background
        private static readonly Color BgMedium     = new Color(101, 77, 50);   // Medium brown
        private static readonly Color BgLight      = new Color(160, 130, 90);  // Light brown
        private static readonly Color BgCream      = new Color(252, 246, 232); // Cream
        private static readonly Color GoldAccent   = new Color(255, 210, 60);  // SDV gold
        private static readonly Color GoldDark     = new Color(180, 145, 50);  // Dark gold
        private static readonly Color TextPrimary  = new Color(255, 245, 230); // Cream text
        private static readonly Color TextSecondary = new Color(200, 185, 155); // Dimmed cream
        private static readonly Color TextDim      = new Color(150, 140, 125);  // Very dim
        private static readonly Color DividerColor = new Color(140, 115, 75, 150); // Divider
        private static readonly Color CardBg       = new Color(252, 246, 232); // Card background
        private static readonly Color CardSelected = new Color(255, 233, 140); // Selected card
        private static readonly Color HoverBg      = new Color(200, 195, 180, 80); // Hover effect

        /// <summary>Рисует стрелку ◄ или ► из игровых курсоров.</summary>
        private static void DrawArrow(SpriteBatch b, Rectangle rect, bool left)
        {
            var src = left
                ? new Rectangle(352, 495, 12, 11)
                : new Rectangle(365, 495, 12, 11);
            b.Draw(Game1.mouseCursors, rect, src, Color.White);
        }

        /// <summary>Рисует текст по центру ширины контента, а не панели.</summary>
        private void DrawCentered(SpriteBatch b, string text, SpriteFont font, int y, Color color,
            float scale = 1f)
        {
            float fit = Math.Max(0.1f, scale);
            int height = Math.Max(1, (int)Math.Ceiling(font.MeasureString("A").Y * fit));
            UiText.Draw(b, font, text, new Rectangle(Frame.Left, y, Frame.Width, height),
                color, UiTextAlign.Center, fit, false, 0.87f,
                full => _hoverText = full, 0f);
        }

        /// <summary>Заголовок секции: штатный dialogueFont в один проход, без искусственного утолщения.</summary>
        private static void DrawSectionHeader(SpriteBatch b, string text, int x, int y) =>
            b.DrawString(Game1.dialogueFont, text, new Vector2(x, y), UiColors.Wood,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

        /// <summary>Заголовок группы: тот же нативный dialogueFont без второго прохода.</summary>
        private static void DrawGroupHeader(SpriteBatch b, string text, int x, int y) =>
            b.DrawString(Game1.dialogueFont, text, new Vector2(x, y), UiColors.Ink,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

        /// <summary>Рисует строку Info обычным нативным шрифтом: подпись слева, значение справа.</summary>
        private void DrawKV(SpriteBatch b, string key, string value, int x, ref int y,
            float rightEdge, float labelWidth)
        {
            int rowH = UiMetrics.RowH;
            var font = Game1.smallFont;
            string fullKey = key + ":";
            var labelRect = new Rectangle(x, y, (int)Math.Max(0, labelWidth - 12f), rowH);
            string shownKey = UiText.Draw(b, font, fullKey, labelRect,
                UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f);

            // Значение прижато к правому краю и обрезается по доступной ширине.
            int maxW = (int)Math.Max(0, rightEdge - (x + labelWidth));
            var valueRect = new Rectangle((int)(x + labelWidth), y, maxW, rowH);
            string shownValue = UiText.Draw(b, font, value, valueRect,
                UiColors.Ink, UiTextAlign.Right, 1f, false, 0.87f);

            // Явная подсказка надёжнее callback-а: полная строка появляется даже если обрезана только подпись.
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if ((shownKey != fullKey || shownValue != value)
                && (labelRect.Contains(mouse) || valueRect.Contains(mouse)))
            {
                _hoverText = fullKey + " " + value;
            }

            y += rowH;
        }

        /// <summary>Рисует текст в заданном масштабе с тенью и утолщёнными штрихами.</summary>
        private static void DrawTextScaled(SpriteBatch b, SpriteFont font, string text,
            Vector2 pos, float scale, Color color)
        {
            // Один проход без тени: полупрозрачная тень сглаживала пиксельные штрихи.
            var anchor = new Vector2((int)Math.Round(pos.X), (int)Math.Round(pos.Y));
            b.DrawString(font, text, anchor, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.87f);
        }

        // Сетка 10×10 для иконки разворота: две диагональные стрелки ↗↙, без спрайтов.
        private static readonly (int X, int Y)[] ExpandIconCells =
        {
            (5, 1), (6, 1), (7, 1), (8, 1), (8, 2), (8, 3), (8, 4), (7, 2), (6, 3), (5, 4),
            (1, 8), (2, 8), (3, 8), (4, 8), (1, 7), (1, 6), (1, 5), (2, 7), (3, 6), (4, 5),
        };

        /// <summary>Пиксельная иконка разворота таблицы: две стрелки ↗↙ блоками 2×2.</summary>
        private static void DrawExpandIcon(SpriteBatch b, int x, int y, int size, Color color)
        {
            int cell = Math.Max(2, size / 10);
            int offset = (size - cell * 10) / 2;
            foreach (var (cx, cy) in ExpandIconCells)
                b.Draw(Game1.staminaRect,
                    new Rectangle(x + offset + cx * cell, y + offset + cy * cell, cell, cell), color);
        }

        /// <summary>Draw a magnifying glass icon for search.</summary>
        private static void DrawSearchIcon(SpriteBatch b, int x, int y, int size)
        {
            // Ванильная лупа находится в верхней строке курсоров, а не в середине атласа.
            var src = new Rectangle(80, 0, 16, 16);
            b.Draw(Game1.mouseCursors, new Rectangle(x, y, size, size), src, Color.White);
        }

        /// <summary>Читаемое имя локации с необязательным алиасом i18n.</summary>
        private string DisplayLocationName(string name) => DisplayText.Location(name, _i18n);

        /// <summary>Читаемая подпись клавиши для настроек (MouseMiddle → СКМ).</summary>
        private string FormatKeyBinding(SButton button) => DisplayText.Key(button, _i18n);
    }
}
