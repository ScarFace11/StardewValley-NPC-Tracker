using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Ближайший переход NPC в другую локацию и оставшееся до него игровое время.</summary>
    public readonly struct DepartureNotice
    {
        public DepartureNotice(string npcName, int time, string location, int minutesLeft)
        {
            NpcName = npcName;
            Time = time;
            Location = location;
            MinutesLeft = minutesLeft;
        }

        public string NpcName { get; }
        public int Time { get; }
        public string Location { get; }
        public int MinutesLeft { get; }
    }

    /// <summary>Ближайшее пребывание NPC в локации игрока и направление после него.</summary>
    public readonly struct MeetingNotice
    {
        public MeetingNotice(string npcName, bool hereNow, int time, string direction,
            int minutesLeft)
        {
            NpcName = npcName;
            HereNow = hereNow;
            Time = time;
            Direction = direction;
            MinutesLeft = minutesLeft;
        }

        public string NpcName { get; }
        public bool HereNow { get; }
        public int Time { get; }
        public string Direction { get; }
        public int MinutesLeft { get; }
    }

    /// <summary>Ищет ближайший уход NPC из текущей локации по уже построенному TimedDayPaths.</summary>
    public static class DepartureAlert
    {
        /// <summary>Ищет текущее или будущее пребывание NPC в локации игрока по TimedDayPaths.</summary>
        public static bool TryGetMeeting(NpcPathStore store, string npcName,
            string currentLocation, int currentTime, out MeetingNotice notice)
        {
            notice = default;
            if (store == null || string.IsNullOrEmpty(npcName)
                || string.IsNullOrEmpty(currentLocation)
                || !store.TimedDayPaths.TryGetValue(npcName, out var timedPath)
                || timedPath == null || timedPath.Count == 0)
                return false;

            var times = new List<int>(timedPath.Keys);
            times.Sort(ScheduleClock.Compare);

            // Сначала проверяем, не находится ли NPC в этой локации уже сейчас: слот заканчивается здесь.
            int active = -1;
            for (int i = 0; i < times.Count
                && !ScheduleClock.IsFuture(times[i], currentTime); i++)
            {
                string destination = ArrivalLocation(store, npcName, times[i], timedPath[times[i]]);
                if (string.IsNullOrEmpty(destination)) continue;
                active = SameLocation(destination, currentLocation) ? i : -1;
            }

            if (active >= 0)
            {
                int until;
                string direction;
                if (!TryFindNextChange(store, npcName, timedPath, times, active + 1, currentLocation,
                        out until, out direction))
                {
                    // NPC остаётся здесь до конца дня: последняя известная точка, а если она прошла — сейчас.
                    until = times.Count > active + 1 ? times[times.Count - 1] : currentTime;
                    direction = null;
                }

                int left = ScheduleTime.MinutesUntil(currentTime, until);
                notice = new MeetingNotice(npcName, hereNow: true, until, direction, left);
                return true;
            }

            // NPC ещё не пришёл: берём первый будущий слот, который заканчивается в этой локации.
            for (int i = 0; i < times.Count; i++)
            {
                if (!ScheduleClock.IsFuture(times[i], currentTime)) continue;

                string arrival = ArrivalLocation(store, npcName, times[i], timedPath[times[i]]);
                if (!SameLocation(arrival, currentLocation)) continue;

                TryFindNextChange(store, npcName, timedPath, times, i + 1, currentLocation,
                    out _, out string direction);
                int minutes = ScheduleTime.MinutesUntil(currentTime, times[i]);
                notice = new MeetingNotice(npcName, hereNow: false, times[i], direction, minutes);
                return true;
            }

            return false;
        }

        // Первый слот после start, который заканчивается не в currentLocation: время и конечная точка.
        private static bool TryFindNextChange(
            NpcPathStore store, string npcName,
            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timedPath, List<int> times,
            int start, string currentLocation, out int time, out string direction)
        {
            for (int i = start; i < times.Count; i++)
            {
                string destination = ArrivalLocation(store, npcName, times[i], timedPath[times[i]]);
                if (string.IsNullOrEmpty(destination)
                    || SameLocation(destination, currentLocation))
                    continue;

                time = times[i];
                direction = destination;
                return true;
            }

            time = -1;
            direction = null;
            return false;
        }

        /// <summary>Ищет переход, до которого осталось не больше maxMinutes игровых минут.</summary>
        public static bool TryGet(NpcPathStore store, string npcName, string currentLocation,
            int currentTime, int maxMinutes, out DepartureNotice notice)
        {
            notice = default;
            if (store == null || string.IsNullOrEmpty(npcName)
                || !store.TimedDayPaths.TryGetValue(npcName, out var timedPath)
                || timedPath == null)
                return false;

            int bestLeft = int.MaxValue;
            int bestTime = 0;
            string bestLocation = null;

            // Сортировка даёт один и тот же ответ при равном остатке: иначе выбор зависел от порядка словаря.
            var times = new List<int>(timedPath.Keys);
            times.Sort(ScheduleClock.Compare);

            foreach (int time in times)
            {
                var segments = timedPath[time];
                if (segments == null || segments.Count == 0) continue;

                string location = TransitionDestination(
                    ArrivalLocation(store, npcName, time, segments), currentLocation);
                if (string.IsNullOrEmpty(location)) continue;

                int left = ScheduleTime.MinutesUntil(currentTime, time);
                if (left <= 0 || left > maxMinutes || left >= bestLeft) continue;

                bestLeft = left;
                bestTime = time;
                bestLocation = location;
            }

            if (bestLocation == null) return false;

            notice = new DepartureNotice(npcName, bestTime, bestLocation, bestLeft);
            return true;
        }

        /// <summary>Ближайший уход, перешагнутый прыжком вперёд: время строго после from и не позже to (минуты расписания).</summary>
        public static bool TryGetPassed(NpcPathStore store, string npcName, int fromMinutes,
            int toMinutes, out DepartureNotice notice)
        {
            notice = default;
            if (store == null || string.IsNullOrEmpty(npcName) || toMinutes <= fromMinutes
                || !store.TimedDayPaths.TryGetValue(npcName, out var timedPath)
                || timedPath == null || timedPath.Count == 0)
                return false;

            var times = new List<int>(timedPath.Keys);
            times.Sort(ScheduleClock.Compare);

            string previous = null;
            int bestTime = 0;
            int bestMinutes = int.MaxValue;
            string bestLocation = null;

            foreach (int time in times)
            {
                var segments = timedPath[time];
                if (segments == null || segments.Count == 0) continue;

                string destination = ArrivalLocation(store, npcName, time, segments);
                if (string.IsNullOrEmpty(destination)) continue;

                // Первый слот — старт дня, а не уход: переход виден по равным локациям шага.
                string origin = previous ?? FirstSegmentLocation(segments);
                if (!SameLocation(origin, destination))
                {
                    int minutes = ScheduleClock.Normalize(time);
                    if (minutes > fromMinutes && minutes <= toMinutes && minutes < bestMinutes)
                    {
                        bestMinutes = minutes;
                        bestTime = time;
                        bestLocation = destination;
                    }
                }

                previous = destination;
            }

            if (bestLocation == null) return false;

            notice = new DepartureNotice(npcName, bestTime, bestLocation, toMinutes - bestMinutes);
            return true;
        }

        /// <summary>Самый ранний перешагнутый уход среди названных NPC; дальние не нужны, чтобы не спамить.</summary>
        public static bool TryGetNearestPassed(NpcPathStore store, IReadOnlyList<string> names,
            int fromMinutes, int toMinutes, out DepartureNotice notice)
        {
            notice = default;
            if (store == null || names == null || toMinutes <= fromMinutes) return false;

            bool found = false;
            int bestMinutes = int.MaxValue;

            for (int i = 0; i < names.Count; i++)
            {
                if (!TryGetPassed(store, names[i], fromMinutes, toMinutes, out var candidate))
                    continue;

                int minutes = ScheduleClock.Normalize(candidate.Time);
                // Равные мгновения решает локация: иначе порядок избранного менял бы сообщение.
                if (found && (minutes > bestMinutes || (minutes == bestMinutes
                    && string.CompareOrdinal(candidate.Location, notice.Location) >= 0)))
                    continue;

                found = true;
                bestMinutes = minutes;
                notice = candidate;
            }

            return found;
        }

        /// <summary>Цель перехода — последний сегмент маршрута; маршрут с возвратом в currentLocation цели не имеет.</summary>
        private static string TransitionDestination(string destination, string currentLocation)
        {
            if (string.IsNullOrEmpty(destination)) return null;
            if (SameLocation(destination, currentLocation)) return null;
            return destination;
        }

        /// <summary>Куда NPC приходит шагом: записанный конец прохода, иначе последний ключ сегментов.</summary>
        private static string ArrivalLocation(NpcPathStore store, string npcName, int time,
            Dictionary<string, HashSet<TilePoint>> segments)
        {
            if (store != null
                && store.TimedDayDestinations.TryGetValue(npcName, out var byTime)
                && byTime != null
                && byTime.TryGetValue(time, out string end)
                && HasSegment(segments, end))
                return end;

            return LastSegmentLocation(segments);
        }

        // Чужой или устаревший конец шага не даёт ложную цель: локация обязана быть в сегментах шага.
        private static bool HasSegment(
            IReadOnlyDictionary<string, HashSet<TilePoint>> segments, string location)
        {
            if (segments == null || string.IsNullOrEmpty(location)) return false;

            foreach (string name in segments.Keys)
            {
                if (SameLocation(name, location)) return true;
            }
            return false;
        }

        /// <summary>Локация первого сегмента шага — откуда NPC вышел этим слотом.</summary>
        private static string FirstSegmentLocation(
            IReadOnlyDictionary<string, HashSet<TilePoint>> segments)
        {
            if (segments == null) return null;

            foreach (string location in segments.Keys)
            {
                if (!string.IsNullOrEmpty(location)) return location;
            }

            return null;
        }

        /// <summary>Локация последнего сегмента маршрута — куда NPC приходит этим слотом.</summary>
        private static string LastSegmentLocation(
            IReadOnlyDictionary<string, HashSet<TilePoint>> segments)
        {
            if (segments == null) return null;

            string last = null;
            foreach (string location in segments.Keys)
            {
                if (!string.IsNullOrEmpty(location))
                    last = location;
            }

            return last;
        }

        private static bool SameLocation(string left, string right) =>
            !string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right)
            && string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
