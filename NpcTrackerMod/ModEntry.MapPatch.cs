using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using StardewValley.Menus;

namespace NpcTrackerMod
{
    /// <summary>Вставляет маршруты между картой и её подсказками локаций.</summary>
    [HarmonyPatch(typeof(MapPage), nameof(MapPage.drawMap))]
    internal static class MapPageDrawMapPatch
    {
        private static void Postfix(MapPage __instance, SpriteBatch b)
        {
            ModEntry.Instance?.DrawMapRoutesBeforeLabels(__instance, b);
        }
    }
}
