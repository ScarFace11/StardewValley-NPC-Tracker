using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Сброс перед ручной пересборкой: без него NPC из очередей дня не встанут в очередь снова.</summary>
    public static class RouteRebuildPlan
    {
        /// <summary>Снимает отметки очередей, старые маршруты и отчёт дня, иначе пересборка проходит впустую.</summary>
        public static void Reset(HashSet<string> dayQueued, HashSet<string> globalQueued,
            NpcPathStore store, RouteBuildStatus status)
        {
            dayQueued?.Clear();
            globalQueued?.Clear();
            store?.ClearAll();
            status?.Clear();
        }
    }
}
