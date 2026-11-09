using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.Core
{
    /// <summary>Shared helper for schedule-based display strings.</summary>
    public static class ScheduleDisplayHelper
    {
        /// <summary>Returns a localised "→ Saloon at 12:00" string for the next scheduled entry of after the current in-game time, or when no future entry exists (or…</summary>
        public static string GetNextDestinationLabel(NPC npc, ITranslationHelper i18n)
        {
            if (npc?.Schedule == null || npc.Schedule.Count == 0)
                return null;

            int currentTime = Game1.timeOfDay;
            int nextTime    = int.MaxValue;
            bool found      = false;

            // Линейный поиск минимального ключа > currentTime без аллокаций.
            foreach (int key in npc.Schedule.Keys)
            {
                if (key > currentTime && key < nextTime)
                {
                    nextTime = key;
                    found    = true;
                }
            }

            if (!found) return null;

            var entry = npc.Schedule[nextTime];

            // Внутренние имена модовых локаций (Custom_..., WarpRoom) в подсказке нечитаемы.
            string location = string.IsNullOrEmpty(entry.targetLocationName)
                ? "?"
                : LocationNames.Clean(entry.targetLocationName);

            return LocalizationHelper.Get(i18n, "tooltip.nextAt", new
            {
                location,
                time = RouteRenderer.FormatTime(nextTime)
            });
        }
    }
}
