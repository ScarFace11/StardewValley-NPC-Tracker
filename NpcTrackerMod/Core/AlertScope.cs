using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcTrackerMod.Core
{
    /// <summary>Кому шлются HUD-оповещения: видимая цель всегда входит, остальные — выбранные NPC.</summary>
    public static class AlertScope
    {
        public static List<string> Resolve(IEnumerable<string> selected, string target)
        {
            var names = new List<string>();
            if (!string.IsNullOrEmpty(target)) names.Add(target);

            names.AddRange((selected ?? Enumerable.Empty<string>())
                .Where(name => !string.IsNullOrEmpty(name)
                    && !string.Equals(name, target, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal));

            return names;
        }
    }
}
