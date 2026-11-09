using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Проверяет расчёт прокрутки, при которой элемент остаётся видимым.</summary>
    public class UiMathEnsureVisibleTests
    {
        [Fact]
        public void EnsureVisible_VisibleItem_KeepsOffset()
        {
            Assert.Equal(2, UiMath.EnsureVisible(2, 3, 3, 10));
        }

        [Fact]
        public void EnsureVisible_ItemAbove_ScrollsUpToItem()
        {
            Assert.Equal(1, UiMath.EnsureVisible(4, 1, 3, 10));
        }

        [Fact]
        public void EnsureVisible_ItemBelow_ScrollsJustEnough()
        {
            Assert.Equal(3, UiMath.EnsureVisible(1, 5, 3, 10));
        }

        [Fact]
        public void EnsureVisible_LastItem_ClampsToMaxOffset()
        {
            Assert.Equal(7, UiMath.EnsureVisible(0, 9, 3, 10));
        }

        [Fact]
        public void EnsureVisible_EverythingFits_ReturnsZero()
        {
            Assert.Equal(0, UiMath.EnsureVisible(5, 2, 5, 3));
        }

        [Fact]
        public void EnsureVisible_EmptyList_ReturnsZero()
        {
            Assert.Equal(0, UiMath.EnsureVisible(4, 0, 3, 0));
        }
    }
}
