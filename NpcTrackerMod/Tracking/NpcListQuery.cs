using System;
using System.Collections.Generic;
using NpcTrackerMod.Core;

namespace NpcTrackerMod.Tracking
{
    /// <summary>Строка списка NPC: всё нужное для поиска и сортировки собрано заранее, без XNA и SMAPI.</summary>
    public readonly struct NpcRow
    {
        public NpcRow(
            string name,
            string modSource,
            string rawLocation,
            string displayLocation,
            int statusRank,
            string sortLocation,
            string displayName = null)
        {
            Name            = name;
            ModSource       = modSource;
            RawLocation     = rawLocation;
            DisplayLocation = displayLocation;
            StatusRank      = statusRank;
            SortLocation    = sortLocation;
            DisplayName     = string.IsNullOrWhiteSpace(
                GameText.WithoutMissingTranslation(displayName)) ? name : displayName;
        }

        public string Name { get; }

        /// <summary>Имя в интерфейсе: по нему ищет игрок, внутреннее Name остаётся ключом.</summary>
        public string DisplayName { get; }

        /// <summary>Название мода-источника или «Жители деревни»; null — источника нет.</summary>
        public string ModSource { get; }

        /// <summary>Внутреннее имя текущей локации NPC; пусто — локация неизвестна.</summary>
        public string RawLocation { get; }

        /// <summary>Читаемое имя локации для поиска.</summary>
        public string DisplayLocation { get; }

        /// <summary>0 — доступен, 1 — уходит, 2 — недоступен, 3 — неизвестно.</summary>
        public int StatusRank { get; }

        /// <summary>Ключ сортировки по локации; «~» у неизвестных — в начало ordinal-порядка.</summary>
        public string SortLocation { get; }
    }

    /// <summary>Поиск, фильтры и порядок списка NPC. Чистые функции — вызывающий собирает строки сам.</summary>
    public static class NpcListQuery
    {
        private static readonly char[] QuerySeparators = { ' ', '\t' };

        /// <summary>Все слова запроса должны найтись в имени, моде или локации — каждое в любом из полей.</summary>
        public static bool Matches(NpcRow row, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;

            foreach (string token in query.Split(QuerySeparators,
                StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Contains(row.Name, token)
                    && !Contains(row.DisplayName, token)
                    && !Contains(row.ModSource, token)
                    && !Contains(row.RawLocation, token)
                    && !Contains(row.DisplayLocation, token))
                    return false;
            }

            return true;
        }

        /// <summary>Поиск по имени NPC без всей строки списка: панель карты показывает только имя.</summary>
        public static bool MatchesName(string name, string displayName, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;

            foreach (string token in query.Split(QuerySeparators,
                StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Contains(name, token) && !Contains(displayName, token)) return false;
            }

            return true;
        }

        /// <summary>Фильтрует строки и раскладывает их в порядке выбранного режима сортировки.</summary>
        public static List<NpcRow> FilterAndSort(
            IEnumerable<NpcRow> rows,
            string query,
            string modFilter,
            string availableLocation,
            int sortMode,
            ISet<string> selected = null,
            bool selectedFirst = false)
        {
            var result = new List<NpcRow>();
            if (rows == null) return result;

            bool onlyAvailable = !string.IsNullOrEmpty(availableLocation);
            // Пустая строка — это «все моды», а не фильтр «NPC без мода».
            string source = string.IsNullOrWhiteSpace(modFilter) ? null : modFilter;

            foreach (var row in rows)
            {
                if (!Matches(row, query)) continue;
                if (source != null && !string.Equals(row.ModSource, source, StringComparison.Ordinal))
                    continue;
                if (onlyAvailable && !string.Equals(row.RawLocation, availableLocation, StringComparison.Ordinal))
                    continue;

                result.Add(row);
            }

            result.Sort(ComparerFor(sortMode, selected, selectedFirst));
            return result;
        }

        private static Comparison<NpcRow> ComparerFor(
            int sortMode, ISet<string> selected, bool selectedFirst)
        {
            return (a, b) =>
            {
                if (selectedFirst)
                {
                    bool aSelected = selected?.Contains(a.Name) == true;
                    bool bSelected = selected?.Contains(b.Name) == true;
                    if (aSelected != bSelected) return aSelected ? -1 : 1;
                }

                switch (sortMode)
                {
                    case 1:
                        int byStatus = a.StatusRank.CompareTo(b.StatusRank);
                        return byStatus != 0 ? byStatus : CompareNames(a, b);
                    case 2:
                        int byLocation = string.CompareOrdinal(a.SortLocation, b.SortLocation);
                        return byLocation != 0 ? byLocation : CompareNames(a, b);
                    default:
                        return CompareNames(a, b);
                }
            };
        }

        // Игрок видит DisplayName, поэтому порядок идёт по нему: внутреннее имя — только тай-брейк.
        private static int CompareNames(NpcRow left, NpcRow right)
        {
            int byDisplay = string.Compare(left.DisplayName, right.DisplayName,
                StringComparison.CurrentCultureIgnoreCase);
            return byDisplay != 0 ? byDisplay : string.CompareOrdinal(left.Name, right.Name);
        }

        /// <summary>Имена по подписи, при равных — по внутреннему имени: списки NPC идут как видит игрок.</summary>
        public static void SortByDisplayName(List<string> names, Func<string, string> displayOf)
        {
            if (names == null || names.Count < 2) return;

            var labels = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string name in names)
            {
                string label = displayOf != null ? displayOf(name) : null;
                labels[name ?? string.Empty] = string.IsNullOrEmpty(label) ? name : label;
            }

            names.Sort((left, right) =>
            {
                int byLabel = string.Compare(labels[left ?? string.Empty], labels[right ?? string.Empty],
                    StringComparison.CurrentCultureIgnoreCase);
                return byLabel != 0
                    ? byLabel
                    : string.CompareOrdinal(left ?? string.Empty, right ?? string.Empty);
            });
        }

        /// <summary>Подписи по алфавиту без повторов: пункты фильтра модов идут как видит игрок.</summary>
        public static List<string> SortedLabels(IEnumerable<string> labels)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (labels == null) return result;

            foreach (string label in labels)
            {
                if (string.IsNullOrWhiteSpace(label) || !seen.Add(label)) continue;
                result.Add(label);
            }

            result.Sort(StringComparer.CurrentCultureIgnoreCase);
            return result;
        }

        private static bool Contains(string value, string query) =>
            !string.IsNullOrEmpty(value) &&
            value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
