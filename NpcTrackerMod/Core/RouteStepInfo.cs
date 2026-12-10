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

        /// <summary>Все времена шагов без фильтра: вариант, если выбран и построен, иначе активное дневное расписание.</summary>
        public static List<int> GetAllKeys(NpcPathStore store, ModState state, string npcName, bool useVariant) =>
            useVariant
                ? store.GetVariantStepKeys(npcName, state.SelectedVariantKey)
                : store.GetStepKeys(npcName);

        /// <summary>Список времён шагов: только до фильтра времени, иначе весь день.</summary>
        public static List<int> GetKeys(NpcPathStore store, ModState state, string npcName, bool useVariant) =>
            RouteTimeFilter.KeysUpToTime(GetAllKeys(store, state, npcName, useVariant), state.TimeFilter);

        /// <summary>Пересчитывает RouteStepTotal/Time/ScheduleKey и зажимает индекс; возвращает ключи шагов.</summary>
        public static List<int> Refresh(NpcPathStore store, ModState state, string npcName, int nowTime)
        {
            var empty = new List<int>();

            if (state == null) return empty;
            if (store == null || string.IsNullOrEmpty(npcName))
            {
                state.RouteStepNpcName = null;
                state.RouteStepTotal = 0;
                state.RouteStepTime  = 0;
                state.RouteStepScheduleKey = null;
                return empty;
            }

            bool useVariant = UseVariant(store, state, npcName);
            return Refresh(store, state, npcName,
                GetKeys(store, state, npcName, useVariant), nowTime);
        }

        /// <summary>То же для уже полученных ключей: рендерер не должен выпрашивать их дважды.</summary>
        public static List<int> Refresh(NpcPathStore store, ModState state, string npcName,
            List<int> keys, int nowTime)
        {
            if (state == null) return keys ?? new List<int>();
            if (store == null || string.IsNullOrEmpty(npcName) || keys == null)
            {
                state.RouteStepNpcName = null;
                state.RouteStepTotal = 0;
                state.RouteStepTime  = 0;
                state.RouteStepScheduleKey = null;
                return keys ?? new List<int>();
            }

            bool useVariant = UseVariant(store, state, npcName);

            string scheduleKey = useVariant
                ? state.SelectedVariantKey
                : (store.ActiveScheduleKeys.TryGetValue(npcName, out string schedKey) ? schedKey : null);

            // Сменился NPC или расписание — шаг начинается с того, что идёт сейчас, а не с первого.
            bool ownerChanged = !string.Equals(state.RouteStepNpcName, npcName, StringComparison.Ordinal)
                || !string.Equals(state.RouteStepScheduleKey, scheduleKey, StringComparison.Ordinal)
                || state.RouteStepTotal != keys.Count;

            // Счётчики шагов всегда принадлежат одному NPC: меню сверяет это имя с CurrentNpcName.
            state.RouteStepNpcName = npcName;
            state.RouteStepTotal = keys.Count;
            state.RouteStepScheduleKey = scheduleKey;

            if (keys.Count == 0)
            {
                // Тайминговых данных нет: шагов нет, время сбрасывается, запрос на переход по времени ждёт данных.
                state.RouteStepTime = 0;
                return keys;
            }

            if (state.RouteStepSnapToTime || ownerChanged)
            {
                state.RouteStepIndex = RouteStepIndex.AtTime(keys, nowTime);
                state.RouteStepSnapToTime = false;
            }

            int idx = Math.Max(0, Math.Min(state.RouteStepIndex, keys.Count - 1));
            state.RouteStepIndex = idx;
            state.RouteStepTime  = keys[idx];

            return keys;
        }
    }
}
