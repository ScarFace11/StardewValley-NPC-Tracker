using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>
    /// Parse разбирает один слот расписания. Существующие тесты проверяют
    /// «счастливый путь», здесь — дефолты, наследование локации и мусорные токены.
    /// </summary>
    public class ScheduleEntryParserParseTests
    {
        [Fact]
        public void Parse_EmptyParts_ReturnsAllDefaults()
        {
            var result = Parse(new string[0]);

            Assert.Equal("0", result.time);
            Assert.Equal(string.Empty, result.location);
            Assert.Equal(0, result.x);
            Assert.Equal(0, result.y);
            Assert.Equal(2, result.facing);
            Assert.Null(result.behavior);
            Assert.Null(result.message);
        }

        [Fact]
        public void Parse_TimeOnly_LeavesLocationEmptyAndDefaultsFacing()
        {
            var result = Parse(new[] { "900" });

            Assert.Equal("900", result.time);
            Assert.Equal(string.Empty, result.location);
            Assert.Equal(2, result.facing);
        }

        [Fact]
        public void Parse_LocationWithoutTime_IsTreatedAsLocation()
        {
            var result = Parse(new[] { "Town", "5", "10" });

            Assert.Equal("0", result.time);
            Assert.Equal("Town", result.location);
            Assert.Equal(5, result.x);
            Assert.Equal(10, result.y);
        }

        [Fact]
        public void Parse_MissingLocationInheritsLastLocation()
        {
            var result = Parse(new[] { "900", "5", "10" }, "Farm");

            Assert.Equal("Farm", result.location);
            Assert.Equal(5, result.x);
            Assert.Equal(10, result.y);
        }

        [Fact]
        public void Parse_NegativeCoordinates_AreAccepted()
        {
            var result = Parse(new[] { "900", "Town", "-1", "-5", "3" });

            Assert.Equal(-1, result.x);
            Assert.Equal(-5, result.y);
            Assert.Equal(3, result.facing);
        }

        [Fact]
        public void Parse_NonNumericFacing_FallsBackToSouthAndBecomesEndBehavior()
        {
            var result = Parse(new[] { "900", "Town", "5", "10", "sleep" });

            Assert.Equal(2, result.facing);
            Assert.Equal("sleep", result.behavior);
        }

        [Fact]
        public void Parse_OutOfRangeFacing_IsPassedThroughUnchanged()
        {
            var result = Parse(new[] { "900", "Town", "5", "10", "9" });

            Assert.Equal(9, result.facing);
        }

        [Fact]
        public void Parse_MessageStartingWithStrings_IsTreatedAsMessage()
        {
            var result = Parse(new[] { "900", "Town", "5", "10", "2", "\"Strings\\NPC.cs.1\"" });

            Assert.Null(result.behavior);
            Assert.Equal("\"Strings\\NPC.cs.1\"", result.message);
        }

        [Fact]
        public void Parse_BehaviorAndMessage_BothCaptured()
        {
            var result = Parse(new[]
            {
                "900", "Town", "5", "10", "2", "sleep", "\"Strings\\NPC.cs.1\""
            });

            Assert.Equal("sleep", result.behavior);
            Assert.Equal("\"Strings\\NPC.cs.1\"", result.message);
        }

        [Fact]
        public void Parse_ExtraTokensAfterMessage_AreIgnored()
        {
            var result = Parse(new[]
            {
                "900", "Town", "5", "10", "2", "sleep", "\"Strings\\NPC.cs.1\"", "extra", "more"
            });

            Assert.Equal("sleep", result.behavior);
            Assert.Equal("\"Strings\\NPC.cs.1\"", result.message);
        }

        private static (string time, string location, int x, int y, int facing, string behavior, string message)
            Parse(string[] parts, string lastLocation = null)
        {
            ScheduleEntryParser.Parse(
                parts,
                lastLocation,
                out string time,
                out string location,
                out int x,
                out int y,
                out int facing,
                out string behavior,
                out string message);

            return (time, location, x, y, facing, behavior, message);
        }
    }
}
