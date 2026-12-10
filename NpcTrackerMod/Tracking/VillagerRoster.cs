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

            // Внутреннее имя английское, а отображаемое может быть переведённым: общий признак — один житель.
            MergeByIdentity(all, canonicalByName, keptNames, displayNameOf, rankOf);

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

        /// <summary>Склеивает записи с общим признаком имени: внутренним или отображаемым, без регистра и пробелов.</summary>
        private static void MergeByIdentity(List<string> all,
            Dictionary<string, string> canonicalByName, HashSet<string> keptNames,
            Func<string, string> displayNameOf, Func<string, int> rankOf)
        {
            var kept = new List<string>(keptNames);
            if (kept.Count < 2) return;

            var parent = new int[kept.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;

            int Find(int i)
            {
                while (parent[i] != i)
                {
                    parent[i] = parent[parent[i]];
                    i = parent[i];
                }

                return i;
            }

            void Union(int left, int right)
            {
                int a = Find(left), b = Find(right);
                if (a != b) parent[b] = a;
            }

            // Один признак может встретиться у двух записей: «Gunther» и «Гюнтер» делят английское имя.
            var byToken = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < kept.Count; i++)
            {
                foreach (string token in IdentityTokens(kept[i], DisplayOf(displayNameOf, kept[i])))
                {
                    if (!byToken.TryGetValue(token, out int first))
                    {
                        byToken[token] = i;
                        continue;
                    }

                    Union(first, i);
                }
            }

            var keepers = new Dictionary<int, string>();
            for (int i = 0; i < kept.Count; i++)
            {
                int root = Find(i);
                string candidate = kept[i];
                if (!keepers.TryGetValue(root, out string keeper)
                    || RankOf(rankOf, candidate) > RankOf(rankOf, keeper)
                    || (RankOf(rankOf, candidate) == RankOf(rankOf, keeper)
                        && string.CompareOrdinal(candidate, keeper) < 0))
                    keepers[root] = candidate;
            }

            if (keepers.Count == kept.Count) return;

            var mergedTo = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < kept.Count; i++)
                mergedTo[kept[i]] = keepers[Find(i)];

            foreach (string name in all)
                if (mergedTo.TryGetValue(canonicalByName[name], out string keeper))
                    canonicalByName[name] = keeper;

            keptNames.Clear();
            foreach (string keeper in mergedTo.Values) keptNames.Add(keeper);
        }

        // Признаки жителя: внутреннее имя и отображаемое, без регистра и пробелов по краям.
        private static IEnumerable<string> IdentityTokens(string name, string display)
        {
            string internalName = NameToken(name);
            if (internalName.Length > 0) yield return internalName;

            string shown = NameToken(display);
            if (shown.Length > 0 && shown != internalName) yield return shown;
        }

        private static string NameToken(string value) =>
            (value ?? string.Empty).Trim().ToLowerInvariant();

        private static string DisplayOf(Func<string, string> displayNameOf, string name)
        {
            string display = displayNameOf?.Invoke(name);
            return string.IsNullOrWhiteSpace(display) ? name : display;
        }

        private static int RankOf(Func<string, int> rankOf, string name) =>
            rankOf?.Invoke(name) ?? 0;
    }
}
