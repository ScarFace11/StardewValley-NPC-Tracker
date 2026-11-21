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

        [Fact]
        public void ResolveStepNpc_KeepsExplicitChoiceWhileItStaysSelected()
        {
            var selected = new HashSet<string> { "Abigail", "Sebastian" };

            string step = NpcSelection.ResolveStepNpc(selected, "Sebastian", "Abigail");

            Assert.Equal("Sebastian", step);
        }

        [Fact]
        public void ResolveStepNpc_FallsBackToCurrentWhenChoiceWasDeselected()
        {
            var selected = new HashSet<string> { "Abigail" };

            string step = NpcSelection.ResolveStepNpc(selected, "Sebastian", "Abigail");

            Assert.Equal("Abigail", step);
        }

        [Fact]
        public void ResolveStepNpc_ReturnsFirstSelectedWhenNothingIsCurrent()
        {
            var selected = new HashSet<string> { "Abigail" };

            string step = NpcSelection.ResolveStepNpc(selected, null, null);

            Assert.Equal("Abigail", step);
        }

        [Fact]
        public void ResolveStepNpc_ClearsAnEmptySelection()
        {
            string step = NpcSelection.ResolveStepNpc(
                new HashSet<string>(), "Abigail", "Abigail");

            Assert.Null(step);
        }
    }
}
