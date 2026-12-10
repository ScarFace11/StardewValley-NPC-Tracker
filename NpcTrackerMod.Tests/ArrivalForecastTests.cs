using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ArrivalForecastTests
    {
        [Theory]
        [InlineData(900, 907, 7)]
        [InlineData(900, 900, 0)]
        [InlineData(905, 902, 0)]
        [InlineData(2350, 10, 20)]
        public void MinutesLeft_DoesNotWrapPastEstimateIntoNextDay(
            int now, int arrival, int expected)
        {
            Assert.Equal(expected, ArrivalForecast.MinutesLeft(now, arrival));
        }

        [Theory]
        [InlineData(900, 907, 0, 907)]
        [InlineData(905, 902, 0, 905)]
        [InlineData(905, 902, 3, 908)]
        [InlineData(2350, 2345, 15, 5)]
        public void ArrivalAt_KeepsFutureEstimateAndMovesPastOneForward(
            int now, int arrival, int remainingMinutes, int expected)
        {
            Assert.Equal(expected,
                ArrivalForecast.ArrivalAt(now, arrival, remainingMinutes));
        }
    }
}
