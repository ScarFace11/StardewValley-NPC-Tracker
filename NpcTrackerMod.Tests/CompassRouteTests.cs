using System;
using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class CompassRouteTests
    {
        // Игрок в начале координат, NPC тоже: расстояния в тестах читаются напрямую.
        private const int PlayerX = 0, PlayerY = 0, NpcX = 0, NpcY = 0;

        private static Func<string, string, IReadOnlyList<string>> Finder(
            params (string From, string To)[] edges)
        {
            var graph = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var edge in edges)
            {
                if (!graph.TryGetValue(edge.From, out var targets))
                    graph[edge.From] = targets = new List<string>();
                targets.Add(edge.To);
                // Ключ цели нужен BFS, даже если из неё нет рёбер.
                if (!graph.ContainsKey(edge.To)) graph[edge.To] = new List<string>();
            }

            return (from, to) => LocationPath.ShortestPath(graph, from, to);
        }

        private static bool Choose(string current, string target,
            IEnumerable<CompassCandidate> candidates,
            Func<string, string, IReadOnlyList<string>> finder,
            out CompassPick pick) =>
            CompassRoute.Choose(current, target, PlayerX, PlayerY, NpcX, NpcY,
                candidates, finder, out pick);

        [Fact]
        public void Choose_PrefersFewerHopsAtEqualCost()
        {
            var finder = Finder(("A", "Town"));
            // Прямой вход дороже на 20 клеток, но без перехода — итог одинаковый.
            var candidates = new[]
            {
                new CompassCandidate("A", 10, 0),
                new CompassCandidate("Town", 30, 0),
            };

            Assert.True(Choose("Farm", "Town", candidates, finder, out var pick));
            Assert.Equal(30, pick.TileX);
            Assert.Equal(0, pick.Hops);
            Assert.Equal(50, pick.Distance);
        }

        [Fact]
        public void Choose_PrefersNearEntranceAtEqualHops()
        {
            var finder = Finder(("A", "Town"));
            var candidates = new[]
            {
                new CompassCandidate("A", 30, 0),
                new CompassCandidate("A", 10, 0),
            };

            Assert.True(Choose("Farm", "Town", candidates, finder, out var pick));
            Assert.Equal(10, pick.TileX);
            Assert.Equal(1, pick.Hops);
            Assert.Equal(50, pick.Distance);
        }

        [Fact]
        public void Choose_RejectsRouteThroughCurrentLocation()
        {
            var finder = Finder(("Backwoods", "Farm"), ("Farm", "Town"));
            var candidates = new[] { new CompassCandidate("Backwoods", 10, 0) };

            Assert.False(Choose("Farm", "Town", candidates, finder, out _));
        }

        [Fact]
        public void Choose_RejectsWarpIntoOwnLocation()
        {
            var finder = Finder(("Farm", "Town"));
            var candidates = new[] { new CompassCandidate("Farm", 10, 0) };

            Assert.False(Choose("Farm", "Town", candidates, finder, out _));
        }

        [Fact]
        public void Choose_IgnoresUnreachableWarp()
        {
            var finder = Finder(("A", "Town"));
            var candidates = new[]
            {
                new CompassCandidate("Nowhere", 5, 0),
                new CompassCandidate("A", 10, 0),
            };

            Assert.True(Choose("Farm", "Town", candidates, finder, out var pick));
            Assert.Equal(10, pick.TileX);
        }

        [Fact]
        public void Choose_OnlyUnreachableWarpGivesNoPick()
        {
            var finder = Finder(("A", "Town"));
            var candidates = new[] { new CompassCandidate("Nowhere", 5, 0) };

            Assert.False(Choose("Farm", "Town", candidates, finder, out _));
        }

        [Fact]
        public void Choose_MeasuresWalkingInsideIntermediateLocation()
        {
            var finder = Finder(("A", "Town"));
            var portals = new Dictionary<string, List<CompassCandidate>>(StringComparer.OrdinalIgnoreCase)
            {
                // Из A в Town ведёт только дальний угол: 200 клеток пешком внутри A.
                ["A"] = new List<CompassCandidate> { new CompassCandidate("Town", 5, 200, 100, 0) },
            };

            var candidates = new[]
            {
                new CompassCandidate("A", 10, 0, 5, 0),
                new CompassCandidate("Town", 200, 0, 100, 0),
            };

            Assert.True(CompassRoute.Choose("Farm", "Town", 0, 0, 100, 0, candidates,
                finder, out var pick,
                from => portals.TryGetValue(from, out var list) ? list : null));
            Assert.Equal(200, pick.TileX);
            Assert.Equal(200, pick.Distance);
        }

        [Fact]
        public void Choose_UsesExactArrivalTile()
        {
            var finder = Finder();
            var candidates = new[] { new CompassCandidate("Town", 10, 0, 0, 5) };

            Assert.True(Choose("Farm", "Town", candidates, finder, out var pick));
            Assert.Equal(15, pick.Distance);
        }

        [Fact]
        public void Choose_SplitsEntranceAndRestDistance()
        {
            var finder = Finder();
            var candidates = new[] { new CompassCandidate("Town", 10, 0, 0, 5) };

            Assert.True(Choose("Farm", "Town", candidates, finder, out var pick));
            Assert.Equal(10, pick.EntranceDistance);
            Assert.Equal(5, pick.RestDistance);
            Assert.Equal(15, pick.Distance);
        }

        [Fact]
        public void Choose_RestDistanceDoesNotDependOnPlayerTile()
        {
            var finder = Finder();
            var candidates = new[] { new CompassCandidate("Town", 10, 0) };

            // Игрок отошёл на 10 клеток в сторону от входа: меняется только дорога до входа.
            Assert.True(CompassRoute.Choose("Farm", "Town", 20, 0, NpcX, NpcY,
                candidates, finder, out var near));
            Assert.True(CompassRoute.Choose("Farm", "Town", -10, 0, NpcX, NpcY,
                candidates, finder, out var far));

            Assert.Equal(20, near.RestDistance);
            Assert.Equal(20, far.RestDistance);
            Assert.Equal(10, near.EntranceDistance);
            Assert.Equal(20, far.EntranceDistance);
            Assert.Equal(30, near.Distance);
            Assert.Equal(40, far.Distance);
        }

        [Fact]
        public void Choose_ChargesHopCostWithoutArrivalTile()
        {
            var finder = Finder();
            var candidates = new[] { new CompassCandidate("Town", 10, 0) };

            Assert.True(Choose("Farm", "Town", candidates, finder, out var pick));
            Assert.Equal(30, pick.Distance);
        }
    }
}
