using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Проверяет CurrentNpcName после снятия выбранного NPC.</summary>
    public class NpcSelectionTests
    {
        [Fact]
        public void ResolveCurrentAfterRemoval_ClearsWhenLastSelectedNpcWasRemoved()
        {
            var selected = new HashSet<string> { "Abigail" };
            selected.Remove("Abigail");

            string current = NpcSelection.ResolveCurrentAfterRemoval(selected, "Abigail");

            Assert.Null(current);
        }

        [Fact]
        public void ResolveCurrentAfterRemoval_PromotesRemainingSelectedNpc()
        {
            var selected = new HashSet<string> { "Abigail", "Sebastian" };
            selected.Remove("Abigail");

            string current = NpcSelection.ResolveCurrentAfterRemoval(selected, "Abigail");

            Assert.Equal("Sebastian", current);
        }

        [Fact]
        public void ResolveCurrentAfterRemoval_KeepsCurrentWhenAnotherNpcWasRemoved()
        {
            var selected = new HashSet<string> { "Abigail", "Sebastian" };
            selected.Remove("Sebastian");

            string current = NpcSelection.ResolveCurrentAfterRemoval(selected, "Abigail");

            Assert.Equal("Abigail", current);
        }

        [Fact]
        public void ResolveCurrentAfterRemoval_ClearsAnEmptySelection()
        {
            string current = NpcSelection.ResolveCurrentAfterRemoval(
                new HashSet<string>(), "Abigail");

            Assert.Null(current);
        }
    }
}
