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
        [InlineData(2600, 100, 1380)]
        [InlineData(2600, 0, 1320)]
        [InlineData(2500, 0, 1380)]
        [InlineData(100, 2500, 0)]
        [InlineData(2600, 2600, 0)]
        public void MinutesUntil_AfterMidnightUsesTheSameScheduleClockWithoutNegative(
            int fromTime, int toTime, int expected)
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

        [Theory]
        [InlineData(600, "06:00")]
        [InlineData(2400, "24:00")]
        [InlineData(2500, "25:00")]
        [InlineData(2600, "26:00")]
        public void FormatOfDay_KeepsNextDayHoursForFilter(int gameTime, string expected)
        {
            Assert.Equal(expected, ScheduleTime.FormatOfDay(gameTime));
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

        [Fact]
        public void EstimateTimes_MixedAfterMidnightFormats_UseOneTimeline()
        {
            Assert.Equal(new[] { 0, 25, 50 }, ScheduleTime.EstimateTimes(0, 2450, 2));
            Assert.Equal(new[] { 100, 100, 100 }, ScheduleTime.EstimateTimes(100, 2500, 2));
        }

        [Fact]
        public void EstimateTravelTimes_MixedAfterMidnightFormats_UseOneTimeline()
        {
            Assert.Equal(new[] { 0, 5, 10 }, ScheduleTime.EstimateTravelTimes(0, 2410, 2));
        }
    }
}