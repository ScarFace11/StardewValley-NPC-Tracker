using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class AlertScopeTests
    {
        [Fact]
        public void Resolve_puts_the_visible_target_first_and_keeps_sorted_selection()
        {
            var selected = new[] { "Shane", null, "Abigail", "Shane", "" };

            Assert.Equal(new[] { "Leah", "Abigail", "Shane" },
                AlertScope.Resolve(selected, "Leah"));
        }

        [Fact]
        public void Resolve_does_not_duplicate_target_already_selected()
        {
            var selected = new[] { "Leah", "Abigail" };

            Assert.Equal(new[] { "Leah", "Abigail" }, AlertScope.Resolve(selected, "Leah"));
        }

        [Fact]
        public void Resolve_falls_back_to_target_without_selection()
        {
            Assert.Equal(new[] { "Leah" }, AlertScope.Resolve(new List<string>(), "Leah"));
            Assert.Equal(new[] { "Leah" }, AlertScope.Resolve(null, "Leah"));
        }

        [Fact]
        public void Resolve_keeps_sorted_selection_without_target()
        {
            var selected = new[] { "Shane", "Abigail" };

            Assert.Equal(new[] { "Abigail", "Shane" }, AlertScope.Resolve(selected, null));
        }

        [Fact]
        public void Resolve_is_empty_without_selection_and_target()
        {
            Assert.Empty(AlertScope.Resolve(new List<string>(), null));
            Assert.Empty(AlertScope.Resolve(new List<string>(), ""));
        }
    }
}
