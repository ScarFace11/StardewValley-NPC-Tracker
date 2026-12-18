using System;
using System.Collections.Generic;
using NpcTrackerMod.Core;
using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Сквозной путь строк «Главного»: тот же MainRowSource, к которому ходит отрисовка меню.</summary>
    public class MainRowSourceTests
    {
        private int _clock = 1210;
        private int _day = 12;
        private int _revision = 7;
        private int _version = 3;

        // Собирается так же, как в меню: источники времени и данных — делегаты, строки строит делегат.
        private MainRowSource Source(Func<int, List<MainPresenceRow>> buildAll,
            Func<string, int, List<MainPresenceRow>> buildLocation = null) =>
            new MainRowSource(() => _clock, () => _day, () => _revision, () => _version,
                buildAll, buildLocation);

        private static List<MainPresenceRow> One(string name, int leaveTime, int now) =>
            new List<MainPresenceRow>
            {
                new MainPresenceRow(name, ScheduleTime.MinutesUntil(now, leaveTime),
                    leaveTime, "Town", MainRowKind.Leaves)
            };

        [Fact]
        public void MainAllRows_InsideOneStep_CountsMinutesAndBuildsOnce()
        {
            var source = Source(now => One("Abigail", 1300, now));

            var at1210 = source.MainAllRows();
            Assert.Equal(50, at1210[0].MinutesLeft);
            Assert.Equal(1, source.AllBuildCount);

            _clock = 1217;
            var at1217 = source.MainAllRows();
            Assert.Equal(43, at1217[0].MinutesLeft);
            // Тот же список: шаг не пересобирался, обновился только остаток.
            Assert.Same(at1210, at1217);
            Assert.Equal(1, source.AllBuildCount);

            _clock = 1219;
            var at1219 = source.MainAllRows();
            Assert.Equal(41, at1219[0].MinutesLeft);
            Assert.Same(at1210, at1219);
            Assert.Equal(1, source.AllBuildCount);
        }

        [Fact]
        public void MainAllRows_AtTheNextStep_RebuildsTheRows()
        {
            var source = Source(now => One("Abigail", 1300, now));

            _clock = 1219;
            var at1219 = source.MainAllRows();
            _clock = 1220;
            var at1220 = source.MainAllRows();

            Assert.Equal(41, at1219[0].MinutesLeft);
            Assert.NotSame(at1219, at1220);
            Assert.Equal(2, source.AllBuildCount);
            Assert.Equal(40, at1220[0].MinutesLeft);
        }

        [Fact]
        public void MainAllRows_PastStopInsideStep_RebuildsWithoutThePassedRow()
        {
            var source = Source(now => One("Abigail", now <= 1215 ? 1215 : 1400, now));

            _clock = 1210;
            var at1210 = source.MainAllRows();
            Assert.Equal(5, at1210[0].MinutesLeft);
            Assert.Equal(1, source.AllBuildCount);

            _clock = 1214;
            var at1214 = source.MainAllRows();
            Assert.Equal(1, at1214[0].MinutesLeft);
            Assert.Equal(1, source.AllBuildCount);

            // 12:15 уже прошло: строка не висит с прошедшим временем.
            _clock = 1216;
            var at1216 = source.MainAllRows();
            Assert.Equal(2, source.AllBuildCount);
            Assert.NotSame(at1214, at1216);
            Assert.Equal(1400, at1216[0].LeaveTime);
            Assert.Equal(104, at1216[0].MinutesLeft);
        }

        [Fact]
        public void MainAllRows_AcrossMidnight_CountsMinutesNotADay()
        {
            _clock = 2350;
            var source = Source(now => One("Abigail", 2400, now));

            var at2350 = source.MainAllRows();
            Assert.Equal(10, at2350[0].MinutesLeft);

            _clock = 2359;
            var at2359 = source.MainAllRows();
            Assert.Equal(1, at2359[0].MinutesLeft);
            Assert.Equal(1, source.AllBuildCount);
        }

        [Fact]
        public void MainAllRows_StopAfterMidnightWrittenAsOneOClock_CountsAnHour()
        {
            _clock = 2350;
            var source = Source(now => One("Abigail", 100, now));

            var at2350 = source.MainAllRows();
            Assert.Equal(70, at2350[0].MinutesLeft);
            Assert.InRange(at2350[0].MinutesLeft.Value, 0, 120);

            _clock = 2359;
            var at2359 = source.MainAllRows();
            Assert.Equal(61, at2359[0].MinutesLeft);
            Assert.Equal(1, source.AllBuildCount);
        }

        [Fact]
        public void MainLocationRows_RefreshInsideStep_KeepsCompositionAndList()
        {
            var source = Source(now => One("Abigail", 1300, now),
                (location, now) => One("Pierre", 1300, now));

            var at1210 = source.MainLocationRows("Town");
            Assert.Equal("Pierre", at1210[0].NpcName);
            Assert.Equal(50, at1210[0].MinutesLeft);
            Assert.Equal(1, source.LocationBuildCount);

            _clock = 1217;
            var at1217 = source.MainLocationRows("Town");
            Assert.Equal("Pierre", at1217[0].NpcName);
            Assert.Equal(43, at1217[0].MinutesLeft);
            Assert.Same(at1210, at1217);
            Assert.Equal(1, source.LocationBuildCount);

            // Кеш «все жители» отдельный: строки локации его не трогают.
            Assert.Equal(0, source.AllBuildCount);
        }

        [Fact]
        public void MainLocationRows_DifferentLocationsDoNotMix()
        {
            var source = Source(now => One("Abigail", 1300, now),
                (location, now) => One(location == "Town" ? "Pierre" : "Abigail", 1300, now));

            var town = source.MainLocationRows("Town");
            var forest = source.MainLocationRows("Forest");
            var townAgain = source.MainLocationRows("Town");

            Assert.Equal("Pierre", town[0].NpcName);
            Assert.Equal("Abigail", forest[0].NpcName);
            Assert.Equal("Pierre", townAgain[0].NpcName);
            Assert.Equal(3, source.LocationBuildCount);
        }

        [Fact]
        public void MainAllRows_NewDayOrRevision_RebuildsTheRows()
        {
            var source = Source(now => One("Abigail", 1300, now));

            source.MainAllRows();
            _day++;
            source.MainAllRows();
            _revision++;
            source.MainAllRows();
            _version++;
            source.MainAllRows();

            Assert.Equal(4, source.AllBuildCount);
        }

        [Fact]
        public void MainAllRows_WithoutABuilder_ReturnsEmptyRows()
        {
            var source = Source(null);

            var rows = source.MainAllRows();

            Assert.NotNull(rows);
            Assert.Empty(rows);
            Assert.Equal(1, source.AllBuildCount);
        }
    }
}
