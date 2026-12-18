using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class RouteTimeFilterTests
    {
        private static Dictionary<string, HashSet<TilePoint>> Segments(params string[] locations)
        {
            var map = new Dictionary<string, HashSet<TilePoint>>();
            foreach (string location in locations)
                map[location] = new HashSet<TilePoint> { new TilePoint(1, 1) };
            return map;
        }

        [Fact]
        public void Collect_ReusesBuffer_WithoutLeakingPreviousLocations()
        {
            var buffer = new Dictionary<string, HashSet<TilePoint>>();
            var first = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
            {
                [900] = Segments("Town")
            };

            Assert.True(RouteTimeFilter.Collect(first, 1000, buffer, out int lastTime));
            Assert.Equal(900, lastTime);
            Assert.Equal("Town", Assert.Single(buffer.Keys));

            // У второго NPC запись без тайлов: локация первого не должна остаться в буфере.
            var second = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
            {
                [950] = null
            };

            Assert.False(RouteTimeFilter.Collect(second, 1000, buffer, out _));
            Assert.Empty(buffer);
        }

        [Fact]
        public void Collect_SkipsFutureEntries_AndUnionsPastLocations()
        {
            var buffer = new Dictionary<string, HashSet<TilePoint>>();
            var path = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
            {
                [800] = Segments("Town"),
                [900] = Segments("Beach"),
                [1000] = Segments("Farm")
            };

            Assert.True(RouteTimeFilter.Collect(path, 900, buffer, out int lastTime));
            Assert.Equal(900, lastTime);
            Assert.Equal(2, buffer.Count);
            Assert.DoesNotContain("Farm", buffer.Keys);
        }

        [Fact]
        public void Collect_AfterMidnightEntryCountsAsPastOfNextDay()
        {
            var buffer = new Dictionary<string, HashSet<TilePoint>>();
            var path = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
            {
                [2200] = Segments("Town"),
                [100] = Segments("Beach")
            };

            Assert.True(RouteTimeFilter.Collect(path, 2500, buffer, out int lastTime));
            Assert.Equal(100, lastTime);
            Assert.Equal(2, buffer.Count);
        }

        [Fact]
        public void LastKeyUpTo_ComparesAfterMidnightKeysByClock()
        {
            var keys = new List<int> { 900, 1200, 2200, 100 };

            // 01:00 идёт после 22:00, а не раньше: фильтр 15:00 не должен брать ночной ключ.
            Assert.Equal(1200, RouteTimeFilter.LastKeyUpTo(keys, 1500));
            Assert.Equal(2200, RouteTimeFilter.LastKeyUpTo(keys, 2300));
            Assert.Equal(100, RouteTimeFilter.LastKeyUpTo(keys, 100));
        }

        // Запись после полуночи (01:00) — позже фильтра 12:00, а не раньше по числу часов.
        [Fact]
        public void IsAfterFilter_ComparesByClock()
        {
            Assert.False(RouteTimeFilter.IsAfterFilter(1100, 1200));
            Assert.True(RouteTimeFilter.IsAfterFilter(1300, 1200));
            Assert.True(RouteTimeFilter.IsAfterFilter(100, 1200));
            Assert.True(RouteTimeFilter.IsAfterFilter(2500, 2400));
            Assert.False(RouteTimeFilter.IsAfterFilter(2300, 2400));
        }

        [Fact]
        public void IsAfterFilter_NoFilter_KeepsEverything()
        {
            Assert.False(RouteTimeFilter.IsAfterFilter(100, -1));
            Assert.False(RouteTimeFilter.IsAfterFilter(2500, -1));
        }

        [Fact]
        public void LastKeyUpTo_EmptyOrNull_ReturnsMinusOne()
        {
            Assert.Equal(-1, RouteTimeFilter.LastKeyUpTo(null, 900));
            Assert.Equal(-1, RouteTimeFilter.LastKeyUpTo(new List<int>(), 900));
            Assert.Equal(-1, RouteTimeFilter.LastKeyUpTo(new List<int> { 900 }, 800));
        }

        [Fact]
        public void Collect_NullInputs_ReturnFalse()
        {
            Assert.False(RouteTimeFilter.Collect(null, 900,
                new Dictionary<string, HashSet<TilePoint>>(), out _));
            Assert.False(RouteTimeFilter.Collect(
                new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>(), 900, null, out _));
        }
    }
}
