using System.Collections.Generic;
using NpcTrackerMod.Tracking;

namespace NpcTrackerMod.Core
{
    /// <summary>Связка RouteSnapshot с NpcPathStore и NpcRegistry (часть класса вне чистой части RouteSnapshot.cs — этот файл не включается в тестовый проект).</summary>
    public partial class RouteSnapshot
    {
        /// <summary>Собирает полный снимок из хранилища и реестра. Вызывается хостом.</summary>
        public static RouteSnapshot Capture(
            NpcPathStore store,
            NpcRegistry registry,
            bool includeGlobalPaths = true)
        {
            var snapshot = new RouteSnapshot
            {
                Version = CurrentVersion,
                DayPaths = ToListPaths(store.DayPaths),
                GlobalPaths = includeGlobalPaths
                    ? ToListPaths(store.GlobalPaths)
                    : new Dictionary<string, Dictionary<string, List<TilePoint>>>(),
                IncludeGlobalPaths = includeGlobalPaths,
                TimedDayPaths = ToListTimedPaths(store.TimedDayPaths),
                TimedDaySteps = CopyTimedStepPaths(store.TimedDaySteps),
                TimedDayDestinations = CopyDestinations(store.TimedDayDestinations),
                Breaks = ToListBreaks(store.Breaks),
                VariantTimedPaths = ToListVariantPaths(store.VariantTimedPaths),
                VariantTimedSteps = CopyVariantStepPaths(store.VariantTimedSteps),
                VariantRawSchedules = CopyVariantRaw(store.VariantRawSchedules),
                ActiveScheduleKeys = new Dictionary<string, string>(store.ActiveScheduleKeys),
                ApproximatePaths = new List<string>(registry.ApproximatePaths)
            };

            foreach (var name in registry.TotalNpcList)
            {
                if (!string.IsNullOrEmpty(name))
                    snapshot.TotalNpcList.Add(name);
            }

            foreach (var kvp in registry.NpcVariantKeys)
            {
                if (!string.IsNullOrEmpty(kvp.Key) && kvp.Value != null)
                    snapshot.NpcVariantKeys[kvp.Key] = new List<string>(kvp.Value);
            }

            return snapshot;
        }

        /// <summary>Применяет снимок к хранилищу и реестру. Атомарно: сначала строятся все новые словари, и только после успешного построения старые данные заменяются…</summary>
        public void ApplyTo(NpcPathStore store, NpcRegistry registry)
        {
            // Фаза 1: построение (хранилище не трогается — сбой здесь безопасен).
            var dayPaths = ToSetPaths(DayPaths);
            var globalPaths = ToSetPaths(GlobalPaths);
            var timedDayPaths = ToSetTimedPaths(TimedDayPaths);
            var timedDaySteps = CopyTimedStepPaths(TimedDaySteps);
            var timedDayDestinations = CopyDestinations(TimedDayDestinations);
            var variantTimedPaths = ToSetVariantPaths(VariantTimedPaths);
            var variantTimedSteps = CopyVariantStepPaths(VariantTimedSteps);
            var variantRaw = CopyVariantRaw(VariantRawSchedules);
            var activeKeys = new Dictionary<string, string>(
                ActiveScheduleKeys ?? new Dictionary<string, string>());
            var breaks = ToBreakMap(Breaks);

            // Фаза 2: замена (не может выбросить исключение).
            store.ClearDay();

            foreach (var kvp in dayPaths)
                store.DayPaths[kvp.Key] = kvp.Value;
            if (IncludeGlobalPaths)
            {
                store.GlobalPaths.Clear();
                foreach (var kvp in globalPaths)
                    store.GlobalPaths[kvp.Key] = kvp.Value;
            }
            foreach (var kvp in timedDayPaths)
                store.TimedDayPaths[kvp.Key] = kvp.Value;
            foreach (var kvp in timedDaySteps)
                store.TimedDaySteps[kvp.Key] = kvp.Value;
            foreach (var kvp in timedDayDestinations)
                store.TimedDayDestinations[kvp.Key] = kvp.Value;
            foreach (var kvp in variantTimedPaths)
                store.VariantTimedPaths[kvp.Key] = kvp.Value;
            foreach (var kvp in variantTimedSteps)
                store.VariantTimedSteps[kvp.Key] = kvp.Value;
            foreach (var kvp in variantRaw)
                store.VariantRawSchedules[kvp.Key] = kvp.Value;
            foreach (var kvp in activeKeys)
                store.ActiveScheduleKeys[kvp.Key] = kvp.Value;

            // Переходы пишутся через AddBreak: он же восстанавливает их ключи дедупликации.
            foreach (var kvp in breaks)
            {
                foreach (var routeBreak in kvp.Value)
                    store.AddBreak(kvp.Key, routeBreak.Location, routeBreak.From,
                        routeBreak.To, routeBreak.Destination, routeBreak.NoWarp);
            }

            // Реестр: заменяются только данные маршрутов; пользовательский выбор
            registry.SyncFromSnapshot(TotalNpcList, NpcVariantKeys, ApproximatePaths);
        }

        /// <summary>Копирует концы шагов, чтобы снимок не делил словари с хранилищем.</summary>
        private static Dictionary<string, Dictionary<int, string>> CopyDestinations(
            Dictionary<string, Dictionary<int, string>> src)
        {
            var result = new Dictionary<string, Dictionary<int, string>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (string.IsNullOrEmpty(kvp.Key) || kvp.Value == null) continue;
                result[kvp.Key] = new Dictionary<int, string>(kvp.Value);
            }
            return result;
        }

        /// <summary>Копирует переходы хранилища в сериализуемый вид снимка.</summary>
        private static Dictionary<string, List<RouteBreak>> ToListBreaks(
            Dictionary<string, List<(string Location, TilePoint From, TilePoint To, string Destination, bool NoWarp)>> src)
        {
            var result = new Dictionary<string, List<RouteBreak>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (string.IsNullOrEmpty(kvp.Key) || kvp.Value == null) continue;

                var list = new List<RouteBreak>(kvp.Value.Count);
                foreach (var (location, from, to, destination, noWarp) in kvp.Value)
                {
                    if (string.IsNullOrEmpty(location)) continue;

                    list.Add(new RouteBreak
                    {
                        Location    = location,
                        From        = from,
                        To          = to,
                        Destination = destination,
                        NoWarp      = noWarp
                    });
                }

                if (list.Count > 0) result[kvp.Key] = list;
            }
            return result;
        }

        /// <summary>Копирует переходы снимка, чтобы применение не зависело от его списков.</summary>
        private static Dictionary<string, List<RouteBreak>> ToBreakMap(
            Dictionary<string, List<RouteBreak>> src)
        {
            var result = new Dictionary<string, List<RouteBreak>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (string.IsNullOrEmpty(kvp.Key) || kvp.Value == null) continue;

                var list = new List<RouteBreak>(kvp.Value.Count);
                foreach (var item in kvp.Value)
                {
                    if (item == null || string.IsNullOrEmpty(item.Location)) continue;

                    list.Add(new RouteBreak
                    {
                        Location    = item.Location,
                        From        = item.From,
                        To          = item.To,
                        Destination = item.Destination,
                        NoWarp      = item.NoWarp
                    });
                }

                if (list.Count > 0) result[kvp.Key] = list;
            }
            return result;
        }

        /// <summary>Копирует строки вариантов, чтобы снимок не делил словари с хранилищем.</summary>
        private static Dictionary<string, Dictionary<string, string>> CopyVariantRaw(
            Dictionary<string, Dictionary<string, string>> src)
        {
            var result = new Dictionary<string, Dictionary<string, string>>();
            if (src == null) return result;

            foreach (var kvp in src)
            {
                if (string.IsNullOrEmpty(kvp.Key) || kvp.Value == null) continue;
                result[kvp.Key] = new Dictionary<string, string>(kvp.Value);
            }
            return result;
        }
    }
}
