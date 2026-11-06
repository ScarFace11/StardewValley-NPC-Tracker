using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>
    /// Собирает состояние мира (сезон, день, погода, брак, сердечки) и делегирует
    /// выбор ключа в <see cref="ScheduleVariantSelector"/>. Повторяет логику
    /// приоритетов из NPC.getSchedule() игры.
    /// </summary>
    public static class ScheduleVariantResolver
    {
        /// <summary>
        /// Возвращает наиболее подходящий ключ расписания для NPC на текущий игровой день.
        /// Если ни один ключ-кандидат не найден — возвращает фолбэк-ключ.
        /// </summary>
        public static string GetActiveKey(NPC npc, IMonitor monitor)
        {
            var rawData = npc.getMasterScheduleRawData();
            if (rawData == null || rawData.Count == 0) return null;
            return GetActiveKeyCore(npc, monitor, rawData);
        }

        /// <summary>
        /// Возвращает активный ключ из переданного набора ключей.
        /// Используется для кастомных NPC, у которых getMasterScheduleRawData() пуст
        /// (расписания загружены из JSON-файлов модов, а не через игровой API).
        /// </summary>
        public static string GetActiveKeyFromKeys(NPC npc, IMonitor monitor, IEnumerable<string> availableKeys)
        {
            if (availableKeys == null) return null;

            var keySet = new HashSet<string>(availableKeys);
            if (keySet.Count == 0) return null;
            return GetActiveKeyCore(npc, monitor, keySet.ToDictionary(k => k, _ => string.Empty));
        }

        /// <summary>
        /// Возвращает только одну запись словаря, соответствующую активному ключу.
        /// Если ключ не найден — возвращает всю коллекцию (поведение как раньше).
        /// getMasterScheduleRawData() вызывается ровно один раз.
        /// </summary>
        public static Dictionary<string, string> GetActiveSchedule(NPC npc, IMonitor monitor)
        {
            var rawData = npc.getMasterScheduleRawData();
            if (rawData == null || rawData.Count == 0)
                return new Dictionary<string, string>();

            // Передаём уже загруженный rawData, чтобы не вызывать getMasterScheduleRawData повторно.
            string key = GetActiveKeyCore(npc, monitor, rawData);
            if (key != null && rawData.TryGetValue(key, out string value))
                return new Dictionary<string, string> { [key] = value };

            return rawData;
        }

        // ── Ядро выбора ключа ────────────────────────────────────────────────────

        private static string GetActiveKeyCore(
            NPC npc, IMonitor monitor, Dictionary<string, string> rawData)
        {
            string season    = Game1.currentSeason ?? "spring";
            int    day       = Game1.dayOfMonth;
            bool   isRaining = Game1.isRaining || Game1.isLightning;
            bool   isMarried = Game1.player != null
                               && Game1.player.isMarriedOrRoommates()
                               && !string.IsNullOrEmpty(Game1.player.spouse)
                               && Game1.player.spouse == npc.Name;
            int    hearts    = Game1.player.getFriendshipHeartLevelForNPC(npc.Name);

            string dayOfWeek = ScheduleVariantSelector.GetDayOfWeek(day);

            string key = ScheduleVariantSelector.FindCandidateKey(
                rawData.Keys, season, day, dayOfWeek, isMarried, isRaining, hearts);

            if (key != null)
            {
                monitor?.Log(
                    $"[ScheduleVariantResolver] {npc.Name}: выбран ключ '{key}'" +
                    $" (женат={isMarried}, дождь={isRaining}, сердечки={hearts})",
                    LogLevel.Trace);
                return key;
            }

            string fallback = ScheduleVariantSelector.SelectFallback(rawData.Keys);
            monitor?.Log(
                $"[ScheduleVariantResolver] {npc.Name}: ни один ключ-кандидат не найден, " +
                $"используется '{fallback}'",
                LogLevel.Debug);
            return fallback;
        }
    }
}
