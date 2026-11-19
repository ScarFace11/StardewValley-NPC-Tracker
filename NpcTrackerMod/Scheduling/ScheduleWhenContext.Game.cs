using NpcTrackerMod.Scheduling;
using System.Collections.Generic;
using StardewValley;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Собирает состояние текущего дня для проверки условий When.</summary>
    public readonly partial struct ScheduleWhenContext
    {
        /// <summary>Снимок сегодняшнего дня: сезон, число, день недели и погода.</summary>
        public static ScheduleWhenContext FromGame()
        {
            string season = Game1.currentSeason ?? "spring";
            int    day    = Game1.dayOfMonth;

            return new ScheduleWhenContext(
                season,
                day,
                ScheduleVariantSelector.GetDayOfWeek(day),
                isRaining:   Game1.isRaining,
                isSnowing:   Game1.isSnowing,
                isStormy:    Game1.isLightning,
                isWindy:     Game1.isDebrisWeather,
                isGreenRain: Game1.isGreenRain,
                seenEvents:  Game1.player?.eventsSeen,
                mailFlags:   CollectMailFlags(),
                spouse:      Game1.player?.spouse ?? string.Empty);
        }

        /// <summary>`HasFlag` учитывает полученную, завтрашнюю и лежащую в ящике почту.</summary>
        private static HashSet<string> CollectMailFlags()
        {
            var flags = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var player = Game1.player;
            if (player == null) return flags;

            AddRange(flags, player.mailReceived);
            AddRange(flags, player.mailForTomorrow);
            AddRange(flags, player.mailbox);
            AddRange(flags, Game1.worldStateIDs);
            return flags;
        }

        private static void AddRange(HashSet<string> target, IEnumerable<string> values)
        {
            if (values == null) return;
            foreach (string value in values)
                if (!string.IsNullOrWhiteSpace(value)) target.Add(value);
        }
    }
}
