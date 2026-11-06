using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Переключатель с галочкой и текстовой подписью.</summary>
    internal class ClickableCheckbox
    {
        public Rectangle  Bounds    { get; }
        public string     Label     { get; }
        public bool       IsChecked { get; private set; }

        private readonly Action<bool> _onToggle;

        public ClickableCheckbox(Rectangle bounds, string label, bool initial, Action<bool> onToggle)
        {
            Bounds    = bounds;
            Label     = label;
            IsChecked = initial;
            _onToggle = onToggle;
        }

        public bool ContainsPoint(int x, int y) => Bounds.Contains(x, y);

        public void Toggle()
        {
            IsChecked = !IsChecked;
            _onToggle?.Invoke(IsChecked);
        }

        public void Draw(SpriteBatch b)
        {
            try
            {
                var box = new Rectangle(Bounds.X, Bounds.Y + (Bounds.Height - 26) / 2, 26, 26);
                UiTheme.DrawCheck(b, box, IsChecked);

                var textPos = new Vector2(
                    box.Right + 12,
                    Bounds.Y + Bounds.Height / 2f - Game1.dialogueFont.MeasureString(Label).Y / 2f);

                Utility.drawTextWithShadow(b, Label, Game1.dialogueFont, textPos, UiTheme.Ink);
            }
            catch { /* игнорируем ошибки отрисовки отдельного компонента */ }
        }
    }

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

    /// <summary>Пергаментный стиль меню: светлая панель, коричневые рамки, плоские строки и таблички-кнопки.</summary>
    internal static class UiTheme
    {
        public static readonly Color Parchment   = new Color(250, 233, 196);
        public static readonly Color ParchmentHi = new Color(255, 244, 214);
        public static readonly Color ParchmentLo = new Color(240, 215, 170);
        public static readonly Color BorderDark  = new Color(116, 78, 40);
        public static readonly Color BorderSoft  = new Color(203, 166, 112);
        public static readonly Color Ink         = new Color(72, 50, 28);
        public static readonly Color InkSoft     = new Color(126, 94, 56);
        public static readonly Color Accent      = new Color(158, 100, 22);
        public static readonly Color CheckGreen  = new Color(74, 152, 58);
        public static readonly Color RowAlt      = new Color(150, 110, 60, 26);
        public static readonly Color Hover       = new Color(255, 240, 200, 110);
        public static readonly Color Separator   = new Color(116, 78, 40, 70);

        /// <summary>Рисует тень, пергаментную подложку и двойную рамку панели.</summary>
        public static void DrawPanel(SpriteBatch b, Rectangle r)
        {
            b.Draw(Game1.staminaRect, new Rectangle(r.X + 5, r.Y + 6, r.Width, r.Height),
                new Color(38, 24, 10, 90));
            b.Draw(Game1.staminaRect, r, Parchment);

            Border(b, r, BorderDark, 2);
            Border(b, new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6), ParchmentHi, 1);
            Border(b, new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8), BorderSoft, 1);
        }

        /// <summary>Рисует полосу-плашку с заголовком под верхней рамкой панели.</summary>
        public static void DrawHeader(SpriteBatch b, Rectangle panel, string title, SpriteFont font)
        {
            var band = new Rectangle(panel.X + 10, panel.Y + 6, panel.Width - 20, 42);
            b.Draw(Game1.staminaRect, band, ParchmentHi);
            Border(b, band, BorderSoft, 1);

            string shown = UiTextFit.Fit(font, title, band.Width - 16);
            var sz = font.MeasureString(shown);
            Utility.drawTextWithShadow(b, shown, font,
                new Vector2(band.X + (band.Width - sz.X) / 2f,
                            band.Y + (band.Height - sz.Y) / 2f),
                Ink);

            b.Draw(Game1.staminaRect,
                new Rectangle(panel.X + 12, band.Bottom + 2, panel.Width - 24, 1),
                Separator);
        }

        /// <summary>Прямоугольная рамка заданной толщины по краям rect.</summary>
        public static void Border(SpriteBatch b, Rectangle r, Color color, int thickness)
        {
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, r.Width, thickness), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, thickness, r.Height), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
        }

        /// <summary>Заливка строки списка: чередование и подсветка под курсором.</summary>
        public static void DrawRow(SpriteBatch b, Rectangle r, bool alternate, bool hover)
        {
            if (alternate) b.Draw(Game1.staminaRect, r, RowAlt);
            if (hover) b.Draw(Game1.staminaRect, r, Hover);
        }

        /// <summary>Квадратная галочка в пергаментной рамке.</summary>
        public static void DrawCheck(SpriteBatch b, Rectangle box, bool isChecked)
        {
            b.Draw(Game1.staminaRect, box, ParchmentHi);
            Border(b, box, BorderDark, 2);
            if (!isChecked) return;

            b.Draw(Game1.mouseCursors_1_6,
                new Rectangle(box.X + 4, box.Y + 4, box.Width - 8, box.Height - 8),
                new Rectangle(291, 253, 9, 9), Color.White);
        }

        /// <summary>Табличка-кнопка: пергамент, коричневая рамка, текст по центру.</summary>
        public static void DrawButton(SpriteBatch b, Rectangle r, string label, bool hover,
            Color? textColor = null)
        {
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y + 2, r.Width, r.Height),
                new Color(60, 40, 20, 40));
            b.Draw(Game1.staminaRect, r, hover ? new Color(255, 238, 190) : ParchmentHi);
            Border(b, r, hover ? Accent : BorderDark, 2);

            string shown = UiTextFit.Fit(Game1.smallFont, label, r.Width - 12);
            var sz = Game1.smallFont.MeasureString(shown);
            Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                new Vector2(r.X + (r.Width - sz.X) / 2f,
                            r.Y + (r.Height - sz.Y) / 2f),
                textColor ?? Ink);
        }

        /// <summary>Пергаментная наклейка без текста (под иконку).</summary>
        public static void DrawPlaque(SpriteBatch b, Rectangle r)
        {
            b.Draw(Game1.staminaRect, r, ParchmentHi);
            Border(b, r, BorderSoft, 2);
        }

        /// <summary>Тонкий ползунок с квадратным бегунком.</summary>
        public static void DrawSlider(SpriteBatch b, Rectangle track, int knobX, bool hover)
        {
            int lineY = track.Y + track.Height / 2 - 2;
            b.Draw(Game1.staminaRect, new Rectangle(track.X, lineY, track.Width, 4),
                new Color(150, 112, 66));

            var knob = new Rectangle(knobX - 5, track.Y - 6, 10, track.Height + 12);
            b.Draw(Game1.staminaRect, knob, hover ? new Color(255, 246, 216) : ParchmentHi);
            Border(b, knob, hover ? Accent : BorderDark, 1);
        }

        /// <summary>Вкладка с вертикальной подписью; активная — ярче и с тёмной рамкой.</summary>
        public static void DrawTab(SpriteBatch b, Rectangle r, string label, SpriteFont font, bool active)
        {
            b.Draw(Game1.staminaRect, new Rectangle(r.X + 3, r.Y + 4, r.Width, r.Height),
                new Color(38, 24, 10, 70));
            b.Draw(Game1.staminaRect, r, active ? ParchmentHi : ParchmentLo);
            Border(b, r, active ? BorderDark : BorderSoft, 2);

            var sz = font.MeasureString(label);
            float scale = Math.Min(1f,
                Math.Min((r.Width - 12f) / Math.Max(1f, sz.Y),
                         (r.Height - 14f) / Math.Max(1f, sz.X)));
            scale = Math.Max(0.7f, scale);

            var origin = new Vector2(sz.X / 2f, sz.Y / 2f);
            var pos = new Vector2(r.X + r.Width / 2f, r.Y + r.Height / 2f);

            b.DrawString(font, label, pos + new Vector2(1f, 1f),
                new Color(70, 52, 34, 140), MathHelper.PiOver2, origin, scale,
                SpriteEffects.None, 0.85f);
            b.DrawString(font, label, pos, active ? Ink : InkSoft,
                MathHelper.PiOver2, origin, scale, SpriteEffects.None, 0.86f);
        }

        /// <summary>Тонкая полоска прокрутки с пергаментным бегунком.</summary>
        public static void DrawScrollbar(SpriteBatch b, Rectangle track, int thumbY, int thumbH)
        {
            b.Draw(Game1.staminaRect, track, new Color(196, 162, 108, 90));

            var thumb = new Rectangle(track.X, thumbY, track.Width, thumbH);
            b.Draw(Game1.staminaRect, thumb, new Color(168, 124, 66, 220));
            Border(b, thumb, BorderDark, 1);
        }
    }

    /// <summary>Цвета текста на пергаменте: серый здесь не читается.</summary>
    internal static class UiColors
    {
        public static readonly Color Ink      = UiTheme.Ink;
        public static readonly Color InkSoft  = UiTheme.InkSoft;
        public static readonly Color Time     = UiTheme.Accent;
        public static readonly Color Dim      = new Color(158, 142, 118);
        public static readonly Color Neutral  = UiTheme.BorderDark;
        public static readonly Color Positive = new Color(64, 132, 46);
        public static readonly Color Negative = new Color(178, 56, 38);
    }

    /// <summary>Кнопка, ширина которой считается по подписи: текст никогда не режется рамкой.</summary>
    internal static class UiButton
    {
        public static int Width(string label, int minWidth = 76, int padding = 28) =>
            Math.Max(minWidth, (int)Game1.smallFont.MeasureString(label).X + padding);

        public static void Draw(SpriteBatch b, Rectangle rect, string label, Color background, Color foreground)
        {
            b.Draw(Game1.staminaRect, rect, background);
            UiTheme.Border(b, rect, UiTheme.BorderDark, 2);

            var size = Game1.smallFont.MeasureString(label);
            Utility.drawTextWithShadow(b, label, Game1.smallFont,
                new Vector2(rect.X + (rect.Width - size.X) / 2f,
                            rect.Y + (rect.Height - size.Y) / 2f),
                foreground);
        }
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
