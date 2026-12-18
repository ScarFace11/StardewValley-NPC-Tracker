using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleSpanPickerTests
    {
        private static ScheduleSpan Span(int start, string location) =>
            new ScheduleSpan(start, start, location);

        private static ScheduleSpan Range(int start, int end, string location) =>
            new ScheduleSpan(start, end, location);

        [Fact]
        public void TryGetSpanAt_ReturnsSpanContainingTime()
        {
            var spans = new List<ScheduleSpan>
            {
                new ScheduleSpan(800, 1000, "Town"),
                new ScheduleSpan(1000, 1200, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetSpanAt(spans, 1100, out string location));
            Assert.Equal("Saloon", location);
        }

        [Fact]
        public void TryGetSpanAt_ReturnsLastSpanWhenWarpSharesTime()
        {
            var spans = new List<ScheduleSpan>
            {
                new ScheduleSpan(900, 900, "Town"),
                new ScheduleSpan(900, 900, "BusStop")
            };

            Assert.True(ScheduleSpanPicker.TryGetSpanAt(spans, 900, out string location));
            Assert.Equal("BusStop", location);
        }

        [Fact]
        public void TryGetSpanAt_OpenEndedLastSpanMatchesAfterItsStart()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(800, 1000, "Town"),
                Range(2200, 2200, "Home")
            };

            Assert.True(ScheduleSpanPicker.TryGetSpanAt(spans, 2400, out string location));
            Assert.Equal("Home", location);
        }

        [Fact]
        public void TryGetSpanAt_OutsideSpansReturnsFalse()
        {
            var spans = new List<ScheduleSpan> { new ScheduleSpan(800, 900, "Town") };

            Assert.False(ScheduleSpanPicker.TryGetSpanAt(spans, 1000, out string location));
            Assert.Null(location);
        }

        [Fact]
        public void TryGetSpanAt_MapsAfterMidnightTimeToSameDaySpan()
        {
            var spans = new List<ScheduleSpan> { new ScheduleSpan(100, 200, "Town") };

            Assert.True(ScheduleSpanPicker.TryGetSpanAt(spans, 2500, out string location));
            Assert.Equal("Town", location);
        }

        [Fact]
        public void TryGetSpanAt_NullOrEmptySpansReturnsFalse()
        {
            Assert.False(ScheduleSpanPicker.TryGetSpanAt(null, 900, out _));
            Assert.False(ScheduleSpanPicker.TryGetSpanAt(
                new List<ScheduleSpan>(), 900, out _));
        }

        [Fact]
        public void TryGetStay_ReturnsCurrentSpanEndAndNextLocation()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(800, 1000, "Town"),
                Range(1000, 1200, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 900,
                out string location, out int endTime, out string destination));
            Assert.Equal("Town", location);
            Assert.Equal(1000, endTime);
            Assert.Equal("Saloon", destination);
        }

        [Fact]
        public void TryGetStay_SkipsSameLocationBeforeTheChange()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(800, 1000, "Town"),
                Range(1000, 1100, "Town"),
                Range(1100, 1200, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 900,
                out _, out int endTime, out string destination));
            Assert.Equal(1100, endTime);
            Assert.Equal("Saloon", destination);
        }

        [Fact]
        public void TryGetStay_LastSpanHasNoEnd()
        {
            var spans = new List<ScheduleSpan> { Range(800, 1000, "Town") };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 900,
                out string location, out int endTime, out string destination));
            Assert.Equal("Town", location);
            Assert.Equal(0, endTime);
            Assert.Null(destination);
        }

        [Fact]
        public void TryGetStay_AtTransitionUsesTheNewSpan()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(800, 1000, "Town"),
                Range(1000, 1200, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 1000,
                out string location, out int endTime, out string destination));
            Assert.Equal("Saloon", location);
            Assert.Equal(0, endTime);
            Assert.Null(destination);
        }

        [Fact]
        public void TryGetStay_MapsAfterMidnightToTheSameDay()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(100, 300, "Town"),
                Range(300, 400, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 2500,
                out string location, out int endTime, out string destination));
            Assert.Equal("Town", location);
            Assert.Equal(300, endTime);
            Assert.Equal("Saloon", destination);
        }

        [Fact]
        public void TryGetStay_OpenEndedLastSpanStaysAfterMidnight()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(100, 300, "Town"),
                Range(2200, 2200, "Home")
            };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 2400,
                out string location, out int endTime, out string destination));
            Assert.Equal("Home", location);
            Assert.Equal(0, endTime);
            Assert.Null(destination);
        }

        [Fact]
        public void TryGetStay_OutsideSpansReturnsFalse()
        {
            var spans = new List<ScheduleSpan> { Range(800, 900, "Town") };

            Assert.False(ScheduleSpanPicker.TryGetStay(spans, 1000,
                out string location, out int endTime, out string destination));
            Assert.Null(location);
            Assert.Equal(0, endTime);
            Assert.Null(destination);
        }

        [Fact]
        public void TryGetStay_NullSpansReturnsFalse()
        {
            Assert.False(ScheduleSpanPicker.TryGetStay(null, 900,
                out _, out _, out _));
        }

        [Fact]
        public void TryGetStay_OpenEndedLastSpanStaysAfterItsStart()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(800, 900, "Town"),
                Range(1000, 1000, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 1100,
                out string location, out int endTime, out string destination));
            Assert.Equal("Saloon", location);
            Assert.Equal(0, endTime);
            Assert.Null(destination);
        }

        [Fact]
        public void TryGetStay_GapBeforeOpenEndedLastSpanReturnsFalse()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(800, 900, "Town"),
                Range(1000, 1000, "Saloon")
            };

            Assert.False(ScheduleSpanPicker.TryGetStay(spans, 950,
                out _, out _, out _));
        }

        [Fact]
        public void TryGetStay_LastSpanWithKnownEndDoesNotStayActive()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(800, 900, "Town"),
                Range(1000, 1200, "Saloon")
            };

            Assert.False(ScheduleSpanPicker.TryGetStay(spans, 1300,
                out _, out _, out _));
        }

        [Fact]
        public void TryGetStay_OpenEndedLastSpanMapsAfterMidnight()
        {
            var spans = new List<ScheduleSpan> { Range(100, 100, "Town") };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 2500,
                out string location, out int endTime, out string destination));
            Assert.Equal("Town", location);
            Assert.Equal(0, endTime);
            Assert.Null(destination);
        }

        // Текущий отрезок: вечернее время сравнивается по сквозному времени, а не как число часов.
        [Fact]
        public void IsCurrent_EveningTimeInsideTheSpanIsCurrent()
        {
            Assert.True(ScheduleSpanPicker.IsCurrent(Range(900, 1200, "Town"), 930));
            Assert.True(ScheduleSpanPicker.IsCurrent(Range(900, 1200, "Town"), 1200));
            Assert.False(ScheduleSpanPicker.IsCurrent(Range(900, 1200, "Town"), 1230));
            Assert.False(ScheduleSpanPicker.IsCurrent(Range(900, 1200, "Town"), 800));
        }

        [Fact]
        public void IsCurrent_AfterMidnightTimeFitsTheNightSpan()
        {
            Assert.True(ScheduleSpanPicker.IsCurrent(Range(2200, 2600, "Town"), 2500));
            Assert.True(ScheduleSpanPicker.IsCurrent(Range(100, 200, "Town"), 2500));
            Assert.False(ScheduleSpanPicker.IsCurrent(Range(2200, 2400, "Town"), 100));
        }

        [Fact]
        public void IsCurrent_IntermediateWarpSpanIsNotCurrentAfterTheMoment()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (800, "Farm"), (900, "Town"), (900, "BusStop"), (1000, "Saloon")
            });

            Assert.False(spans[1].IsOpenEnded);
            Assert.False(ScheduleSpanPicker.IsCurrent(spans[1], 930));
            Assert.True(ScheduleSpanPicker.IsCurrent(spans[2], 930));
            Assert.False(ScheduleSpanPicker.IsCurrent(spans[1], 1100));
            Assert.True(ScheduleSpanPicker.IsCurrent(spans[3], 1100));
        }

        [Fact]
        public void IsCurrent_OpenEndedSpanStaysCurrentAfterItsStart()
        {
            Assert.True(ScheduleSpanPicker.IsCurrent(Range(2200, 2200, "Home"), 2400));
            Assert.False(ScheduleSpanPicker.IsCurrent(Range(2200, 2200, "Home"), 2100));
        }

        [Fact]
        public void TryGetNextSpanStop_SameTimeWarpReturnsLastLocation()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(900, "Town"),
                Span(900, "BusStop"),
                Span(1000, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetNextSpanStop(spans, 800,
                out int time, out string location));
            Assert.Equal(900, time);
            Assert.Equal("BusStop", location);
        }

        [Fact]
        public void TryGetStay_SameTimeWarpDestinationIsTheLastLocation()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(800, 900, "Town"),
                Span(900, "BusStop"),
                Span(900, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 850,
                out string location, out int endTime, out string destination));
            Assert.Equal("Town", location);
            Assert.Equal(900, endTime);
            Assert.Equal("Saloon", destination);
        }

        [Fact]
        public void TryGetNextSpanStop_NullSpansReturnsFalse()
        {
            Assert.False(ScheduleSpanPicker.TryGetNextSpanStop(null, 900,
                out int time, out string location));
            Assert.Equal(0, time);
            Assert.Null(location);
        }

        [Fact]
        public void TryGetNextSpanStop_EmptySpansReturnsFalse()
        {
            Assert.False(ScheduleSpanPicker.TryGetNextSpanStop(
                new List<ScheduleSpan>(), 900, out _, out _));
        }

        [Fact]
        public void TryGetNextSpanStop_IgnoresPastAndCurrentStarts()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(800, "Farm"),
                Span(900, "Town"),
                Span(1200, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetNextSpanStop(spans, 900,
                out int time, out string location));
            Assert.Equal(1200, time);
            Assert.Equal("Saloon", location);
        }

        [Fact]
        public void TryGetNextSpanStop_PicksEarliestFutureStart()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(1400, "Beach"),
                Span(1000, "Town"),
                Span(1200, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetNextSpanStop(spans, 900,
                out int time, out string location));
            Assert.Equal(1000, time);
            Assert.Equal("Town", location);
        }

        [Fact]
        public void TryGetNextSpanStop_SkipsEmptyLocations()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(1000, ""),
                Span(1100, null),
                Span(1200, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetNextSpanStop(spans, 900,
                out int time, out string location));
            Assert.Equal(1200, time);
            Assert.Equal("Saloon", location);
        }

        [Fact]
        public void TryGetNextSpanStop_NoFutureSpanReturnsFalse()
        {
            var spans = new List<ScheduleSpan> { Span(800, "Farm") };

            Assert.False(ScheduleSpanPicker.TryGetNextSpanStop(spans, 900,
                out int time, out string location));
            Assert.Equal(0, time);
            Assert.Null(location);
        }

        [Fact]
        public void TryGetNextSpanChange_NullSpansReturnsFalse()
        {
            Assert.False(ScheduleSpanPicker.TryGetNextSpanChange(null, 900, "Town",
                out int time, out string location));
            Assert.Equal(0, time);
            Assert.Null(location);
        }

        [Fact]
        public void TryGetNextSpanChange_EmptySpansReturnsFalse()
        {
            Assert.False(ScheduleSpanPicker.TryGetNextSpanChange(
                new List<ScheduleSpan>(), 900, "Town", out _, out _));
        }

        [Fact]
        public void TryGetNextSpanChange_SkipsCurrentLocationAndPicksNextDifferent()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(1000, "Town"),
                Span(1100, "Saloon"),
                Span(1200, "Beach")
            };

            Assert.True(ScheduleSpanPicker.TryGetNextSpanChange(spans, 900, "Town",
                out int time, out string location));
            Assert.Equal(1100, time);
            Assert.Equal("Saloon", location);
        }

        [Fact]
        public void TryGetNextSpanChange_ComparesLocationsIgnoringCaseAndWhitespace()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(1000, " Town "),
                Span(1100, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetNextSpanChange(spans, 900, "town",
                out int time, out string location));
            Assert.Equal(1100, time);
            Assert.Equal("Saloon", location);
        }

        [Fact]
        public void TryGetNextSpanChange_UnknownCurrentLocationDoesNotFilterSpans()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(1000, "Town"),
                Span(1100, "Saloon")
            };

            Assert.True(ScheduleSpanPicker.TryGetNextSpanChange(spans, 900, null,
                out int time, out string location));
            Assert.Equal(1000, time);
            Assert.Equal("Town", location);
        }

        [Fact]
        public void TryGetNextSpanChange_OnlyCurrentLocationReturnsFalse()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(1000, "Town"),
                Span(1100, " town ")
            };

            Assert.False(ScheduleSpanPicker.TryGetNextSpanChange(spans, 900, "Town",
                out int time, out string location));
            Assert.Equal(0, time);
            Assert.Null(location);
        }

        [Fact]
        public void TryGetNextSpanChange_IgnoresPastEmptyAndSameLocationSpans()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(800, "Saloon"),
                Span(1000, ""),
                Span(1100, "Town"),
                Span(1200, "Beach")
            };

            Assert.True(ScheduleSpanPicker.TryGetNextSpanChange(spans, 900, "Town",
                out int time, out string location));
            Assert.Equal(1200, time);
            Assert.Equal("Beach", location);
        }
    }
}
