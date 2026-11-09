using System;

namespace NpcTrackerMod.Core
{
    /// <summary>Что делает NPC относительно следующей записи расписания.</summary>
    public enum NextStopKind
    {
        /// <summary>Следующей записи с локацией нет.</summary>
        None,

        /// <summary>Остаётся в той же локации до указанного времени.</summary>
        Stay,

        /// <summary>Уходит в другую локацию.</summary>
        Move
    }

    /// <summary>Сравнение текущей и следующей локации без привязки к UI.</summary>
    public static class NextStopStatus
    {
        /// <summary>Классифицирует переход; пробелы и регистр не считаются различием.</summary>
        public static NextStopKind Classify(string currentLocation, string nextLocation)
        {
            if (string.IsNullOrWhiteSpace(nextLocation))
                return NextStopKind.None;

            if (string.IsNullOrWhiteSpace(currentLocation))
                return NextStopKind.Move;

            return string.Equals(currentLocation.Trim(), nextLocation.Trim(),
                StringComparison.OrdinalIgnoreCase)
                ? NextStopKind.Stay
                : NextStopKind.Move;
        }
    }
}
