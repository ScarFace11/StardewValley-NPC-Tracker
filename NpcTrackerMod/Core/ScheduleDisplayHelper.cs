using System.Collections.Generic;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.Core
{
    /// <summary>Shared helper for schedule-based display strings.</summary>
    public static class ScheduleDisplayHelper
    {
        /// <summary>Ближайшая после текущего времени запись расписания: время и внутреннее имя локации.</summary>
        public static bool TryGetNextStop(NPC npc, out int time, out string location)
        {
            time     = 0;
            location = null;

            if (npc?.Schedule == null || npc.Schedule.Count == 0)
                return false;

            var entries = new List<(int Time, string Location)>(npc.Schedule.Count);
            foreach (var entry in npc.Schedule)
                entries.Add((entry.Key, entry.Value?.targetLocationName));

            return NextSchedulePicker.TryPick(entries, Game1.timeOfDay, out time, out location);
        }

        /// <summary>Локализованная строка «→ Saloon в 12:00» для следующей записи расписания.</summary>
        public static string GetNextDestinationLabel(NPC npc, ITranslationHelper i18n)
        {
            if (!TryGetNextStop(npc, out int nextTime, out string nextLocation))
                return null;

            // Внутренние имена модовых локаций (Custom_..., WarpRoom) в подсказке нечитаемы.
            string location = LocationNames.Clean(nextLocation);

            return LocalizationHelper.Get(i18n, "tooltip.nextAt", new
            {
                location,
                time = RouteRenderer.FormatTime(nextTime)
            });
        }
    }
}
