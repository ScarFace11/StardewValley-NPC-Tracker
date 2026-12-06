using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Режим, в котором выбраны тайлы маршрута.</summary>
    public enum RouteTileMode
    {
        None,
        Day,
        Global,
        Step,
        StepFallback,
        TimeFilter
    }

    /// <summary>Выбранные тайлы маршрута и данные текущего шага.</summary>
    public readonly struct RouteTileSelection
    {
        public RouteTileSelection(
            Dictionary<string, HashSet<TilePoint>> segments,
            RouteTileMode mode,
            List<int> stepKeys = null,
            int stepIndex = 0,
            int stepTimeKey = 0,
            bool useVariant = false,
            int filterTime = -1,
            Dictionary<string, HashSet<TilePoint>> fallbackSegments = null)
        {
            Segments = segments;
            Mode = mode;
            StepKeys = stepKeys;
            StepIndex = stepIndex;
            StepTimeKey = stepTimeKey;
            UseVariant = useVariant;
            FilterTime = filterTime;
            FallbackSegments = fallbackSegments;
        }

        public Dictionary<string, HashSet<TilePoint>> Segments { get; }
        public RouteTileMode Mode { get; }
        public List<int> StepKeys { get; }
        public int StepIndex { get; }
        public int StepTimeKey { get; }
        public bool UseVariant { get; }
        public int FilterTime { get; }
        public Dictionary<string, HashSet<TilePoint>> FallbackSegments { get; }

        public bool HasSegments => Segments != null;
        public bool IsStepMode => Mode == RouteTileMode.Step || Mode == RouteTileMode.StepFallback;
    }

    /// <summary>Единый выбор сегментов маршрута для мира, превью и игровой карты.</summary>
    public static class RouteTileSelector
    {
        /// <summary>Выбирает сегменты по тем же правилам, что и мир: global, step, time filter, day.</summary>
        public static RouteTileSelection Select(
            NpcPathStore store,
            ModState state,
            string npcName,
            Dictionary<string, HashSet<TilePoint>> timeFilterBuffer = null)
        {
            if (store == null || state == null || string.IsNullOrEmpty(npcName))
                return default;

            if (state.SwitchGlobalNpcPath)
            {
                return store.GlobalPaths.TryGetValue(npcName, out var global) && global != null
                    ? new RouteTileSelection(global, RouteTileMode.Global)
                    : default;
            }

            if (state.RouteStepMode)
                return SelectStep(store, state, npcName);

            if (state.TimeFilter >= 0
                && store.TimedDayPaths.TryGetValue(npcName, out var timedPath)
                && timedPath != null
                && timedPath.Count > 0)
            {
                return SelectTimeFiltered(timedPath, state.TimeFilter, timeFilterBuffer);
            }

            return SelectDay(store, npcName);
        }

        private static RouteTileSelection SelectStep(
            NpcPathStore store, ModState state, string npcName)
        {
            bool useVariant = RouteStepInfo.UseVariant(store, state, npcName);
            List<int> keys = RouteStepInfo.GetKeys(store, state, npcName, useVariant);

            if (keys.Count > 0)
            {
                Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timed;
                if (useVariant)
                    store.VariantTimedPaths[npcName].TryGetValue(state.SelectedVariantKey, out timed);
                else
                    store.TimedDayPaths.TryGetValue(npcName, out timed);

                int index = Math.Max(0, Math.Min(state.RouteStepIndex, keys.Count - 1));
                int timeKey = keys[index];

                if (timed != null && timed.TryGetValue(timeKey, out var step) && step != null)
                    return new RouteTileSelection(step, RouteTileMode.Step, keys, index, timeKey, useVariant);

                return new RouteTileSelection(null, RouteTileMode.Step, keys, index, timeKey, useVariant);
            }

            if (useVariant)
                return new RouteTileSelection(null, RouteTileMode.Step, keys, 0, 0, true);

            if (store.DayPaths.TryGetValue(npcName, out var fallback) && fallback != null)
                return new RouteTileSelection(fallback, RouteTileMode.StepFallback, keys);

            return new RouteTileSelection(null, RouteTileMode.StepFallback, keys);
        }

        private static RouteTileSelection SelectTimeFiltered(
            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timedPath,
            int timeFilter,
            Dictionary<string, HashSet<TilePoint>> buffer)
        {
            buffer = buffer ?? new Dictionary<string, HashSet<TilePoint>>(StringComparer.Ordinal);
            foreach (var set in buffer.Values)
                set.Clear();

            bool hasSelectedTime = false;
            int lastTime = -1;
            int lastClock = int.MinValue;

            foreach (var pair in timedPath)
            {
                if (ScheduleClock.IsFuture(pair.Key, timeFilter)) continue;

                hasSelectedTime = true;
                int clock = ScheduleClock.Normalize(pair.Key);
                if (clock > lastClock)
                {
                    lastClock = clock;
                    lastTime = pair.Key;
                }
                if (pair.Value == null) continue;

                foreach (var location in pair.Value)
                {
                    if (!buffer.TryGetValue(location.Key, out var tiles))
                    {
                        tiles = new HashSet<TilePoint>();
                        buffer[location.Key] = tiles;
                    }
                    tiles.UnionWith(location.Value);
                }
            }

            return hasSelectedTime && buffer.Count > 0
                ? new RouteTileSelection(buffer, RouteTileMode.TimeFilter, filterTime: lastTime)
                : default;
        }

        private static RouteTileSelection SelectDay(NpcPathStore store, string npcName)
        {
            if (store.DayPaths.TryGetValue(npcName, out var day) && day != null)
            {
                store.GlobalPaths.TryGetValue(npcName, out var fallback);
                return new RouteTileSelection(day, RouteTileMode.Day, fallbackSegments: fallback);
            }

            return store.GlobalPaths.TryGetValue(npcName, out var global) && global != null
                ? new RouteTileSelection(global, RouteTileMode.Global)
                : default;
        }
    }
}