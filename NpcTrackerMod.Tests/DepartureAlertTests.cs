using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class DepartureAlertTests
    {
        private static NpcPathStore Store(params (int Time, string[] Locations)[] entries)
        {
            var store = new NpcPathStore();
            var timed = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>();

            foreach (var entry in entries)
            {
                var segments = new Dictionary<string, HashSet<TilePoint>>();
                foreach (string location in entry.Locations)
                    segments[location] = new HashSet<TilePoint> { new TilePoint(1, 1) };
                timed[entry.Time] = segments;
            }

            store.TimedDayPaths["Abigail"] = timed;
            return store;
        }

        [Fact]
        public void TryGet_ReturnsDepartureWithinTenMinutes()
        {
            var store = Store(
                (900, new[] { "Farm" }),
                (1000, new[] { "Farm", "Town" }));

            Assert.True(DepartureAlert.TryGet(store, "Abigail", "Farm", 950, 10,
                out var notice));
            Assert.Equal(1000, notice.Time);
            Assert.Equal("Town", notice.Location);
            Assert.Equal(10, notice.MinutesLeft);
        }

        [Fact]
        public void TryGet_IgnoresLaterDeparture()
        {
            var store = Store(
                (1000, new[] { "Farm", "Town" }),
                (1200, new[] { "Farm", "Beach" }));

            Assert.True(DepartureAlert.TryGet(store, "Abigail", "Farm", 950, 10,
                out var notice));
            Assert.Equal(1000, notice.Time);
        }

        [Fact]
        public void TryGet_ReturnsFalseWhenOnlySameLocationRemains()
        {
            var store = Store((1000, new[] { "Farm" }));

            Assert.False(DepartureAlert.TryGet(store, "Abigail", "Farm", 950, 10,
                out _));
        }

        [Fact]
        public void TryGet_ReturnsFalseWhenDepartureIsTooFarAway()
        {
            var store = Store((1200, new[] { "Farm", "Town" }));

            Assert.False(DepartureAlert.TryGet(store, "Abigail", "Farm", 900, 10,
                out _));
        }

        [Fact]
        public void TryGet_HandlesMissingStoreAndNpc()
        {
            Assert.False(DepartureAlert.TryGet(null, "Abigail", "Farm", 950, 10, out _));
            Assert.False(DepartureAlert.TryGet(new NpcPathStore(), "Abigail", "Farm", 950, 10, out _));
        }

        [Fact]
        public void TryGetMeeting_CurrentStayReturnsEndAndDirection()
        {
            var store = Store(
                (900, new[] { "Farm" }),
                (1000, new[] { "Town" }));

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "Farm", 950,
                out var notice));
            Assert.True(notice.HereNow);
            Assert.Equal(1000, notice.Time);
            Assert.Equal("Town", notice.Direction);
            Assert.Equal(10, notice.MinutesLeft);
        }

        [Fact]
        public void TryGetMeeting_FutureArrivalReturnsTimeAndDirection()
        {
            var store = Store(
                (900, new[] { "Farm" }),
                (1000, new[] { "Town" }),
                (1200, new[] { "Beach" }));

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "Town", 900,
                out var notice));
            Assert.False(notice.HereNow);
            Assert.Equal(1000, notice.Time);
            Assert.Equal("Beach", notice.Direction);
            Assert.Equal(60, notice.MinutesLeft);
        }

        [Fact]
        public void TryGetMeeting_ReturnsFalseWithoutMatchingLocation()
        {
            var store = Store((900, new[] { "Farm" }));

            Assert.False(DepartureAlert.TryGetMeeting(store, "Abigail", "Town", 800, out _));
        }

        [Fact]
        public void TryGetMeeting_CurrentStayAtLastKnownSlotHasNoDirection()
        {
            var store = Store(
                (900, new[] { "Farm" }),
                (1200, new[] { "Farm" }));

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "Farm", 950,
                out var notice));
            Assert.True(notice.HereNow);
            Assert.Equal(1200, notice.Time);
            Assert.Null(notice.Direction);
            Assert.Equal(130, notice.MinutesLeft);
        }

        [Fact]
        public void TryGetMeeting_CurrentStayPastLastSlotCountsZeroMinutes()
        {
            var store = Store((900, new[] { "Farm" }));

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "Farm", 1000,
                out var notice));
            Assert.True(notice.HereNow);
            Assert.Equal(1000, notice.Time);
            Assert.Null(notice.Direction);
            Assert.Equal(0, notice.MinutesLeft);
        }

        [Fact]
        public void TryGetMeeting_FutureArrivalAtLastSlotHasNoDirection()
        {
            var store = Store((1000, new[] { "Town" }));

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "Town", 900,
                out var notice));
            Assert.False(notice.HereNow);
            Assert.Equal(1000, notice.Time);
            Assert.Null(notice.Direction);
            Assert.Equal(60, notice.MinutesLeft);
        }

        [Fact]
        public void TryGetMeeting_MatchesLocationCaseInsensitively()
        {
            var store = Store(
                (900, new[] { "Farm" }),
                (1000, new[] { "Town" }));

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "farm", 950,
                out var notice));
            Assert.Equal("Town", notice.Direction);
            Assert.Equal(10, notice.MinutesLeft);
        }

        [Fact]
        public void TryGetMeeting_HandlesMissingInput()
        {
            Assert.False(DepartureAlert.TryGetMeeting(null, "Abigail", "Farm", 950, out _));
            Assert.False(DepartureAlert.TryGetMeeting(new NpcPathStore(), "Abigail", "Farm", 950, out _));
            Assert.False(DepartureAlert.TryGetMeeting(Store((900, new[] { "Farm" })),
                "Abigail", null, 950, out _));
        }

        // 01:00 записан и как 2500, и как 100: оба варианта обязаны дать 90 минут, а не 0.
        [Theory]
        [InlineData(100)]
        [InlineData(2500)]
        public void TryGet_CountsDepartureAfterMidnight(int departure)
        {
            var store = Store(
                (2330, new[] { "Farm" }),
                (departure, new[] { "Farm", "Town" }));

            Assert.True(DepartureAlert.TryGet(store, "Abigail", "Farm", 2330, 120,
                out var notice));
            Assert.Equal(departure, notice.Time);
            Assert.Equal("Town", notice.Location);
            Assert.Equal(90, notice.MinutesLeft);
        }

        [Fact]
        public void TryGetMeeting_CurrentStayAfterMidnightCountsNinetyMinutes()
        {
            var store = Store(
                (2330, new[] { "Farm" }),
                (2500, new[] { "Town" }));

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "Farm", 2330,
                out var notice));
            Assert.True(notice.HereNow);
            Assert.Equal(2500, notice.Time);
            Assert.Equal("Town", notice.Direction);
            Assert.Equal(90, notice.MinutesLeft);
        }

        [Fact]
        public void TryGet_breaks_equal_remaining_minutes_by_earliest_time()
        {
            var store = Store(
                (2500, new[] { "Farm", "Beach" }),
                (100, new[] { "Farm", "Town" }));

            Assert.True(DepartureAlert.TryGet(store, "Abigail", "Farm", 2400, 60,
                out var notice));
            Assert.Equal(100, notice.Time);
            Assert.Equal("Town", notice.Location);
            Assert.Equal(60, notice.MinutesLeft);
        }

        [Fact]
        public void TryGet_CrossesMidnight()
        {
            var store = Store((20, new[] { "Farm", "Town" }));

            Assert.True(DepartureAlert.TryGet(store, "Abigail", "Farm", 2350, 60,
                out var notice));
            Assert.Equal(20, notice.Time);
            Assert.Equal("Town", notice.Location);
            Assert.Equal(30, notice.MinutesLeft);
        }

        // Маршрут из нескольких сегментов: цель — конечная точка перехода, а не промежуточная локация.
        [Fact]
        public void TryGet_MultiSegmentTransition_ReportsFinalDestination()
        {
            var store = Store((1000, new[] { "Farm", "BusStop", "Town" }));

            Assert.True(DepartureAlert.TryGet(store, "Abigail", "Farm", 950, 10,
                out var notice));
            Assert.Equal("Town", notice.Location);
        }

        // Слот ухода начинается в текущей локации: пребывание кончается им, а не следующим слотом.
        [Fact]
        public void TryGetMeeting_DepartureSlotStartingHereEndsStay()
        {
            var store = Store(
                (900, new[] { "Farm" }),
                (1000, new[] { "Farm", "BusStop", "Town" }),
                (1200, new[] { "Town" }));

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "Farm", 950,
                out var notice));
            Assert.True(notice.HereNow);
            Assert.Equal(1000, notice.Time);
            Assert.Equal("Town", notice.Direction);
            Assert.Equal(10, notice.MinutesLeft);
        }

        // Возврат в уже посещённую локацию: цель — конец прохода, а не последний ключ карты сегментов.
        [Fact]
        public void TryGet_RevisitInOneSlot_ReportsRecordedEndLocation()
        {
            var store = Store((1000, new[] { "Town", "BusStop" }));
            store.TimedDaySteps["Abigail"] = new Dictionary<int, Dictionary<string, List<TilePoint>>>
            {
                [1000] = new Dictionary<string, List<TilePoint>>
                {
                    ["Town"] = new List<TilePoint> { new TilePoint(1, 1), new TilePoint(3, 3) },
                    ["BusStop"] = new List<TilePoint> { new TilePoint(2, 2) }
                }
            };
            store.SetDayDestination("Abigail", 1000, "Town");

            Assert.True(DepartureAlert.TryGet(store, "Abigail", "Farm", 950, 10,
                out var notice));
            Assert.Equal("Town", notice.Location);

            Assert.True(DepartureAlert.TryGetMeeting(store, "Abigail", "Town", 1100,
                out var meeting));
            Assert.True(meeting.HereNow);
        }

        // Чужой или устаревший конец шага не даёт ложную цель: такой локации нет в сегментах шага.
        [Fact]
        public void TryGet_ForeignDestinationNotInStep_FallsBackToLastSegment()
        {
            var store = Store((1000, new[] { "Farm", "BusStop", "Town" }));
            store.SetDayDestination("Abigail", 1000, "Beach");

            Assert.True(DepartureAlert.TryGet(store, "Abigail", "Farm", 950, 10,
                out var notice));
            Assert.Equal("Town", notice.Location);
        }

        // После слота ухода NPC уже не здесь, даже если маршрут начинался в этой локации.
        [Fact]
        public void TryGetMeeting_AfterDepartureIsNotHereNow()
        {
            var store = Store(
                (900, new[] { "Farm" }),
                (1000, new[] { "Farm", "Town" }),
                (1200, new[] { "Town" }));

            Assert.False(DepartureAlert.TryGetMeeting(store, "Abigail", "Farm", 1100, out _));
        }
    }
}
