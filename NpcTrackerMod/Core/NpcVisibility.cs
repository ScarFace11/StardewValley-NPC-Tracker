using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Источник сведений о жителе: правило скрытия не тянет за собой игру.</summary>
    public interface IVillagerData
    {
        bool HasScheduleData(string npcName);
        bool HasRoute(string npcName);
    }

    /// <summary>Одно правило скрытия строки жителя для «Обзора» и вкладки NPC.</summary>
    public static class NpcVisibility
    {
        /// <summary>Без расписания и без маршрута строка скрыта; выбранный вручную житель в списке остаётся.</summary>
        public static bool HidesVillager(IVillagerData data, string npcName,
            ICollection<string> selected)
        {
            if (data == null || string.IsNullOrEmpty(npcName)) return false;
            if (data.HasScheduleData(npcName) || data.HasRoute(npcName)) return false;

            return selected == null || !selected.Contains(npcName);
        }
    }
}
