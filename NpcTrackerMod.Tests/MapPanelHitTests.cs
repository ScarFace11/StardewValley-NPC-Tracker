using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Открытое избранное на карте не должно пропускать клик в строки под собой.</summary>
    public class MapPanelHitTests
    {
        [Fact]
        public void SwallowsClick_OpenAndInside_SwallowsTheClick()
        {
            Assert.True(MapPanelHit.SwallowsClick(true, 100, 200, 240, 120, 120, 260));
        }

        [Fact]
        public void SwallowsClick_ClosedList_DoesNotSwallow()
        {
            Assert.False(MapPanelHit.SwallowsClick(false, 100, 200, 240, 120, 120, 260));
        }

        [Fact]
        public void SwallowsClick_OutsideTheArea_DoesNotSwallow()
        {
            Assert.False(MapPanelHit.SwallowsClick(true, 100, 200, 240, 120, 340, 260));
            Assert.False(MapPanelHit.SwallowsClick(true, 100, 200, 240, 120, 120, 320));
        }

        [Fact]
        public void SwallowsClick_EmptyArea_NeverSwallows()
        {
            Assert.False(MapPanelHit.SwallowsClick(true, 0, 0, 0, 0, 0, 0));
            Assert.False(MapPanelHit.SwallowsClick(true, 100, 200, 0, 120, 100, 260));
        }
    }
}
