using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class AlertScopeTests
    {
        [Fact]
        public void Resolve_prefers_selection_sorted_and_deduplicated()
        {
            var selected = new[] { "Shane", null, "Abigail", "Shane", "" };

            Assert.Equal(new[] { "Abigail", "Shane" }, AlertScope.Resolve(selected, "Leah"));
        }

        [Fact]
        public void Resolve_falls_back_to_target_without_selection()
        {
            Assert.Equal(new[] { "Leah" }, AlertScope.Resolve(new List<string>(), "Leah"));
            Assert.Equal(new[] { "Leah" }, AlertScope.Resolve(null, "Leah"));
        }

        [Fact]
        public void Resolve_is_empty_without_selection_and_target()
        {
            Assert.Empty(AlertScope.Resolve(new List<string>(), null));
            Assert.Empty(AlertScope.Resolve(new List<string>(), ""));
        }
    }
}
