using System;
using System.Collections.Generic;
using NpcTrackerMod.Core;

namespace NpcTrackerMod.UI
{
    /// <summary>Чистые функции раскладки и подписей вкладки «Главное», без зависимости от игры.</summary>
    public static class MainTabLayout
    {
        /// <summary>Окно сводки «ближайший час» и строка о перемещениях используют одно значение.</summary>
        public const int SummaryWindowMinutes = 60;

        /// <summary>Ключ сортировки ленты: NPC без времени ухода уходит в конец.</summary>
        public static int StaySortKey(int? minutes) => minutes ?? int.MaxValue;

        /// <summary>Сколько минут осталось до смены точки; без времени — в конец.</summary>
        public static int TimeChangeSortKey(MainPresenceRow row, int time) =>
            row.LeaveTime > 0 ? ScheduleTime.MinutesUntil(time, row.LeaveTime) : int.MaxValue;

        /// <summary>Порядок «На время»: избранные закреплены сверху, остальные — по ближайшей смене.</summary>
        public static List<MainPresenceRow> OrderTimeRows(IEnumerable<MainPresenceRow> rows, int time,
            IEnumerable<string> pinned)
        {
            var byName = new Dictionary<string, MainPresenceRow>(StringComparer.Ordinal);
            if (rows != null)
            {
                foreach (var row in rows)
                    if (!byName.ContainsKey(row.NpcName)) byName.Add(row.NpcName, row);
            }

            var ordered = new List<MainPresenceRow>(byName.Count);
            var pinnedNames = pinned == null ? new List<string>() : new List<string>(pinned);
            pinnedNames.Sort(StringComparer.Ordinal);
            foreach (string name in pinnedNames)
            {
                if (!byName.TryGetValue(name, out var row)) continue;

                ordered.Add(row);
                byName.Remove(name);
            }

            var rest = new List<MainPresenceRow>(byName.Values);
            rest.Sort((a, b) =>
            {
                int byTime = TimeChangeSortKey(a, time).CompareTo(TimeChangeSortKey(b, time));
                return byTime != 0 ? byTime : string.CompareOrdinal(a.NpcName, b.NpcName);
            });
            ordered.AddRange(rest);
            return ordered;
        }

        /// <summary>Сколько целых строк влезает между заголовком и действиями; 0 — места нет.</summary>
        public static int ListRows(int listTop, int listBottom, int rowHeight, int maxRows)
        {
            if (rowHeight <= 0) return 0;

            int rows = Math.Max(0, listBottom - listTop) / rowHeight;
            return Math.Min(Math.Max(0, maxRows), rows);
        }

        /// <summary>Сколько жителей сменят точку внутри своей локации в ближайшие withinMinutes.</summary>
        public static int MovesWithin(IEnumerable<MainPresenceRow> rows, int withinMinutes)
        {
            if (rows == null) return 0;

            int count = 0;
            foreach (var row in rows)
                if (row.Kind == MainRowKind.Moves
                    && row.MinutesLeft is int minutes && minutes >= 0 && minutes <= withinMinutes)
                    count++;

            return count;
        }

        /// <summary>Сводка под именем локации: все жители снимка и сколько из них уйдут в ближайший час.</summary>
        public static (int Count, int Leaving) PlaceSummary(IEnumerable<MainPresenceRow> rows)
        {
            if (rows == null) return (0, 0);

            int count = 0;
            int leaving = 0;
            foreach (var row in rows)
            {
                count++;
                if (CountsAsDeparture(row, SummaryWindowMinutes)) leaving++;
            }

            return (count, leaving);
        }

        private static bool CountsAsDeparture(MainPresenceRow row, int withinMinutes) =>
            row.LeavesLocation
            && row.MinutesLeft is int minutes
            && minutes >= 0
            && minutes <= withinMinutes;

        /// <summary>Ближайшее событие набора; если времени ни у кого нет — житель с завершённым расписанием.</summary>
        public static MainPresenceRow NearestHereRow(IEnumerable<MainPresenceRow> rows)
        {
            var nearest = default(MainPresenceRow);
            var finished = default(MainPresenceRow);
            bool hasFinished = false;
            int best = int.MaxValue;

            if (rows != null)
            {
                foreach (var row in rows)
                {
                    if (!hasFinished && row.ScheduleFinished)
                    {
                        finished = row;
                        hasFinished = true;
                    }

                    if (!(row.MinutesLeft is int minutes) || minutes >= best) continue;

                    nearest = row;
                    best = minutes;
                }
            }

            if (!string.IsNullOrEmpty(nearest.NpcName)) return nearest;
            return hasFinished ? finished : default;
        }

        /// <summary>Строка, которую забирает карточка: житель, вид события и время; единственную строку карточка не забирает.</summary>
        public static int CardRowIndex(IReadOnlyList<MainPresenceRow> rows, MainPresenceRow card)
        {
            if (rows == null || rows.Count <= 1 || string.IsNullOrEmpty(card.NpcName)) return -1;

            for (int i = 0; i < rows.Count; i++)
                if (SameRow(rows[i], card)) return i;

            return -1;
        }

        /// <summary>Обход строк стрелками: строка карточки идёт первой, если её нет в списке; второй результат — сдвиг прокрутки.</summary>
        public static (List<MainPresenceRow> Rows, int CardOffset) NavRows(
            IEnumerable<MainPresenceRow> listRows, MainPresenceRow card)
        {
            var nav = new List<MainPresenceRow>();
            int cardOffset = 0;
            if (!string.IsNullOrEmpty(card.NpcName) && !ContainsSame(listRows, card))
            {
                nav.Add(card);
                cardOffset = 1;
            }

            if (listRows != null) nav.AddRange(listRows);
            return (nav, cardOffset);
        }

        private static bool SameRow(MainPresenceRow left, MainPresenceRow right) =>
            string.Equals(left.NpcName, right.NpcName, StringComparison.Ordinal)
            && left.Kind == right.Kind
            && left.LeaveTime == right.LeaveTime;

        private static bool ContainsSame(IEnumerable<MainPresenceRow> rows, MainPresenceRow card)
        {
            if (rows == null) return false;

            foreach (var row in rows)
                if (SameRow(row, card)) return true;

            return false;
        }

        /// <summary>Цель без явного выбора — верхняя строка ленты; порядок задаёт вызывающий.</summary>
        public static string ResolveTarget(IEnumerable<string> orderedNames, string current)
        {
            if (orderedNames == null) return null;

            string first = null;
            foreach (string name in orderedNames)
            {
                if (first == null) first = name;
                if (string.Equals(name, current, StringComparison.Ordinal)) return name;
            }

            return first;
        }

        /// <summary>Строка проходит поиск «Главного»: имя, текущее место или следующая локация, без учёта регистра.</summary>
        public static bool MatchesSearch(MainPresenceRow row, string query,
            Func<string, string> displayLocation)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;

            return MatchesSearchTrimmed(row, query.Trim(), displayLocation);
        }

        /// <summary>Готовый отфильтрованный список: пустой запрос отдаёт тот же набор, иначе — прежний порядок без лишних строк.</summary>
        public static List<MainPresenceRow> FilterSearch(IEnumerable<MainPresenceRow> rows, string query,
            Func<string, string> displayLocation)
        {
            if (rows == null) return new List<MainPresenceRow>();
            if (string.IsNullOrWhiteSpace(query))
                return rows as List<MainPresenceRow> ?? new List<MainPresenceRow>(rows);

            // Запрос обрезается один раз на список: фильтр вызывается каждый кадр.
            string needle = query.Trim();
            var matches = new List<MainPresenceRow>();
            foreach (var row in rows)
                if (MatchesSearchTrimmed(row, needle, displayLocation)) matches.Add(row);

            return matches;
        }

        // Готовая (обрезанная) игла: проверка без повторного Trim на каждой строке.
        private static bool MatchesSearchTrimmed(MainPresenceRow row, string needle,
            Func<string, string> displayLocation)
        {
            if (ContainsText(row.NpcName, needle)) return true;

            return MatchesPlace(row.Location, needle, displayLocation)
                || MatchesPlace(row.Destination, needle, displayLocation);
        }

        private static bool MatchesPlace(string location, string query,
            Func<string, string> displayLocation)
        {
            if (string.IsNullOrEmpty(location)) return false;
            if (ContainsText(location, query)) return true;

            return ContainsText(displayLocation?.Invoke(location), query);
        }

        private static bool ContainsText(string text, string query) =>
            !string.IsNullOrEmpty(text)
            && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Строка влезает в ширину с отступами: длинные подписи шапки сокращаются.</summary>
        public static bool FitsWidth(int width, int textW, int pad) =>
            textW <= Math.Max(1, width - pad);

        /// <summary>Порядок ленты: явная цель закреплена первой, остальные — по времени ухода, затем по имени.</summary>
        public static List<string> OrderRows(IEnumerable<KeyValuePair<string, int>> rows, string target)
        {
            var ordered = rows == null
                ? new List<KeyValuePair<string, int>>()
                : new List<KeyValuePair<string, int>>(rows);

            ordered.Sort((a, b) =>
            {
                bool aTarget = string.Equals(a.Key, target, StringComparison.Ordinal);
                bool bTarget = string.Equals(b.Key, target, StringComparison.Ordinal);
                if (aTarget != bTarget) return aTarget ? -1 : 1;

                int byTime = a.Value.CompareTo(b.Value);
                return byTime != 0 ? byTime : string.CompareOrdinal(a.Key, b.Key);
            });

            var names = new List<string>(ordered.Count);
            foreach (var row in ordered) names.Add(row.Key);
            return names;
        }

        /// <summary>Длительность: до часа — минуты, дальше «1ч30» без нулевого остатка.</summary>
        public static string MinutesLabel(int minutes, Func<string, object, string> translate)
        {
            if (translate == null) throw new ArgumentNullException(nameof(translate));
            if (minutes < 60) return translate("settings.notifications.minutes", new { minutes });

            int hours = minutes / 60;
            int rest = minutes % 60;
            return rest == 0
                ? translate("main.now.hours", new { hours })
                : translate("main.now.hoursMinutes", new { hours, minutes = rest });
        }
    }
}
