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
            return GameText.LocationName(name, location?.DisplayName);
        }
    }
}
