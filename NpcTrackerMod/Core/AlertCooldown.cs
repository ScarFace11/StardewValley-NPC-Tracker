using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Кулдаун одного события оповещения: ключ включает само событие, иначе глохнут разные уходы.</summary>
    public static class AlertCooldown
    {
        public static bool CanSend(IDictionary<string, int> sentAt, string key, int now,
            int cooldownMinutes)
        {
            if (cooldownMinutes > 0 && sentAt.TryGetValue(key, out int lastAt))
            {
                int elapsed = now - lastAt;
                if (elapsed < 0) elapsed += 1440;
                if (elapsed < cooldownMinutes) return false;
            }

            sentAt[key] = now;
            return true;
        }
    }
}
