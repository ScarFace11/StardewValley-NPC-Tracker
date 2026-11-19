using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Правила выбора текущего NPC при изменении набора выбранных.</summary>
    public static class NpcSelection
    {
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
