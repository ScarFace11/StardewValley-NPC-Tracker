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
                var srcRect = IsChecked
                    ? new Rectangle(291, 253, 9, 9)
                    : new Rectangle(273, 253, 9, 9);

                b.Draw(Game1.mouseCursors_1_6,
                    new Vector2(Bounds.X, Bounds.Y),
                    srcRect, Color.White, 0f, Vector2.Zero, 5f, SpriteEffects.None, 0.4f);

                var textPos = new Vector2(
                    Bounds.X + 70,
                    Bounds.Y + Bounds.Height / 2f - Game1.dialogueFont.MeasureString(Label).Y / 2f);

                Utility.drawTextWithShadow(b, Label, Game1.dialogueFont, textPos, Game1.textColor);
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

    /// <summary>Цвета текста для светлых карточек: серый на персиковом фоне не читается.</summary>
    internal static class UiColors
    {
        public static readonly Color Ink      = new Color(72, 56, 36);
        public static readonly Color InkSoft  = new Color(120, 97, 66);
        public static readonly Color Time     = new Color(146, 96, 18);
        public static readonly Color Dim      = new Color(158, 142, 118);
        public static readonly Color Neutral  = new Color(126, 96, 60);
        public static readonly Color Positive = new Color(56, 118, 42);
        public static readonly Color Negative = new Color(184, 62, 40);
    }

    /// <summary>Кнопка, ширина которой считается по подписи: текст никогда не режется рамкой.</summary>
    internal static class UiButton
    {
        public static int Width(string label, int minWidth = 76, int padding = 28) =>
            Math.Max(minWidth, (int)Game1.smallFont.MeasureString(label).X + padding);

        public static void Draw(SpriteBatch b, Rectangle rect, string label, Color background, Color foreground)
        {
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                rect.X, rect.Y, rect.Width, rect.Height, background, 1f, false);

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
