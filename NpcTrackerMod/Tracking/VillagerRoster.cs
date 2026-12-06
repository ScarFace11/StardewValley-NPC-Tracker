using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Tracking
{
    /// <summary>Житель в общем списке: внутреннее имя для маршрутов и отображаемое имя для UI.</summary>
    public readonly struct VillagerEntry
    {
        public VillagerEntry(string name, string displayName)
        {
            Name = name;
            DisplayName = displayName;
        }

        public string Name { get; }
        public string DisplayName { get; }
    }

    /// <summary>Собирает единый список жителей: одна запись на персонажа, детерминированный выбор.</summary>
    public static class VillagerRoster
    {
        /// <summary>Оставляет запись с большим рангом, при равенстве — с меньшим ordinal-именем.</summary>
        public static List<VillagerEntry> Build(
            IEnumerable<string> names,
            Func<string, string> displayNameOf,
            Func<string, int> rankOf,
            out Dictionary<string, string> canonicalByName,
            Func<string, string> spriteKeyOf = null)
        {
            canonicalByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var chosen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var all = new List<string>();

            if (names != null)
            {
                foreach (string name in names)
                {
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    all.Add(name);
                    string display = DisplayOf(displayNameOf, name);
                    if (!chosen.TryGetValue(display, out string kept))
                    {
                        chosen[display] = name;
                        continue;
                    }

                    int rank = RankOf(rankOf, name);
                    int keptRank = RankOf(rankOf, kept);
                    if (rank > keptRank
                        || (rank == keptRank && string.CompareOrdinal(name, kept) < 0))
                        chosen[display] = name;
                }
            }

            foreach (string name in all)
            {
                string display = DisplayOf(displayNameOf, name);
                if (chosen.TryGetValue(display, out string canonical))
                    canonicalByName[name] = canonical;
            }

            var keptNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in all)
                keptNames.Add(canonicalByName[name]);

            if (spriteKeyOf != null)
            {
                // Один спрайт и отсутствие расписания у копии — дубль; оставляем запись с маршрутом.
                var bySprite = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (string name in keptNames)
                {
                    string sprite = spriteKeyOf(name);
                    if (string.IsNullOrEmpty(sprite)) continue;
                    if (!bySprite.TryGetValue(sprite, out var group))
                        bySprite[sprite] = group = new List<string>();
                    group.Add(name);
                }

                var replaced = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var group in bySprite.Values)
                {
                    string keeper = null;
                    int keeperRank = -1;
                    foreach (string candidate in group)
                    {
                        int rank = RankOf(rankOf, candidate);
                        if (rank <= 0) continue;

                        if (keeper == null || rank > keeperRank
                            || (rank == keeperRank && string.CompareOrdinal(candidate, keeper) < 0))
                        {
                            keeper = candidate;
                            keeperRank = rank;
                        }
                    }

                    if (keeper == null) continue;
                    foreach (string candidate in group)
                    {
                        if (candidate == keeper || RankOf(rankOf, candidate) > 0) continue;
                        replaced[candidate] = keeper;
                    }
                }

                if (replaced.Count > 0)
                {
                    foreach (string name in all)
                    {
                        string canonical = canonicalByName[name];
                        if (replaced.TryGetValue(canonical, out string keeper))
                            canonicalByName[name] = keeper;
                    }

                    foreach (string replacedName in replaced.Keys)
                        keptNames.Remove(replacedName);
                }
            }

            var villagers = new List<VillagerEntry>(keptNames.Count);
            foreach (string name in keptNames)
                villagers.Add(new VillagerEntry(name, DisplayOf(displayNameOf, name)));
            villagers.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return villagers;
        }

        private static string DisplayOf(Func<string, string> displayNameOf, string name)
        {
            string display = displayNameOf?.Invoke(name);
            return string.IsNullOrWhiteSpace(display) ? name : display;
        }

        private static int RankOf(Func<string, int> rankOf, string name) =>
            rankOf?.Invoke(name) ?? 0;
    }
}
