using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class NextSchedulePickerTests
    {
        [Fact]
        public void TryPick_EmptyEntriesReturnsFalse()
        {
            Assert.False(NextSchedulePicker.TryPick(
                new List<(int, string)>(), 900, out _, out _));
        }

        [Fact]
        public void TryPick_NullEntriesReturnsFalse()
        {
            Assert.False(NextSchedulePicker.TryPick(null, 900, out _, out _));
        }

        [Fact]
        public void TryPick_IgnoresPastAndCurrentTimes()
        {
            var entries = new List<(int, string)>
            {
                (800, "Farm"),
                (900, "Town"),
                (1200, "Saloon")
            };

            Assert.True(NextSchedulePicker.TryPick(entries, 900, out int time, out string location));
            Assert.Equal(1200, time);
            Assert.Equal("Saloon", location);
        }

        [Fact]
        public void TryPick_SkipsEmptyLocationAndKeepsLooking()
        {
            var entries = new List<(int, string)>
            {
                (1000, ""),
                (1100, null),
                (1200, "Saloon")
            };

            Assert.True(NextSchedulePicker.TryPick(entries, 900, out int time, out string location));
            Assert.Equal(1200, time);
            Assert.Equal("Saloon", location);
        }

        [Fact]
        public void TryPick_PicksEarliestValidEntry()
        {
            var entries = new List<(int, string)>
            {
                (1400, "Beach"),
                (1000, "Town"),
                (1200, "Saloon")
            };

            Assert.True(NextSchedulePicker.TryPick(entries, 900, out int time, out string location));
            Assert.Equal(1000, time);
            Assert.Equal("Town", location);
        }

        [Fact]
        public void TryPick_NoFutureEntryReturnsFalse()
        {
            var entries = new List<(int, string)> { (800, "Farm") };

            Assert.False(NextSchedulePicker.TryPick(entries, 900, out _, out _));
        }
    }
}
