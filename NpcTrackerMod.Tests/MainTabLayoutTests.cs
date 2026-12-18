using System;
using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Core;
using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class MainTabLayoutTests
    {
        // Подмена локализации: запоминает ключ и токены, чтобы проверить выбор формы.
        private sealed class Translation
        {
            public string Key;
            public object Tokens;

            public string Get(string key, object tokens)
            {
                Key = key;
                Tokens = tokens;
                return key;
            }
        }

        private static int Token(Translation translation, string name) =>
            (int)translation.Tokens.GetType().GetProperty(name).GetValue(translation.Tokens);

        [Theory]
        [InlineData(0)]
        [InlineData(59)]
        public void MinutesLabel_under_hour_keeps_minutes(int minutes)
        {
            var translation = new Translation();

            Assert.Equal("settings.notifications.minutes",
                MainTabLayout.MinutesLabel(minutes, translation.Get));
            Assert.Equal("settings.notifications.minutes", translation.Key);
            Assert.Equal(minutes, Token(translation, "minutes"));
        }

        [Theory]
        [InlineData(60, 1)]
        [InlineData(1440, 24)]
        public void MinutesLabel_whole_hours_skip_zero_remainder(int minutes, int hours)
        {
            var translation = new Translation();

            Assert.Equal("main.now.hours", MainTabLayout.MinutesLabel(minutes, translation.Get));
            Assert.Equal(hours, Token(translation, "hours"));
        }

        [Fact]
        public void MinutesLabel_ninety_is_hour_and_thirty()
        {
            var translation = new Translation();

            Assert.Equal("main.now.hoursMinutes",
                MainTabLayout.MinutesLabel(90, translation.Get));
            Assert.Equal(1, Token(translation, "hours"));
            Assert.Equal(30, Token(translation, "minutes"));
        }

        [Theory]
        [InlineData(61, 1, 1)]
        [InlineData(119, 1, 59)]
        [InlineData(1439, 23, 59)]
        public void MinutesLabel_counts_hours_past_sixty(int minutes, int hours, int rest)
        {
            var translation = new Translation();

            Assert.Equal("main.now.hoursMinutes",
                MainTabLayout.MinutesLabel(minutes, translation.Get));
            Assert.Equal(hours, Token(translation, "hours"));
            Assert.Equal(rest, Token(translation, "minutes"));
        }

        [Fact]
        public void MinutesLabel_does_not_wrap_past_a_day()
        {
            var translation = new Translation();

            Assert.Equal("main.now.hours", MainTabLayout.MinutesLabel(1500, translation.Get));
            Assert.Equal(25, Token(translation, "hours"));
        }

        private static MainPresenceRow Presence(int? minutes, bool leaves) =>
            new MainPresenceRow("NPC", minutes, minutes.HasValue ? 1800 : 0,
                leaves ? "Town" : null, minutes.HasValue
                    ? (leaves ? MainRowKind.Leaves : MainRowKind.Moves)
                    : MainRowKind.Here);

        private static MainPresenceRow Finished(string name) =>
            new MainPresenceRow(name, null, 0, null, MainRowKind.Finished);

        [Fact]
        public void NearestHereRow_takesSmallestMinutes()
        {
            var rows = new List<MainPresenceRow>
            {
                Presence(40, true),
                Presence(10, false),
                Presence(20, true),
            };

            var nearest = MainTabLayout.NearestHereRow(rows);

            Assert.Equal(10, nearest.MinutesLeft);
            Assert.Equal(MainRowKind.Moves, nearest.Kind);
        }

        [Fact]
        public void NearestHereRow_ignoresRowsWithoutSchedule()
        {
            var rows = new List<MainPresenceRow>
            {
                new MainPresenceRow("NoPlan", 5, 1000, null, MainRowKind.NoSchedule),
                Presence(10, false),
            };

            var nearest = MainTabLayout.NearestHereRow(rows);

            Assert.Equal("NPC", nearest.NpcName);
            Assert.False(nearest.ScheduleMissing);
        }

        [Fact]
        public void NearestHereRow_fallsBackToFinishedSchedule()
        {
            var rows = new List<MainPresenceRow>
            {
                Presence(null, false),
                Finished("Done"),
            };

            var nearest = MainTabLayout.NearestHereRow(rows);

            Assert.Equal("Done", nearest.NpcName);
            Assert.True(nearest.ScheduleFinished);
        }

        [Fact]
        public void NearestHereRow_prefersTimedDepartureOverFinished()
        {
            var rows = new List<MainPresenceRow>
            {
                Finished("Done"),
                Presence(15, true),
            };

            Assert.Equal("NPC", MainTabLayout.NearestHereRow(rows).NpcName);
        }

        [Fact]
        public void NearestHereRow_emptyIsDefault() =>
            Assert.Null(MainTabLayout.NearestHereRow(null).NpcName);

        private static List<MainPresenceRow> LocationRows() => new List<MainPresenceRow>
        {
            new MainPresenceRow("Here", 30, 1800, null, MainRowKind.Here, "Town"),
            new MainPresenceRow("Mismatch", null, 0, null, MainRowKind.Here, "Town", "Beach"),
            new MainPresenceRow("NoPlan", null, 0, null, MainRowKind.NoSchedule, "Town"),
            new MainPresenceRow("Arrive", 10, 1300, "Town", MainRowKind.Arrive, "Farm"),
            new MainPresenceRow("Leave", 20, 1400, "Beach", MainRowKind.Leaves, "Town"),
        };

        [Fact]
        public void CountLocationGroups_counts_here_including_no_schedule_and_mismatch()
        {
            var counts = MainTabLayout.CountLocationGroups(LocationRows());

            Assert.Equal(3, counts.Here);
            Assert.Equal(1, counts.Arrive);
            Assert.Equal(1, counts.Leave);
        }

        [Fact]
        public void FilterLocationRows_here_keeps_no_schedule_rows()
        {
            var filtered = MainTabLayout.FilterLocationRows(LocationRows(),
                MainLocationFilter.Here);

            Assert.Equal(new[] { "Here", "Mismatch", "NoPlan" },
                filtered.Select(row => row.NpcName));
        }

        [Fact]
        public void FilterLocationRows_all_keeps_source_order()
        {
            var filtered = MainTabLayout.FilterLocationRows(LocationRows(),
                MainLocationFilter.All);

            Assert.Equal(new[] { "Here", "Mismatch", "NoPlan", "Arrive", "Leave" },
                filtered.Select(row => row.NpcName));
        }

        [Fact]
        public void PlaceSummary_countsEveryRowButOnlyDeparturesWithinHour()
        {
            var rows = new List<MainPresenceRow>
            {
                Presence(20, true),
                Presence(40, false),
                Presence(61, true),
                Presence(null, false),
                Finished("Done"),
            };

            var summary = MainTabLayout.PlaceSummary(rows);

            Assert.Equal(5, summary.Count);
            Assert.Equal(1, summary.Leaving);
        }

        [Fact]
        public void PlaceSummary_nullIsZero()
        {
            var summary = MainTabLayout.PlaceSummary(null);

            Assert.Equal(0, summary.Count);
            Assert.Equal(0, summary.Leaving);
        }

        [Fact]
        public void MinutesLabel_requires_translator()
        {
            Assert.Throws<ArgumentNullException>(() => MainTabLayout.MinutesLabel(30, null));
        }

        [Theory]
        [InlineData(0, 420, 60, 14, 7)]
        [InlineData(0, 419, 60, 14, 6)]
        [InlineData(0, 59, 60, 14, 0)]
        [InlineData(0, 900, 60, 5, 5)]
        [InlineData(100, 900, 60, 14, 13)]
        public void ListRows_fits_rows_between_top_and_bottom(
            int listTop, int listBottom, int rowHeight, int maxRows, int expected)
        {
            Assert.Equal(expected,
                MainTabLayout.ListRows(listTop, listBottom, rowHeight, maxRows));
        }

        [Fact]
        public void ShowsCard_keeps_the_card_when_three_rows_fit()
        {
            Assert.True(MainTabLayout.ShowsCard(false, true, true));
            Assert.True(MainTabLayout.ShowsCard(true, false, false));
            Assert.True(MainTabLayout.ShowsCard(true, true, true));
            Assert.False(MainTabLayout.ShowsCard(true, true, false));
        }

        [Fact]
        public void ListRows_is_zero_when_no_full_row_fits()
        {
            Assert.Equal(0, MainTabLayout.ListRows(0, 63, 64, 14));
            Assert.Equal(0, MainTabLayout.ListRows(300, 200, 64, 14));
            Assert.Equal(0, MainTabLayout.ListRows(0, 900, 0, 14));
        }

        private static List<KeyValuePair<string, int>> Rows(params (string Name, int Minutes)[] rows)
        {
            var entries = new List<KeyValuePair<string, int>>(rows.Length);
            foreach (var row in rows)
                entries.Add(new KeyValuePair<string, int>(row.Name, row.Minutes));

            return entries;
        }

        [Fact]
        public void OrderRows_pins_target_first_even_when_it_leaves_last()
        {
            var rows = Rows(("Abigail", 5), ("Sebastian", 300), ("Sam", 60));

            Assert.Equal(new[] { "Sebastian", "Abigail", "Sam" },
                MainTabLayout.OrderRows(rows, "Sebastian"));
        }

        [Fact]
        public void OrderRows_sorts_by_stay_time_then_name()
        {
            var rows = Rows(("Sam", 60), ("Abigail", 5), ("Sebastian", 60), ("Pam", int.MaxValue));

            Assert.Equal(new[] { "Abigail", "Sam", "Sebastian", "Pam" },
                MainTabLayout.OrderRows(rows, null));
        }

        [Fact]
        public void OrderRows_ignores_target_outside_the_rows()
        {
            var rows = Rows(("Sam", 60), ("Abigail", 5));

            Assert.Equal(new[] { "Abigail", "Sam" }, MainTabLayout.OrderRows(rows, "Pam"));
        }

        [Fact]
        public void OrderRows_keeps_every_name_once()
        {
            var rows = Rows(("Abigail", 5), ("Sebastian", 300), ("Sam", 60));
            var ordered = MainTabLayout.OrderRows(rows, "Sebastian");

            Assert.Equal(3, ordered.Count);
            Assert.Equal(new[] { "Abigail", "Sam", "Sebastian" }, ordered.OrderBy(n => n).ToArray());
        }

        [Fact]
        public void OrderRows_empty_or_missing_rows_is_empty()
        {
            Assert.Empty(MainTabLayout.OrderRows(null, "Sam"));
            Assert.Empty(MainTabLayout.OrderRows(Rows(), "Sam"));
        }

        [Fact]
        public void OrderRows_single_row_is_its_own_target()
        {
            Assert.Equal(new[] { "Sam" }, MainTabLayout.OrderRows(Rows(("Sam", 60)), "Sam"));
        }

        [Fact]
        public void OrderTimeRows_sorts_by_nearest_change_and_keeps_unknown_last()
        {
            var rows = new[]
            {
                new MainPresenceRow("Late", null, 900, null, MainRowKind.Here),
                new MainPresenceRow("Unknown", null, 0, null, MainRowKind.UnknownLocation),
                new MainPresenceRow("Early", null, 700, null, MainRowKind.Here),
            };

            var ordered = MainTabLayout.OrderTimeRows(rows, 600, null);

            Assert.Equal(new[] { "Early", "Late", "Unknown" },
                ordered.Select(row => row.NpcName).ToArray());
        }

        [Fact]
        public void OrderTimeRows_pins_selected_in_stable_order()
        {
            var rows = new[]
            {
                new MainPresenceRow("Early", null, 700, null, MainRowKind.Here),
                new MainPresenceRow("Late", null, 900, null, MainRowKind.Here),
                new MainPresenceRow("Middle", null, 800, null, MainRowKind.Here),
            };

            var ordered = MainTabLayout.OrderTimeRows(rows, 600, new[] { "Late", "Early" });

            Assert.Equal(new[] { "Early", "Late", "Middle" },
                ordered.Select(row => row.NpcName).ToArray());
        }

        [Theory]
        [InlineData(200, 180, 18, true)]
        [InlineData(200, 183, 18, false)]
        [InlineData(30, 10, 18, true)]
        public void FitsWidth_uses_width_minus_padding(int width, int textW, int pad, bool expected)
        {
            Assert.Equal(expected, MainTabLayout.FitsWidth(width, textW, pad));
        }

        [Fact]
        public void StaySortKey_puts_npc_without_schedule_last()
        {
            Assert.Equal(int.MaxValue, MainTabLayout.StaySortKey(null));
            Assert.Equal(0, MainTabLayout.StaySortKey(0));

            var rows = Rows(("Pam", MainTabLayout.StaySortKey(null)), ("Sam", 60));
            Assert.Equal(new[] { "Sam", "Pam" }, MainTabLayout.OrderRows(rows, null));
        }

        [Fact]
        public void ResolveTarget_keeps_current_when_it_is_selected()
        {
            Assert.Equal("Abigail", MainTabLayout.ResolveTarget(
                new[] { "Sebastian", "Abigail", "Sam" }, "Abigail"));
        }

        [Fact]
        public void ResolveTarget_without_choice_takes_top_row_not_alphabetical_first()
        {
            Assert.Equal("Sebastian", MainTabLayout.ResolveTarget(
                new[] { "Sebastian", "Abigail", "Sam" }, null));
        }

        [Fact]
        public void ResolveTarget_ignores_current_outside_the_rows()
        {
            Assert.Equal("Sebastian", MainTabLayout.ResolveTarget(
                new[] { "Sebastian", "Abigail" }, "Pam"));
        }

        [Fact]
        public void ResolveTarget_without_rows_is_null()
        {
            Assert.Null(MainTabLayout.ResolveTarget(Array.Empty<string>(), "Abigail"));
            Assert.Null(MainTabLayout.ResolveTarget(null, null));
        }

        private static MainPresenceRow Row(string name, int minutes, int leaveTime, MainRowKind kind) =>
            new MainPresenceRow(name, minutes, leaveTime, null, kind);

        // Карточка забирает строку, когда совпали житель, вид события и время; минуты не в счёт.
        [Fact]
        public void CardRowIndex_matches_villager_kind_and_time()
        {
            var rows = new List<MainPresenceRow>
            {
                Row("Abigail", 30, 600, MainRowKind.Arrive),
                Row("Abigail", 60, 600, MainRowKind.Leaves),
                Row("Abigail", 0, 720, MainRowKind.Leaves),
                Row("Sam", 10, 660, MainRowKind.Leaves),
            };

            Assert.Equal(2, MainTabLayout.CardRowIndex(rows, Row("Abigail", 45, 720, MainRowKind.Leaves)));
        }

        [Fact]
        public void CardRowIndex_ignores_same_villager_at_other_time()
        {
            var rows = new List<MainPresenceRow>
            {
                Row("Abigail", 30, 600, MainRowKind.Arrive),
                Row("Abigail", 0, 720, MainRowKind.Leaves),
            };

            Assert.Equal(-1, MainTabLayout.CardRowIndex(rows, Row("Abigail", 30, 660, MainRowKind.Arrive)));
        }

        [Fact]
        public void CardRowIndex_ignores_same_villager_with_other_kind()
        {
            var rows = new List<MainPresenceRow>
            {
                Row("Abigail", 30, 600, MainRowKind.Arrive),
                Row("Sam", 0, 600, MainRowKind.Leaves),
            };

            Assert.Equal(-1, MainTabLayout.CardRowIndex(rows, Row("Abigail", 30, 600, MainRowKind.Leaves)));
        }

        [Fact]
        public void CardRowIndex_removes_a_sole_row()
        {
            var rows = new List<MainPresenceRow> { Row("Abigail", 30, 600, MainRowKind.Leaves) };

            Assert.Equal(0, MainTabLayout.CardRowIndex(rows, rows[0]));
        }

        [Fact]
        public void CardRowIndex_without_card_or_rows_is_minus_one()
        {
            var rows = new List<MainPresenceRow>
            {
                Row("Abigail", 30, 600, MainRowKind.Leaves),
                Row("Sam", 10, 660, MainRowKind.Leaves),
            };

            Assert.Equal(-1, MainTabLayout.CardRowIndex(rows, default(MainPresenceRow)));
            Assert.Equal(-1, MainTabLayout.CardRowIndex(rows, Row(null, 30, 600, MainRowKind.Leaves)));
            Assert.Equal(-1, MainTabLayout.CardRowIndex(null, rows[0]));
        }

        // Стрелки начинают с карточки, даже когда её строки в списке уже нет.
        [Fact]
        public void NavRows_starts_from_card_row_moved_out_of_list()
        {
            var card = Row("Abigail", 30, 600, MainRowKind.Leaves);
            var rows = new List<MainPresenceRow> { Row("Sam", 10, 660, MainRowKind.Leaves) };

            var (nav, cardOffset) = MainTabLayout.NavRows(rows, card);

            Assert.Equal(1, cardOffset);
            Assert.Equal(new[] { "Abigail", "Sam" }, nav.Select(row => row.NpcName));
        }

        [Fact]
        public void NavRows_card_row_stays_sole_row_without_copy()
        {
            var card = Row("Abigail", 30, 600, MainRowKind.Leaves);
            var rows = new List<MainPresenceRow> { card };

            var (nav, cardOffset) = MainTabLayout.NavRows(rows, card);

            Assert.Equal(0, cardOffset);
            Assert.Single(nav);
            Assert.Equal("Abigail", nav[0].NpcName);
        }

        [Fact]
        public void NavRows_pinned_row_alone_is_still_navigable()
        {
            var card = Row("Abigail", 30, 600, MainRowKind.Here);

            var (nav, cardOffset) = MainTabLayout.NavRows(new List<MainPresenceRow>(), card);

            Assert.Equal(1, cardOffset);
            Assert.Single(nav);
        }

        [Fact]
        public void NavRows_without_card_lists_rows_only()
        {
            var rows = new List<MainPresenceRow>
            {
                Row("Abigail", 30, 600, MainRowKind.Leaves),
                Row("Sam", 10, 660, MainRowKind.Leaves),
            };

            var (nav, cardOffset) = MainTabLayout.NavRows(rows, default(MainPresenceRow));

            Assert.Equal(0, cardOffset);
            Assert.Equal(new[] { "Abigail", "Sam" }, nav.Select(row => row.NpcName));
        }

        private static MainPresenceRow SearchRow(string name, string location, string destination) =>
            new MainPresenceRow(name, null, 0, destination, MainRowKind.Here, location);

        // Подмена DisplayLocationName: известные внутренние имена получают подпись, остальные остаются как есть.
        private static string DisplayPlace(string name) => name switch
        {
            "SeedShop" => "Магазин Пьера",
            "Saloon" => "Салун",
            _ => name,
        };

        [Theory]
        [InlineData("Abigail", "abi")]
        [InlineData("Abigail", "ABI")]
        public void MatchesSearch_finds_villager_by_name(string name, string query) =>
            Assert.True(MainTabLayout.MatchesSearch(
                SearchRow(name, "SeedShop", null), query, DisplayPlace));

        [Theory]
        [InlineData("seed")]
        [InlineData("SEEDSHOP")]
        public void MatchesSearch_finds_current_location_by_internal_name(string query) =>
            Assert.True(MainTabLayout.MatchesSearch(
                SearchRow("Abigail", "SeedShop", null), query, DisplayPlace));

        [Fact]
        public void MatchesSearch_finds_current_location_by_display_name() =>
            Assert.True(MainTabLayout.MatchesSearch(
                SearchRow("Abigail", "SeedShop", null), "пьер", DisplayPlace));

        [Fact]
        public void MatchesSearch_finds_destination_by_internal_and_display_name()
        {
            Assert.True(MainTabLayout.MatchesSearch(
                SearchRow("Abigail", "SeedShop", "Saloon"), "SALOON", DisplayPlace));
            Assert.True(MainTabLayout.MatchesSearch(
                SearchRow("Abigail", "SeedShop", "Saloon"), "салун", DisplayPlace));
        }

        [Fact]
        public void MatchesSearch_does_not_confuse_current_place_with_destination() =>
            Assert.False(MainTabLayout.MatchesSearch(
                SearchRow("Abigail", "SeedShop", null), "салун", DisplayPlace));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void MatchesSearch_blank_query_matches_every_row(string query) =>
            Assert.True(MainTabLayout.MatchesSearch(
                SearchRow("Abigail", null, null), query, DisplayPlace));

        [Fact]
        public void MatchesSearch_trims_surrounding_spaces() =>
            Assert.True(MainTabLayout.MatchesSearch(
                SearchRow("Abigail", "SeedShop", "Saloon"), "  салун ", DisplayPlace));

        [Fact]
        public void MatchesSearch_unknown_text_does_not_match() =>
            Assert.False(MainTabLayout.MatchesSearch(
                SearchRow("Abigail", "SeedShop", "Saloon"), "Гильдия", DisplayPlace));

        [Fact]
        public void MatchesSearch_without_display_names_uses_internal_only() =>
            Assert.True(MainTabLayout.MatchesSearch(
                SearchRow("Abigail", "SeedShop", null), "shop", null));

        [Fact]
        public void MatchesSearch_empty_row_is_safe() =>
            Assert.False(MainTabLayout.MatchesSearch(default(MainPresenceRow), "abi", DisplayPlace));

        [Fact]
        public void FilterSearch_keeps_order_and_only_matching_rows()
        {
            var rows = new List<MainPresenceRow>
            {
                SearchRow("Abigail", "SeedShop", null),
                SearchRow("Sam", "Farm", "Saloon"),
                SearchRow("Pam", "Saloon", null),
                SearchRow("Sebastian", "Beach", null),
            };

            var filtered = MainTabLayout.FilterSearch(rows, "салун", DisplayPlace);

            Assert.Equal(new[] { "Sam", "Pam" }, filtered.Select(row => row.NpcName));
        }

        [Fact]
        public void FilterSearch_matches_display_name()
        {
            var rows = new List<MainPresenceRow>
            {
                new MainPresenceRow("MarlonFay", null, 0, null, MainRowKind.Here),
            };

            var filtered = MainTabLayout.FilterSearch(rows, "marlon", DisplayPlace,
                name => name == "MarlonFay" ? "Marlon" : name);

            Assert.Single(filtered);
            Assert.Equal("MarlonFay", filtered[0].NpcName);
        }

        [Fact]
        public void FilterSearch_blank_query_returns_the_same_rows()
        {
            var rows = new List<MainPresenceRow> { SearchRow("Abigail", "SeedShop", null) };

            Assert.Same(rows, MainTabLayout.FilterSearch(rows, "   ", DisplayPlace));
        }

        [Fact]
        public void FilterSearch_null_rows_is_empty() =>
            Assert.Empty(MainTabLayout.FilterSearch(null, "abi", DisplayPlace));
    }
}
