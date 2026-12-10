using System;
using NpcTrackerMod.Core;
using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class MainTabLayoutAtTimeTests
    {
        // Подмена локализации: запоминает ключ и токены, чтобы проверить выбранную формулировку.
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

        private static object Token(Translation translation, string name) =>
            translation.Tokens?.GetType().GetProperty(name)?.GetValue(translation.Tokens);

        private static string Clock(int gameTime) => ScheduleTime.Format(gameTime);

        [Theory]
        [InlineData(0, 108, 2400)]
        [InlineData(100, 114, 2500)]
        [InlineData(200, 120, 2600)]
        [InlineData(600, 0, 600)]
        public void AtTimeIndexFor_maps_after_midnight_to_the_same_day_slider(
            int clock, int index, int projected)
        {
            Assert.Equal(index, MainTabLayout.AtTimeIndexFor(clock));
            Assert.Equal(projected, MainTabLayout.AtTimeFromIndex(index));
        }

        [Theory]
        [InlineData(2400, 0)]
        [InlineData(2500, 100)]
        [InlineData(2600, 200)]
        [InlineData(600, 605)]
        public void AtTimeIsNow_accepts_the_current_ten_minute_step(int time, int now)
        {
            Assert.True(MainTabLayout.AtTimeIsNow(time, now));
        }

        [Fact]
        public void AtTimeIsNow_rejects_a_future_step()
        {
            Assert.False(MainTabLayout.AtTimeIsNow(1800, 600));
        }

        [Fact]
        public void AtTimeSummary_names_following_and_fixed_modes()
        {
            var following = new Translation();
            var fixedTime = new Translation();

            Assert.Equal("main.time.following",
                MainTabLayout.AtTimeSummary(true, 1800, Clock, following.Get));
            Assert.Equal("main.time.fixed",
                MainTabLayout.AtTimeSummary(false, 1800, Clock, fixedTime.Get));
            Assert.Equal("18:00", Token(following, "time"));
            Assert.Equal("18:00", Token(fixedTime, "time"));
        }

        [Fact]
        public void AtTimePlaceLabel_uses_at_time_prefix_for_a_future_step()
        {
            var translation = new Translation();

            string label = MainTabLayout.AtTimePlaceLabel("Town", 1800, 600,
                location => location, Clock, translation.Get);

            Assert.Equal("main.now.atTime", label);
            Assert.Equal("18:00", Token(translation, "time"));
            Assert.Equal("Town", Token(translation, "location"));
        }

        [Fact]
        public void AtTimePlaceLabel_uses_now_prefix_for_the_current_step()
        {
            var translation = new Translation();

            string label = MainTabLayout.AtTimePlaceLabel("Town", 600, 605,
                location => location, Clock, translation.Get);

            Assert.Equal("main.now.current", label);
            Assert.Equal("Town", Token(translation, "location"));
        }

        [Fact]
        public void AtTimePlaceLabel_replaces_a_warp_room_with_in_transit()
        {
            var translation = new Translation();

            string label = MainTabLayout.AtTimePlaceLabel("TownWarp", 600, 605,
                location => location, Clock, translation.Get);

            Assert.Equal("main.now.inTransit", label);
            Assert.Null(translation.Tokens);
        }

        [Fact]
        public void AtTimePlaceLabel_leaves_the_right_column_empty_for_an_unknown_location()
        {
            var translation = new Translation();

            string label = MainTabLayout.AtTimePlaceLabel(null, 600, 605,
                location => location, Clock, translation.Get);

            Assert.Null(label);
            Assert.Null(translation.Key);
        }

        [Fact]
        public void AtTimeDetail_shows_warp_current_location_as_in_transit()
        {
            var translation = new Translation();
            var row = new MainPresenceRow("NPC", null, 1800, "Beach",
                MainRowKind.Here, "TownWarp");

            string detail = MainTabLayout.AtTimeDetail(row, true, location => location,
                Clock, translation.Get, "no schedule");

            Assert.Equal("main.location.cardHereUntilNext", detail);
            Assert.Equal("main.now.inTransit", Token(translation, "location"));
            Assert.Equal("Beach", Token(translation, "next"));
        }

        [Fact]
        public void AtTimeDetail_omits_a_warp_destination()
        {
            var translation = new Translation();
            var row = new MainPresenceRow("NPC", null, 1800, "TownWarp",
                MainRowKind.Here, "Town");

            string detail = MainTabLayout.AtTimeDetail(row, true, location => location,
                Clock, translation.Get, "no schedule");

            Assert.Equal("main.location.cardHereUntil", detail);
            Assert.Equal("Town", Token(translation, "location"));
            Assert.Null(Token(translation, "next"));
        }

        [Fact]
        public void AtTimeDetail_keeps_the_unknown_location_state()
        {
            var translation = new Translation();
            var row = new MainPresenceRow("NPC", null, 0, null,
                MainRowKind.UnknownLocation);

            string detail = MainTabLayout.AtTimeDetail(row, true, location => location,
                Clock, translation.Get, "no schedule");

            Assert.Equal("main.now.unknownLocation", detail);
        }

        [Fact]
        public void AtTimeDetail_keeps_the_missing_schedule_reason()
        {
            var translation = new Translation();
            var row = new MainPresenceRow("NPC", null, 0, null,
                MainRowKind.NoSchedule);

            string detail = MainTabLayout.AtTimeDetail(row, true, location => location,
                Clock, translation.Get, "no schedule");

            Assert.Equal("no schedule", detail);
            Assert.Null(translation.Key);
        }
    }
}
