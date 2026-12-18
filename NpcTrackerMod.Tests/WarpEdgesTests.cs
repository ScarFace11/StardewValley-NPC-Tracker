using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Битые варпы чужого мода: null-элемент и пустая цель не попадают в граф переходов.</summary>
    public class WarpEdgesTests
    {
        // Похоже на Warp из игры: класс, поэтому в список может попасть null.
        private sealed class FakeWarp
        {
            public FakeWarp(int x, int y, string targetName)
            {
                X = x;
                Y = y;
                TargetName = targetName;
            }

            public int X { get; }
            public int Y { get; }
            public string TargetName { get; }
        }

        private static List<(int X, int Y, string TargetName)> Collect(IEnumerable<FakeWarp> warps) =>
            WarpEdges.Collect(warps, warp => (warp.X, warp.Y, warp.TargetName));

        [Fact]
        public void Collect_NullElement_IsSkipped()
        {
            var warps = new List<FakeWarp>
            {
                new FakeWarp(1, 2, "Town"),
                null,
                new FakeWarp(3, 4, "Beach"),
            };

            var edges = Collect(warps);

            Assert.Equal(new[] { (1, 2, "Town"), (3, 4, "Beach") }, edges);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Collect_EmptyTargetName_IsSkipped(string target)
        {
            var warps = new List<FakeWarp>
            {
                new FakeWarp(1, 2, target),
                new FakeWarp(5, 6, "SeedShop"),
            };

            var edges = Collect(warps);

            Assert.Equal(new[] { (5, 6, "SeedShop") }, edges);
        }

        [Fact]
        public void Collect_AllBroken_GivesEmptyList()
        {
            var warps = new List<FakeWarp> { null, new FakeWarp(0, 0, null), new FakeWarp(0, 0, "") };

            Assert.Empty(Collect(warps));
        }

        [Fact]
        public void Collect_NullOrEmptyInput_GivesEmptyList()
        {
            Assert.Empty(Collect(null));
            Assert.Empty(Collect(new List<FakeWarp>()));
        }

        [Fact]
        public void Collect_KeepsOrderAndCoordinates()
        {
            var warps = new List<FakeWarp>
            {
                new FakeWarp(40, 12, "Forest"),
                new FakeWarp(1, 1, "Town"),
            };

            Assert.Equal(new[] { (40, 12, "Forest"), (1, 1, "Town") }, Collect(warps));
        }
    }
}
