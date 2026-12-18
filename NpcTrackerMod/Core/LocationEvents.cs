using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Событие локации: житель уже здесь, придёт или уйдёт.</summary>
    public enum LocationEventKind
    {
        Here,
        Arrive,
        Leave
    }

    /// <summary>Событие одной локации: тип, время и откуда/куда идёт житель.</summary>
    public readonly struct LocationEvent
    {
        public LocationEvent(string npcName, LocationEventKind kind, int time,
            string from, string to, int? minutesLeft)
        {
            NpcName = npcName;
            Kind = kind;
            Time = time;
            From = from;
            To = to;
            MinutesLeft = minutesLeft;
        }

        public string NpcName { get; }
        public LocationEventKind Kind { get; }
        public int Time { get; }
        public string From { get; }
        public string To { get; }
        public int? MinutesLeft { get; }
    }

    /// <summary>Строит события локации из отрезков расписания без XNA и StardewValley.</summary>
    public static class LocationEventBuilder
    {
        /// <summary>Текущие посетители и будущие приходы/уходы; сначала «здесь», затем по времени.</summary>
        /// <param name="presentNow">Жители, физически стоящие в локации: их видно даже без расписания.</param>
        public static List<LocationEvent> Build(string location, int now,
            IEnumerable<(string Npc, IReadOnlyList<ScheduleSpan> Spans)> npcs,
            IEnumerable<string> presentNow = null)
        {
            var events = new List<LocationEvent>();
            if (string.IsNullOrWhiteSpace(location) || npcs == null) return events;

            var present = new HashSet<string>(StringComparer.Ordinal);
            if (presentNow != null)
                foreach (string name in presentNow)
                    if (!string.IsNullOrEmpty(name)) present.Add(name);

            var seenNpcs = new HashSet<string>(StringComparer.Ordinal);
            var seenEvents = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (npc, spans) in npcs)
            {
                if (string.IsNullOrEmpty(npc) || !seenNpcs.Add(npc)) continue;

                bool hasSpans = spans != null && spans.Count > 0;
                // Последняя запись дня не заканчивается, а физическое присутствие важнее прогноза.
                bool here = present.Contains(npc)
                    || (hasSpans && ScheduleSpanPicker.TryGetStay(spans, now, out string current,
                        out _, out _) && SameLocation(current, location));
                if (here)
                    Add(events, seenEvents, new LocationEvent(npc, LocationEventKind.Here, now,
                        location, location, 0));

                if (!hasSpans) continue;

                for (int i = 0; i < spans.Count; i++)
                {
                    var span = spans[i];
                    string previous = i > 0 ? spans[i - 1].Location : null;
                    bool inTarget = SameLocation(span.Location, location);
                    bool wasInTarget = SameLocation(previous, location);
                    // Переход внутри той же локации приходом или уходом не считается.
                    if (inTarget == wasInTarget) continue;
                    // Прошедшие и текущие переходы уже описаны строкой «здесь».
                    if (!ScheduleClock.IsFuture(span.Start, now)) continue;

                    var kind = inTarget ? LocationEventKind.Arrive : LocationEventKind.Leave;
                    string from = inTarget ? previous : location;
                    string to = inTarget ? location : span.Location;
                    int minutes = ScheduleTime.MinutesUntil(now, span.Start);
                    Add(events, seenEvents, new LocationEvent(npc, kind, span.Start, from, to, minutes));
                }
            }

            // Житель без расписания тоже виден, если он действительно здесь.
            foreach (string npc in present)
                if (seenNpcs.Add(npc))
                    Add(events, seenEvents, new LocationEvent(npc, LocationEventKind.Here, now,
                        location, location, 0));

            events.Sort(Compare);
            return events;
        }

        /// <summary>Все локации из расписаний, по алфавиту показанного имени: из них собирается список выбора.</summary>
        /// <param name="displayOf">Подпись локации для игрока; без неё сортировка идёт по внутреннему имени.</param>
        public static List<string> LocationNames(
            IEnumerable<(string Npc, IReadOnlyList<ScheduleSpan> Spans)> npcs,
            IEnumerable<string> currentLocations = null,
            Func<string, string> displayOf = null)
        {
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (npcs != null)
            {
                foreach (var (_, spans) in npcs)
                {
                    if (spans == null) continue;

                    foreach (var span in spans)
                    {
                        // Пробелы по краям срезаются: " Town " и "Town" — одна локация.
                        string name = span.Location?.Trim();
                        // Warp-комнаты — технические телепорты, в выборе локаций они не нужны.
                        if (string.IsNullOrWhiteSpace(name) || IsWarpLocation(name)
                            || !seen.Add(name)) continue;
                        names.Add(name);
                    }
                }
            }

            // Места, где жители стоят сейчас: без расписания их бы не было в списке.
            if (currentLocations != null)
            {
                foreach (string location in currentLocations)
                {
                    string name = location?.Trim();
                    if (string.IsNullOrWhiteSpace(name) || IsWarpLocation(name)
                        || !seen.Add(name)) continue;
                    names.Add(name);
                }
            }

            // Подпись считается один раз на локацию: каждый вызов displayOf читает i18n и игру.
            var labels = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string name in names)
            {
                string label = displayOf?.Invoke(name);
                labels[name] = string.IsNullOrEmpty(label) ? name : label;
            }

            // Сортировка по подписи, при равных подписях — по внутреннему имени.
            var culture = StringComparer.CurrentCultureIgnoreCase;
            names.Sort((left, right) =>
            {
                int byLabel = culture.Compare(labels[left], labels[right]);
                return byLabel != 0 ? byLabel : string.CompareOrdinal(left, right);
            });

            return names;
        }

        public static bool IsWarpLocation(string name) =>
            !string.IsNullOrEmpty(name)
            && name.IndexOf("Warp", StringComparison.OrdinalIgnoreCase) >= 0;

        private static void Add(List<LocationEvent> events, HashSet<string> seen, LocationEvent item)
        {
            string key = string.Join("|", KeyText.Format(item.NpcName), (int)item.Kind, item.Time,
                KeyText.Format(item.From), KeyText.Format(item.To));
            if (seen.Add(key)) events.Add(item);
        }

        private static int Compare(LocationEvent left, LocationEvent right)
        {
            bool leftHere = left.Kind == LocationEventKind.Here;
            bool rightHere = right.Kind == LocationEventKind.Here;
            if (leftHere != rightHere) return leftHere ? -1 : 1;

            int byMinutes = (left.MinutesLeft ?? 0).CompareTo(right.MinutesLeft ?? 0);
            if (byMinutes != 0) return byMinutes;

            int byTime = left.Time.CompareTo(right.Time);
            if (byTime != 0) return byTime;

            int byName = string.CompareOrdinal(left.NpcName, right.NpcName);
            return byName != 0 ? byName : left.Kind.CompareTo(right.Kind);
        }

        private static bool SameLocation(string left, string right) =>
            string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
