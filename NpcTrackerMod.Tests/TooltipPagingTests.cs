using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class TooltipPagingTests
    {
        [Theory]
        [InlineData(27, 3, 9)]
        [InlineData(28, 3, 10)]
        [InlineData(3, 3, 1)]
        [InlineData(1, 3, 1)]
        [InlineData(0, 3, 0)]
        [InlineData(27, 0, 0)]
        public void PageCount_RoundsUp(int total, int pageSize, int expected) =>
            Assert.Equal(expected, TooltipPaging.PageCount(total, pageSize));

        [Theory]
        [InlineData(5, 27, 3, 5)]
        [InlineData(99, 27, 3, 8)]
        [InlineData(-3, 27, 3, 0)]
        [InlineData(4, 0, 3, 0)]
        [InlineData(2, 28, 3, 2)]
        public void ClampPage_KeepsPageInRange(int page, int total, int pageSize, int expected) =>
            Assert.Equal(expected, TooltipPaging.ClampPage(page, total, pageSize));

        [Theory]
        [InlineData(0, 3, 0)]
        [InlineData(3, 3, 9)]
        [InlineData(9, 3, 27)]
        [InlineData(-1, 3, 0)]
        public void Start_ReturnsFirstIndex(int page, int pageSize, int expected) =>
            Assert.Equal(expected, TooltipPaging.Start(page, pageSize));

        [Theory]
        [InlineData(0, 27, 3, 3)]
        [InlineData(8, 27, 3, 27)]
        [InlineData(9, 28, 3, 28)]
        [InlineData(10, 28, 3, 28)]
        [InlineData(0, 0, 3, 0)]
        public void End_ClampsToTotal(int page, int total, int pageSize, int expected) =>
            Assert.Equal(expected, TooltipPaging.End(page, total, pageSize));
    }
}
