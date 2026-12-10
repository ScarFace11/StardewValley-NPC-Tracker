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
        public void Collect_NullInputs_ReturnFalse()
        {
            Assert.False(RouteTimeFilter.Collect(null, 900,
                new Dictionary<string, HashSet<TilePoint>>(), out _));
            Assert.False(RouteTimeFilter.Collect(
                new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>(), 900, null, out _));
        }
    }
}
