namespace NpcTrackerMod.Core
{
    /// <summary>Ключ оверлея карты: чистая функция, поэтому пересборка покрыта тестами.</summary>
    internal static class MapOverlayKey
    {
        /// <summary>Всё, от чего зависят точки оверлея и их цвет; смена любого входа даёт новую сборку.</summary>
        public static string Build(
            string regionId, int x, int y, int width, int height,
            int storeRevision, string displayedNames, bool switchTarget, string stepNpc,
            bool switchGlobal, bool stepMode, int stepIndex, int timeFilter, string variantKey,
            string hoverNpc, string currentNpc, bool singleColor, string routeColor,
            int styleVersion, int npcListVersion, string season, int offsetX, int offsetY)
        {
            // Строки идут с длиной впереди: «|» в имени NPC иначе сдвинул бы поля ключа.
            return string.Join("|",
                KeyText.Format(regionId),
                x, y, width, height,
                storeRevision,
                KeyText.Format(displayedNames),
                switchTarget,
                KeyText.Format(stepNpc),
                switchGlobal,
                stepMode,
                stepIndex,
                timeFilter,
                KeyText.Format(variantKey),
                KeyText.Format(hoverNpc),
                KeyText.Format(currentNpc),
                singleColor,
                KeyText.Format(routeColor),
                styleVersion,
                npcListVersion,
                season,
                offsetX, offsetY);
        }
    }
}
