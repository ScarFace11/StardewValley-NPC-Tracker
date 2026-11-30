using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class NpcTravelTimeTests
    {
        [Theory]
        [InlineData(0, 2, 0)]
        [InlineData(1, 2, 1)]
        [InlineData(13, 2, 10)]
        [InlineData(14, 2, 11)]
        [InlineData(13, 4, 5)]
        public void MinutesForTiles_UsesGameSpeedAndClock(int tiles, int speed, int expected)
        {
            Assert.Equal(expected, NpcTravelTime.MinutesForTiles(tiles, speed));
        }

        [Theory]
        [InlineData(13, 3.5, 700, 6)]
        [InlineData(13, 4, 1400, 3)]
        public void MinutesForTiles_UsesFractionalSpeedAndObservedClock(
            int tiles, double speed, double millisecondsPerGameMinute, int expected)
        {
            Assert.Equal(expected, NpcTravelTime.MinutesForTiles(
                tiles, speed, millisecondsPerGameMinute));
        }

        [Fact]
        public void Estimate_CountsActualTileMovesBeforeAndAfterWarp()
        {
            var segments = new List<KeyValuePair<string, List<TilePoint>>>
            {
                new("Farm", new List<TilePoint>
                {
                    new(10, 10), new(11, 10), new(12, 10), new(12, 11)
                }),
                new("Town", new List<TilePoint>
                {
                    new(20, 20), new(21, 20), new(22, 20),
                    new(23, 20), new(23, 21), new(23, 22)
                })
            };

            var estimate = NpcTravelTime.Estimate(900, segments);

            Assert.Equal(900, estimate.DepartureTime);
            Assert.Equal(900, estimate.Stops[0].Time);
            Assert.Equal(903, estimate.Stops[1].Time);
            Assert.Equal(0, estimate.Stops[0].Tiles);
            Assert.Equal(3, estimate.Stops[1].Tiles);
            Assert.Equal(903, estimate.DestinationTime);
            Assert.Equal(907, estimate.ArrivalTime);
        }

        [Theory]
        [InlineData(0, 5, 0)]
        [InlineData(-2, 5, 0)]
        [InlineData(1, 5, 10)]
        [InlineData(2, 5, 20)]
        public void PlayerMinutes_CountsEachLocationHop(int hops, int speed, int expected)
        {
            Assert.Equal(expected, NpcTravelTime.PlayerMinutes(hops, speed));
        }

        [Fact]
        public void PlayerMinutes_UsesObservedClock()
        {
            int hop = NpcTravelTime.MinutesForTiles(NpcTravelTime.TilesPerLocation, 5, 3500);

            Assert.Equal(2, hop);
            Assert.Equal(6, NpcTravelTime.PlayerMinutes(3, 5, 3500));
        }

        [Fact]
        public void Estimate_EmptyRouteReturnsDepartureTime()
        {
            var estimate = NpcTravelTime.Estimate(
                900, new List<KeyValuePair<string, List<TilePoint>>>());

            Assert.Equal(900, estimate.DepartureTime);
            Assert.Equal(900, estimate.ArrivalTime);
            Assert.Empty(estimate.Stops);
        }
    }
}
