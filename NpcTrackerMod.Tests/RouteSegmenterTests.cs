using System;
using System.Collections.Generic;
using NpcTrackerMod.Core;
using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Проверяет разбиение маршрута по локациям и найденные разрывы.</summary>
    public class RouteSegmenterTests
    {
        private static RouteSplit Split(
            IEnumerable<(int X, int Y)> points,
            string start = "Town",
            Func<string, TilePoint, string> resolve = null) =>
            RouteSegmenter.Split(points, start, resolve);

        [Fact]
        public void Split_SinglePoint_OneSegmentAndNoJumps()
        {
            var split = Split(new[] { (10, 20) });

            Assert.Empty(split.Jumps);
            Assert.Equal("Town", split.EndLocation);
            Assert.Single(split.Segments);
            Assert.Contains(new TilePoint(10, 20), split.Segments["Town"]);
        }

        [Fact]
        public void Split_AdjacentChain_StaysInOneLocation()
        {
            var split = Split(new[] { (1, 1), (2, 1), (3, 2) });

            Assert.Empty(split.Jumps);
            Assert.Single(split.Segments);
            Assert.Equal(3, split.Segments["Town"].Count);
        }

        [Fact]
        public void Split_TeleportWithWarp_StartsNewSegmentInDestination()
        {
            var split = Split(
                new[] { (1, 1), (2, 1), (40, 40), (41, 40) },
                resolve: (_, __) => "Farm");

            Assert.Single(split.Jumps);
            var jump = split.Jumps[0];
            Assert.Equal("Town", jump.Location);
            Assert.Equal(new TilePoint(2, 1), jump.From);
            Assert.Equal(new TilePoint(40, 40), jump.To);
            Assert.Equal("Farm", jump.Destination);
            Assert.False(jump.NoWarp);

            Assert.Equal(2, split.Segments["Town"].Count);
            Assert.Equal(2, split.Segments["Farm"].Count);
            Assert.Equal("Farm", split.EndLocation);
        }

        [Fact]
        public void Split_TeleportWithoutWarp_KeepsLocationAndFlagsGap()
        {
            var split = Split(
                new[] { (1, 1), (2, 1), (40, 40) },
                resolve: (_, __) => null);

            Assert.Single(split.Jumps);
            Assert.True(split.Jumps[0].NoWarp);
            Assert.Null(split.Jumps[0].Destination);
            Assert.Equal("Town", split.EndLocation);
            Assert.Single(split.Segments);
            Assert.Equal(3, split.Segments["Town"].Count);
        }

        [Fact]
        public void Split_TwoJumps_ResolvesLocationChain()
        {
            var split = Split(
                new[] { (1, 1), (50, 50), (90, 90) },
                resolve: (from, _) => from == "Town" ? "Farm" : "Forest");

            Assert.Equal(2, split.Jumps.Count);
            Assert.Equal("Farm", split.Jumps[1].Location);
            Assert.Equal("Forest", split.EndLocation);
            Assert.Equal(3, split.Segments.Count);
        }

        [Fact]
        public void Split_DiagonalStep_IsAdjacent()
        {
            var split = Split(new[] { (1, 1), (2, 2) }, resolve: (_, __) => "Farm");

            Assert.Empty(split.Jumps);
            Assert.Single(split.Segments);
        }

        [Fact]
        public void Split_EmptyStartLocation_ReturnsNothing()
        {
            var split = Split(new[] { (1, 1) }, start: null);

            Assert.Empty(split.Segments);
            Assert.Empty(split.Jumps);
            Assert.Null(split.EndLocation);
        }

        [Fact]
        public void Split_NoPoints_ReturnsNothing()
        {
            var split = Split(Array.Empty<(int, int)>());

            Assert.Empty(split.Segments);
            Assert.Empty(split.Jumps);
            Assert.Null(split.EndLocation);
        }

        [Fact]
        public void Split_MissingResolver_TreatsJumpAsGap()
        {
            var split = Split(new[] { (1, 1), (30, 30) });

            Assert.Single(split.Jumps);
            Assert.True(split.Jumps[0].NoWarp);
        }

        [Fact]
        public void Split_OrderedSegments_PreserveRouteOrder()
        {
            var split = Split(new[] { (3, 1), (2, 1), (1, 1), (1, 2) });

            Assert.Equal(new[]
            {
                new TilePoint(3, 1), new TilePoint(2, 1),
                new TilePoint(1, 1), new TilePoint(1, 2)
            }, split.OrderedSegments["Town"]);
        }

        [Fact]
        public void Split_OrderedSegments_StartAfterWarpWithArrivalTile()
        {
            var split = Split(
                new[] { (1, 1), (2, 1), (40, 40), (41, 40) },
                resolve: (_, __) => "Farm");

            Assert.Equal(new[] { new TilePoint(1, 1), new TilePoint(2, 1) },
                split.OrderedSegments["Town"]);
            Assert.Equal(new[] { new TilePoint(40, 40), new TilePoint(41, 40) },
                split.OrderedSegments["Farm"]);
        }
    }
}
