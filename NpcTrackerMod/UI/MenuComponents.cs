using System;
using System.Collections.Generic;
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
        private const int MinPortrait = 24;

        // Вердикты по текстурам запоминаются: GetData для одной и той же картинки не повторяется.
        private static readonly Dictionary<Texture2D, bool> Verdicts = new Dictionary<Texture2D, bool>();
        private static readonly Dictionary<Texture2D, bool> Transparency = new Dictionary<Texture2D, bool>();

        /// <summary>Годится ли текстура как портрет или это заглушка мода.</summary>
        public static bool IsUsable(Texture2D portrait)
        {
            if (portrait == null) return false;
            if (portrait.Width < MinPortrait || portrait.Height < MinPortrait) return false;
            if (Verdicts.TryGetValue(portrait, out bool cached)) return cached;

            bool usable = !IsFlat(portrait);
            Verdicts[portrait] = usable;
            return usable;
        }

        /// <summary>Причина, по которой вместо портрета рисуется буква; null — портрет годится.</summary>
        public static string GetFallbackReason(Texture2D portrait)
        {
            if (portrait == null) return "no portrait texture";

            string size = $"{portrait.Width}x{portrait.Height}";
            if (portrait.Width < MinPortrait || portrait.Height < MinPortrait)
                return $"texture {size}, minimum is {MinPortrait}";

            return IsUsable(portrait) ? null : $"flat placeholder {size}";
        }

        /// <summary>Заглушка модов — один непрозрачный цвет; у портрета есть прозрачный фон.</summary>
        private static bool IsFlat(Texture2D portrait)
        {
            try
            {
                var data = new Color[portrait.Width * portrait.Height];
                portrait.GetData(data);

                // Прозрачные пиксели — признак настоящего портрета, а не цветного квадрата.
                for (int i = 0; i < data.Length; i++)
                {
                    if (data[i].A == 0) return false;
                }

                Color first = data[0];
                for (int i = 1; i < data.Length; i++)
                {
                    if (data[i] != first) return false;
                }
                return true;
            }
            catch
            {
                // Текстура недоступна для чтения — считаем её настоящим портретом.
                return false;
            }
        }

        /// <summary>Есть ли в портрете прозрачные пиксели: у непрозрачных нужна рамка, иначе квадрат сливается со строкой.</summary>
        public static bool HasTransparency(Texture2D portrait)
        {
            if (portrait == null) return true;
            if (Transparency.TryGetValue(portrait, out bool cached)) return cached;

            bool transparent = true;

            try
            {
                var data = new Color[portrait.Width * portrait.Height];
                portrait.GetData(data);

                transparent = false;
                for (int i = 0; i < data.Length; i++)
                {
                    if (data[i].A != 0) continue;
                    transparent = true;
                    break;
                }
            }
            catch
            {
                // Текстура недоступна для чтения — рамку не добавляем.
            }

            Transparency[portrait] = transparent;
            return transparent;
        }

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
        /// <summary>Возвращает строку, которая гарантированно влезает в maxWidth; обрезка кончается тремя точками, потому что символа «…» в игровых шрифтах нет.</summary>
        public static string Fit(SpriteFont font, string text, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0) return text;
            if (font.MeasureString(text).X <= maxWidth) return text;

            // Ширина монотонна по длине префикса, поэтому хватает log2(len) замеров вместо перебора.
            int lo   = 1;
            int hi   = text.Length - 1;
            int best = 0;

            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                string candidate = text.Substring(0, mid).TrimEnd() + "...";

                if (font.MeasureString(candidate).X <= maxWidth)
                {
                    best = mid;
                    lo   = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            return best > 1 ? text.Substring(0, best).TrimEnd() + "..." : "...";
        }
    }

    /// <summary>Кеш ширин текста: MeasureString дорогой, а подписи повторяются каждый кадр.</summary>
    internal static class UiMeasure
    {
        private static readonly Dictionary<string, float> Cache
            = new Dictionary<string, float>(StringComparer.Ordinal);

        private static SpriteFont _cachedFont;

        /// <summary>Ширина строки в пикселях; повторные запросы берутся из кеша.</summary>
        public static float Width(SpriteFont font, string text)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            if (!ReferenceEquals(font, _cachedFont))
            {
                Cache.Clear();
                _cachedFont = font;
            }

            if (Cache.TryGetValue(text, out float width)) return width;

            // Кеш не должен расти бесконечно при наборе поиска.
            if (Cache.Count > 512) Cache.Clear();

            width = font.MeasureString(text).X;
            Cache[text] = width;
            return width;
        }
    }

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
            string shown = UiTextFit.Fit(font, title, panel.Width - 40);
            var sz = font.MeasureString(shown);
            UiTheme.DrawText(b, shown, font,
                new Vector2(panel.X + (panel.Width - sz.X) / 2f, panel.Y + 10),
                UiColors.Ink);
        }

        // ── Кнопки и вкладки ──────────────────────────────────────────────────────────

        /// <summary>Деревянная кнопка с подписью по центру.</summary>
        public static void DrawButton(SpriteBatch b, Rectangle r, string label, bool hover,
            Color? textColor = null, float? labelScale = null)
        {
            float scale = MathHelper.Clamp(r.Height / 58f, 0.5f, 0.85f);

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height,
                hover ? new Color(255, 242, 208) : Color.White, scale, false);

            DrawTextCentered(b, Game1.smallFont, label, r, 1f,
                textColor ?? UiColors.Ink, r.Width - 18);
        }

        /// <summary>Кнопка-переключатель: светлая плашка для второго положения, тёмная для первого.</summary>
        public static void DrawStateButton(SpriteBatch b, Rectangle r, string label,
            bool on, bool hover)
        {
            float scale = MathHelper.Clamp(r.Height / 58f, 0.5f, 0.85f);

            // Оба положения светлые: подпись должна читаться в любом состоянии.
            Color tint = on
                ? (hover ? new Color(255, 240, 198) : new Color(255, 250, 236))
                : (hover ? new Color(246, 232, 206) : new Color(238, 222, 196));

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height, tint, scale, false);

            DrawTextCentered(b, Game1.smallFont, label, r, 1f,
                UiColors.Ink, r.Width - 20);
        }

        /// <summary>Вкладка с горизонтальной подписью: активная светлая и выступает из панели.</summary>
        public static void DrawTab(SpriteBatch b, Rectangle r, string label, bool active)
        {
            // Неактивная плашка остаётся светлой: на тёмном фоне вкладки иначе не читаются.
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height,
                active ? Color.White : new Color(238, 218, 186), 0.75f, active);

            DrawTextCentered(b, Game1.dialogueFont, label, r, 1f,
                active ? UiColors.Ink : UiColors.Neutral, r.Width - 24);
        }

        // ── Флажок ───────────────────────────────────────────────────────────────────

        /// <summary>Ванильный флажок: коричневая рамка и зелёный крест у выбранного.</summary>
        public static void DrawCheckSprite(SpriteBatch b, int x, int y, bool on, float alpha = 1f)
        {
            var src = on ? new Rectangle(236, 425, 9, 9) : new Rectangle(227, 425, 9, 9);

            b.Draw(Game1.mouseCursors, new Vector2(x, y), src, Color.White * alpha, 0f,
                Vector2.Zero, 3.5f, SpriteEffects.None, 0.9f);
        }

        // ── Слайдер и полоса прокрутки ───────────────────────────────────────────────

        /// <summary>Слайдер на спрайтах настроек игры: серый жёлоб и оранжевый ползунок.</summary>
        public static void DrawSlider(SpriteBatch b, Rectangle track, int knobX, bool hover)
        {
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors,
                new Rectangle(403, 383, 6, 6),
                track.X, track.Y, track.Width, track.Height, Color.White, 4f, false);

            const int knobW = 30;
            const int knobH = 18;
            int kx = MathHelper.Clamp(knobX - knobW / 2, track.X - 8, track.Right - knobW + 8);
            int ky = track.Y + (track.Height - knobH) / 2;

            b.Draw(Game1.mouseCursors, new Vector2(kx, ky),
                new Rectangle(420, 441, 10, 6),
                hover ? new Color(255, 236, 200) : Color.White,
                0f, Vector2.Zero, 3f, SpriteEffects.None, 0.9f);
        }

        /// <summary>Ванильная полоса прокрутки: стрелки и тёплый бегунок без белой подложки.</summary>
        public static void DrawVanillaScrollbar(SpriteBatch b, Rectangle up, Rectangle down,
            Rectangle track, int thumbY, int thumbH, bool hoverUp, bool hoverDown)
        {
            if (hoverUp)
                b.Draw(Game1.staminaRect, up, new Color(255, 244, 214, 110));
            if (hoverDown)
                b.Draw(Game1.staminaRect, down, new Color(255, 244, 214, 110));

            b.Draw(Game1.mouseCursors, new Rectangle(up.X + 4, up.Y + 4, 20, 16),
                new Rectangle(421, 459, 11, 12), Color.White);
            b.Draw(Game1.mouseCursors, new Rectangle(down.X + 4, down.Y + 4, 20, 16),
                new Rectangle(421, 472, 11, 12), Color.White);

            var thumb = new Rectangle(track.X + 3, thumbY, Math.Max(8, track.Width - 6), thumbH);
            b.Draw(Game1.staminaRect, thumb, new Color(206, 137, 40));
            Border(b, thumb, new Color(124, 72, 22), 1);
        }

        /// <summary>Полоса прокрутки инспектора: деревянный жёлоб и золотой бегунок без стрелок.</summary>
        public static void DrawScrollbar(SpriteBatch b, Rectangle track, int thumbY, int thumbH)
        {
            DrawWoodTrack(b, track, new Color(208, 174, 128));

            var thumb = new Rectangle(track.X + 2, thumbY,
                Math.Max(12, track.Width - 4), Math.Max(20, thumbH));
            DrawWoodTrack(b, thumb, new Color(238, 190, 92));
        }

        /// <summary>Узкая деревянная плашка из текстуры меню для жёлоба и бегунка.</summary>
        private static void DrawWoodTrack(SpriteBatch b, Rectangle r, Color tint)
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

        // ── Поля и рамки ─────────────────────────────────────────────────────────────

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

        /// <summary>Плоская рамка из Cursors: тонкая обводка без деревянного узора.</summary>
        public static void DrawInkBox(SpriteBatch b, Rectangle r, Color tint, bool shadow = false) =>
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(403, 383, 6, 6),
                r.X, r.Y, r.Width, r.Height, tint, 4f, shadow);

        /// <summary>Прямоугольная рамка заданной толщины по краям rect.</summary>
        public static void Border(SpriteBatch b, Rectangle r, Color color, int thickness)
        {
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, r.Width, thickness), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, thickness, r.Height), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
        }

        // ── Текст ────────────────────────────────────────────────────────────────────

        /// <summary>Текст без тени: пиксельные штрихи не сглаживаются.</summary>
        public static void DrawText(SpriteBatch b, string text, SpriteFont font,
            Vector2 position, Color color) =>
            b.DrawString(font, text, position, color);

        /// <summary>Текст по центру области с мягкой тенью.</summary>
        public static void DrawTextCentered(SpriteBatch b, SpriteFont font, string text,
            Rectangle area, float scale, Color color, float maxWidth = 0f)
        {
            string shown = maxWidth > 0f ? UiTextFit.Fit(font, text, maxWidth / scale) : text;
            var size = font.MeasureString(shown) * scale;

            // Один проход без тени: тень сглаживала пиксельные штрихи.
            var pos = new Vector2((int)Math.Round(area.X + (area.Width - size.X) / 2f),
                                  (int)Math.Round(area.Y + (area.Height - size.Y) / 2f));

            b.DrawString(font, shown, pos, color,
                0f, Vector2.Zero, scale, SpriteEffects.None, 0.88f);
        }
    }

    /// <summary>Цвета текста на светлых карточках инспектора.</summary>
    internal static class UiColors
    {
        // Природная палитра: дерево, золото, листва и пергамент ванильных меню.
        public static readonly Color Wood      = new Color(149, 85, 14);
        public static readonly Color Gold      = new Color(176, 135, 22);
        public static readonly Color Leaf      = new Color(21, 84, 11);
        public static readonly Color Parchment = new Color(246, 238, 219);

        public static readonly Color Ink      = new Color(72, 44, 20);
        public static readonly Color InkSoft  = new Color(126, 94, 56);
        public static readonly Color Time     = new Color(132, 60, 8);
        public static readonly Color Dim      = new Color(158, 142, 118);
        public static readonly Color Neutral  = new Color(116, 78, 40);
        public static readonly Color Positive = new Color(64, 132, 46);
        public static readonly Color Negative = new Color(178, 56, 38);

        // Сильное, но ванильное выделение строки: пшеничный тон поверх пергамента.
        public static readonly Color RowCurrent = new Color(255, 231, 155);
        public static readonly Color RowHover   = new Color(255, 241, 199);
    }

    /// <summary>Кнопка, ширина которой считается по подписи.</summary>
    internal static class UiButton
    {
        public static int Width(string label, int minWidth = 76, int padding = 28) =>
            Math.Max(minWidth, (int)Game1.smallFont.MeasureString(label).X + padding);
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
