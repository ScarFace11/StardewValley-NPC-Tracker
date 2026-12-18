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

            // Переведённое имя важнее английского: оно переживает склейку дублей.
            var displayFor = new Dictionary<string, string>(StringComparer.Ordinal);

            // Внутреннее имя английское, а отображаемое может быть переведённым: одинаковый признак требует подтверждения.
            MergeByIdentity(all, canonicalByName, keptNames, displayNameOf, rankOf, spriteKeyOf, displayFor);

            if (spriteKeyOf != null)
            {
                // Один спрайт и отсутствие расписания у копии — дубль; оставляем запись с маршрутом.
                var bySprite = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (string name in keptNames)
                {
                    string sprite = SpriteOf(spriteKeyOf, name);
                    if (sprite == null) continue;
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
                villagers.Add(new VillagerEntry(name,
                    displayFor.TryGetValue(name, out string shown)
                        ? shown : DisplayOf(displayNameOf, name)));
            villagers.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return villagers;
        }

        /// <summary>Склеивает записи: одно внутреннее имя или общий признак при подтверждении спрайтом.</summary>
        private static void MergeByIdentity(List<string> all,
            Dictionary<string, string> canonicalByName, HashSet<string> keptNames,
            Func<string, string> displayNameOf, Func<string, int> rankOf,
            Func<string, string> spriteKeyOf, Dictionary<string, string> displayFor)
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
            var byToken = new Dictionary<string, List<(int Index, bool Internal)>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < kept.Count; i++)
            {
                foreach (var (token, isInternal) in IdentityTokens(kept[i], DisplayOf(displayNameOf, kept[i])))
                {
                    if (!byToken.TryGetValue(token, out var owners))
                        byToken[token] = owners = new List<(int, bool)>();
                    owners.Add((i, isInternal));
                }
            }

            // Отображаемое имя может случайно совпасть с внутренним именем другого жителя: такой паре нужен общий спрайт.
            foreach (var owners in byToken.Values)
            {
                for (int a = 0; a < owners.Count; a++)
                for (int b = a + 1; b < owners.Count; b++)
                    if (SameVillager(kept, owners[a], owners[b], spriteKeyOf))
                        Union(owners[a].Index, owners[b].Index);
            }

            var members = new Dictionary<int, List<string>>();
            for (int i = 0; i < kept.Count; i++)
            {
                int root = Find(i);
                if (!members.TryGetValue(root, out var group))
                    members[root] = group = new List<string>();
                group.Add(kept[i]);
            }

            if (members.Count == kept.Count) return;

            var keepers = new Dictionary<int, string>();
            foreach (var pair in members)
            {
                string keeper = pair.Value[0];
                foreach (string candidate in pair.Value)
                {
                    if (RankOf(rankOf, candidate) > RankOf(rankOf, keeper)
                        || (RankOf(rankOf, candidate) == RankOf(rankOf, keeper)
                            && string.CompareOrdinal(candidate, keeper) < 0))
                        keeper = candidate;
                }

                keepers[pair.Key] = keeper;
                displayFor[keeper] = PickDisplay(pair.Value, keeper, displayNameOf, rankOf);
            }

            var mergedTo = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < kept.Count; i++)
                mergedTo[kept[i]] = keepers[Find(i)];

            foreach (string name in all)
                if (mergedTo.TryGetValue(canonicalByName[name], out string keeper))
                    canonicalByName[name] = keeper;

            keptNames.Clear();
            foreach (string keeper in mergedTo.Values) keptNames.Add(keeper);
        }

        // Переведённое имя важнее английского: отображаемое, которое не повторяет ни одно внутреннее имя группы.
        private static string PickDisplay(IEnumerable<string> members, string keeper,
            Func<string, string> displayNameOf, Func<string, int> rankOf)
        {
            var internalNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<string>();
            foreach (string name in members)
            {
                internalNames.Add(NameToken(name));
                list.Add(name);
            }

            string best = null;
            int bestRank = int.MinValue;

            foreach (string name in list)
            {
                string display = DisplayOf(displayNameOf, name);
                // Английское имя тоже отличается от внутреннего имени копии, но переводом не является.
                if (internalNames.Contains(NameToken(display))) continue;

                int rank = RankOf(rankOf, name);
                if (best == null || rank > bestRank
                    || (rank == bestRank && string.CompareOrdinal(display, best) < 0))
                {
                    best = display;
                    bestRank = rank;
                }
            }

            return best ?? DisplayOf(displayNameOf, keeper);
        }

        // Подтверждение совпадения: общее внутреннее имя или тот же спрайт у обеих записей.
        private static bool SameVillager(List<string> kept, (int Index, bool Internal) left,
            (int Index, bool Internal) right, Func<string, string> spriteKeyOf)
        {
            if (left.Internal && right.Internal) return true;

            string sprite = SpriteOf(spriteKeyOf, kept[left.Index]);
            return sprite != null
                && string.Equals(sprite, SpriteOf(spriteKeyOf, kept[right.Index]),
                    StringComparison.Ordinal);
        }

        private static string SpriteOf(Func<string, string> spriteKeyOf, string name)
        {
            string sprite = spriteKeyOf?.Invoke(name);
            return string.IsNullOrEmpty(sprite) ? null : sprite;
        }

        // Признаки жителя: внутреннее имя и отображаемое, без регистра и пробелов по краям.
        private static IEnumerable<(string Token, bool Internal)> IdentityTokens(string name, string display)
        {
            string internalName = NameToken(name);
            if (internalName.Length > 0) yield return (internalName, true);

            string shown = NameToken(display);
            if (shown.Length > 0 && shown != internalName) yield return (shown, false);
        }

        private static string NameToken(string value) =>
            (value ?? string.Empty).Trim().ToLowerInvariant();

        private static string DisplayOf(Func<string, string> displayNameOf, string name)
        {
            // «(no translation:key)» от мода — не отображаемое имя.
            string display = Core.GameText.WithoutMissingTranslation(displayNameOf?.Invoke(name));
            return string.IsNullOrWhiteSpace(display) ? name : display;
        }

        private static int RankOf(Func<string, int> rankOf, string name) =>
            rankOf?.Invoke(name) ?? 0;
    }
}
