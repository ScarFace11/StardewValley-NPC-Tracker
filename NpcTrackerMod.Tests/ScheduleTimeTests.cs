using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleTimeTests
    {
        [Theory]
        [InlineData(950, 590)]
        [InlineData(1000, 600)]
        [InlineData(2400, 1440)]
        [InlineData(2500, 1500)]
        public void ToMinutes_UsesGameClockFormat(int gameTime, int expected)
        {
            Assert.Equal(expected, ScheduleTime.ToMinutes(gameTime));
        }

        [Theory]
        [InlineData(590, 950)]
        [InlineData(600, 1000)]
        [InlineData(1440, 0)]
        [InlineData(1500, 100)]
        public void FromMinutes_WrapsPastMidnight(int minutes, int expected)
        {
            Assert.Equal(expected, ScheduleTime.FromMinutes(minutes));
        }

        [Theory]
        [InlineData(1440, 2400)]
        [InlineData(1500, 2500)]
        [InlineData(1560, 2600)]
        public void FromMinutesOfDay_KeepsTheNextDay(int minutes, int expected)
        {
            Assert.Equal(expected, ScheduleTime.FromMinutesOfDay(minutes));
        }

        [Theory]
        [InlineData(1000, 1200, 120)]
        [InlineData(2330, 2400, 30)]
        [InlineData(2330, 100, 90)]
        [InlineData(2330, 2500, 90)]
        [InlineData(1000, 2500, 900)]
        [InlineData(2330, 2330, 0)]
        public void MinutesUntil_counts_forward_through_midnight(int fromTime, int toTime, int expected)
        {
            Assert.Equal(expected, ScheduleTime.MinutesUntil(fromTime, toTime));
        }

        [Theory]
        [InlineData(950, "09:50")]
        [InlineData(2400, "00:00")]
        [InlineData(2450, "00:50")]
        public void Format_UsesTwentyFourHourClock(int gameTime, string expected)
        {
            Assert.Equal(expected, ScheduleTime.Format(gameTime));
        }

        [Fact]
        public void EstimateTimes_CrossesMidnightInOrder()
        {
            Assert.Equal(new[] { 2300, 0, 100 }, ScheduleTime.EstimateTimes(2300, 100, 2));
        }

        [Fact]
        public void EstimateTimes_WithoutHopsReturnsEmptyList()
        {
            Assert.Empty(ScheduleTime.EstimateTimes(900, 1000, 0));
        }
    }
}