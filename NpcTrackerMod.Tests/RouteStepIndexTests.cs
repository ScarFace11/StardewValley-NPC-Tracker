using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class RouteStepIndexTests
    {
        [Fact]
        public void AtTime_StartsFromFirstStepBeforeTheDay() =>
            Assert.Equal(0, RouteStepIndex.AtTime(new List<int> { 900, 1200 }, 620));

        [Fact]
        public void AtTime_TakesTheExactStepItHits() =>
            Assert.Equal(1, RouteStepIndex.AtTime(new List<int> { 900, 1200 }, 1200));

        [Fact]
        public void AtTime_TakesTheLastStepNotAfterNow() =>
            Assert.Equal(1, RouteStepIndex.AtTime(new List<int> { 900, 1200, 1700 }, 1250));

        [Fact]
        public void AtTime_KeepsTheLastStepAfterTheDay() =>
            Assert.Equal(2, RouteStepIndex.AtTime(new List<int> { 900, 1200, 1700 }, 2500));

        [Fact]
        public void AtTime_ReturnsZeroWithoutKeys() =>
            Assert.Equal(0, RouteStepIndex.AtTime(new List<int>(), 1200));

        [Fact]
        public void AtTime_ReturnsZeroForNull() =>
            Assert.Equal(0, RouteStepIndex.AtTime(null, 1200));
    }
}
