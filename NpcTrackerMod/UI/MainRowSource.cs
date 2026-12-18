using System;
using System.Collections.Generic;
using NpcTrackerMod.Core;

namespace NpcTrackerMod.UI
{
    /// <summary>Строки «Главного» для отрисовки: шаг в десять минут, точный остаток и счёт пересборок.</summary>
    public sealed class MainRowSource
    {
        private readonly Func<int> _now;
        private readonly Func<int> _day;
        private readonly Func<int> _revision;
        private readonly Func<int> _version;
        private readonly Func<int, List<MainPresenceRow>> _buildAll;
        private readonly Func<string, int, List<MainPresenceRow>> _buildLocation;

        private Slot _all;
        private Slot _location;

        public MainRowSource(Func<int> now, Func<int> day, Func<int> revision, Func<int> version,
            Func<int, List<MainPresenceRow>> buildAll,
            Func<string, int, List<MainPresenceRow>> buildLocation)
        {
            _now = now;
            _day = day;
            _revision = revision;
            _version = version;
            _buildAll = buildAll;
            _buildLocation = buildLocation;
        }

        /// <summary>Сколько раз строки MainAllRows строились заново.</summary>
        public int AllBuildCount => _all?.BuildCount ?? 0;

        /// <summary>Сколько раз строки «По локации» строились заново.</summary>
        public int LocationBuildCount => _location?.BuildCount ?? 0;

        /// <summary>Строки всех жителей: внутри шага обновляется только остаток до события.</summary>
        public List<MainPresenceRow> MainAllRows() =>
            Get(ref _all, null, now => _buildAll?.Invoke(now));

        /// <summary>Строки выбранной локации: тот же шаг, но своя область, счётчик и список.</summary>
        public List<MainPresenceRow> MainLocationRows(string location) =>
            Get(ref _location, location, now => _buildLocation?.Invoke(location, now));

        private List<MainPresenceRow> Get(ref Slot slot, string scope,
            Func<int, List<MainPresenceRow>> build)
        {
            int now = _now();
            int day = _day();
            int revision = _revision();
            int version = _version();

            if (slot != null && slot.Matches(day, revision, version, now, scope))
            {
                if (slot.Minute == now) return slot.Rows;

                // Внутри шага меняется только остаток; прошедшее событие снимает шаг.
                slot.Minute = now;
                if (slot.Refresh(now)) return slot.Rows;
            }

            slot = new Slot
            {
                Rows = build(now) ?? new List<MainPresenceRow>(),
                Scope = scope,
                Day = day,
                Revision = revision,
                Version = version,
                Step = MainRowClock.StepKey(now),
                Minute = now,
                BuildCount = (slot?.BuildCount ?? 0) + 1,
            };
            return slot.Rows;
        }

        /// <summary>Один набор строк: ключ шага, точная минута последнего пересчёта и счёт пересборок.</summary>
        private sealed class Slot
        {
            public List<MainPresenceRow> Rows;
            public string Scope;
            public int Day;
            public int Revision;
            public int Version;
            public int Step;
            public int Minute;
            public int BuildCount;

            public bool Matches(int day, int revision, int version, int now, string scope) =>
                Day == day && Revision == revision && Version == version
                && Step == MainRowClock.StepKey(now)
                && string.Equals(Scope, scope, StringComparison.Ordinal);

            /// <summary>false — в наборе есть прошедшее событие, нужна пересборка.</summary>
            public bool Refresh(int now)
            {
                if (MainRowClock.HasPastStop(Rows, now)) return false;

                for (int i = 0; i < Rows.Count; i++)
                    Rows[i] = MainRowClock.WithCountdown(Rows[i], now);
                return true;
            }
        }
    }
}
