using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Поле поиска: светлая плашка, подсказка, мигающий курсор и крестик очистки.</summary>
    internal static class UiSearchField
    {
        /// <summary>Место крестика внутри поля; им же проверяются клики.</summary>
        public static Rectangle ClearRect(Rectangle field)
        {
            const int size = 24;
            return new Rectangle(field.Right - 32, field.Y + (field.Height - size) / 2,
                size, size);
        }

        /// <summary>Рисует поле целиком и отдаёт место крестика; пусто, когда ввода нет.</summary>
        public static Rectangle Draw(SpriteBatch b, Rectangle field, string text,
            string placeholder, bool focused)
        {
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                field.X, field.Y, field.Width, field.Height,
                focused ? Color.White : new Color(244, 236, 220), 0.72f, false);

            SpriteFont font = Game1.smallFont;
            text = text ?? string.Empty;

            int textX = field.X + 12;
            int textW = Math.Max(1, field.Right - 44 - textX);
            int textY = field.Y + (int)((field.Height - font.MeasureString("A").Y) / 2f);

            if (text.Length == 0 && !focused)
            {
                b.DrawString(font, placeholder ?? string.Empty, new Vector2(textX, textY),
                    new Color(122, 104, 82), 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);
                return Rectangle.Empty;
            }

            // Курсор мигает раз в полсекунды, как в полях ввода самой игры.
            bool cursorOn = (int)(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 500) % 2 == 0;
            string shown = Tail(font, text + (focused && cursorOn ? "|" : ""), textW);
            b.DrawString(font, shown, new Vector2(textX, textY),
                new Color(64, 46, 26), 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);

            if (text.Length == 0) return Rectangle.Empty;

            var clear = ClearRect(field);
            b.Draw(Game1.mouseCursors, clear, new Rectangle(337, 494, 12, 12), Color.White);
            return clear;
        }

        /// <summary>Хвост строки: введённое остаётся у курсора, а начало уезжает влево.</summary>
        private static string Tail(SpriteFont font, string text, int maxWidth)
        {
            if (font.MeasureString(text).X <= maxWidth) return text;

            int start = text.Length - 1;
            while (start > 0 && font.MeasureString(text.Substring(start - 1)).X <= maxWidth)
                start--;

            return text.Substring(start);
        }
    }
}
