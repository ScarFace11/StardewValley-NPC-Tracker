using System.Linq;
using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleTargetParserTests
    {
        [Fact]
        public void Parse_ReturnsOnlyTargetLocations()
        {
            var entries = ScheduleTargetParser.Parse(
                "850 Blacksmith 77 14 2/1700 Blacksmith 80 12 2/1900 Saloon 10 10 2", null);

            Assert.Equal(3, entries.Count);
            Assert.Equal((850, "Blacksmith"), entries[0]);
            Assert.Equal((1700, "Blacksmith"), entries[1]);
            Assert.Equal((1900, "Saloon"), entries[2]);
        }

        [Fact]
        public void Parse_InheritsLocationWhenSlotOmitsIt()
        {
            var entries = ScheduleTargetParser.Parse(
                "900 SeedShop 12 20 2/1000 15 21 2", null);

            Assert.Equal(2, entries.Count);
            Assert.Equal("SeedShop", entries[1].Location);
            Assert.Equal(1000, entries[1].Time);
        }

        [Fact]
        public void Parse_BedUsesHomeLocation()
        {
            var entries = ScheduleTargetParser.Parse("2400 bed", "FarmHouse");

            Assert.Single(entries);
            Assert.Equal((2400, "FarmHouse"), entries[0]);
        }

        // Строка из JSON другого мода: лишние пробелы, табуляция и верхний регистр не должны терять слот.
        [Theory]
        [InlineData("2400  bed")]
        [InlineData("2400\tbed")]
        [InlineData("2400 BED")]
        [InlineData("  2400   bed  ")]
        public void Parse_BedSlotWithAnySpacing_GoesHome(string raw)
        {
            var entries = ScheduleTargetParser.Parse(raw, "FarmHouse");

            var entry = Assert.Single(entries);
            Assert.Equal((2400, "FarmHouse"), entry);
        }

        [Fact]
        public void Parse_BedWithDoubleSpaces_BeforeOtherSlots_KeepsOrder()
        {
            var entries = ScheduleTargetParser.Parse("900  Town 1 1 2/2200  bed", "FarmHouse");

            Assert.Equal(2, entries.Count);
            Assert.Equal((900, "Town"), entries[0]);
            Assert.Equal((2200, "FarmHouse"), entries[1]);
        }

        [Fact]
        public void Parse_SkipsMailAndAnimationSlots()
        {
            var entries = ScheduleTargetParser.Parse(
                "MAIL foo/900 Town 1 1 2/a1200 Town 2 2 2/1500 Beach 3 3 2", null);

            Assert.Equal(2, entries.Count);
            Assert.Equal((900, "Town"), entries[0]);
            Assert.Equal((1500, "Beach"), entries[1]);
        }

        [Fact]
        public void Parse_NullOrEmpty_ReturnsEmpty()
        {
            Assert.Empty(ScheduleTargetParser.Parse(null, null));
            Assert.Empty(ScheduleTargetParser.Parse("", null));
        }

        [Fact]
        public void Parse_KeepsWieghtedEntriesInOrder()
        {
            var entries = ScheduleTargetParser.Parse(
                "2300 SeedShop 1 1 2/700 SeedShop 1 1 2", null);

            Assert.Equal(new[] { 2300, 700 }, entries.Select(e => e.Time).ToArray());
        }
    }
}
