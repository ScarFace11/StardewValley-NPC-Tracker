using System;
using StardewValley;

namespace NpcTrackerMod.Core
{
    /// <summary>Читаемые имена локаций: DisplayName, иначе очищенное внутреннее имя.</summary>
    public static class LocationNames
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
}
