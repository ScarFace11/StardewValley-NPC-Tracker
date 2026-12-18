using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Core;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Собирает состояние мира (сезон, день, погода, брак, сердечки) и делегирует выбор ключа в . Повторяет логику приоритетов из NPC.getSchedule() игры.</summary>
    public static class ScheduleVariantResolver
    {
        /// <summary>Возвращает наиболее подходящий ключ расписания для NPC на текущий игровой день. Если ни один ключ-кандидат не найден — возвращает фолбэк-ключ.</summary>
        public static string GetActiveKey(NPC npc, IMonitor monitor)
        {
            var rawData = npc.getMasterScheduleRawData();
            if (rawData == null || rawData.Count == 0) return null;
            return GetActiveKeyCore(npc, monitor, rawData);
        }

        /// <summary>Возвращает активный ключ из переданного набора ключей.</summary>
        public static string GetActiveKeyFromKeys(NPC npc, IMonitor monitor, IEnumerable<string> availableKeys)
        {
            if (availableKeys == null) return null;

            var keySet = new HashSet<string>(availableKeys);
            if (keySet.Count == 0) return null;
            return GetActiveKeyCore(npc, monitor, keySet.ToDictionary(k => k, _ => string.Empty));
        }

        /// <summary>Идёт ли сейчас праздник или пассивный фестиваль (ванильный или модовый).</summary>
        public static bool HasFestivalToday()
        {
            if (Game1.netWorldState?.Value?.ActivePassiveFestivals?.Count > 0) return true;

            try { return Utility.isFestivalDay(); }
            catch { return false; }
        }

        /// <summary>ID всех пассивных фестивалей игры и модов, включая активные сегодня.</summary>
        public static HashSet<string> GetKnownFestivalIds()
        {
            var ids = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var active = Game1.netWorldState?.Value?.ActivePassiveFestivals;
            if (active != null)
            {
                foreach (string id in active)
                    if (!string.IsNullOrWhiteSpace(id)) ids.Add(id.Trim());
            }

            try
            {
                var data = DataLoader.PassiveFestivals(Game1.content);
                if (data != null)
                {
                    foreach (string id in data.Keys)
                        if (!string.IsNullOrWhiteSpace(id)) ids.Add(id.Trim());
                }
            }
            catch
            {
                // Без данных игры остаются активные фестивали и известные названия.
            }

            return ids;
        }

        /// <summary>Возвращает ключ пола NPC для кастомных расписаний.</summary>
        public static string GetGenderKey(NPC npc)
        {
            if (npc == null) return null;

            switch (npc.Gender)
            {
                case Gender.Male: return "male";
                case Gender.Female: return "female";
                default: return "undefined";
            }
        }

        /// <summary>Возвращает только одну запись словаря, соответствующую активному ключу. Если ключ не найден — возвращает всю коллекцию (поведение как раньше).</summary>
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
            bool   isMarried = npc.isMarried();
            bool   isRoommate = npc.isRoommate();
            int    hearts    = Game1.player.getFriendshipHeartLevelForNPC(npc.Name);
            bool   isGreenRain = Game1.IsGreenRainingHere();
            int    year      = Game1.year;

            string dayOfWeek = ScheduleVariantSelector.GetDayOfWeek(day);

            var passiveFestivals = new List<ScheduleVariantSelector.PassiveFestivalState>();
            foreach (string festivalId in Game1.netWorldState.Value.ActivePassiveFestivals)
            {
                if (!string.IsNullOrWhiteSpace(festivalId))
                    passiveFestivals.Add(new ScheduleVariantSelector.PassiveFestivalState(
                        festivalId, Utility.GetDayOfPassiveFestival(festivalId)));
            }

            string key = ScheduleVariantSelector.FindCandidateKey(
                rawData.Keys, season, day, dayOfWeek, isMarried, isRaining, hearts,
                GetGenderKey(npc), npc.Name, isGreenRain, year, passiveFestivals, isRoommate);

            if (key != null)
            {
                if (LogSettings.Verbose)
                    monitor?.Log(
                        $"[ScheduleVariantResolver] {npc.Name}: выбран ключ '{key}'" +
                        $" (женат={isMarried}, сосед={isRoommate}, дождь={isRaining}, сердечки={hearts})",
                        LogLevel.Trace);
                return key;
            }

            if (isMarried)
            {
                if (LogSettings.Verbose)
                    monitor?.Log(
                        $"[ScheduleVariantResolver] {npc.Name}: брачного ключа нет, " +
                        "обычное расписание не используется",
                        LogLevel.Trace);
                return null;
            }

            string fallback = ScheduleVariantSelector.SelectFallback(rawData.Keys);
            if (LogSettings.Verbose)
                monitor?.Log(
                    $"[ScheduleVariantResolver] {npc.Name}: ни один ключ-кандидат не найден, " +
                    $"используется '{fallback}'",
                    LogLevel.Trace);
            return fallback;
        }
    }
}
