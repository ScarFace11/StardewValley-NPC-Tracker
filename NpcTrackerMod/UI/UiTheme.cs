using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Классические элементы меню SDV: рамки из menuTexture, флажок и ползунок из курсоров.</summary>
    internal static class UiTheme
    {
        /// <summary>Источник 9-slice рамки меню: деревянная панель с оранжевой фаской.</summary>
        public static Rectangle BoxSource => new Rectangle(0, 256, 60, 60);

        /// <summary>Тёплый оттенок пустой панели меню.</summary>
        private static readonly Color FieldTint = new Color(246, 238, 222);

        // ── Панель и название ─────────────────────────────────────────────────────────

        /// <summary>Стандартная панель меню с деревянной рамкой.</summary>
        public static void DrawPanel(SpriteBatch b, Rectangle r) =>
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height, Color.White, 1f, true);

        /// <summary>Плашка с названием мода: сидит на верхней рамке панели, как у ванильных окон.</summary>
        public static void DrawTitlePlate(SpriteBatch b, Rectangle panel, string title)
        {
            var size = Game1.dialogueFont.MeasureString(title ?? string.Empty);

            int w = (int)size.X + 64;
            // У верхнего края экрана плашка остаётся видимой целиком.
            var plate = new Rectangle(panel.X + (panel.Width - w) / 2,
                Math.Max(2, panel.Y - 29), w, 58);

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                plate.X, plate.Y, plate.Width, plate.Height, Color.White, 0.75f, true);

            DrawTextCentered(b, Game1.dialogueFont, title, plate, 1f, UiColors.Ink);
        }

        /// <summary>Заголовок по центру верхней части панели.</summary>
        public static void DrawHeader(SpriteBatch b, Rectangle panel, string title, SpriteFont font)
        {
            string shown = UiText.Fit(font, title, panel.Width - 40);
            var sz = font.MeasureString(shown);
            UiTheme.DrawText(b, shown, font,
                new Vector2(panel.X + (panel.Width - sz.X) / 2f, panel.Y + 10),
                UiColors.Ink);
        }

        /// <summary>Заголовок секции: нативный dialogueFont, деревянный тон и пиксельное утолщение вторым проходом.</summary>
        public static void DrawSectionHeader(SpriteBatch b, string text, Rectangle area,
            Action<string> onTruncated)
        {
            if (area.Width <= 1) return;

            string shown = UiText.Fit(Game1.dialogueFont, text, area.Width - 1);
            var size = Game1.dialogueFont.MeasureString(shown);
            var pos = new Vector2(area.X, (int)Math.Round(area.Y + (area.Height - size.Y) / 2f));

            // Второй проход на 1 px даёт пиксельное утолщение без изменения шрифта.
            b.DrawString(Game1.dialogueFont, shown, pos, UiColors.Wood,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
            b.DrawString(Game1.dialogueFont, shown, pos + new Vector2(1f, 0f), UiColors.Wood,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

            if (shown != text && area.Contains(Game1.getMouseX(), Game1.getMouseY()))
                onTruncated?.Invoke(text);
        }

        // ── Кнопки и вкладки ──────────────────────────────────────────────────────────

        /// <summary>Смысловой стиль кнопки: основное действие, опасное, второстепенное или обычное.</summary>
        public enum ButtonStyle
        {
            Default,
            Primary,
            Danger,
            Muted
        }

        /// <summary>Деревянная кнопка с подписью по центру.</summary>
        public static void DrawButton(SpriteBatch b, Rectangle r, string label, bool hover,
            Color? textColor = null, float? labelScale = null,
            ButtonStyle style = ButtonStyle.Default)
        {
            float scale = MathHelper.Clamp(r.Height / 58f, 0.5f, 0.85f);

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height, ButtonTint(style, hover), scale, false);

            DrawTextCentered(b, Game1.smallFont, label, r, 1f,
                textColor ?? UiColors.Ink, r.Width - 18);
        }

        // Оттенки только из палитры дерева и пергамента: стиль читается без новых цветов.
        private static Color ButtonTint(ButtonStyle style, bool hover)
        {
            switch (style)
            {
                case ButtonStyle.Primary:
                    return hover ? new Color(255, 236, 172) : new Color(255, 222, 132);
                case ButtonStyle.Danger:
                    return hover ? new Color(242, 202, 178) : new Color(228, 190, 170);
                case ButtonStyle.Muted:
                    return hover ? new Color(240, 224, 196) : new Color(226, 208, 180);
                default:
                    return hover ? new Color(255, 226, 174) : Color.White;
            }
        }

        /// <summary>Деревянная кнопка с игровой иконкой слева от подписи.</summary>
        public static void DrawButtonWithIcon(SpriteBatch b, Rectangle r, string label, bool hover,
            Rectangle iconSource, Color? textColor = null)
        {
            float scale = MathHelper.Clamp(r.Height / 58f, 0.5f, 0.85f);

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height,
                hover ? new Color(255, 226, 174) : Color.White, scale, false);

            const float iconScale = 2f;
            int iconW = (int)(iconSource.Width * iconScale);
            int iconH = (int)(iconSource.Height * iconScale);
            int iconX = r.X + 10;
            int iconY = r.Y + (r.Height - iconH) / 2;
            b.Draw(Game1.mouseCursors, new Rectangle(iconX, iconY, iconW, iconH),
                iconSource, Color.White);

            int textX = iconX + iconW + 6;
            var area = new Rectangle(textX, r.Y, Math.Max(0, r.Right - 10 - textX), r.Height);
            DrawTextCentered(b, Game1.smallFont, label, area, 1f,
                textColor ?? UiColors.Ink, area.Width);
        }

        /// <summary>Кнопка-переключатель: светлая плашка для второго положения, тёмная для первого.</summary>
        public static void DrawStateButton(SpriteBatch b, Rectangle r, string label,
            bool on, bool hover)
        {
            float scale = MathHelper.Clamp(r.Height / 58f, 0.5f, 0.85f);

            // Выбранное положение — тёплое золото, второе — приглушённый пергамент.
            Color tint = on
                ? (hover ? new Color(255, 236, 172) : new Color(255, 222, 132))
                : (hover ? new Color(240, 224, 196) : new Color(226, 208, 180));

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height, tint, scale, false);

            DrawTextCentered(b, Game1.smallFont, label, r, 1f,
                on ? UiColors.Ink : UiColors.Neutral, r.Width - 20);
        }

        /// <summary>Вкладка с горизонтальной подписью: активная светлая и выступает из панели.</summary>
        public static void DrawTab(SpriteBatch b, Rectangle r, string label, bool active)
        {
            // Неактивная плашка остаётся светлой: на тёмном фоне вкладки иначе не читаются.
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height,
                active ? Color.White : new Color(238, 218, 186), 0.75f, active);

            DrawTextCentered(b, Game1.dialogueFont, label,
                new Rectangle(r.X + 12, r.Y, r.Width - 24, r.Height), 1f,
                active ? UiColors.Ink : UiColors.Neutral, r.Width - 24);
        }

        // ── Флажок ───────────────────────────────────────────────────────────────────

        /// <summary>Ванильный флажок: коричневая рамка и зелёный крест у выбранного.</summary>
        public static void DrawCheckSprite(SpriteBatch b, int x, int y, bool on, float alpha = 1f,
            float scale = 3.5f)
        {
            var src = on ? new Rectangle(236, 425, 9, 9) : new Rectangle(227, 425, 9, 9);

            b.Draw(Game1.mouseCursors, new Vector2(x, y), src, Color.White * alpha, 0f,
                Vector2.Zero, scale, SpriteEffects.None, 0.9f);
        }

        // ── Слайдер и полоса прокрутки ───────────────────────────────────────────────

        /// <summary>Размер ползунка: по его высоте считается и жёлоб слайдера.</summary>
        // Слайдер настроек игры: жёлоб 6×6 и ползунок 10×6, оба в масштабе 4 — высота 24.
        public const int SliderKnobW = 40;
        public const int SliderKnobH = 24;
        public const int SliderTrackH = SliderKnobH;

        /// <summary>Копия ванильного OptionsSlider: тот же спрайт, масштаб и высота, что в настройках игры.</summary>
        public static void DrawSlider(SpriteBatch b, Rectangle track, int knobX, bool hover)
        {
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors,
                new Rectangle(403, 383, 6, 6),
                track.X, track.Y, track.Width, track.Height, Color.White, 4f, false);

            // Ползунок идёт от левого края жёлоба до правого, не выступая наружу.
            int minX = track.X;
            int maxX = Math.Max(minX, track.Right - SliderKnobW);
            int kx = MathHelper.Clamp(knobX - SliderKnobW / 2, minX, maxX);

            b.Draw(Game1.mouseCursors, new Vector2(kx, track.Y),
                new Rectangle(420, 441, 10, 6),
                hover ? new Color(255, 240, 214) : Color.White,
                0f, Vector2.Zero, 4f, SpriteEffects.None, 0.9f);
        }

        /// <summary>Полоса прокрутки инспектора: деревянный жёлоб и золотой бегунок без стрелок.</summary>
        public static void DrawScrollbar(SpriteBatch b, Rectangle track, int thumbY, int thumbH)
        {
            DrawWoodTrack(b, track, new Color(208, 174, 128));

            var thumb = new Rectangle(track.X + 2, thumbY,
                Math.Max(12, track.Width - 4), Math.Max(20, thumbH));
            DrawWoodTrack(b, thumb, new Color(238, 190, 92));
        }

        /// <summary>Фон строки из текстуры меню вместо плоской заливки.</summary>
        public static void DrawRowFill(SpriteBatch b, Rectangle r, Color tint) =>
            b.Draw(Game1.menuTexture, r, new Rectangle(BoxSource.X + 16, BoxSource.Y + 16, 1, 1), tint);

        /// <summary>Рамка строки из 9-slice текстуры меню.</summary>
        public static void DrawRowBox(SpriteBatch b, Rectangle r, Color tint)
        {
            float scale = MathHelper.Clamp(r.Height / 120f, 0.35f, 0.6f);
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height, tint, scale, false);
        }

        /// <summary>Внутренняя рамка строки: четыре плотных края без заливки и без тонких линий.</summary>
        public static void DrawRowBorder(SpriteBatch b, Rectangle r, Color tint, int thickness)
        {
            if (thickness <= 0 || r.Width <= thickness * 2 || r.Height <= thickness * 2) return;

            var pixel = new Rectangle(BoxSource.X + 16, BoxSource.Y + 16, 1, 1);
            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Y, r.Width, thickness), pixel, tint);
            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), pixel, tint);
            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Y + thickness, thickness, r.Height - thickness * 2), pixel, tint);
            b.Draw(Game1.menuTexture, new Rectangle(r.Right - thickness, r.Y + thickness, thickness, r.Height - thickness * 2), pixel, tint);
        }

        /// <summary>Рамка строки без заливки: у объединённых строк остаются только внешние края.</summary>
        public static void DrawRowFrame(SpriteBatch b, Rectangle r, Color tint)
        {
            const int edge = 8;
            var src = BoxSource;
            int midW = Math.Max(0, r.Width - edge * 2);
            int midH = Math.Max(0, r.Height - edge * 2);

            // Углы берутся из тех же 16×16 фрагментов, что и у DrawRowBox.
            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Y, edge, edge),
                new Rectangle(src.X, src.Y, 16, 16), tint);
            b.Draw(Game1.menuTexture, new Rectangle(r.Right - edge, r.Y, edge, edge),
                new Rectangle(src.Right - 16, src.Y, 16, 16), tint);
            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Bottom - edge, edge, edge),
                new Rectangle(src.X, src.Bottom - 16, 16, 16), tint);
            b.Draw(Game1.menuTexture, new Rectangle(r.Right - edge, r.Bottom - edge, edge, edge),
                new Rectangle(src.Right - 16, src.Bottom - 16, 16, 16), tint);

            if (midW > 0)
            {
                b.Draw(Game1.menuTexture, new Rectangle(r.X + edge, r.Y, midW, edge),
                    new Rectangle(src.X + 16, src.Y, src.Width - 32, 16), tint);
                b.Draw(Game1.menuTexture, new Rectangle(r.X + edge, r.Bottom - edge, midW, edge),
                    new Rectangle(src.X + 16, src.Bottom - 16, src.Width - 32, 16), tint);
            }

            if (midH > 0)
            {
                b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Y + edge, edge, midH),
                    new Rectangle(src.X, src.Y + 16, 16, src.Height - 32), tint);
                b.Draw(Game1.menuTexture, new Rectangle(r.Right - edge, r.Y + edge, edge, midH),
                    new Rectangle(src.Right - 16, src.Y + 16, 16, src.Height - 32), tint);
            }
        }

        /// <summary>Узкая деревянная плашка из текстуры меню для жёлоба и бегунка.</summary>
        public static void DrawWoodTrack(SpriteBatch b, Rectangle r, Color tint)
        {
            const int s = 5;
            var src = BoxSource;
            int midW = r.Width - s * 2;
            int midH = r.Height - s * 2;

            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Y, s, s),
                new Rectangle(src.X, src.Y, 16, 16), tint);
            b.Draw(Game1.menuTexture, new Rectangle(r.Right - s, r.Y, s, s),
                new Rectangle(src.Right - 16, src.Y, 16, 16), tint);
            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Bottom - s, s, s),
                new Rectangle(src.X, src.Bottom - 16, 16, 16), tint);
            b.Draw(Game1.menuTexture, new Rectangle(r.Right - s, r.Bottom - s, s, s),
                new Rectangle(src.Right - 16, src.Bottom - 16, 16, 16), tint);

            if (midW > 0)
            {
                b.Draw(Game1.menuTexture, new Rectangle(r.X + s, r.Y, midW, s),
                    new Rectangle(src.X + 16, src.Y, src.Width - 32, 16), tint);
                b.Draw(Game1.menuTexture, new Rectangle(r.X + s, r.Bottom - s, midW, s),
                    new Rectangle(src.X + 16, src.Bottom - 16, src.Width - 32, 16), tint);
            }

            if (midH > 0)
            {
                b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Y + s, s, midH),
                    new Rectangle(src.X, src.Y + 16, 16, src.Height - 32), tint);
                b.Draw(Game1.menuTexture, new Rectangle(r.Right - s, r.Y + s, s, midH),
                    new Rectangle(src.Right - 16, src.Y + 16, 16, src.Height - 32), tint);
            }

            if (midW > 0 && midH > 0)
                b.Draw(Game1.menuTexture, new Rectangle(r.X + s, r.Y + s, midW, midH),
                    new Rectangle(src.X + 16, src.Y + 16, src.Width - 32, src.Height - 32), tint);
        }

        // ── Рамки ────────────────────────────────────────────────────────────────────

        /// <summary>Плоская рамка из Cursors: тонкая обводка без деревянного узора.</summary>
        public static void DrawInkBox(SpriteBatch b, Rectangle r, Color tint, bool shadow = false) =>
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(403, 383, 6, 6),
                r.X, r.Y, r.Width, r.Height, tint, 4f, shadow);

        // ── Текст ────────────────────────────────────────────────────────────────────

        /// <summary>Текст без тени: пиксельные штрихи не сглаживаются.</summary>
        public static void DrawText(SpriteBatch b, string text, SpriteFont font,
            Vector2 position, Color color) =>
            b.DrawString(font, text, position, color);

        /// <summary>Текст по центру области с мягкой тенью.</summary>
        public static void DrawTextCentered(SpriteBatch b, SpriteFont font, string text,
            Rectangle area, float scale, Color color, float maxWidth = 0f)
        {
            string shown = maxWidth > 0f ? UiText.Fit(font, text, maxWidth / scale) : text;
            var size = font.MeasureString(shown) * scale;

            // Один проход без тени: тень сглаживала пиксельные штрихи.
            var pos = new Vector2((int)Math.Round(area.X + (area.Width - size.X) / 2f),
                                  (int)Math.Round(area.Y + (area.Height - size.Y) / 2f));

            b.DrawString(font, shown, pos, color,
                0f, Vector2.Zero, scale, SpriteEffects.None, 0.88f);
        }
    }
}
