using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcTrackerMod.Core
{
    /// <summary>Кому шлются HUD-оповещения: выбранные NPC, а без выбора — текущая цель.</summary>
    public static class AlertScope
    {
        public static List<string> Resolve(IEnumerable<string> selected, string target)
        {
            var names = (selected ?? Enumerable.Empty<string>())
                .Where(name => !string.IsNullOrEmpty(name))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();

            if (names.Count == 0 && !string.IsNullOrEmpty(target)) names.Add(target);

            return names;
        }
    }
}
