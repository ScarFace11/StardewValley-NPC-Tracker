using NpcTrackerMod.Rendering;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class TileRendererGridTests
    {
        // Карта без единого слоя (пустая/битая модовая): сетке нечего измерять, Layers[0] брать нельзя.
        [Fact]
        public void FirstLayerIndex_MapWithoutLayers_ReturnsNoLayer()
        {
            Assert.Equal(-1, GridLayerSelection.FirstLayerIndex(0));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void FirstLayerIndex_MapWithLayers_StaysInsideLayerList(int count)
        {
            int index = GridLayerSelection.FirstLayerIndex(count);

            Assert.Equal(0, index);
            Assert.InRange(index, 0, count - 1);
        }
    }
}
