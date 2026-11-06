using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>
    /// TilePoint — ключ словарей и элемент HashSet в слое данных, поэтому важны
    /// не только Equals/GetHashCode, но и поведение в коллекциях.
    /// </summary>
    public class TilePointTests
    {
        [Fact]
        public void ToString_UsesParenthesesAndComma()
        {
            Assert.Equal("(12, -3)", new TilePoint(12, -3).ToString());
        }

        [Fact]
        public void Equals_Object_WithSamePoint_ReturnsTrue()
        {
            object other = new TilePoint(4, 7);

            Assert.True(new TilePoint(4, 7).Equals(other));
        }

        [Fact]
        public void Equals_Object_WithNullOrForeignType_ReturnsFalse()
        {
            var point = new TilePoint(1, 2);

            Assert.False(point.Equals((object)null));
            Assert.False(point.Equals("(1, 2)"));
        }

        [Fact]
        public void Equals_DiffersWhenEitherCoordinateDiffers()
        {
            Assert.False(new TilePoint(1, 2).Equals(new TilePoint(2, 1)));
            Assert.False(new TilePoint(1, 2).Equals(new TilePoint(1, 3)));
            Assert.False(new TilePoint(1, 2).Equals(new TilePoint(0, 2)));
        }

        [Fact]
        public void HashSet_CollapsesEqualPoints()
        {
            var set = new HashSet<TilePoint>
            {
                new TilePoint(3, 4),
                new TilePoint(3, 4),
                new TilePoint(4, 3)
            };

            Assert.Equal(2, set.Count);
        }

        [Fact]
        public void Dictionary_TreatsEqualPointsAsSameKey()
        {
            var map = new Dictionary<TilePoint, string>
            {
                [new TilePoint(0, 0)] = "origin"
            };

            map[new TilePoint(0, 0)] = "replaced";

            Assert.Single(map);
            Assert.Equal("replaced", map[new TilePoint(0, 0)]);
        }

        [Fact]
        public void Default_IsOrigin()
        {
            TilePoint point = default;

            Assert.Equal(0, point.X);
            Assert.Equal(0, point.Y);
            Assert.Equal(new TilePoint(0, 0), point);
        }

        [Fact]
        public void NegativeCoordinates_AreSupportedByHashAndEquality()
        {
            var point = new TilePoint(-5, -9);

            Assert.Equal(point.GetHashCode(), new TilePoint(-5, -9).GetHashCode());
            Assert.NotEqual(point.GetHashCode(), new TilePoint(-9, -5).GetHashCode());
        }
    }
}
