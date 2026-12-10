using NpcTrackerMod.Rendering;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class TileBucketsTests
    {
        [Fact]
        public void NeighbouringTiles_ShareBucket()
        {
            Assert.Equal(TileBuckets.KeyOfTile(3, 5), TileBuckets.KeyOfTile(7, 0));
        }

        [Fact]
        public void BucketBoundary_ChangesKey()
        {
            Assert.NotEqual(TileBuckets.KeyOfTile(TileBuckets.Size - 1, 0),
                TileBuckets.KeyOfTile(TileBuckets.Size, 0));
        }

        [Fact]
        public void NegativeTiles_RoundDown()
        {
            Assert.Equal(-1, TileBuckets.Bucket(-1));
            Assert.Equal(0, TileBuckets.Bucket(0));
            Assert.Equal(TileBuckets.KeyOfTile(-1, 0), TileBuckets.KeyOfTile(-TileBuckets.Size, 0));
            Assert.NotEqual(TileBuckets.KeyOfTile(-1, 0), TileBuckets.KeyOfTile(0, 0));
        }

        [Fact]
        public void SameBucketNumber_OnBothAxes_GivesDifferentKeys()
        {
            Assert.NotEqual(TileBuckets.Key(1, 2), TileBuckets.Key(2, 1));
        }
    }
}
