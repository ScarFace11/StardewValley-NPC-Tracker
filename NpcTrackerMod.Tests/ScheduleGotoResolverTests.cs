using System.Collections.Generic;
using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleGotoResolverTests
    {
        [Fact]
        public void Resolve_VanillaChain_ReturnsFinalValue()
        {
            var raw = new Dictionary<string, string>
            {
                ["fall"] = "GOTO fall_2",
                ["fall_2"] = "900 Town 10 20 2"
            };

            Assert.Equal("900 Town 10 20 2", ScheduleGotoResolver.Resolve(raw, "GOTO fall"));
        }

        [Fact]
        public void Resolve_CustomUsesLastPatch()
        {
            var custom = new Dictionary<string, List<string>>
            {
                ["rain"] = new List<string>
                {
                    "900 Town 1 1 2",
                    "GOTO rain_2"
                },
                ["rain_2"] = new List<string> { "1000 Town 2 2 2" }
            };

            Assert.Equal("1000 Town 2 2 2", ScheduleGotoResolver.Resolve(custom, "GOTO rain"));
        }

        [Fact]
        public void Resolve_Cycle_ReturnsNull()
        {
            var raw = new Dictionary<string, string>
            {
                ["a"] = "GOTO b",
                ["b"] = "GOTO a"
            };

            Assert.Null(ScheduleGotoResolver.Resolve(raw, "GOTO a"));
        }

        [Fact]
        public void Resolve_MissingTarget_ReturnsNull()
        {
            var raw = new Dictionary<string, string>();

            Assert.Null(ScheduleGotoResolver.Resolve(raw, "GOTO missing"));
        }

        [Fact]
        public void Resolve_PlainValue_ReturnsUnchanged()
        {
            var raw = new Dictionary<string, string>();

            Assert.Equal("900 Town 1 1 2", ScheduleGotoResolver.Resolve(raw, "900 Town 1 1 2"));
        }

        [Fact]
        public void Resolve_VanillaKeyInAnotherCase_Resolves()
        {
            var raw = new Dictionary<string, string>
            {
                ["spring"] = "900 Town 1 1 2"
            };

            Assert.Equal("900 Town 1 1 2", ScheduleGotoResolver.Resolve(raw, "GOTO Spring"));
        }

        [Fact]
        public void Resolve_CustomKeyInAnotherCase_Resolves()
        {
            var custom = new Dictionary<string, List<string>>
            {
                ["Spring"] = new List<string> { "900 Town 1 1 2" }
            };

            Assert.Equal("900 Town 1 1 2", ScheduleGotoResolver.Resolve(custom, "GOTO spring"));
        }

        [Fact]
        public void Resolve_VanillaGotoWithWhitespaceAroundValue_ResolvesChain()
        {
            var raw = new Dictionary<string, string>
            {
                ["spring"] = "  GOTO summer \n",
                ["summer"] = "900 Town 1 1 2"
            };

            Assert.Equal("900 Town 1 1 2", ScheduleGotoResolver.Resolve(raw, "\tGOTO Spring  "));
        }

        [Fact]
        public void Resolve_CustomGotoWithWhitespaceAroundValue_Resolves()
        {
            var custom = new Dictionary<string, List<string>>
            {
                ["Spring"] = new List<string> { "900 Town 1 1 2", " GOTO Summer " },
                ["summer"] = new List<string> { "1000 Town 2 2 2" }
            };

            Assert.Equal("1000 Town 2 2 2", ScheduleGotoResolver.Resolve(custom, "  GOTO spring"));
        }
    }
}
