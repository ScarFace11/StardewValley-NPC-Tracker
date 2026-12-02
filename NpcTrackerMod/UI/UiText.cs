using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace NpcTrackerMod.UI
{
    /// <summary>Обрезка строки по фактической ширине шрифта.</summary>
    internal static class UiTextFit
    {
        /// <summary>Запас в пикселях: короткое превышение ширины не стоит заменять многоточием.</summary>
        public const float TruncationTolerance = 18f;

        /// <summary>Возвращает строку, которая влезает в maxWidth с допуском; обрезка кончается тремя точками, потому что символа «…» в игровых шрифтах нет.</summary>
        public static string Fit(SpriteFont font, string text, float maxWidth, float tolerance = 0f)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (maxWidth <= 0f) return string.Empty;
            if (font.MeasureString(text).X <= maxWidth + Math.Max(0f, tolerance)) return text;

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

    /// <summary>Выравнивание обрезанной строки внутри её области.</summary>
    internal enum UiTextAlign
    {
        Left,
        Center,
        Right
    }

    /// <summary>Единый путь для обрезки, отрисовки и tooltip-подсказки текста.</summary>
    internal static class UiText
    {
        /// <summary>Обрезает строку по фактической ширине шрифта.</summary>
        public static string Fit(SpriteFont font, string text, float maxWidth, float tolerance = 0f) =>
            UiTextFit.Fit(font, text, maxWidth, tolerance);

        /// <summary>Переносит строку по словам на ширину шрифта, чтобы обычный текст не заканчивался многоточием.</summary>
        public static List<string> Wrap(SpriteFont font, string text, float maxWidth)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                lines.Add(string.Empty);
                return lines;
            }
            if (maxWidth <= 0f)
            {
                lines.Add(text);
                return lines;
            }

            foreach (string paragraph in text.Replace("\r", string.Empty).Split('\n'))
            {
                if (paragraph.Length == 0)
                {
                    lines.Add(string.Empty);
                    continue;
                }

                string line = string.Empty;
                foreach (string word in paragraph.Split(' '))
                {
                    if (word.Length == 0) continue;

                    string candidate = line.Length == 0 ? word : line + " " + word;
                    if (font.MeasureString(candidate).X <= maxWidth)
                    {
                        line = candidate;
                        continue;
                    }

                    if (line.Length > 0)
                    {
                        lines.Add(line);
                        line = string.Empty;
                    }

                    if (font.MeasureString(word).X <= maxWidth)
                        line = word;
                    else
                        lines.Add(Fit(font, word, maxWidth));
                }

                if (line.Length > 0) lines.Add(line);
            }

            if (lines.Count == 0) lines.Add(string.Empty);
            return lines;
        }

        /// <summary>Рисует строку и показывает полный текст в tooltip, если она обрезана.</summary>
        public static string Draw(SpriteBatch b, SpriteFont font, string text, Rectangle bounds,
            Color color, UiTextAlign align = UiTextAlign.Left, float scale = 1f,
            bool centerVertically = true, float depth = 0.87f,
            Action<string> tooltip = null, float tolerance = UiTextFit.TruncationTolerance)
        {
            if (b == null || font == null || bounds.Width <= 0) return string.Empty;
            if (text == null) text = string.Empty;

            string shown = Fit(font, text, bounds.Width / Math.Max(0.1f, scale), tolerance);
            var size = font.MeasureString(shown) * scale;
            float x = align == UiTextAlign.Right
                ? bounds.Right - size.X
                : align == UiTextAlign.Center
                    ? bounds.X + (bounds.Width - size.X) / 2f
                    : bounds.X;
            float y = centerVertically
                ? bounds.Y + (bounds.Height - font.MeasureString("A").Y * scale) / 2f
                : bounds.Y;

            b.DrawString(font, shown, new Vector2((int)Math.Round(x), (int)Math.Round(y)),
                color, 0f, Vector2.Zero, scale, SpriteEffects.None, depth);

            if (shown != text && tooltip != null
                && bounds.Contains(Game1.getMouseX(), Game1.getMouseY()))
                tooltip(text);

            return shown;
        }

        /// <summary>Рисует текст с затуханием у правого края: хвост растворяется в фоне, а не обрывается многоточием.</summary>
        public static void DrawFaded(SpriteBatch b, SpriteFont font, string text, Vector2 position,
            float maxWidth, Color color, float fadeWidth = 20f, float depth = 0.88f)
        {
            if (b == null || font == null || string.IsNullOrEmpty(text) || maxWidth <= 0f) return;

            if (font.MeasureString(text).X <= maxWidth)
            {
                b.DrawString(font, text, new Vector2((int)Math.Round(position.X), (int)Math.Round(position.Y)),
                    color, 0f, Vector2.Zero, 1f, SpriteEffects.None, depth);
                return;
            }

            float right = position.X + maxWidth;
            float fadeStart = right - Math.Max(1f, Math.Min(fadeWidth, maxWidth / 2f));
            float x = position.X;
            float y = (int)Math.Round(position.Y);
            for (int i = 0; i < text.Length; i++)
            {
                string glyph = text.Substring(i, 1);
                float width = font.MeasureString(glyph).X;
                if (x + width > right) break;

                float alpha = x <= fadeStart ? 1f : 1f - (x - fadeStart) / (right - fadeStart);
                b.DrawString(font, glyph, new Vector2((int)Math.Round(x), y),
                    color * Math.Max(0f, alpha), 0f, Vector2.Zero, 1f, SpriteEffects.None, depth);
                x += width;
            }
        }

        /// <summary>Добавляет область обрезанной строки в список фокуса геймпада.</summary>
        public static void Register(List<(Rectangle Rect, Action Action, string Hint)> interactive,
            Rectangle bounds, Action action, string hint = null)
        {
            if (interactive == null || action == null) return;
            interactive.Add((bounds, action, hint));
        }
    }
}
