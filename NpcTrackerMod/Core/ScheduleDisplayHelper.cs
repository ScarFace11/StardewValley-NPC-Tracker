using System;
using System.Collections.Generic;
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

            if (NextSchedulePicker.TryPick(entries, Game1.timeOfDay, out time, out location))
            {
                location = BedToHome(npc, location);
                return true;
            }

            return false;
        }

        /// <summary>Время окончания текущего пребывания в локации: первая смена локации или последняя запись.</summary>
        public static bool TryGetStayUntil(NPC npc, string currentLocation, out int time)
        {
            time = 0;
            if (npc?.Schedule == null || npc.Schedule.Count == 0)
                return false;

            var entries = new List<(int Time, string Location)>(npc.Schedule.Count);
            foreach (var entry in npc.Schedule)
                entries.Add((entry.Key, entry.Value?.targetLocationName));

            return NextSchedulePicker.TryGetStayUntil(entries, Game1.timeOfDay,
                currentLocation, out time);
        }

        /// <summary>Ближайшая реальная смена точки: повторные слоты той же локации и тайла пропускаются.</summary>
        public static bool TryGetNextMove(NPC npc, string currentLocation, out int time, out string location)
        {
            time     = 0;
            location = null;
            if (npc?.Schedule == null || npc.Schedule.Count == 0) return false;

            var entries = new List<(int Time, string Location, int X, int Y)>(npc.Schedule.Count);
            foreach (var entry in npc.Schedule)
            {
                var desc = entry.Value;
                entries.Add((entry.Key, desc?.targetLocationName,
                    desc?.targetTile.X ?? 0, desc?.targetTile.Y ?? 0));
            }

            (int X, int Y)? point = null;
            if (!string.IsNullOrWhiteSpace(currentLocation)
                && string.Equals(npc.currentLocation?.Name?.Trim(), currentLocation.Trim(),
                    StringComparison.OrdinalIgnoreCase))
                point = (npc.TilePoint.X, npc.TilePoint.Y);

            if (!NextSchedulePicker.TryPickNextPoint(entries, Game1.timeOfDay, currentLocation,
                    point, out time, out location))
                return false;

            location = BedToHome(npc, location);
            return true;
        }

        /// <summary>Все записи с локацией уже прошли: следующий уход будет только завтра.</summary>
        public static bool IsScheduleFinished(NPC npc, int currentTime)
        {
            if (npc?.Schedule == null || npc.Schedule.Count == 0) return false;

            bool hasLocation = false;
            foreach (var entry in npc.Schedule)
            {
                string location = entry.Value?.targetLocationName;
                if (!string.IsNullOrWhiteSpace(location)) hasLocation = true;
                if (!string.IsNullOrEmpty(location) && entry.Key > currentTime) return false;
            }

            // Пустое расписание — это отсутствие данных, а не завершённый день.
            return hasLocation;
        }

        /// <summary>`bed` в игровом расписании означает дом NPC, а не отдельную локацию.</summary>
        private static string BedToHome(NPC npc, string location) =>
            string.Equals(location, "bed", System.StringComparison.OrdinalIgnoreCase)
                ? npc?.DefaultMap ?? location
                : location;

        /// <summary>Локализованная строка «→ Saloon в 12:00» для следующей записи расписания.</summary>
        public static string GetNextDestinationLabel(NPC npc, ITranslationHelper i18n)
        {
            if (!TryGetNextStop(npc, out int nextTime, out string nextLocation))
                return null;

            // Внутренние имена модовых локаций (Custom_..., WarpRoom) в подсказке нечитаемы.
            string location = DisplayText.Location(nextLocation, i18n);

            return LocalizationHelper.Get(i18n, "tooltip.nextAt", new
            {
                location,
                time = DisplayText.Time(nextTime)
            });
        }
    }
}
