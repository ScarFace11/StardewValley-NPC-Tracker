using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class NextStopStatusTests
    {
        [Theory]
        [InlineData("Blacksmith", "Blacksmith", NextStopKind.Stay)]
        [InlineData("Blacksmith", " blacksmith ", NextStopKind.Stay)]
        [InlineData("Blacksmith", "Town", NextStopKind.Move)]
        [InlineData(null, "Town", NextStopKind.Move)]
        [InlineData("", "Town", NextStopKind.Move)]
        [InlineData("Town", null, NextStopKind.None)]
        [InlineData("Town", "  ", NextStopKind.None)]
        public void Classify_ComparesLocations(string current, string next, NextStopKind expected) =>
            Assert.Equal(expected, NextStopStatus.Classify(current, next));
    }
}
