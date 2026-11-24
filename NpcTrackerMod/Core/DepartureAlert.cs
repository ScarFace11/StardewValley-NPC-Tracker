using System;
using System.Collections.Generic;
using System.Linq;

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
            times.Sort();

            // Сначала проверяем, не находится ли NPC в этой локации уже сейчас.
            int active = -1;
            for (int i = 0; i < times.Count && times[i] <= currentTime; i++)
                if (ContainsLocation(timedPath[times[i]], currentLocation))
                    active = i;

            if (active >= 0)
            {
                int until;
                string direction;
                if (!TryFindNextChange(timedPath, times, active + 1, currentLocation,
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

            // NPC ещё не пришёл: берём первый будущий слот с этой локацией.
            for (int i = 0; i < times.Count; i++)
            {
                if (times[i] <= currentTime || !ContainsLocation(timedPath[times[i]], currentLocation))
                    continue;

                TryFindNextChange(timedPath, times, i + 1, currentLocation,
                    out _, out string direction);
                int minutes = ScheduleTime.MinutesUntil(currentTime, times[i]);
                notice = new MeetingNotice(npcName, hereNow: false, times[i], direction, minutes);
                return true;
            }

            return false;
        }

        // Первый слот после start, где NPC уже не в currentLocation: время и следующая локация.
        private static bool TryFindNextChange(
            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timedPath, List<int> times,
            int start, string currentLocation, out int time, out string direction)
        {
            for (int i = start; i < times.Count; i++)
            {
                if (ContainsLocation(timedPath[times[i]], currentLocation)) continue;

                time = times[i];
                direction = FindDifferentLocation(timedPath[times[i]], currentLocation);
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
            times.Sort();

            foreach (int time in times)
            {
                var segments = timedPath[time];
                if (segments == null || segments.Count == 0) continue;

                string location = FindDifferentLocation(segments, currentLocation);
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

        /// <summary>Первая локация слота, отличная от текущей.</summary>
        private static string FindDifferentLocation(
            IReadOnlyDictionary<string, HashSet<TilePoint>> segments, string currentLocation)
        {
            foreach (string location in segments.Keys)
            {
                if (string.IsNullOrEmpty(location)) continue;
                if (!string.IsNullOrEmpty(currentLocation)
                    && string.Equals(location.Trim(), currentLocation.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                    continue;

                return location;
            }

            return null;
        }

        private static bool ContainsLocation(
            IReadOnlyDictionary<string, HashSet<TilePoint>> segments, string location) =>
            segments != null && segments.Keys.Any(key => string.Equals(
                key?.Trim(), location?.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
