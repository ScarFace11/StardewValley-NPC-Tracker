using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Выбор шага маршрута по игровому времени: чистые данные, без экрана.</summary>
    public static class RouteStepIndex
    {
        /// <summary>Индекс шага, который идёт сейчас: последний шаг с временем не позже текущего.</summary>
        public static int AtTime(List<int> keys, int timeOfDay)
        {
            if (keys == null || keys.Count == 0) return 0;

            int index = 0;
            int now = ScheduleClock.Normalize(timeOfDay);
            for (int i = 0; i < keys.Count; i++)
            {
                if (ScheduleClock.Normalize(keys[i]) > now) break;
                index = i;
            }

            return index;
        }
    }
}
