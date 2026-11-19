using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class LocationTravelTests
    {
        [Theory]
        [InlineData(600, 360)]
        [InlineData(930, 570)]
        [InlineData(1600, 960)]
        [InlineData(2400, 1440)]
        public void ToMinutes_ConvertsGameTime(int gameTime, int expected) =>
            Assert.Equal(expected, ScheduleTime.ToMinutes(gameTime));

        [Theory]
        [InlineData(360, 600)]
        [InlineData(570, 930)]
        [InlineData(960, 1600)]
        public void FromMinutes_ConvertsBack(int minutes, int expected) =>
            Assert.Equal(expected, ScheduleTime.FromMinutes(minutes));

        [Fact]
        public void EstimateTimes_SplitsSpanEvenly()
        {
            var times = ScheduleTime.EstimateTimes(800, 1200, 2);

            Assert.Equal(new List<int> { 800, 1000, 1200 }, times);
        }

        [Fact]
        public void EstimateTimes_SameTimeKeepsEveryStepAtThatTime()
        {
            var times = ScheduleTime.EstimateTimes(1600, 1600, 3);

            Assert.Equal(new List<int> { 1600, 1600, 1600, 1600 }, times);
        }

        [Fact]
        public void EstimateTimes_RoundsToFiveMinutes()
        {
            var times = ScheduleTime.EstimateTimes(900, 1000, 2);

            Assert.Equal(new List<int> { 900, 930, 1000 }, times);
        }

        [Fact]
        public void EstimateTimes_CrossesMidnight()
        {
            var times = ScheduleTime.EstimateTimes(2300, 200, 2);

            Assert.Equal(new List<int> { 2300, 30, 200 }, times);
        }

        [Fact]
        public void EstimateTimes_NoHopsReturnsEmpty()
        {
            Assert.Empty(ScheduleTime.EstimateTimes(800, 900, 0));
        }

        [Fact]
        public void EstimateTravelTimes_ZeroGapStillMovesBetweenLocations()
        {
            var times = ScheduleTime.EstimateTravelTimes(1500, 1500, 2);

            Assert.Equal(new List<int> { 1500, 1510, 1520 }, times);
        }

        [Fact]
        public void EstimateTravelTimes_DoesNotExceedShortScheduleGap()
        {
            var times = ScheduleTime.EstimateTravelTimes(1500, 1505, 1);

            Assert.Equal(new List<int> { 1500, 1505 }, times);
        }

        [Fact]
        public void EstimateTravelTimes_CrossesMidnight()
        {
            var times = ScheduleTime.EstimateTravelTimes(2330, 10, 2);

            Assert.Equal(new List<int> { 2330, 2340, 2350 }, times);
        }

        [Theory]
        [InlineData(600, "06:00")]
        [InlineData(930, "09:30")]
        [InlineData(1600, "16:00")]
        [InlineData(2400, "00:00")]
        [InlineData(2450, "00:50")]
        public void Format_UsesTwentyFourHourClock(int gameTime, string expected) =>
            Assert.Equal(expected, ScheduleTime.Format(gameTime));
    }
}
