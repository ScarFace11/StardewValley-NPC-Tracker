using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Поля пошагового режима, которые сбрасываются вместе с выбором NPC.</summary>
    public interface IStepTrackingState
    {
        bool RouteStepMode { get; set; }
        bool RouteStepSnapToTime { get; set; }
        int RouteStepIndex { get; set; }
        int RouteStepTime { get; set; }
        int RouteStepTotal { get; set; }
        string RouteStepScheduleKey { get; set; }
        string RouteStepNpcName { get; set; }
        string StepNpcName { get; set; }
    }

    /// <summary>Правила выбора текущего NPC при изменении набора выбранных.</summary>
    public static class NpcSelection
    {
        /// <summary>Выключает пошаговый режим и очищает его счётчики при сбросе выбора NPC.</summary>
        public static void ResetStepTracking(IStepTrackingState state)
        {
            if (state == null) return;

            state.RouteStepMode = false;
            state.RouteStepSnapToTime = false;
            state.RouteStepIndex = 0;
            state.RouteStepTime = 0;
            state.RouteStepTotal = 0;
            state.RouteStepScheduleKey = null;
            state.RouteStepNpcName = null;
            state.StepNpcName = null;
        }

        /// <summary>Выключает пошаговый режим, когда после снятия NPC выбор стал пустым.</summary>
        public static void ResetStepTrackingIfEmpty(IStepTrackingState state, int selectedCount)
        {
            if (selectedCount <= 0) ResetStepTracking(state);
        }

        /// <summary>NPC пошагового просмотра: явный выбор, пока он ещё выбран, иначе текущий.</summary>
        public static string ResolveStepNpc(
            HashSet<string> selectedNpcNames, string stepNpcName, string currentNpcName)
        {
            if (selectedNpcNames == null || selectedNpcNames.Count == 0)
                return null;

            if (!string.IsNullOrEmpty(stepNpcName) && selectedNpcNames.Contains(stepNpcName))
                return stepNpcName;

            return ResolveCurrentAfterRemoval(selectedNpcNames, currentNpcName);
        }

        /// <summary>NPC, для которого строится выбранный вариант: в шагах — StepNpc, иначе текущий.</summary>
        public static string ResolveVariantBuildNpc(bool stepMode, string stepNpc, string currentNpc)
        {
            return stepMode && !string.IsNullOrEmpty(stepNpc) ? stepNpc : currentNpc;
        }

        /// <summary>Сохраняет текущего NPC, если он ещё выбран, иначе берёт другого или очищает.</summary>
        public static string ResolveCurrentAfterRemoval(
            HashSet<string> selectedNpcNames, string currentNpcName)
        {
            if (selectedNpcNames == null || selectedNpcNames.Count == 0)
                return null;

            if (!string.IsNullOrEmpty(currentNpcName) && selectedNpcNames.Contains(currentNpcName))
                return currentNpcName;

            foreach (string name in selectedNpcNames)
            {
                if (!string.IsNullOrEmpty(name))
                    return name;
            }

            return null;
        }
    }
}
