using System;
using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class MainTabLayoutTests
    {
        private static readonly MainBodyMetrics Metrics =
            new MainBodyMetrics(26, 216, 6, 34, 82, 40, 8);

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

        private static MainBodyBlock[] Blocks(bool nextVisible, bool hasSummary) =>
            MainTabLayout.BodyBlocks(nextVisible, hasSummary).ToArray();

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

        [Fact]
        public void MinutesLabel_requires_translator()
        {
            Assert.Throws<ArgumentNullException>(() => MainTabLayout.MinutesLabel(30, null));
        }

        [Fact]
        public void BodyBlocks_empty_selection_has_no_event_and_no_summary()
        {
            Assert.Equal(new[]
            {
                MainBodyBlock.Caption, MainBodyBlock.World, MainBodyBlock.Gap, MainBodyBlock.Actions,
            }, Blocks(false, false));
        }

        [Fact]
        public void BodyBlocks_event_and_summary_keep_order_and_gaps()
        {
            Assert.Equal(new[]
            {
                MainBodyBlock.Caption, MainBodyBlock.World, MainBodyBlock.Gap,
                MainBodyBlock.NextCaption, MainBodyBlock.Next, MainBodyBlock.Gap,
                MainBodyBlock.Summary, MainBodyBlock.Gap, MainBodyBlock.Actions,
            }, Blocks(true, true));
        }

        [Fact]
        public void BodyBlocks_summary_without_event_keeps_gap_before_it()
        {
            Assert.Equal(new[]
            {
                MainBodyBlock.Caption, MainBodyBlock.World, MainBodyBlock.Gap,
                MainBodyBlock.Summary, MainBodyBlock.Gap, MainBodyBlock.Actions,
            }, Blocks(false, true));
        }

        [Fact]
        public void ContentHeight_empty_selection_counts_gap_before_actions()
        {
            // 26 подпись + 216 лента + 6 зазор + (40 × 2 + 8) кнопки.
            Assert.Equal(336, MainTabLayout.ContentHeight(Blocks(false, false), Metrics));
        }

        [Fact]
        public void ContentHeight_summary_with_sync_uses_two_lines()
        {
            var metrics = new MainBodyMetrics(26, 216, 6, 34,
                MainTabLayout.SummaryHeight(4, 26, 24, 2), 40, 8);

            Assert.Equal(82, metrics.SummaryH);
            Assert.Equal(490, MainTabLayout.ContentHeight(Blocks(true, true), metrics));
        }

        [Fact]
        public void ContentHeight_summary_without_sync_is_one_line_shorter()
        {
            var withSync = new MainBodyMetrics(26, 216, 6, 34,
                MainTabLayout.SummaryHeight(4, 26, 24, 2), 40, 8);
            var withoutSync = new MainBodyMetrics(26, 216, 6, 34,
                MainTabLayout.SummaryHeight(4, 26, 24, 1), 40, 8);

            Assert.Equal(58, withoutSync.SummaryH);
            Assert.Equal(24, MainTabLayout.ContentHeight(Blocks(true, true), withSync)
                - MainTabLayout.ContentHeight(Blocks(true, true), withoutSync));
        }

        [Fact]
        public void ContentHeight_matches_sum_of_block_heights()
        {
            var blocks = Blocks(true, true);

            int sum = blocks.Sum(block => MainTabLayout.BlockHeight(block, Metrics));
            Assert.Equal(sum, MainTabLayout.ContentHeight(blocks, Metrics));
        }

        [Fact]
        public void SummaryHeight_is_zero_without_lines()
        {
            Assert.Equal(0, MainTabLayout.SummaryHeight(4, 26, 24, 0));
            Assert.Equal(58, MainTabLayout.SummaryHeight(4, 26, 24, 1));
        }

        [Fact]
        public void SummaryHeight_grows_one_line_at_a_time()
        {
            Assert.Equal(106, MainTabLayout.SummaryHeight(4, 26, 24, 3));
            Assert.Equal(130, MainTabLayout.SummaryHeight(4, 26, 24, 4));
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

        [Theory]
        [InlineData(MainBodyBlock.Caption, 26)]
        [InlineData(MainBodyBlock.World, 216)]
        [InlineData(MainBodyBlock.Gap, 6)]
        [InlineData(MainBodyBlock.NextCaption, 26)]
        [InlineData(MainBodyBlock.Next, 34)]
        [InlineData(MainBodyBlock.Summary, 82)]
        [InlineData(MainBodyBlock.Actions, 88)]
        public void BlockHeight_takes_its_own_metric(MainBodyBlock block, int expected)
        {
            Assert.Equal(expected, MainTabLayout.BlockHeight(block, Metrics));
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

        private static MainEvent Event(string npc, int time, string location) =>
            new MainEvent(npc, time, location);

        [Theory]
        [InlineData(512, 6, 190, 120, 2)]
        [InlineData(512, 6, 235, 120, 2)]
        [InlineData(512, 6, 236, 120, 1)]
        [InlineData(480, 10, 220, 120, 1)]
        [InlineData(140, 10, 40, 45, 2)]
        [InlineData(140, 10, 48, 40, 1)]
        public void ActionColumns_stacks_buttons_when_a_label_does_not_fit_half(
            int width, int gap, int firstW, int secondW, int expected)
        {
            Assert.Equal(expected,
                MainTabLayout.ActionColumns(width, gap, firstW, secondW, 18));
        }

        [Theory]
        [InlineData(512, 8, 228, true)]
        [InlineData(512, 8, 229, false)]
        [InlineData(240, 8, 92, true)]
        [InlineData(240, 8, 93, false)]
        public void ChipCaptionFits_keeps_caption_only_up_to_half_minus_padding(
            int width, int gap, int captionW, bool expected)
        {
            Assert.Equal(expected, MainTabLayout.ChipCaptionFits(width, gap, captionW, 24));
            Assert.Equal(expected, MainTabLayout.FitsHalf(width, gap, captionW, 24));
        }

        [Theory]
        [InlineData(200, 180, 18, true)]
        [InlineData(200, 183, 18, false)]
        [InlineData(30, 10, 18, true)]
        public void FitsWidth_uses_width_minus_padding(int width, int textW, int pad, bool expected)
        {
            Assert.Equal(expected, MainTabLayout.FitsWidth(width, textW, pad));
        }

        [Theory]
        [InlineData(100, 40, 100)]
        [InlineData(100, 140, 140)]
        public void PinnedRowTop_never_goes_above_the_body(int natural, int viewTop, int expected)
        {
            Assert.Equal(expected, MainTabLayout.PinnedRowTop(natural, viewTop));
        }

        [Fact]
        public void PinnedTrackTop_and_height_stay_inside_the_body()
        {
            Assert.Equal(96, MainTabLayout.PinnedTrackTop(60, 40, 56));
            Assert.Equal(120, MainTabLayout.PinnedTrackTop(120, 40, 56));
            Assert.Equal(50, MainTabLayout.PinnedTrackHeight(120, 300, 350));
            Assert.Equal(1, MainTabLayout.PinnedTrackHeight(120, 360, 350));
        }

        [Fact]
        public void PinnedWheelBottom_covers_the_pinned_row()
        {
            Assert.Equal(96, MainTabLayout.PinnedWheelBottom(70, 40, 56));
            Assert.Equal(200, MainTabLayout.PinnedWheelBottom(200, 40, 56));
        }

        [Fact]
        public void BlockHeight_actions_size_grows_with_rows()
        {
            var stacked = new MainBodyMetrics(26, 216, 6, 34, 82, 40, 8, 3);

            Assert.Equal(136, MainTabLayout.BlockHeight(MainBodyBlock.Actions, stacked));
            Assert.Equal(88, MainTabLayout.BlockHeight(MainBodyBlock.Actions, Metrics));
        }

        [Fact]
        public void TryPickNextEvent_empty_selection_has_no_event()
        {
            Assert.False(MainTabLayout.TryPickNextEvent(new List<MainEvent>(),
                out _, out _, out var npcs));
            Assert.Empty(npcs);

            Assert.False(MainTabLayout.TryPickNextEvent(null, out _, out _, out var missing));
            Assert.Empty(missing);
        }

        [Fact]
        public void TryPickNextEvent_single_npc_reports_time_and_place()
        {
            var events = new List<MainEvent> { Event("Abigail", 900, "Town") };

            Assert.True(MainTabLayout.TryPickNextEvent(events, out int time, out string location,
                out var npcs));
            Assert.Equal(900, time);
            Assert.Equal("Town", location);
            Assert.Equal(new[] { "Abigail" }, npcs);
        }

        [Fact]
        public void TryPickNextEvent_equal_times_list_both_npcs_in_given_order()
        {
            var events = new List<MainEvent>
            {
                Event("Sebastian", 1200, "Mountain"),
                Event("Abigail", 1200, "Town"),
            };

            Assert.True(MainTabLayout.TryPickNextEvent(events, out int time, out string location,
                out var npcs));
            Assert.Equal(1200, time);
            Assert.Equal("Mountain", location);
            Assert.Equal(new[] { "Sebastian", "Abigail" }, npcs);
        }

        [Fact]
        public void TryPickNextEvent_earliest_wins_and_drops_later_ones()
        {
            var events = new List<MainEvent>
            {
                Event("Sam", 1500, "Beach"),
                Event("Abigail", 900, "Town"),
                Event("Sebastian", 1200, "Mountain"),
            };

            Assert.True(MainTabLayout.TryPickNextEvent(events, out int time, out string location,
                out var npcs));
            Assert.Equal(900, time);
            Assert.Equal("Town", location);
            Assert.Equal(new[] { "Abigail" }, npcs);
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

        [Fact]
        public void RangeFitsBeside_keeps_position_when_title_still_fits()
        {
            Assert.True(MainTabLayout.RangeFitsBeside(504, 140, 130));
        }

        [Fact]
        public void RangeFitsBeside_allows_exact_title_width()
        {
            Assert.True(MainTabLayout.RangeFitsBeside(504, 374, 130));
        }

        [Fact]
        public void RangeFitsBeside_drops_position_when_it_squeezes_title()
        {
            Assert.False(MainTabLayout.RangeFitsBeside(504, 400, 130));
            Assert.False(MainTabLayout.RangeFitsBeside(504, 504, 130));
        }

        [Fact]
        public void RangeFitsBeside_without_position_keeps_row()
        {
            Assert.True(MainTabLayout.RangeFitsBeside(504, 0, 130));
        }

        [Fact]
        public void ContentHeight_without_blocks_is_zero()
        {
            Assert.Equal(0, MainTabLayout.ContentHeight(null, Metrics));
            Assert.Equal(0, MainTabLayout.ContentHeight(Array.Empty<MainBodyBlock>(), Metrics));
        }

        [Fact]
        public void ContentHeight_summary_without_event_counts_gap_once()
        {
            var metrics = new MainBodyMetrics(26, 216, 6, 34,
                MainTabLayout.SummaryHeight(4, 26, 24, 1), 40, 8);

            // 26 подпись + 216 лента + 6 зазор + 58 сводка + 6 зазор + 88 кнопки.
            Assert.Equal(400, MainTabLayout.ContentHeight(Blocks(false, true), metrics));
        }
    }
}
