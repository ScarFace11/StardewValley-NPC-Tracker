using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Полный снимок маршрутов NPC — сериализуемый DTO без зависимостей на XNA/SMAPI.</summary>
    public partial class RouteSnapshot
    {
        /// <summary>Текущая версия формата снимка.</summary>
        // v6: снимок несёт конец шага, чтобы цель ухода совпадала у хоста и клиентов.
        // v5: снимок несёт переходы по варпам, чтобы пунктир на карте совпадал у хоста и клиентов.
        public const int CurrentVersion = 6;

        /// <summary>Версия снимка; проверяется получателем перед применением.</summary>
        public int Version { get; set; } = CurrentVersion;

        /// <summary>Дневные пути: NPC → локация → тайлы.</summary>
        public Dictionary<string, Dictionary<string, List<TilePoint>>> DayPaths { get; set; }
            = new Dictionary<string, Dictionary<string, List<TilePoint>>>();

        /// <summary>Глобальные пути: NPC → локация → тайлы.</summary>
        public Dictionary<string, Dictionary<string, List<TilePoint>>> GlobalPaths { get; set; }
            = new Dictionary<string, Dictionary<string, List<TilePoint>>>();

        /// <summary>Снимок содержит полный набор глобальных путей и может заменить их у получателя.</summary>
        public bool IncludeGlobalPaths { get; set; }

        /// <summary>NPC с приблизительным маршрутом из-за непроверяемых условий When.</summary>
        public List<string> ApproximatePaths { get; set; } = new List<string>();

        /// <summary>Дневные пути по временным слотам: NPC → время → локация → тайлы.</summary>
        public Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> TimedDayPaths { get; set; }
            = new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>();

        /// <summary>Маршруты вариантов расписания: NPC → вариант → время → локация → тайлы.</summary>
        public Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>
            VariantTimedPaths { get; set; }
            = new Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>();

        /// <summary>Упорядоченные дневные шаги: NPC → время → локация → тайлы по порядку.</summary>
        public Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> TimedDaySteps { get; set; }
            = new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>();

        /// <summary>Упорядоченные шаги вариантов: NPC → вариант → время → локация → тайлы по порядку.</summary>
        public Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>
            VariantTimedSteps { get; set; }
            = new Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>();

        /// <summary>Конец дневного шага: NPC → время → локация.</summary>
        public Dictionary<string, Dictionary<int, string>> TimedDayDestinations { get; set; }
            = new Dictionary<string, Dictionary<int, string>>();

        /// <summary>Сырые строки вариантов: NPC → вариант → расписание без GOTO.</summary>
        public Dictionary<string, Dictionary<string, string>> VariantRawSchedules { get; set; }
            = new Dictionary<string, Dictionary<string, string>>();

        /// <summary>Переходы по варпам: NPC → переходы для пунктира между локациями.</summary>
        public Dictionary<string, List<RouteBreak>> Breaks { get; set; }
            = new Dictionary<string, List<RouteBreak>>();

        /// <summary>Ключ активного расписания для каждого NPC.</summary>
        public Dictionary<string, string> ActiveScheduleKeys { get; set; }
            = new Dictionary<string, string>();

        /// <summary>Все доступные ключи вариантов расписания для каждого NPC.</summary>
        public Dictionary<string, List<string>> NpcVariantKeys { get; set; }
            = new Dictionary<string, List<string>>();

        /// <summary>Полный список отслеживаемых NPC.</summary>
        public List<string> TotalNpcList { get; set; }
            = new List<string>();

        // ── Преобразования HashSet → List (для сериализации) ──────────────────────

        /// <summary>Копирует карту «локация → тайлы» в сериализуемый вид.</summary>
        internal static Dictionary<string, List<TilePoint>> ToListMap(
            Dictionary<string, HashSet<TilePoint>> src)
        {
            var result = new Dictionary<string, List<TilePoint>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                result[kvp.Key] = kvp.Value == null
                    ? new List<TilePoint>()
                    : new List<TilePoint>(kvp.Value);
            }
            return result;
        }

        /// <summary>Копирует карту «NPC → локация → тайлы» в сериализуемый вид.</summary>
        internal static Dictionary<string, Dictionary<string, List<TilePoint>>> ToListPaths(
            Dictionary<string, Dictionary<string, HashSet<TilePoint>>> src)
        {
            var result = new Dictionary<string, Dictionary<string, List<TilePoint>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                result[kvp.Key] = ToListMap(kvp.Value);
            }
            return result;
        }

        /// <summary>Копирует карту «время → локация → тайлы» в сериализуемый вид.</summary>
        internal static Dictionary<int, Dictionary<string, List<TilePoint>>> ToListTimed(
            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> src)
        {
            var result = new Dictionary<int, Dictionary<string, List<TilePoint>>>();
            if (src == null) return result;

            foreach (var kvp in src)
                result[kvp.Key] = ToListMap(kvp.Value);
            return result;
        }

        /// <summary>Копирует карту «NPC → время → локация → тайлы» в сериализуемый вид.</summary>
        internal static Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> ToListTimedPaths(
            Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>> src)
        {
            var result = new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                result[kvp.Key] = ToListTimed(kvp.Value);
            }
            return result;
        }

        /// <summary>Копирует упорядоченные шаги «время → локация → тайлы», сохраняя порядок.</summary>
        internal static Dictionary<int, Dictionary<string, List<TilePoint>>> CopyTimedStepMap(
            Dictionary<int, Dictionary<string, List<TilePoint>>> src)
        {
            var result = new Dictionary<int, Dictionary<string, List<TilePoint>>>();
            if (src == null) return result;

            foreach (var kvp in src)
                result[kvp.Key] = CopyStepMap(kvp.Value);
            return result;
        }

        /// <summary>Копирует упорядоченные дневные шаги NPC, сохраняя порядок тайлов.</summary>
        internal static Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> CopyTimedStepPaths(
            Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> src)
        {
            var result = new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (string.IsNullOrEmpty(kvp.Key)) continue;
                result[kvp.Key] = CopyTimedStepMap(kvp.Value);
            }
            return result;
        }

        /// <summary>Копирует упорядоченные шаги вариантов NPC, сохраняя порядок тайлов.</summary>
        internal static Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>
            CopyVariantStepPaths(
                Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>> src)
        {
            var result =
                new Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (string.IsNullOrEmpty(kvp.Key)) continue;
                result[kvp.Key] = CopyVariantStepMap(kvp.Value);
            }
            return result;
        }

        /// <summary>Копирует шаги одного варианта: время → локация → тайлы по порядку.</summary>
        private static Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> CopyVariantStepMap(
            Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> src)
        {
            var result = new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (string.IsNullOrEmpty(kvp.Key)) continue;
                result[kvp.Key] = CopyTimedStepMap(kvp.Value);
            }
            return result;
        }

        /// <summary>Копирует карту «локация → тайлы по порядку».</summary>
        private static Dictionary<string, List<TilePoint>> CopyStepMap(
            Dictionary<string, List<TilePoint>> src)
        {
            var result = new Dictionary<string, List<TilePoint>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (string.IsNullOrEmpty(kvp.Key)) continue;
                result[kvp.Key] = kvp.Value == null
                    ? new List<TilePoint>()
                    : new List<TilePoint>(kvp.Value);
            }
            return result;
        }

        /// <summary>Копирует карту «NPC → вариант → время → локация → тайлы» в сериализуемый вид.</summary>
        internal static Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>
            ToListVariantPaths(
                Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>> src)
        {
            var result =
                new Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                result[kvp.Key] = ToListVariants(kvp.Value);
            }
            return result;
        }

        /// <summary>Копирует карту «вариант → время → локация → тайлы» в сериализуемый вид.</summary>
        internal static Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> ToListVariants(
            Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>> src)
        {
            var result = new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                result[kvp.Key] = ToListTimed(kvp.Value);
            }
            return result;
        }

        // ── Преобразования List → HashSet (из сериализованного вида) ──────────────

        /// <summary>Восстанавливает карту «локация → тайлы» из сериализованного вида.</summary>
        internal static Dictionary<string, HashSet<TilePoint>> ToSetMap(
            Dictionary<string, List<TilePoint>> src)
        {
            var result = new Dictionary<string, HashSet<TilePoint>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                var set = new HashSet<TilePoint>();
                if (kvp.Value != null)
                    foreach (var pt in kvp.Value)
                        set.Add(pt);
                result[kvp.Key] = set;
            }
            return result;
        }

        /// <summary>Восстанавливает карту «NPC → локация → тайлы» из сериализованного вида.</summary>
        internal static Dictionary<string, Dictionary<string, HashSet<TilePoint>>> ToSetPaths(
            Dictionary<string, Dictionary<string, List<TilePoint>>> src)
        {
            var result = new Dictionary<string, Dictionary<string, HashSet<TilePoint>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                result[kvp.Key] = ToSetMap(kvp.Value);
            }
            return result;
        }

        /// <summary>Восстанавливает карту «время → локация → тайлы» из сериализованного вида.</summary>
        internal static Dictionary<int, Dictionary<string, HashSet<TilePoint>>> ToSetTimed(
            Dictionary<int, Dictionary<string, List<TilePoint>>> src)
        {
            var result = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>();
            if (src == null) return result;

            foreach (var kvp in src)
                result[kvp.Key] = ToSetMap(kvp.Value);
            return result;
        }

        /// <summary>Восстанавливает карту «NPC → время → локация → тайлы» из сериализованного вида.</summary>
        internal static Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>> ToSetTimedPaths(
            Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> src)
        {
            var result = new Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                result[kvp.Key] = ToSetTimed(kvp.Value);
            }
            return result;
        }

        /// <summary>Восстанавливает карту «NPC → вариант → время → локация → тайлы» из сериализованного вида.</summary>
        internal static Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>>
            ToSetVariantPaths(
                Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>> src)
        {
            var result =
                new Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                result[kvp.Key] = ToSetVariants(kvp.Value);
            }
            return result;
        }

        /// <summary>Восстанавливает карту «вариант → время → локация → тайлы» из сериализованного вида.</summary>
        internal static Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>> ToSetVariants(
            Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> src)
        {
            var result = new Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (kvp.Key == null) continue;
                result[kvp.Key] = ToSetTimed(kvp.Value);
            }
            return result;
        }
    }

    /// <summary>Переход по варпу в снимке: выход в локации, цель и тайл входа.</summary>
    public class RouteBreak
    {
        public string Location { get; set; }
        public TilePoint From { get; set; }
        public TilePoint To { get; set; }
        public string Destination { get; set; }
        public bool NoWarp { get; set; }
    }
}
