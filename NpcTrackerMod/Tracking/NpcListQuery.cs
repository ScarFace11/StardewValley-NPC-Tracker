using System;
using System.Collections.Generic;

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
            DisplayName     = string.IsNullOrWhiteSpace(displayName) ? name : displayName;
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

            foreach (var row in rows)
            {
                if (!Matches(row, query)) continue;
                if (modFilter != null && !string.Equals(row.ModSource, modFilter, StringComparison.Ordinal))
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
                        return byStatus != 0 ? byStatus : string.CompareOrdinal(a.Name, b.Name);
                    case 2:
                        int byLocation = string.CompareOrdinal(a.SortLocation, b.SortLocation);
                        return byLocation != 0 ? byLocation : string.CompareOrdinal(a.Name, b.Name);
                    default:
                        return string.CompareOrdinal(a.Name, b.Name);
                }
            };
        }

        private static bool Contains(string value, string query) =>
            !string.IsNullOrEmpty(value) &&
            value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
