using NpcTrackerMod.Rendering;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Проверяет перевод точки Data/WorldMap в экранную позицию MapPage.</summary>
    public class WorldMapProjectionTests
    {
        // Valley/Farm: MapPixelArea 68,62,50,34 при базовой карте 300x180.
        [Fact]
        public void TryProject_MovesMapPixelByCurrentBounds()
        {
            Assert.True(WorldMapProjection.TryProject(
                272f, 248f, 360, 180, 300, 180, out int x1, out int y1));
            Assert.Equal(632, x1);
            Assert.Equal(428, y1);

            // Другой UI scale сдвигает карту, но не её внутренние координаты.
            Assert.True(WorldMapProjection.TryProject(
                272f, 248f, 168, 72, 300, 180, out int x2, out int y2));
            Assert.Equal(440, x2);
            Assert.Equal(320, y2);
        }

        // Ginger Island/West: MapPixelArea 39,82,80,80 при той же базовой карте.
        [Fact]
        public void TryProject_WorksForAnotherRegion()
        {
            Assert.True(WorldMapProjection.TryProject(
                156f, 328f, 360, 180, 300, 180, out int x, out int y));
            Assert.Equal(516, x);
            Assert.Equal(508, y);
        }

        // Ручной сдвиг маршрута из конфига двигает точку и не выпускает её за карту.
        [Fact]
        public void TryProject_AppliesTheConfiguredOffset()
        {
            Assert.True(WorldMapProjection.TryProject(
                272f, 248f, 360, 180, 300, 180, out int x, out int y, offsetX: 3, offsetY: -4));
            Assert.Equal(635, x);
            Assert.Equal(424, y);

            // Сдвиг за левый край отбрасывает точку, а не рисует её вне карты.
            Assert.False(WorldMapProjection.TryProject(
                0f, 0f, 360, 180, 300, 180, out _, out _, offsetX: -1));
        }

        // Сдвиг применяется раньше границы: точка чуть за краем возвращается на карту.
        [Fact]
        public void TryProject_OffsetBringsAnOutsidePointBack()
        {
            Assert.False(WorldMapProjection.TryProject(-2f, 0f, 100, 0, 300, 180, out _, out _));

            Assert.True(WorldMapProjection.TryProject(-2f, 0f, 100, 0, 300, 180,
                out int x, out _, offsetX: 4));
            Assert.Equal(102, x);
        }

        // Границы остаются полуоткрытыми и со сдвигом: пиксель за правый край — уже не карта.
        [Fact]
        public void TryProject_OffsetKeepsTheHalfOpenBounds()
        {
            Assert.True(WorldMapProjection.TryProject(0f, 0f, 0, 0, 300, 180,
                out int x, out _, offsetX: 1199));
            Assert.Equal(1199, x);

            Assert.False(WorldMapProjection.TryProject(0f, 0f, 0, 0, 300, 180,
                out _, out _, offsetX: 1200));
        }

        // Крайние значения int не дают исключения и не рисуют точку.
        [Fact]
        public void TryProject_ExtremeOffsetsDropThePoint()
        {
            Assert.False(WorldMapProjection.TryProject(10f, 10f, 0, 0, 300, 180,
                out _, out _, offsetX: int.MaxValue, offsetY: int.MinValue));

            Assert.False(WorldMapProjection.TryProject(10f, 10f, 0, 0, 300, 180,
                out _, out _, offsetX: int.MinValue));
        }

        [Theory]
        [InlineData(0f, 0f, true)]
        [InlineData(1199f, 719f, true)]
        [InlineData(1200f, 0f, false)]
        [InlineData(0f, 720f, false)]
        [InlineData(-1f, 0f, false)]
        public void TryProject_UsesHalfOpenFourTimesBounds(float mapPixelX, float mapPixelY, bool expected)
        {
            Assert.Equal(expected, WorldMapProjection.TryProject(
                mapPixelX, mapPixelY, 0, 0, 300, 180, out _, out _));
        }
    }
}
