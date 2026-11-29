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

        [Fact]
        public void TryGetStayUntil_ReturnsLastEntryWhenLocationNeverChanges()
        {
            var entries = new List<(int, string)>
            {
                (710, "Home"),
                (730, "Home"),
                (800, "Home")
            };

            Assert.True(NextSchedulePicker.TryGetStayUntil(entries, 700, "Home", out int until));
            Assert.Equal(800, until);
        }

        [Fact]
        public void TryGetStayUntil_ReturnsFirstDifferentLocation()
        {
            var entries = new List<(int, string)>
            {
                (710, "Home"),
                (730, "Home"),
                (800, "Town")
            };

            Assert.True(NextSchedulePicker.TryGetStayUntil(entries, 700, "Home", out int until));
            Assert.Equal(800, until);
        }

        [Fact]
        public void TryGetStayUntil_StopsAtEarlierDifferentLocation()
        {
            var entries = new List<(int, string)>
            {
                (710, "Home"),
                (730, "Town"),
                (800, "Home")
            };

            Assert.True(NextSchedulePicker.TryGetStayUntil(entries, 700, "Home", out int until));
            Assert.Equal(730, until);
        }

        [Fact]
        public void TryGetStayUntil_ReturnsFalseWhenNextStopIsAnotherLocation()
        {
            var entries = new List<(int, string)> { (710, "Town") };

            Assert.False(NextSchedulePicker.TryGetStayUntil(entries, 700, "Home", out _));
        }

        [Fact]
        public void TryGetStayUntil_IgnoresPastAndEmptyEntries()
        {
            var entries = new List<(int, string)>
            {
                (700, "Home"),
                (710, ""),
                (730, "Home"),
                (800, "Town")
            };

            Assert.True(NextSchedulePicker.TryGetStayUntil(entries, 700, "Home", out int until));
            Assert.Equal(800, until);
        }

        [Fact]
        public void TryPickNextPoint_SkipsRepeatedSameLocationAndTile()
        {
            var entries = new List<(int, string, int, int)>
            {
                (700, "Town", 5, 5),
                (800, "Town", 5, 5),
                (900, "Town", 5, 5),
                (1000, "Town", 6, 5)
            };

            Assert.True(NextSchedulePicker.TryPickNextPoint(entries, 750, "Town", null,
                out int time, out string location));
            Assert.Equal(1000, time);
            Assert.Equal("Town", location);
        }

        [Fact]
        public void TryPickNextPoint_ReturnsFalseWhenOnlyRepeatsFollow()
        {
            var entries = new List<(int, string, int, int)>
            {
                (700, "Town", 5, 5),
                (800, "Town", 5, 5),
                (900, "Town", 5, 5)
            };

            Assert.False(NextSchedulePicker.TryPickNextPoint(entries, 750, "Town", (5, 5),
                out _, out _));
        }

        [Fact]
        public void TryPickNextPoint_ReturnsDifferentLocationEvenWithSameTile()
        {
            var entries = new List<(int, string, int, int)>
            {
                (700, "Town", 5, 5),
                (800, "Beach", 5, 5)
            };

            Assert.True(NextSchedulePicker.TryPickNextPoint(entries, 750, "Town", null,
                out int time, out string location));
            Assert.Equal(800, time);
            Assert.Equal("Beach", location);
        }

        [Fact]
        public void TryPickNextPoint_UsesCurrentPointWhenNoPastEntryExists()
        {
            var entries = new List<(int, string, int, int)>
            {
                (800, "Town", 5, 5),
                (900, "Town", 5, 6)
            };

            Assert.True(NextSchedulePicker.TryPickNextPoint(entries, 700, "Town", (5, 5),
                out int time, out string location));
            Assert.Equal(900, time);
            Assert.Equal("Town", location);
        }

        [Fact]
        public void TryPickNextPoint_WithoutAnchorSkipsSameLocationUntilARealMove()
        {
            var entries = new List<(int, string, int, int)>
            {
                (800, "Town", 5, 5),
                (900, "Town", 6, 5),
                (1000, "Beach", 1, 1)
            };

            Assert.True(NextSchedulePicker.TryPickNextPoint(entries, 700, "Town", null,
                out int time, out string location));
            Assert.Equal(1000, time);
            Assert.Equal("Beach", location);
        }

        [Fact]
        public void TryPickNextPoint_IgnoresPastAndCurrentTimes()
        {
            var entries = new List<(int, string, int, int)>
            {
                (700, "Town", 1, 1),
                (800, "Town", 1, 2),
                (900, "Town", 1, 3)
            };

            Assert.True(NextSchedulePicker.TryPickNextPoint(entries, 800, "Town", null,
                out int time, out string location));
            Assert.Equal(900, time);
            Assert.Equal("Town", location);
        }

        [Fact]
        public void TryPickNextPoint_NullEntriesReturnsFalse()
        {
            Assert.False(NextSchedulePicker.TryPickNextPoint(null, 900, "Town", null,
                out _, out _));
        }

        [Fact]
        public void TryPickNextPoint_ComparesLocationIgnoringCaseAndSpaces()
        {
            var entries = new List<(int, string, int, int)>
            {
                (800, " town ", 5, 5),
                (900, "TOWN", 5, 6)
            };

            Assert.True(NextSchedulePicker.TryPickNextPoint(entries, 700, "Town", (5, 5),
                out int time, out string location));
            Assert.Equal(900, time);
            Assert.Equal("TOWN", location);
        }
    }
}
