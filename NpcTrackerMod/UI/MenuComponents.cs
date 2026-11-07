using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Рисует портрет NPC: из текстуры берётся только первый кадр.</summary>
    internal static class PortraitDraw
    {
        private const int MaxFrame = 64;

        /// <summary>Рисует первый кадр портрета в dest. У модов текстура бывает полосой из нескольких кадров анимации.</summary>
        public static void Draw(SpriteBatch b, Texture2D portrait, Rectangle dest)
        {
            if (b == null || portrait == null) return;
            if (dest.Width <= 0 || dest.Height <= 0) return;

            // Кадр портрета — квадрат до 64 px; остальное в текстуре — другие кадры серии.
            int frameW = Math.Min(MaxFrame, portrait.Width);
            int frameH = Math.Min(MaxFrame, portrait.Height);
            if (frameW <= 0 || frameH <= 0) return;

            b.Draw(portrait, dest, new Rectangle(0, 0, frameW, frameH), Color.White);
        }
    }

    /// <summary>Обрезка строки по фактической ширине шрифта.</summary>
    internal static class UiTextFit
    {
        /// <summary>Возвращает строку, которая гарантированно влезает в maxWidth, с многоточием на конце.</summary>
        public static string Fit(SpriteFont font, string text, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0) return text;
            if (font.MeasureString(text).X <= maxWidth) return text;

            for (int len = text.Length - 1; len > 1; len--)
            {
                string candidate = text.Substring(0, len).TrimEnd() + "…";
                if (font.MeasureString(candidate).X <= maxWidth)
                    return candidate;
            }
            return "…";
        }
    }

    /// <summary>Классические элементы меню SDV: текстура menuTexture, галочки из курсоров, золотой ползунок.</summary>
    internal static class UiTheme
    {
        public static Rectangle BoxSource => new Rectangle(0, 256, 60, 60);

        // Неокрашенные тайлы меню: те же формы, что у menuTexture, но без цвета — их тонируют под состояние.
        private static Texture2D _stateTiles;
        private static bool _stateTilesLoaded;

        private static Texture2D StateTiles()
        {
            if (_stateTilesLoaded) return _stateTiles;
            _stateTilesLoaded = true;

            try
            {
                _stateTiles = Game1.content.Load<Texture2D>("Maps/MenuTilesUncolored");
            }
            catch (Exception)
            {
                // Без этого файла остаётся плоская рамка из Cursors.
                _stateTiles = null;
            }

            return _stateTiles;
        }

        /// <summary>Рамка состояния из MenuTilesUncolored: тонируется в зелёный для включённого и красный для сброса.</summary>
        public static void DrawStateFrame(SpriteBatch b, Rectangle r, Color tint, float scale = 0.55f)
        {
            if (r.Width <= 2 || r.Height <= 2) return;

            var tiles = StateTiles();
            if (tiles != null)
            {
                IClickableMenu.drawTextureBox(b, tiles, BoxSource,
                    r.X, r.Y, r.Width, r.Height, tint, scale, false);
                return;
            }

            DrawInkBox(b, r, tint, true);
        }

        /// <summary>Вдавленное поле ввода: тёмный верх и светлый низ вместо деревянной рамки.</summary>
        public static void DrawInsetField(SpriteBatch b, Rectangle r, bool active)
        {
            b.Draw(Game1.staminaRect, r, active ? new Color(250, 240, 220) : new Color(236, 220, 192));
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, r.Width, 2), new Color(172, 138, 94));
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, 2, r.Height), new Color(172, 138, 94));
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Bottom - 2, r.Width, 2), new Color(255, 246, 224));
            b.Draw(Game1.staminaRect, new Rectangle(r.Right - 2, r.Y, 2, r.Height), new Color(255, 246, 224));

            if (active)
                Border(b, r, new Color(205, 155, 45), 1);
        }

        /// <summary>Шапка окна: отдельная полоса под название мода и крестик закрытия.</summary>
        public static void DrawHeaderBar(SpriteBatch b, Rectangle panel, string title, SpriteFont font)
        {
            var bar = new Rectangle(panel.X + 12, panel.Y + 8, panel.Width - 24, 46);

            b.Draw(Game1.staminaRect, bar, new Color(238, 214, 176));
            Border(b, bar, new Color(150, 104, 54), 2);
            b.Draw(Game1.staminaRect,
                new Rectangle(bar.X + 2, bar.Bottom - 6, bar.Width - 4, 1), new Color(198, 164, 116));

            string shown = UiTextFit.Fit(font, title, bar.Width - 120);
            var sz = font.MeasureString(shown);

            Utility.drawTextWithShadow(b, shown, font,
                new Vector2(bar.X + (bar.Width - sz.X) / 2f, bar.Y + (bar.Height - sz.Y) / 2f - 3f),
                new Color(72, 44, 20));
        }

        /// <summary>Плоская кнопка действия: заливка и тонкая рамка без деревянного узора.</summary>
        public static void DrawFlatAction(SpriteBatch b, Rectangle r, string label,
            bool hover, bool enabled, bool border = true)
        {
            b.Draw(Game1.staminaRect, r,
                !enabled ? new Color(232, 220, 202, 150)
                : hover ? new Color(250, 232, 198) : new Color(242, 224, 190));
            if (border)
                Border(b, r, !enabled ? new Color(178, 158, 128) : new Color(158, 100, 58), 2);

            string shown = UiTextFit.Fit(Game1.smallFont, label, r.Width - 12);
            var sz = Game1.smallFont.MeasureString(shown);

            Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                new Vector2(r.X + (r.Width - sz.X) / 2f, r.Y + (r.Height - sz.Y) / 2f),
                !enabled ? new Color(146, 132, 114) : new Color(120, 52, 34));
        }

        /// <summary>Стандартная панель меню с деревянной рамкой.</summary>
        public static void DrawPanel(SpriteBatch b, Rectangle r) =>
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height, Color.White, 1f, true);

        /// <summary>Заголовок по центру верхней части панели.</summary>
        public static void DrawHeader(SpriteBatch b, Rectangle panel, string title, SpriteFont font)
        {
            string shown = UiTextFit.Fit(font, title, panel.Width - 40);
            var sz = font.MeasureString(shown);
            Utility.drawTextWithShadow(b, shown, font,
                new Vector2(panel.X + (panel.Width - sz.X) / 2f, panel.Y + 10),
                Game1.textColor);
        }

        /// <summary>Прямоугольная рамка заданной толщины по краям rect.</summary>
        public static void Border(SpriteBatch b, Rectangle r, Color color, int thickness)
        {
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, r.Width, thickness), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, thickness, r.Height), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
        }

        /// <summary>Кнопка в стиле меню: светлая рамка, текст по центру.</summary>
        public static void DrawButton(SpriteBatch b, Rectangle r, string label, bool hover,
            Color? textColor = null)
        {
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height,
                hover ? new Color(255, 240, 200) : Color.White, 0.8f, false);

            string shown = UiTextFit.Fit(Game1.smallFont, label, r.Width - 12);
            var sz = Game1.smallFont.MeasureString(shown);
            Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                new Vector2(r.X + (r.Width - sz.X) / 2f,
                            r.Y + (r.Height - sz.Y) / 2f),
                textColor ?? Game1.textColor);
        }

        /// <summary>Слайдер на настоящих спрайтах настроек игры: трек и ползунок из Cursors.</summary>
        public static void DrawSlider(SpriteBatch b, Rectangle track, int knobX, bool hover)
        {
            Color tint = hover ? new Color(255, 248, 232) : Color.White;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors,
                new Rectangle(403, 383, 6, 6),
                track.X, track.Y, track.Width, track.Height, tint, 4f, false);

            const int knobW = 40;
            int kx = MathHelper.Clamp(knobX - knobW / 2, track.X - 10, track.Right - knobW + 10);

            b.Draw(Game1.mouseCursors, new Vector2(kx, track.Y),
                new Rectangle(420, 441, 10, 6), Color.White, 0f, Vector2.Zero, 4f,
                SpriteEffects.None, 0.9f);
        }

        /// <summary>Плоская рамка из Cursors: тонкая обводка без деревянного узора, как у строк настроек.</summary>
        public static void DrawInkBox(SpriteBatch b, Rectangle r, Color tint, bool shadow = false) =>
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(403, 383, 6, 6),
                r.X, r.Y, r.Width, r.Height, tint, 4f, shadow);

        /// <summary>Вкладка с вертикальной подписью на текстуре меню.</summary>
        public static void DrawTab(SpriteBatch b, Rectangle r, string label, SpriteFont font, bool active)
        {
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height,
                active ? Color.White : new Color(190, 180, 165), 1f, false);

            var sz = font.MeasureString(label);
            float scale = Math.Min(1f,
                Math.Min((r.Width - 12f) / Math.Max(1f, sz.Y),
                         (r.Height - 14f) / Math.Max(1f, sz.X)));
            scale = Math.Max(0.7f, scale);

            var origin = new Vector2(sz.X / 2f, sz.Y / 2f);
            var pos = new Vector2(r.X + r.Width / 2f, r.Y + r.Height / 2f);

            b.DrawString(font, label, pos,
                active ? Game1.textColor : new Color(100, 90, 75),
                MathHelper.PiOver2, origin, scale, SpriteEffects.None, 0.86f);
        }

        /// <summary>Полоска прокрутки прежних цветов.</summary>
        public static void DrawScrollbar(SpriteBatch b, Rectangle track, int thumbY, int thumbH)
        {
            b.Draw(Game1.staminaRect, track, new Color(180, 165, 140, 100));
            b.Draw(Game1.staminaRect,
                new Rectangle(track.X, thumbY, track.Width, thumbH),
                new Color(130, 100, 60, 200));
        }

        /// <summary>Ванильная полоса прокрутки: стрелки сверху и снизу, деревянный трек и оранжевый бегунок.</summary>
        public static void DrawVanillaScrollbar(SpriteBatch b, Rectangle up, Rectangle down,
            Rectangle track, int thumbY, int thumbH, bool hoverUp, bool hoverDown)
        {
            if (hoverUp)
                IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                    up.X, up.Y, up.Width, up.Height, new Color(255, 240, 200), 0.6f, false);
            if (hoverDown)
                IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                    down.X, down.Y, down.Width, down.Height, new Color(255, 240, 200), 0.6f, false);

            b.Draw(Game1.mouseCursors,
                new Rectangle(up.X + 1, up.Y + 4, 20, 16),
                new Rectangle(421, 459, 11, 12), Color.White);
            b.Draw(Game1.mouseCursors,
                new Rectangle(down.X + 1, down.Y + 4, 20, 16),
                new Rectangle(421, 472, 11, 12), Color.White);

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                track.X - 2, track.Y, track.Width + 4, track.Height,
                new Color(238, 228, 208), 0.5f, false);

            b.Draw(Game1.staminaRect,
                new Rectangle(track.X, thumbY, track.Width, thumbH),
                new Color(214, 143, 43));
            b.Draw(Game1.staminaRect,
                new Rectangle(track.X + 2, thumbY + 2, track.Width - 4, 2),
                new Color(245, 190, 100));
        }
    }

    /// <summary>Цвета текста на светлых карточках инспектора.</summary>
    internal static class UiColors
    {
        public static readonly Color Ink      = new Color(72, 50, 28);
        public static readonly Color InkSoft  = new Color(126, 94, 56);
        public static readonly Color Time     = new Color(150, 99, 18);
        public static readonly Color Dim      = new Color(158, 142, 118);
        public static readonly Color Neutral  = new Color(116, 78, 40);
        public static readonly Color Positive = new Color(64, 132, 46);
        public static readonly Color Negative = new Color(178, 56, 38);

        // Рамки состояний из неокрашенных тайлов меню.
        public static readonly Color StateOn    = new Color(104, 176, 66);
        public static readonly Color StateOff   = new Color(178, 142, 96);
        public static readonly Color StateReset = new Color(198, 82, 64);
        public static readonly Color StateMuted = new Color(186, 158, 136);
    }

    /// <summary>Кнопка, ширина которой считается по подписи.</summary>
    internal static class UiButton
    {
        public static int Width(string label, int minWidth = 76, int padding = 28) =>
            Math.Max(minWidth, (int)Game1.smallFont.MeasureString(label).X + padding);
    }

    /// <summary>Читаемые имена локаций: DisplayName, иначе очищенное внутреннее имя.</summary>
    internal static class LocationNames
    {
        /// <summary>Убирает префикс Custom_ и подчёркивания, если у локации нет осмысленного DisplayName.</summary>
        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;

            var location = Game1.getLocationFromName(name);
            string display = location?.DisplayName;

            // DisplayName у модов часто равен внутреннему имени — такой текст показывать бесполезно.
            bool meaningful = !string.IsNullOrEmpty(display)
                && !string.Equals(display, name, StringComparison.OrdinalIgnoreCase)
                && !display.StartsWith("Custom_", StringComparison.OrdinalIgnoreCase);
            if (meaningful) return display;

            string cleaned = name.Replace("Custom_", string.Empty).Replace('_', ' ').Trim();
            var sb = new System.Text.StringBuilder(cleaned.Length + 8);

            for (int i = 0; i < cleaned.Length; i++)
            {
                char c = cleaned[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(cleaned[i - 1]) && cleaned[i - 1] != ' ')
                    sb.Append(' ');
                sb.Append(c);
            }

            return sb.ToString();
        }
    }

    /// <summary>NPC availability status for color-coded indicators.</summary>
    internal enum NpcStatus
    {
        Available,
        Leaving,
        Unavailable,
        Offline
    }
}
