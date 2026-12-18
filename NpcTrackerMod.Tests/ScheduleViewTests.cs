using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleViewTests
    {
        private static List<ScheduleSpan> Spans(params (int Time, string Location)[] entries) =>
            ScheduleSpanGrouper.Group(entries);

        [Fact]
        public void BeforeFirstEntry_ShowsCurrentLocationUntilNextStayEnds()
        {
            var view = ScheduleView.Create(Spans((700, "SeedShop"), (2300, "SeedShop")), 600, "SeedShop");

            Assert.True(view.Current.HasValue);
            Assert.True(view.Current.Value.UntilOnly);
            Assert.Equal(600, view.Current.Value.Start);
            Assert.Equal(2300, view.Current.Value.End);
            Assert.False(view.Next.HasValue);
            Assert.Equal(0, view.HiddenRows);
        }

        [Fact]
        public void BeforeFirstEntry_WithNextDifferent_HidesOnlyRemainingRows()
        {
            var view = ScheduleView.Create(
                Spans((900, "SeedShop"), (1500, "Mountain"), (2000, "SeedShop")),
                600, "SeedShop");

            Assert.True(view.Current.Value.UntilOnly);
            Assert.Equal(1500, view.Current.Value.End);
            Assert.Equal(1500, view.Next.Value.Start);
            Assert.Equal(1, view.HiddenRows);
        }

        [Fact]
        public void ActiveStay_ShowsFullIntervalAndNextDifferentLocation()
        {
            var view = ScheduleView.Create(
                Spans((900, "SeedShop"), (1500, "Mountain"), (2000, "SeedShop")),
                1200, "SeedShop");

            Assert.True(view.Current.HasValue);
            Assert.Equal(900, view.Current.Value.Start);
            Assert.Equal(1500, view.Current.Value.End);
            Assert.Equal("SeedShop", view.Current.Value.Location);
            Assert.True(view.Next.HasValue);
            Assert.Equal(1500, view.Next.Value.Start);
            Assert.Equal("Mountain", view.Next.Value.Location);
            Assert.Equal(1, view.HiddenRows);
        }

        [Fact]
        public void AfterLastEntry_ShowsLastStayAsPastInsteadOfDash()
        {
            var view = ScheduleView.Create(
                Spans((700, "SeedShop"), (2300, "SeedShop")), 2350, "SeedShop");

            Assert.True(view.Current.HasValue);
            Assert.True(view.Current.Value.IsPast);
            Assert.Equal(700, view.Current.Value.Start);
            Assert.Equal(2300, view.Current.Value.End);
            Assert.False(view.Next.HasValue);
            Assert.Equal(0, view.HiddenRows);
        }

        [Fact]
        public void SameLocationBetweenStops_IsSkippedInNext()
        {
            var view = ScheduleView.Create(
                Spans((900, "Town"), (1200, "Town"), (1500, "Beach"), (1800, "Town")),
                1000, "Town");

            Assert.True(view.Next.HasValue);
            Assert.Equal(1500, view.Next.Value.Start);
            Assert.Equal("Beach", view.Next.Value.Location);
        }

        [Fact]
        public void WithoutCurrentLocation_PromotesNextToCurrent()
        {
            var view = ScheduleView.Create(Spans((900, "Town"), (1500, "Beach")), 800, null);

            Assert.True(view.Current.HasValue);
            Assert.Equal("Town", view.Current.Value.Location);
            Assert.False(view.Next.HasValue);
            Assert.Equal(1, view.HiddenRows);
        }

        [Fact]
        public void WithoutCurrentLocation_SameTimeWarp_PromotesLastStop()
        {
            var view = ScheduleView.Create(Spans((900, "Town"), (900, "BusStop")), 800, null);

            Assert.True(view.Current.HasValue);
            Assert.Equal("BusStop", view.Current.Value.Location);
            Assert.Equal(900, view.Current.Value.Start);
            Assert.False(view.Next.HasValue);
        }

        [Fact]
        public void SameTimeWarp_NextStopIsLastLocation()
        {
            var view = ScheduleView.Create(
                Spans((800, "Farm"), (900, "Town"), (900, "BusStop"), (1000, "Saloon")),
                850, "Farm");

            Assert.True(view.Current.HasValue);
            Assert.Equal("Farm", view.Current.Value.Location);
            Assert.True(view.Next.HasValue);
            Assert.Equal(900, view.Next.Value.Start);
            Assert.Equal("BusStop", view.Next.Value.Location);
        }

        [Fact]
        public void EmptyScheduleWithoutLocation_HasNoQuickStops()
        {
            var view = ScheduleView.Create(new List<ScheduleSpan>(), 1200, null);

            Assert.False(view.Current.HasValue);
            Assert.False(view.Next.HasValue);
            Assert.Equal(0, view.HiddenRows);
        }

        [Fact]
        public void EmptyScheduleWithLocation_ShowsNowStop()
        {
            var view = ScheduleView.Create(new List<ScheduleSpan>(), 1200, "Farm");

            Assert.True(view.Current.HasValue);
            Assert.True(view.Current.Value.NowOnly);
            Assert.Equal("Farm", view.Current.Value.Location);
            Assert.Equal(0, view.HiddenRows);
        }
    }
}
