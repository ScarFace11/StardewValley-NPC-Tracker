using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Отсчёт времени между проверками алертов: даёт окно для перешагнутых уходов.</summary>
    public sealed class AlertClock
    {
        private int _day;
        private int _minutes;
        private bool _valid;

        /// <summary>Забывает прошлую проверку: новый день или загрузка сохранения начинают отсчёт заново.</summary>
        public void Reset() => _valid = false;

        /// <summary>true — время шло вперёд внутри суток; from/to — минуты прошлой и текущей проверки.</summary>
        public bool Advance(int day, int gameTime, out int fromMinutes, out int toMinutes)
        {
            fromMinutes = _minutes;
            toMinutes = ScheduleClock.Normalize(gameTime);

            bool forward = _valid && day == _day && toMinutes > fromMinutes;

            _day = day;
            _minutes = toMinutes;
            _valid = true;

            return forward;
        }
    }

    /// <summary>Уже показанные уведомления: один переход — одно сообщение.</summary>
    public sealed class AlertHistory
    {
        private readonly HashSet<string> _keys = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>true — ключ новый; тот же ключ второй раз возвращает false.</summary>
        public bool TryMark(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;

            return _keys.Add(key);
        }

        public void Clear() => _keys.Clear();
    }
}
