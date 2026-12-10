using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleMixedTimeTests
    {
        private static ScheduleSpan Span(int time, string location) =>
            new ScheduleSpan(time, time, location);

        private static ScheduleSpan Range(int start, int end, string location) =>
            new ScheduleSpan(start, end, location);

        private static Dictionary<string, HashSet<TilePoint>> Segments(string location) =>
            new Dictionary<string, HashSet<TilePoint>>
            {
                [location] = new HashSet<TilePoint> { new TilePoint(1, 1) }
            };

        [Theory]
        [InlineData(600, 360)]
        [InlineData(900, 540)]
        [InlineData(2000, 1200)]
        [InlineData(2200, 1320)]
        [InlineData(2400, 1440)]
        [InlineData(0, 1440)]
        [InlineData(100, 1500)]
        [InlineData(2500, 1500)]
        [InlineData(2600, 1560)]
        [InlineData(300, 1620)]
        public void Normalize_MapsBothAfterMidnightFormatsToOneTimeline(int time, int minutes)
        {
            Assert.Equal(minutes, ScheduleClock.Normalize(time));
        }

        [Fact]
        public void Normalize_MidnightAndOneAmAreTheSameInBothFormats()
        {
            Assert.Equal(ScheduleClock.Normalize(2400), ScheduleClock.Normalize(0));
            Assert.Equal(ScheduleClock.Normalize(2500), ScheduleClock.Normalize(100));
            Assert.Equal(ScheduleClock.Normalize(2600), ScheduleClock.Normalize(200));
        }

        [Fact]
        public void IsFuture_MidnightBoundary()
        {
            Assert.True(ScheduleClock.IsFuture(2400, 2350));
            Assert.True(ScheduleClock.IsFuture(0, 2350));
            Assert.False(ScheduleClock.IsFuture(2400, 0));
            Assert.False(ScheduleClock.IsFuture(0, 2400));
            Assert.False(ScheduleClock.IsFuture(2500, 100));
            Assert.False(ScheduleClock.IsFuture(100, 2500));
            Assert.True(ScheduleClock.IsFuture(300, 2500));
        }

        [Fact]
        public void HasUpcoming_EmptyOrNullTimesReturnsFalse()
        {
            Assert.False(ScheduleClock.HasUpcoming(new List<int>(), 900));
            Assert.False(ScheduleClock.HasUpcoming(null, 900));
        }

        [Fact]
        public void HasUpcoming_SingleEntryBeforeAtAndAfterItsTime()
        {
            var times = new List<int> { 1000 };

            Assert.True(ScheduleClock.HasUpcoming(times, 900));
            Assert.False(ScheduleClock.HasUpcoming(times, 1000));
            Assert.False(ScheduleClock.HasUpcoming(times, 1100));
        }

        [Fact]
        public void HasUpcoming_MixedFormatNonePassed()
        {
            var times = new List<int> { 2000, 2200, 100, 300 };

            Assert.True(ScheduleClock.HasUpcoming(times, 900));
            Assert.True(ScheduleClock.HasUpcoming(times, 2300));
        }

        [Fact]
        public void HasUpcoming_MixedFormatAfterMidnight()
        {
            var times = new List<int> { 2000, 2200, 100, 300 };

            Assert.True(ScheduleClock.HasUpcoming(times, 2400));
            Assert.True(ScheduleClock.HasUpcoming(times, 2500));
            Assert.True(ScheduleClock.HasUpcoming(times, 2600));
        }

        [Fact]
        public void HasUpcoming_MixedFormatAllPassed()
        {
            var times = new List<int> { 2000, 2200, 100, 300 };

            Assert.False(ScheduleClock.HasUpcoming(times, 2700));
        }

        [Fact]
        public void TryGetNextSpanStop_MixedFormatAcrossMidnight()
        {
            var spans = new List<ScheduleSpan>
            {
                Span(2000, "Saloon"),
                Span(2200, "Town"),
                Span(100, "Beach"),
                Span(300, "Farm")
            };

            Assert.True(ScheduleSpanPicker.TryGetNextSpanStop(spans, 2100,
                out int time, out string location));
            Assert.Equal(2200, time);
            Assert.Equal("Town", location);

            Assert.True(ScheduleSpanPicker.TryGetNextSpanStop(spans, 2300,
                out time, out location));
            Assert.Equal(100, time);
            Assert.Equal("Beach", location);

            Assert.True(ScheduleSpanPicker.TryGetNextSpanStop(spans, 2500,
                out time, out location));
            Assert.Equal(300, time);
            Assert.Equal("Farm", location);

            Assert.False(ScheduleSpanPicker.TryGetNextSpanStop(spans, 2700, out _, out _));
        }

        [Fact]
        public void TryGetNextSpanStop_MidnightBoundaryInBothFormats()
        {
            Assert.True(ScheduleSpanPicker.TryGetNextSpanStop(
                new List<ScheduleSpan> { Span(2400, "Town") }, 2350, out int time, out _));
            Assert.Equal(2400, time);

            Assert.True(ScheduleSpanPicker.TryGetNextSpanStop(
                new List<ScheduleSpan> { Span(0, "Town") }, 2350, out time, out _));
            Assert.Equal(0, time);
        }

        [Fact]
        public void TryGetSpanAt_StaySpanCrossingMidnight()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(2200, 100, "Home"),
                Range(100, 300, "Town")
            };

            Assert.True(ScheduleSpanPicker.TryGetSpanAt(spans, 2350, out string location));
            Assert.Equal("Home", location);

            Assert.True(ScheduleSpanPicker.TryGetSpanAt(spans, 2500, out location));
            Assert.Equal("Town", location);
        }

        [Fact]
        public void TryGetStay_CrossingMidnightReturnsCurrentSpanAndNextChange()
        {
            var spans = new List<ScheduleSpan>
            {
                Range(2200, 100, "Home"),
                Range(100, 300, "Town")
            };

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 2450,
                out string location, out int endTime, out string destination));
            Assert.Equal("Home", location);
            Assert.Equal(100, endTime);
            Assert.Equal("Town", destination);

            Assert.True(ScheduleSpanPicker.TryGetStay(spans, 2500,
                out location, out endTime, out destination));
            Assert.Equal("Town", location);
            Assert.Equal(0, endTime);
            Assert.Null(destination);
        }

        [Fact]
        public void TryPick_MixedFormatAfterMidnight()
        {
            var entries = new List<(int, string)>
            {
                (2000, "Saloon"),
                (2200, "Town"),
                (100, "Beach"),
                (300, "Farm")
            };

            Assert.True(NextSchedulePicker.TryPick(entries, 2300, out int time, out string location));
            Assert.Equal(100, time);
            Assert.Equal("Beach", location);

            Assert.True(NextSchedulePicker.TryPick(entries, 2400, out time, out location));
            Assert.Equal(100, time);

            Assert.True(NextSchedulePicker.TryPick(entries, 2500, out time, out location));
            Assert.Equal(300, time);
            Assert.Equal("Farm", location);

            Assert.False(NextSchedulePicker.TryPick(entries, 2700, out _, out _));
        }

        [Fact]
        public void TryPick_SingleEntryBeforeAtAndAfterItsTime()
        {
            var entries = new List<(int, string)> { (1000, "Town") };

            Assert.True(NextSchedulePicker.TryPick(entries, 900, out int time, out _));
            Assert.Equal(1000, time);
            Assert.False(NextSchedulePicker.TryPick(entries, 1000, out _, out _));
            Assert.False(NextSchedulePicker.TryPick(entries, 1100, out _, out _));
        }

        [Fact]
        public void TryGetStayUntil_MixedFormatEndsStayAtAfterMidnightEntry()
        {
            var entries = new List<(int, string)>
            {
                (2000, "Home"),
                (2200, "Home"),
                (100, "Town")
            };

            Assert.True(NextSchedulePicker.TryGetStayUntil(entries, 2100, "Home",
                out int until));
            Assert.Equal(100, until);
        }

        [Fact]
        public void ScheduleView_MixedFormatShowsCurrentStayAndNextStop()
        {
            var spans = ScheduleSpanGrouper.Group(new List<(int, string)>
            {
                (2000, "Saloon"),
                (2200, "Town"),
                (100, "Beach"),
                (300, "Farm")
            });

            var view = ScheduleView.Create(spans, 2300, "Town");

            Assert.True(view.Current.HasValue);
            Assert.Equal("Town", view.Current.Value.Location);
            Assert.False(view.Current.Value.IsPast);
            Assert.True(view.Next.HasValue);
            Assert.Equal(100, view.Next.Value.Start);
            Assert.Equal("Beach", view.Next.Value.Location);
        }

        [Fact]
        public void LocationEvents_MixedFormatReportsAfterMidnightArrival()
        {
            var npcs = new List<(string Npc, IReadOnlyList<ScheduleSpan> Spans)>
            {
                ("Abigail", new List<ScheduleSpan>
                {
                    Range(2200, 100, "Home"),
                    Range(100, 300, "Town")
                })
            };

            var events = LocationEventBuilder.Build("Town", 2300, npcs);

            var arrival = Assert.Single(events);
            Assert.Equal(LocationEventKind.Arrive, arrival.Kind);
            Assert.Equal(100, arrival.Time);
            Assert.Equal(120, arrival.MinutesLeft);
        }

        [Fact]
        public void RouteStepIndex_MixedFormatPicksStepAroundMidnight()
        {
            var keys = new List<int> { 2000, 2200, 100, 300 };

            Assert.Equal(1, RouteStepIndex.AtTime(keys, 2300));
            Assert.Equal(2, RouteStepIndex.AtTime(keys, 2500));
            Assert.Equal(3, RouteStepIndex.AtTime(keys, 2700));
        }

        [Fact]
        public void GetStepKeys_SortsMixedFormatChronologically()
        {
            var store = new NpcPathStore();
            store.TimedDayPaths["Abigail"] =
                new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
                {
                    [2000] = Segments("Town"),
                    [2200] = Segments("Town"),
                    [100] = Segments("Beach"),
                    [300] = Segments("Town")
                };

            Assert.Equal(new[] { 2000, 2200, 100, 300 },
                store.GetStepKeys("Abigail"));
        }

        [Fact]
        public void GetKeys_TimeFilterKeepsStepsUpToTheHour()
        {
            var store = new NpcPathStore();
            store.TimedDayPaths["Abigail"] =
                new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
                {
                    [1800] = Segments("Town"),
                    [2000] = Segments("Town"),
                    [2200] = Segments("Town"),
                    [100] = Segments("Beach")
                };

            var keys = store.GetStepKeys("Abigail");

            Assert.Equal(new[] { 1800, 2000 }, RouteTimeFilter.KeysUpToTime(keys, 2000));

            // 26:00 по часам расписания позже 01:00 следующего дня — шаг остаётся.
            Assert.Equal(new[] { 1800, 2000, 2200, 100 }, RouteTimeFilter.KeysUpToTime(keys, 2600));
            Assert.Empty(RouteTimeFilter.KeysUpToTime(keys, 600));

            Assert.Equal(new[] { 1800, 2000, 2200, 100 }, RouteTimeFilter.KeysUpToTime(keys, -1));
        }

        [Fact]
        public void DepartureAlert_MixedFormatStayEndsAtAfterMidnightEntry()
        {
            var store = new NpcPathStore();
            store.TimedDayPaths["Abigail"] =
                new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
                {
                    [2000] = Segments("Farm"),
                    [2200] = Segments("Town"),
                    [100] = Segments("Beach"),
                    [300] = Segments("Farm")
                };

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "Town", 2300,
                out var notice));
            Assert.True(notice.HereNow);
            Assert.Equal(100, notice.Time);
            Assert.Equal("Beach", notice.Direction);
            Assert.Equal(120, notice.MinutesLeft);
        }

        [Fact]
        public void TryPickNextPoint_MixedFormatFindsMoveAfterMidnight()
        {
            var entries = new List<(int, string, int, int)>
            {
                (2000, "Town", 5, 5),
                (2200, "Town", 5, 5),
                (100, "Town", 6, 5)
            };

            Assert.True(NextSchedulePicker.TryPickNextPoint(entries, 2100, "Town", null,
                out int time, out string location));
            Assert.Equal(100, time);
            Assert.Equal("Town", location);
        }
    }
}
