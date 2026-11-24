using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;

namespace NpcTrackerMod.UI
{
    /// <summary>Кеш ширин текста: MeasureString дорогой, а подписи повторяются каждый кадр.</summary>
    internal static class UiMeasure
    {
        private static readonly Dictionary<string, float> Cache
            = new Dictionary<string, float>(StringComparer.Ordinal);

        private static SpriteFont _cachedFont;

        /// <summary>Максимум из двух строк: оба замера идут через тот же кеш по самой строке.</summary>
        public static float MaxWidth(SpriteFont font, string first, string second) =>
            Math.Max(Width(font, first), Width(font, second));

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
}
