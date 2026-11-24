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

            int now = ScheduleTime.ToMinutes(currentTime);
            var times = new List<int>(timedPath.Keys);
            times.Sort();

            // Сначала проверяем, не находится ли NPC в этой локации уже сейчас.
            int active = -1;
            for (int i = 0; i < times.Count && times[i] <= currentTime; i++)
                if (ContainsLocation(timedPath[times[i]], currentLocation))
                    active = i;

            if (active >= 0)
            {
                int until = currentTime;
                string direction = null;

                for (int i = active + 1; i < times.Count; i++)
                {
                    if (ContainsLocation(timedPath[times[i]], currentLocation)) continue;

                    until = times[i];
                    direction = FindDifferentLocation(timedPath[times[i]], currentLocation);
                    break;
                }

                // NPC остаётся здесь до конца дня: показываем последнюю известную точку.
                if (until == currentTime && times.Count > active + 1)
                    until = times[times.Count - 1];

                // until — слот после active, то есть всегда позже currentTime, поэтому разница неотрицательна.
                int left = ScheduleTime.ToMinutes(until) - now;
                notice = new MeetingNotice(npcName, hereNow: true, until, direction, left);
                return true;
            }

            // NPC ещё не пришёл: берём первый будущий слот с этой локацией.
            for (int i = 0; i < times.Count; i++)
            {
                if (times[i] <= currentTime || !ContainsLocation(timedPath[times[i]], currentLocation))
                    continue;

                string direction = null;
                for (int next = i + 1; next < times.Count; next++)
                {
                    if (ContainsLocation(timedPath[times[next]], currentLocation)) continue;
                    direction = FindDifferentLocation(timedPath[times[next]], currentLocation);
                    break;
                }

                // Условие выше оставляет только times[i] > currentTime, так что разница тоже неотрицательна.
                int minutes = ScheduleTime.ToMinutes(times[i]) - now;
                notice = new MeetingNotice(npcName, hereNow: false, times[i], direction, minutes);
                return true;
            }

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

            foreach (var kvp in timedPath)
            {
                if (kvp.Value == null || kvp.Value.Count == 0) continue;

                string location = FindDifferentLocation(kvp.Value, currentLocation);
                if (string.IsNullOrEmpty(location)) continue;

                int left = ScheduleTime.MinutesUntil(currentTime, kvp.Key);
                if (left <= 0 || left > maxMinutes || left >= bestLeft) continue;

                bestLeft = left;
                bestTime = kvp.Key;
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
            Dictionary<string, HashSet<TilePoint>> segments, string location) =>
            segments != null && segments.Keys.Any(key => string.Equals(
                key?.Trim(), location?.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
