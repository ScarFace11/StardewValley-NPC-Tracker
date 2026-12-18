using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Перемотка времени вперёд через момент ухода: кто, когда и сколько раз уведомляет.</summary>
    public class DepartureJumpTests
    {
        private static void Add(NpcPathStore store, string npcName,
            params (int Time, string[] Locations)[] entries)
        {
            var timed = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>();
            foreach (var entry in entries)
            {
                var segments = new Dictionary<string, HashSet<TilePoint>>();
                foreach (string location in entry.Locations)
                    segments[location] = new HashSet<TilePoint> { new TilePoint(1, 1) };
                timed[entry.Time] = segments;
            }

            store.TimedDayPaths[npcName] = timed;
        }

        private static NpcPathStore Store(string npcName,
            params (int Time, string[] Locations)[] entries)
        {
            var store = new NpcPathStore();
            Add(store, npcName, entries);
            return store;
        }

        [Fact]
        public void TryGetPassed_ForwardJumpAcrossDeparture_ReportsIt()
        {
            var store = Store("Abigail", (900, new[] { "Farm" }), (1000, new[] { "Farm", "Town" }));

            Assert.True(DepartureAlert.TryGetPassed(store, "Abigail", 570, 630, out var notice));
            Assert.Equal(1000, notice.Time);
            Assert.Equal("Town", notice.Location);
            Assert.Equal(30, notice.MinutesLeft);
        }

        [Fact]
        public void TryGetPassed_DepartureStillAhead_IsNotReported()
        {
            var store = Store("Abigail", (1100, new[] { "Farm", "Town" }));

            Assert.False(DepartureAlert.TryGetPassed(store, "Abigail", 600, 650, out _));
        }

        [Fact]
        public void TryGetPassed_BackwardJump_ReportsNothing()
        {
            var store = Store("Abigail", (1000, new[] { "Farm", "Town" }));

            Assert.False(DepartureAlert.TryGetPassed(store, "Abigail", 700, 570, out _));
        }

        // Слот без смены локации — не уход: прыжок через него молчит.
        [Fact]
        public void TryGetPassed_StaySlotIsNotADeparture()
        {
            var store = Store("Abigail", (900, new[] { "Farm" }), (1000, new[] { "Farm" }));

            Assert.False(DepartureAlert.TryGetPassed(store, "Abigail", 570, 700, out _));
        }

        [Fact]
        public void TryGetPassed_ReportsNearestWhenJumpCrossesSeveral()
        {
            var store = Store("Abigail",
                (1000, new[] { "Farm", "Town" }),
                (1100, new[] { "Town", "Beach" }));

            Assert.True(DepartureAlert.TryGetPassed(store, "Abigail", 570, 720, out var notice));
            Assert.Equal(1000, notice.Time);
            Assert.Equal("Town", notice.Location);
        }

        // NPC вне списка (избранного) не уведомляет, даже если его уход перешагнули раньше.
        [Fact]
        public void TryGetNearestPassed_IgnoresNpcsOutsideTheList()
        {
            var store = Store("Abigail", (1000, new[] { "Farm", "Town" }));
            Add(store, "Shane", (950, new[] { "Farm", "Town" }));

            Assert.True(DepartureAlert.TryGetNearestPassed(store, new[] { "Abigail" }, 540, 720,
                out var notice));
            Assert.Equal("Abigail", notice.NpcName);
            Assert.Equal(1000, notice.Time);

            Assert.False(DepartureAlert.TryGetNearestPassed(store, new[] { "Leah" }, 540, 720, out _));
        }

        [Fact]
        public void TryGetNearestPassed_HandlesMissingInput()
        {
            var store = Store("Abigail", (1000, new[] { "Farm", "Town" }));

            Assert.False(DepartureAlert.TryGetNearestPassed(null, new[] { "Abigail" }, 540, 720, out _));
            Assert.False(DepartureAlert.TryGetNearestPassed(store, null, 540, 720, out _));
            Assert.False(DepartureAlert.TryGetNearestPassed(store, new[] { "Abigail" }, 720, 540, out _));
        }

        // Прыжки туда-обратно и повторные вперёд: на каждый переход ровно одно сообщение.
        [Fact]
        public void RepeatedJumps_NeverDuplicateAMessage()
        {
            var store = Store("Abigail",
                (1000, new[] { "Farm", "Town" }),
                (1100, new[] { "Town", "Beach" }));
            var clock = new AlertClock();
            var history = new AlertHistory();
            var shown = new List<int>();

            void Sweep(int day, int time)
            {
                if (!clock.Advance(day, time, out int from, out int to)) return;
                if (!DepartureAlert.TryGetNearestPassed(store, new[] { "Abigail" }, from, to,
                        out var notice))
                    return;
                if (!history.TryMark($"{notice.NpcName}|{notice.Time}|{notice.Location}")) return;

                shown.Add(notice.Time);
            }

            Sweep(1, 900);
            Assert.Empty(shown);

            // Прыжок сразу через два ухода: сообщаем ближайший, второй уже позади — молчит.
            Sweep(1, 1200);
            Assert.Equal(new[] { 1000 }, shown);

            Sweep(1, 1210);
            Sweep(1, 1300);
            Assert.Equal(new[] { 1000 }, shown);

            // Назад и снова вперёд через тот же участок: дубля нет.
            Sweep(1, 950);
            Sweep(1, 1200);
            Assert.Equal(new[] { 1000 }, shown);

            // Новый день начинает отсчёт заново и старые уходы не повторяет.
            Sweep(2, 700);
            Sweep(2, 1300);
            Assert.Equal(new[] { 1000 }, shown);
        }

        // Прыжок уже после ближайшего ухода сообщает следующий, а не прошедший ранее.
        [Fact]
        public void JumpAfterReportedDeparture_ReportsTheNextOne()
        {
            var store = Store("Abigail",
                (1000, new[] { "Farm", "Town" }),
                (1100, new[] { "Town", "Beach" }));
            var clock = new AlertClock();
            var history = new AlertHistory();
            var shown = new List<int>();

            void Sweep(int time)
            {
                if (!clock.Advance(1, time, out int from, out int to)) return;
                if (!DepartureAlert.TryGetNearestPassed(store, new[] { "Abigail" }, from, to,
                        out var notice))
                    return;
                if (!history.TryMark($"{notice.NpcName}|{notice.Time}|{notice.Location}")) return;

                shown.Add(notice.Time);
            }

            Sweep(1030);
            Sweep(1130);
            Assert.Equal(new[] { 1100 }, shown);
        }

        // Прыжок больше суток не вываливает уходы прошедших дней, но дальше день отслеживается снова.
        [Fact]
        public void JumpOverWholeDay_StartsTrackingAgain()
        {
            var store = Store("Abigail", (1000, new[] { "Farm", "Town" }));
            var clock = new AlertClock();
            var history = new AlertHistory();
            int messages = 0;

            bool Sweep(int day, int time)
            {
                if (!clock.Advance(day, time, out int from, out int to)) return false;
                if (!DepartureAlert.TryGetNearestPassed(store, new[] { "Abigail" }, from, to,
                        out var notice))
                    return false;
                if (!history.TryMark($"{notice.NpcName}|{notice.Time}|{notice.Location}")) return false;

                messages++;
                return true;
            }

            Assert.False(Sweep(1, 900));
            Assert.False(Sweep(3, 900));
            Assert.Equal(0, messages);

            Assert.True(Sweep(3, 1200));
            Assert.Equal(1, messages);
        }
    }
}
