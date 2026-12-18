using System;
using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class LocationEventTests
    {
        private static ScheduleSpan Span(int start, int end, string location) =>
            new ScheduleSpan(start, end, location);

        private static List<(string Npc, IReadOnlyList<ScheduleSpan> Spans)> Npcs(
            params (string Npc, List<ScheduleSpan> Spans)[] items) =>
            items.Select(item => (item.Npc, (IReadOnlyList<ScheduleSpan>)item.Spans)).ToList();

        [Fact]
        public void Build_marksCurrentVisitorWithoutFutureEvents()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan> { Span(600, 1200, "Town") }));

            var events = LocationEventBuilder.Build("Town", 900, npcs);

            var only = Assert.Single(events);
            Assert.Equal(LocationEventKind.Here, only.Kind);
            Assert.Equal("Abigail", only.NpcName);
            Assert.Equal(0, only.MinutesLeft);
        }

        [Fact]
        public void Build_reportsArrivalAndDeparture()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan>
            {
                Span(600, 900, "Farm"),
                Span(900, 1500, "Town"),
                Span(1500, 2000, "Beach"),
            }));

            var events = LocationEventBuilder.Build("Town", 700, npcs);

            Assert.Equal(2, events.Count);
            Assert.Equal(LocationEventKind.Arrive, events[0].Kind);
            Assert.Equal(900, events[0].Time);
            Assert.Equal(120, events[0].MinutesLeft);
            Assert.Equal("Farm", events[0].From);
            Assert.Equal("Town", events[0].To);

            Assert.Equal(LocationEventKind.Leave, events[1].Kind);
            Assert.Equal(1500, events[1].Time);
            Assert.Equal(480, events[1].MinutesLeft);
            Assert.Equal("Town", events[1].From);
            Assert.Equal("Beach", events[1].To);
        }

        [Fact]
        public void Build_ignoresTransitionsInsideTheSameLocation()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan>
            {
                Span(600, 900, "Town"),
                Span(900, 1200, "Town"),
                Span(1200, 1500, "Town"),
            }));

            var events = LocationEventBuilder.Build("Town", 700, npcs);

            Assert.Equal(LocationEventKind.Here, Assert.Single(events).Kind);
        }

        [Fact]
        public void Build_skipsPastTransitions()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan>
            {
                Span(600, 900, "Farm"),
                Span(900, 1500, "Town"),
                Span(1500, 2000, "Beach"),
            }));

            Assert.Empty(LocationEventBuilder.Build("Town", 1600, npcs));
        }

        [Fact]
        public void Build_deduplicatesRepeatedTransitions()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan>
            {
                Span(600, 900, "Farm"),
                Span(900, 1200, "Town"),
                Span(600, 700, "Farm"),
                Span(900, 1000, "Town"),
            }));

            var events = LocationEventBuilder.Build("Town", 600, npcs);

            Assert.Equal(LocationEventKind.Arrive, Assert.Single(events).Kind);
            Assert.Equal(900, events[0].Time);
        }

        [Fact]
        public void Build_putsCurrentVisitorsFirstThenByTime()
        {
            var npcs = Npcs(
                ("Abigail", new List<ScheduleSpan>
                {
                    Span(600, 900, "Farm"),
                    Span(900, 1200, "Town"),
                }),
                ("Sam", new List<ScheduleSpan> { Span(600, 1200, "Town") }));

            var events = LocationEventBuilder.Build("Town", 700, npcs);

            Assert.Equal(2, events.Count);
            Assert.Equal("Sam", events[0].NpcName);
            Assert.Equal(LocationEventKind.Here, events[0].Kind);
            Assert.Equal(LocationEventKind.Arrive, events[1].Kind);
        }

        [Fact]
        public void Build_mapsAfterMidnightSelectionToTheSameSpan()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan> { Span(100, 300, "Town") }));

            var only = Assert.Single(LocationEventBuilder.Build("Town", 2500, npcs));

            Assert.Equal(LocationEventKind.Here, only.Kind);
            Assert.Equal(2500, only.Time);
        }

        [Fact]
        public void Build_countsMinutesAcrossMidnight()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan>
            {
                Span(100, 300, "Town"),
                Span(2600, 2800, "Beach"),
            }));

            var only = Assert.Single(LocationEventBuilder.Build("Beach", 2500, npcs));

            Assert.Equal(LocationEventKind.Arrive, only.Kind);
            Assert.Equal(60, only.MinutesLeft);
        }

        [Fact]
        public void Build_comparesLocationsTrimmedAndCaseInsensitive()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan> { Span(600, 1200, " Town ") }));

            Assert.Equal(LocationEventKind.Here,
                Assert.Single(LocationEventBuilder.Build("town", 700, npcs)).Kind);
        }

        [Fact]
        public void Build_skipsNpcsWithoutSpansAndDuplicates()
        {
            var npcs = Npcs(
                ("Abigail", new List<ScheduleSpan>()),
                ("Sam", new List<ScheduleSpan> { Span(600, 1200, "Town") }),
                ("Sam", new List<ScheduleSpan> { Span(600, 1200, "Town") }));

            Assert.Single(LocationEventBuilder.Build("Town", 700, npcs));
        }

        [Fact]
        public void Build_returnsEmptyForMissingInput()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan> { Span(600, 1200, "Town") }));

            Assert.Empty(LocationEventBuilder.Build(null, 700, npcs));
            Assert.Empty(LocationEventBuilder.Build("", 700, npcs));
            Assert.Empty(LocationEventBuilder.Build("Town", 700, null));
        }

        [Fact]
        public void Build_marksOpenEndedLastSpanVisitorHere()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan> { Span(600, 600, "Town") }));

            var only = Assert.Single(LocationEventBuilder.Build("Town", 900, npcs));

            Assert.Equal(LocationEventKind.Here, only.Kind);
            Assert.Equal("Abigail", only.NpcName);
        }

        [Fact]
        public void Build_keepsPresentVisitorWithoutSpans()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan>()));

            var only = Assert.Single(LocationEventBuilder.Build("Town", 700, npcs,
                new[] { "Abigail" }));

            Assert.Equal(LocationEventKind.Here, only.Kind);
            Assert.Equal("Abigail", only.NpcName);
        }

        [Fact]
        public void Build_prefersPresentLocationOverTheSpan()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan> { Span(800, 900, "Farm") }));

            var only = Assert.Single(LocationEventBuilder.Build("Town", 700, npcs,
                new[] { "Abigail" }));

            Assert.Equal(LocationEventKind.Here, only.Kind);
        }

        [Fact]
        public void Build_deduplicatesPresentVisitorWithSpan()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan> { Span(600, 600, "Town") }));

            var only = Assert.Single(LocationEventBuilder.Build("Town", 900, npcs,
                new[] { "Abigail" }));

            Assert.Equal(LocationEventKind.Here, only.Kind);
        }

        [Fact]
        public void Build_includesPresentNameMissingFromNpcs()
        {
            var npcs = Npcs(("Sam", new List<ScheduleSpan> { Span(600, 1200, "Town") }));

            var events = LocationEventBuilder.Build("Town", 700, npcs, new[] { "Leah" });

            Assert.Equal(2, events.Count);
            Assert.All(events, item => Assert.Equal(LocationEventKind.Here, item.Kind));
            Assert.Contains(events, item => item.NpcName == "Leah");
        }

        [Fact]
        public void LocationNames_returnsSortedUniqueNames()
        {
            var npcs = Npcs(
                ("Abigail", new List<ScheduleSpan>
                {
                    Span(600, 900, "Town"),
                    Span(900, 1200, "Beach"),
                    Span(1200, 1300, ""),
                }),
                ("Sam", new List<ScheduleSpan> { Span(600, 1200, "Town") }));

            Assert.Equal(new[] { "Beach", "Town" }, LocationEventBuilder.LocationNames(npcs));
        }

        [Fact]
        public void LocationNames_skipsWarpRooms()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan>
            {
                Span(600, 900, "Town"),
                Span(900, 1000, "Brock Warp Room"),
                Span(1000, 1100, "Alesia_Warp_Room"),
            }));

            Assert.Equal(new[] { "Town" }, LocationEventBuilder.LocationNames(npcs));
        }

        // Список выбора локаций идёт по алфавиту показанных имён, а не внутренних.
        [Fact]
        public void LocationNames_sortsByDisplayName()
        {
            var npcs = Npcs(
                ("Abigail", new List<ScheduleSpan>
                {
                    Span(600, 900, "Custom_Ridgeside_Ridge"),
                    Span(900, 1200, "Town"),
                    Span(1200, 1300, "SeedShop"),
                }));

            var names = LocationEventBuilder.LocationNames(npcs, null,
                name => name == "Custom_Ridgeside_Ridge" ? "Ridgeside"
                    : name == "Town" ? "City"
                    : "Shop");

            Assert.Equal(new[] { "Town", "Custom_Ridgeside_Ridge", "SeedShop" }, names);
        }

        [Fact]
        public void LocationNames_sameDisplayName_FallsBackToInternalOrder()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan>
            {
                Span(600, 900, "Town"),
                Span(900, 1200, "Beach"),
            }));

            var names = LocationEventBuilder.LocationNames(npcs, null, _ => "Место");

            Assert.Equal(new[] { "Beach", "Town" }, names);
        }

        [Fact]
        public void LocationNames_trimsAndDeduplicatesWhitespaceAroundNames()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan>
            {
                Span(600, 900, " Town "),
                Span(900, 1000, "Town"),
                Span(1000, 1100, " Beach "),
            }));

            var names = LocationEventBuilder.LocationNames(npcs, new[] { " Farm ", "Town " });

            Assert.Equal(new[] { "Beach", "Farm", "Town" }, names);
        }

        [Fact]
        public void LocationNames_returnsEmptyForNull()
        {
            Assert.Empty(LocationEventBuilder.LocationNames(null));
        }

        [Fact]
        public void LocationNames_addsCurrentLocationsWithoutDuplicates()
        {
            var npcs = Npcs(("Abigail", new List<ScheduleSpan> { Span(600, 900, "Town") }));

            var names = LocationEventBuilder.LocationNames(npcs,
                new[] { "Farm", "Town", "Brock Warp Room", null });

            Assert.Equal(new[] { "Farm", "Town" }, names);
        }

        [Fact]
        public void Build_homeSpanBeforeFirstEntry_ShowsVisitorHomeAndArrival()
        {
            var spans = ScheduleSpanGrouper.WithHomeStart(
                new List<ScheduleSpan> { Span(900, 1200, "Town") }, "JoshuaHouse");
            var npcs = Npcs(("Joshua", spans));

            var home = LocationEventBuilder.Build("JoshuaHouse", 700, npcs);
            Assert.Equal(2, home.Count);
            Assert.Equal(LocationEventKind.Here, home[0].Kind);
            Assert.Equal(LocationEventKind.Leave, home[1].Kind);
            Assert.Equal(900, home[1].Time);

            var town = Assert.Single(LocationEventBuilder.Build("Town", 700, npcs));
            Assert.Equal(LocationEventKind.Arrive, town.Kind);
            Assert.Equal(900, town.Time);
            Assert.Equal(120, town.MinutesLeft);
        }
    }
}
