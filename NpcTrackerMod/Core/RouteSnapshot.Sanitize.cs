using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    public partial class RouteSnapshot
    {
        /// <summary>
        /// Чистит снимок перед применением: NPC, снятые другим модом, пустые имена и дубликаты не доходят
        /// до хранилища и не рисуются отдельными строками. Формат файла не меняется — это только чтение.
        /// </summary>
        public void Sanitize(ISet<string> knownNpcs, ISet<string> knownLocations = null)
        {
            TotalNpcList = CleanNames(TotalNpcList, knownNpcs);
            ApproximatePaths = CleanNames(ApproximatePaths, knownNpcs);

            DayPaths = OnlyKnown(DayPaths, knownNpcs);
            GlobalPaths = OnlyKnown(GlobalPaths, knownNpcs);
            TimedDayPaths = OnlyKnown(TimedDayPaths, knownNpcs);
            VariantTimedPaths = OnlyKnown(VariantTimedPaths, knownNpcs);
            TimedDaySteps = OnlyKnown(TimedDaySteps, knownNpcs);
            VariantTimedSteps = OnlyKnown(VariantTimedSteps, knownNpcs);
            TimedDayDestinations = OnlyKnown(TimedDayDestinations, knownNpcs);
            VariantRawSchedules = OnlyKnown(VariantRawSchedules, knownNpcs);
            Breaks = OnlyKnown(Breaks, knownNpcs);
            ActiveScheduleKeys = OnlyKnown(ActiveScheduleKeys, knownNpcs);
            NpcVariantKeys = OnlyKnown(NpcVariantKeys, knownNpcs);

            if (knownLocations == null || knownLocations.Count == 0) return;

            DayPaths = CleanLocationMap(DayPaths, knownLocations);
            GlobalPaths = CleanLocationMap(GlobalPaths, knownLocations);
            TimedDayPaths = CleanTimedLocations(TimedDayPaths, knownLocations);
            TimedDaySteps = CleanTimedLocations(TimedDaySteps, knownLocations);
            VariantTimedPaths = CleanVariantLocations(VariantTimedPaths, knownLocations);
            VariantTimedSteps = CleanVariantLocations(VariantTimedSteps, knownLocations);
            TimedDayDestinations = CleanDestinations(TimedDayDestinations, knownLocations);
            Breaks = CleanBreaks(Breaks, knownLocations);
        }

        // Пустые имена и повторы одного NPC в списке дают двойную строку в интерфейсе.
        private static List<string> CleanNames(List<string> names, ISet<string> knownNpcs)
        {
            var result = new List<string>();
            if (names == null) return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in names)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (knownNpcs != null && !knownNpcs.Contains(name)) continue;
                if (!seen.Add(name)) continue;

                result.Add(name);
            }

            return result;
        }

        private static Dictionary<string, TValue> OnlyKnown<TValue>(
            Dictionary<string, TValue> source, ISet<string> knownNpcs)
        {
            var result = new Dictionary<string, TValue>();
            if (source == null) return result;

            foreach (var pair in source)
            {
                if (string.IsNullOrEmpty(pair.Key)) continue;
                if (knownNpcs != null && !knownNpcs.Contains(pair.Key)) continue;

                result[pair.Key] = pair.Value;
            }

            return result;
        }

        // Локация, снятая другим модом, не должна оставлять шаг с пустой картой.
        private static Dictionary<string, List<TilePoint>> CleanLocations(
            Dictionary<string, List<TilePoint>> paths, ISet<string> knownLocations)
        {
            var result = new Dictionary<string, List<TilePoint>>();
            if (paths == null) return result;

            foreach (var pair in paths)
            {
                if (string.IsNullOrEmpty(pair.Key) || !knownLocations.Contains(pair.Key)) continue;
                result[pair.Key] = pair.Value;
            }

            return result;
        }

        private static Dictionary<string, Dictionary<string, List<TilePoint>>> CleanLocationMap(
            Dictionary<string, Dictionary<string, List<TilePoint>>> paths, ISet<string> knownLocations)
        {
            var result = new Dictionary<string, Dictionary<string, List<TilePoint>>>();
            if (paths == null) return result;

            foreach (var pair in paths)
                result[pair.Key] = CleanLocations(pair.Value, knownLocations);

            return result;
        }

        private static Dictionary<int, Dictionary<string, List<TilePoint>>> CleanTimedLocations(
            Dictionary<int, Dictionary<string, List<TilePoint>>> times, ISet<string> knownLocations)
        {
            var result = new Dictionary<int, Dictionary<string, List<TilePoint>>>();
            if (times == null) return result;

            foreach (var pair in times)
                result[pair.Key] = CleanLocations(pair.Value, knownLocations);

            return result;
        }

        private static Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>
            CleanTimedLocations(
                Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>> paths,
                ISet<string> knownLocations)
        {
            var result =
                new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>();
            if (paths == null) return result;

            foreach (var pair in paths)
                result[pair.Key] = CleanTimedLocations(pair.Value, knownLocations);

            return result;
        }

        private static Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>
            CleanVariantLocations(
                Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>> paths,
                ISet<string> knownLocations)
        {
            var result = new Dictionary<string,
                Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>();
            if (paths == null) return result;

            foreach (var pair in paths)
                result[pair.Key] = CleanTimedLocations(pair.Value, knownLocations);

            return result;
        }

        // Неизвестный конец шага — «цели нет»: потребитель сам берёт последний сегмент.
        private static Dictionary<string, Dictionary<int, string>> CleanDestinations(
            Dictionary<string, Dictionary<int, string>> destinations, ISet<string> knownLocations)
        {
            var result = new Dictionary<string, Dictionary<int, string>>();
            if (destinations == null) return result;

            foreach (var pair in destinations)
            {
                var byTime = new Dictionary<int, string>();
                if (pair.Value != null)
                {
                    foreach (var time in pair.Value)
                    {
                        if (Known(knownLocations, time.Value)) byTime[time.Key] = time.Value;
                    }
                }

                result[pair.Key] = byTime;
            }

            return result;
        }

        // Переход в снятую локацию не рисуется: пунктир на карте вёл бы в пустоту.
        private static Dictionary<string, List<RouteBreak>> CleanBreaks(
            Dictionary<string, List<RouteBreak>> breaks, ISet<string> knownLocations)
        {
            var result = new Dictionary<string, List<RouteBreak>>();
            if (breaks == null) return result;

            foreach (var pair in breaks)
            {
                var kept = new List<RouteBreak>();
                if (pair.Value != null)
                {
                    foreach (var routeBreak in pair.Value)
                    {
                        if (routeBreak == null) continue;
                        if (!Known(knownLocations, routeBreak.Location)) continue;
                        if (!Known(knownLocations, routeBreak.Destination)) continue;

                        kept.Add(routeBreak);
                    }
                }

                result[pair.Key] = kept;
            }

            return result;
        }

        // Пустая цель — не ошибка: такой переход просто не имеет конца.
        private static bool Known(ISet<string> knownLocations, string name) =>
            string.IsNullOrEmpty(name) || knownLocations.Contains(name);
    }
}
