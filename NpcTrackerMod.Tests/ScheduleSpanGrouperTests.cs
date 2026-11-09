using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleSpanGrouperTests
    {
        [Fact]
        public void SingleEntry_BecomesInstantSpan()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)> { (610, "Town") });

            var span = Assert.Single(spans);
            Assert.Equal(610, span.Start);
            Assert.Equal(610, span.End);
            Assert.Equal("Town", span.Location);
        }

        [Fact]
        public void RepeatedLocation_MergesIntoRange()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (610, "Town"), (630, "Town"), (900, "Town")
            });

            var span = Assert.Single(spans);
            Assert.Equal(610, span.Start);
            Assert.Equal(900, span.End);
        }

        [Fact]
        public void SameLocationStay_EndsAtNextDifferentLocation()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (850, "Blacksmith"), (1700, "Blacksmith"), (1900, "Saloon")
            });

            Assert.Equal(2, spans.Count);
            Assert.Equal(850, spans[0].Start);
            Assert.Equal(1900, spans[0].End);
            Assert.Equal(1900, spans[1].Start);
            Assert.Equal(1900, spans[1].End);
        }

        [Fact]
        public void AlternatingLocations_StaySeparate()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (610, "Town"), (630, "Farm"), (700, "Town")
            });

            Assert.Equal(3, spans.Count);
            Assert.Equal("Town", spans[0].Location);
            Assert.Equal("Farm", spans[1].Location);
            Assert.Equal("Town", spans[2].Location);
            Assert.Equal(700, spans[2].End);
        }

        [Fact]
        public void WarpAtSameTime_KeepsBothLocations()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (900, "Town"), (900, "BusStop")
            });

            Assert.Equal(2, spans.Count);
            Assert.Equal(900, spans[0].Start);
            Assert.Equal(900, spans[0].End);
            Assert.Equal(900, spans[1].Start);
            Assert.Equal(900, spans[1].End);
        }

        [Fact]
        public void EmptyInput_ReturnsEmptyList()
        {
            Assert.Empty(ScheduleSpanGrouper.Group(new List<(int, string)>()));
            Assert.Empty(ScheduleSpanGrouper.Group(null));
        }

        [Fact]
        public void SameLocationDifferentCase_IsNotMerged()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (610, "Town"), (630, "town")
            });

            Assert.Equal(2, spans.Count);
        }
    }
}
