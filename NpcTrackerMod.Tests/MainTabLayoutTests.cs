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
    }
}
