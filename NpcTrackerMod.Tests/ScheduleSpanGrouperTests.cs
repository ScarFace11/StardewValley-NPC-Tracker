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
        public void EmptyLocationEntry_DoesNotSplitOrGapTheStay()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (700, "Home"), (800, ""), (900, "Home")
            });

            var span = Assert.Single(spans);
            Assert.Equal(700, span.Start);
            Assert.Equal(900, span.End);
            Assert.Equal("Home", span.Location);
        }

        [Fact]
        public void EmptyLocationEntry_NextStayStartsAtItsOwnTime()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (700, "Home"), (800, null), (900, "Town")
            });

            Assert.Equal(2, spans.Count);
            Assert.Equal(700, spans[0].Start);
            Assert.Equal(900, spans[0].End);
            Assert.Equal("Town", spans[1].Location);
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

        [Fact]
        public void WithHomeStart_PrependsHomeBeforeFirstEntry()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (900, "Town"), (1200, "Farm")
            });

            var withHome = ScheduleSpanGrouper.WithHomeStart(spans, "JoshuaHouse");

            Assert.Equal(3, withHome.Count);
            Assert.Equal(600, withHome[0].Start);
            Assert.Equal(900, withHome[0].End);
            Assert.Equal("JoshuaHouse", withHome[0].Location);
            Assert.Equal("Town", withHome[1].Location);
            Assert.Equal(2, spans.Count);
        }

        [Fact]
        public void WithHomeStart_FirstEntryAtDayStart_KeepsSpans()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)> { (600, "Town") });

            Assert.Same(spans, ScheduleSpanGrouper.WithHomeStart(spans, "JoshuaHouse"));
        }

        [Fact]
        public void WithHomeStart_FirstEntryBeforeDayStart_KeepsSpans()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)> { (500, "Town") });

            Assert.Same(spans, ScheduleSpanGrouper.WithHomeStart(spans, "JoshuaHouse"));
        }

        [Fact]
        public void WithHomeStart_WithoutHomeOrSpans_KeepsSpans()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)> { (900, "Town") });

            Assert.Same(spans, ScheduleSpanGrouper.WithHomeStart(spans, null));
            Assert.Same(spans, ScheduleSpanGrouper.WithHomeStart(spans, "  "));
            Assert.Null(ScheduleSpanGrouper.WithHomeStart(null, "JoshuaHouse"));
            Assert.Empty(ScheduleSpanGrouper.WithHomeStart(new List<ScheduleSpan>(), "JoshuaHouse"));
        }

        [Fact]
        public void WithHomeStart_FirstEntryAtHome_MergesIntoOneStay()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (900, "JoshuaHouse"), (1200, "Town")
            });

            var withHome = ScheduleSpanGrouper.WithHomeStart(spans, "JoshuaHouse");

            Assert.Equal(2, withHome.Count);
            Assert.Equal(600, withHome[0].Start);
            Assert.Equal(1200, withHome[0].End);
            Assert.Equal("JoshuaHouse", withHome[0].Location);
            Assert.Equal("Town", withHome[1].Location);
            Assert.Equal(2, spans.Count);
        }

        [Fact]
        public void WithHomeStart_OpenEndedHomeEntry_StartsAtDayStart()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (900, "JoshuaHouse")
            });

            var withHome = ScheduleSpanGrouper.WithHomeStart(spans, "JoshuaHouse");

            var span = Assert.Single(withHome);
            Assert.Equal(600, span.Start);
            Assert.True(span.IsOpenEnded);
            Assert.True(ScheduleSpanPicker.TryGetStay(withHome, 700, out string location,
                out int endTime, out string destination));
            Assert.Equal("JoshuaHouse", location);
            Assert.Equal(0, endTime);
            Assert.Null(destination);
        }

        [Fact]
        public void WithHomeStart_StayBeforeFirstEntry_ReadsHomeUntilEntry()
        {
            var spans = ScheduleSpanGrouper.WithHomeStart(
                ScheduleSpanGrouper.Group(new List<(int, string)> { (900, "Town") }), "JoshuaHouse");

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 700, out string location,
                out int endTime, out string destination));
            Assert.Equal("JoshuaHouse", location);
            Assert.Equal(900, endTime);
            Assert.Equal("Town", destination);
        }
    }
}
