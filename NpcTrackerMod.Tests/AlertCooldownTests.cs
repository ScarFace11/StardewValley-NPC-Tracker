using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class AlertCooldownTests
    {
        [Fact]
        public void CanSend_allows_first_alert_and_blocks_repeat_inside_cooldown()
        {
            var sentAt = new Dictionary<string, int>();

            Assert.True(AlertCooldown.CanSend(sentAt, "a", 600, 30));
            Assert.False(AlertCooldown.CanSend(sentAt, "a", 620, 30));
            Assert.True(AlertCooldown.CanSend(sentAt, "a", 630, 30));
        }

        [Fact]
        public void CanSend_wraps_elapsed_time_through_midnight()
        {
            var sentAt = new Dictionary<string, int> { ["a"] = 1430 };

            Assert.False(AlertCooldown.CanSend(sentAt, "a", 10, 30));
            Assert.True(AlertCooldown.CanSend(sentAt, "a", 20, 30));
        }

        [Fact]
        public void CanSend_treats_zero_cooldown_as_always_allowed()
        {
            var sentAt = new Dictionary<string, int> { ["a"] = 600 };

            Assert.True(AlertCooldown.CanSend(sentAt, "a", 600, 0));
        }

        [Fact]
        public void CanSend_keeps_events_independent()
        {
            var sentAt = new Dictionary<string, int> { ["a|1000|Town"] = 600 };

            Assert.True(AlertCooldown.CanSend(sentAt, "a|1100|Beach", 605, 30));
            Assert.False(AlertCooldown.CanSend(sentAt, "a|1000|Town", 605, 30));
        }
    }
}
