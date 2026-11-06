using NpcTrackerMod.Scheduling;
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
                isGreenRain: Game1.isGreenRain);
        }
    }
}
