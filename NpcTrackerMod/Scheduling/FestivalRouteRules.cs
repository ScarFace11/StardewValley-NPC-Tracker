using System.Collections.Generic;
using System.Linq;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Чистые правила показа фестивальных расписаний в глобальном маршруте и шагах.</summary>
    public static class FestivalRouteRules
    {
        /// <summary>Фестивальные варианты разрешены: включён глобальный показ или идёт пассивный фестиваль.</summary>
        public static bool FestivalAllowed(bool showGlobally, bool hasActivePassiveFestival) =>
            showGlobally || hasActivePassiveFestival;

        /// <summary>Ключ можно показывать: обычные ключи всегда, фестивальные — по правилу выше.</summary>
        public static bool KeyAllowed(string key, bool festivalAllowed,
            IEnumerable<string> knownFestivalIds = null) =>
            festivalAllowed || !ScheduleVariantSelector.IsFestivalKey(key, knownFestivalIds);

        /// <summary>Фильтрует кастомные варианты (ключ и сырая строка) по тем же правилам.</summary>
        public static List<(string Key, string Raw)> FilterVariants(
            IEnumerable<(string Key, string Raw)> variants,
            bool showGlobally, bool hasActivePassiveFestival,
            IEnumerable<string> knownFestivalIds = null)
        {
            var result = new List<(string Key, string Raw)>();
            if (variants == null) return result;

            bool allowed = FestivalAllowed(showGlobally, hasActivePassiveFestival);
            if (allowed)
            {
                result.AddRange(variants);
                return result;
            }

            var ids = knownFestivalIds?.ToList();
            foreach (var variant in variants)
                if (KeyAllowed(variant.Key, false, ids)) result.Add(variant);
            return result;
        }
    }
}
