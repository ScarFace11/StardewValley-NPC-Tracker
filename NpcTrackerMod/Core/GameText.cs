using System;

namespace NpcTrackerMod.Core
{
    /// <summary>Текст из игры или мода: отсутствующий перевод приходит подстановкой «(no translation:key)».</summary>
    public static class GameText
    {
        /// <summary>Маркер, которым игра и SMAPI подменяют отсутствующий перевод.</summary>
        public const string MissingTranslationPrefix = "(no translation:";

        /// <summary>Строка — подстановка вместо перевода, а не имя локации или NPC.</summary>
        public static bool IsMissingTranslation(string text) =>
            !string.IsNullOrEmpty(text)
            && text.IndexOf(MissingTranslationPrefix, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Возвращает null для подстановки, иначе сам текст: вызывающий подставляет своё имя.</summary>
        public static string WithoutMissingTranslation(string text) =>
            IsMissingTranslation(text) ? null : text;

        /// <summary>Подпись источника: DisplayName мода, иначе очищенный ID мода.</summary>
        public static string SourceName(string modId, string displayName)
        {
            string display = WithoutMissingTranslation(displayName);
            if (!string.IsNullOrWhiteSpace(display)) return display;
            return string.IsNullOrEmpty(modId) ? string.Empty : LocationName(modId, null);
        }

        /// <summary>Читаемое имя локации: DisplayName без подстановки перевода, иначе очищенное внутреннее имя.</summary>
        public static string LocationName(string internalName, string displayName)
        {
            string name = internalName ?? string.Empty;
            string display = WithoutMissingTranslation(displayName);

            // DisplayName у модов часто равен внутреннему имени — такой текст показывать бесполезно.
            bool meaningful = !string.IsNullOrWhiteSpace(display)
                && !string.Equals(display, name, StringComparison.OrdinalIgnoreCase)
                && !display.StartsWith("Custom_", StringComparison.OrdinalIgnoreCase);
            if (meaningful) return display;
            if (string.IsNullOrEmpty(name)) return string.Empty;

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
}
