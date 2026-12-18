using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Проверяет десятиминутный ключ кеша строк и точный остаток до события.</summary>
    public class MainRowClockTests
    {
        private static MainPresenceRow Row(string name, int leaveTime, int? minutes = 30) =>
            new MainPresenceRow(name, minutes, leaveTime, "Town", MainRowKind.Leaves);

        [Theory]
        [InlineData(1210, 730)]
        [InlineData(1217, 730)]
        [InlineData(1209, 720)]
        [InlineData(600, 360)]
        [InlineData(610, 370)]
        public void StepKey_RoundsDownToTenMinutes(int time, int expected) =>
            Assert.Equal(expected, MainRowClock.StepKey(time));

        [Fact]
        public void StepKey_KeepsAfterMidnightOnOneClock()
        {
            // 00:57 и 01:02 — соседние шаги, полночь не уводит их в начало суток.
            Assert.Equal(1490, MainRowClock.StepKey(57));
            Assert.Equal(1500, MainRowClock.StepKey(102));
            Assert.Equal(1440, MainRowClock.StepKey(2400));
            // Полночь как 0 и как 2400 — один и тот же шаг.
            Assert.Equal(MainRowClock.StepKey(0), MainRowClock.StepKey(2400));
        }

        [Fact]
        public void StepKey_IsStableInsideAStep()
        {
            // Внутри десяти минут ключ не меняется: кеш не пересобирается на каждой минуте.
            int key = MainRowClock.StepKey(1210);
            Assert.Equal(key, MainRowClock.StepKey(1211));
            Assert.Equal(key, MainRowClock.StepKey(1219));
            Assert.NotEqual(key, MainRowClock.StepKey(1220));
        }

        [Fact]
        public void HasPastStop_OnlyAfterTheStopTime()
        {
            var rows = new List<MainPresenceRow> { Row("Abigail", 1210) };

            Assert.False(MainRowClock.HasPastStop(rows, 1200));
            Assert.False(MainRowClock.HasPastStop(rows, 1210));
            Assert.True(MainRowClock.HasPastStop(rows, 1211));
        }

        [Fact]
        public void HasPastStop_HandlesEmptyNullAndMidnightRows()
        {
            Assert.False(MainRowClock.HasPastStop(null, 1210));
            Assert.False(MainRowClock.HasPastStop(new List<MainPresenceRow>(), 1210));

            var rows = new List<MainPresenceRow> { Row("Abigail", 2500) };
            Assert.False(MainRowClock.HasPastStop(rows, 2450));
            Assert.True(MainRowClock.HasPastStop(rows, 2501));

            // Строка без времени события кеш не снимает.
            var silent = new List<MainPresenceRow> { Row("Abigail", 0, minutes: null) };
            Assert.False(MainRowClock.HasPastStop(silent, 2300));
        }

        [Theory]
        [InlineData(1300, 50, 1210, 50)]
        [InlineData(1300, 50, 1219, 41)]
        [InlineData(2500, 10, 2450, 10)]
        [InlineData(100, 60, 2350, 70)]
        [InlineData(1300, 50, 1300, 0)]
        public void Countdown_CountsFromTheExactTime(
            int leaveTime, int minutesAtBuild, int now, int expected)
        {
            Assert.Equal(expected, MainRowClock.Countdown(leaveTime, minutesAtBuild, now));
        }

        [Fact]
        public void Countdown_DropsTheTimeWhenTheStopHasPassed()
        {
            Assert.Null(MainRowClock.Countdown(1300, 50, 1301));
        }

        [Fact]
        public void Countdown_KeepsRowsWithoutATime()
        {
            Assert.Null(MainRowClock.Countdown(0, null, 1210));
            Assert.Equal(12, MainRowClock.Countdown(0, 12, 1210));
        }

        [Fact]
        public void WithCountdown_RefreshesOnlyRowsWithAStop()
        {
            MainPresenceRow refreshed = MainRowClock.WithCountdown(Row("Abigail", 1300, 50), 1219);
            Assert.Equal(41, refreshed.MinutesLeft);
            Assert.Equal(1300, refreshed.LeaveTime);
            Assert.Equal(MainRowKind.Leaves, refreshed.Kind);
            Assert.Equal("Town", refreshed.Destination);

            MainPresenceRow silent = Row("Abigail", 0, minutes: null);
            Assert.Equal(silent, MainRowClock.WithCountdown(silent, 1219));
        }
    }
}
