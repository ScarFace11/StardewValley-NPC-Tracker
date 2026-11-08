using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Считает пошаговые данные маршрута из NpcPathStore: работа с данными, а не с экраном.</summary>
    public static class RouteStepInfo
    {
        /// <summary>Выбран вариант расписания и он построен — шаги берутся из варианта.</summary>
        public static bool UseVariant(NpcPathStore store, ModState state, string npcName)
        {
            if (store == null || state == null || string.IsNullOrEmpty(npcName)) return false;

            return !string.IsNullOrEmpty(state.SelectedVariantKey)
                   && store.VariantTimedPaths.TryGetValue(npcName, out var variants)
                   && variants.ContainsKey(state.SelectedVariantKey);
        }

        /// <summary>Список времён шагов: вариант, если выбран и построен, иначе активное дневное расписание.</summary>
        public static List<int> GetKeys(NpcPathStore store, ModState state, string npcName, bool useVariant) =>
            useVariant
                ? store.GetVariantStepKeys(npcName, state.SelectedVariantKey)
                : store.GetStepKeys(npcName);

        /// <summary>Пересчитывает RouteStepTotal/Time/ScheduleKey и зажимает индекс; возвращает ключи шагов.</summary>
        public static List<int> Refresh(NpcPathStore store, ModState state, string npcName)
        {
            var empty = new List<int>();

            if (state == null) return empty;
            if (store == null || string.IsNullOrEmpty(npcName))
            {
                state.RouteStepTotal = 0;
                state.RouteStepTime  = 0;
                state.RouteStepScheduleKey = null;
                return empty;
            }

            bool useVariant = UseVariant(store, state, npcName);
            List<int> keys  = GetKeys(store, state, npcName, useVariant);

            state.RouteStepTotal = keys.Count;

            if (keys.Count == 0)
            {
                // Тайминговых данных нет: шагов нет, время и подпись сбрасываются.
                state.RouteStepTime = 0;
                state.RouteStepScheduleKey = useVariant ? state.SelectedVariantKey : null;
                return keys;
            }

            int idx = Math.Max(0, Math.Min(state.RouteStepIndex, keys.Count - 1));
            state.RouteStepIndex = idx;
            state.RouteStepTime  = keys[idx];

            if (useVariant)
                state.RouteStepScheduleKey = state.SelectedVariantKey;
            else
            {
                store.ActiveScheduleKeys.TryGetValue(npcName, out string schedKey);
                state.RouteStepScheduleKey = schedKey;
            }

            return keys;
        }
    }
}
