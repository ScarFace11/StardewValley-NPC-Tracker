using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Проверяет CurrentNpcName после снятия выбранного NPC.</summary>
    public class NpcSelectionTests
    {
        private sealed class StepState : IStepTrackingState
        {
            public bool RouteStepMode { get; set; } = true;
            public bool RouteStepSnapToTime { get; set; } = true;
            public int RouteStepIndex { get; set; } = 4;
            public int RouteStepTime { get; set; } = 1200;
            public int RouteStepTotal { get; set; } = 7;
            public string RouteStepScheduleKey { get; set; } = "spring";
            public string RouteStepNpcName { get; set; } = "Abigail";
            public string StepNpcName { get; set; } = "Abigail";
        }

        [Fact]
        public void ResetStepTracking_ClearsStepModeAndCounters()
        {
            var state = new StepState();

            NpcSelection.ResetStepTracking(state);

            Assert.False(state.RouteStepMode);
            Assert.False(state.RouteStepSnapToTime);
            Assert.Equal(0, state.RouteStepIndex);
            Assert.Equal(0, state.RouteStepTime);
            Assert.Equal(0, state.RouteStepTotal);
            Assert.Null(state.RouteStepScheduleKey);
            Assert.Null(state.RouteStepNpcName);
            Assert.Null(state.StepNpcName);
        }

        [Fact]
        public void ResetStepTracking_NullState_DoesNotThrow()
        {
            NpcSelection.ResetStepTracking(null);
        }

        [Fact]
        public void ResetStepTrackingIfEmpty_ClearsWhenLastNpcRemoved()
        {
            var state = new StepState();

            NpcSelection.ResetStepTrackingIfEmpty(state, 0);

            Assert.False(state.RouteStepMode);
            Assert.Null(state.RouteStepNpcName);
            Assert.Null(state.StepNpcName);
            Assert.Equal(0, state.RouteStepTotal);
        }

        [Fact]
        public void ResetStepTrackingIfEmpty_KeepsModeWhileAnotherNpcSelected()
        {
            var state = new StepState();

            NpcSelection.ResetStepTrackingIfEmpty(state, 1);

            Assert.True(state.RouteStepMode);
            Assert.Equal("Abigail", state.StepNpcName);
            Assert.Equal(7, state.RouteStepTotal);
        }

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
        public void ResolveVariantBuildNpc_StepModeBuildsForStepNpc()
        {
            Assert.Equal("Sebastian",
                NpcSelection.ResolveVariantBuildNpc(true, "Sebastian", "Abigail"));
        }

        [Fact]
        public void ResolveVariantBuildNpc_NotStepModeBuildsForCurrentNpc()
        {
            Assert.Equal("Abigail",
                NpcSelection.ResolveVariantBuildNpc(false, "Sebastian", "Abigail"));
        }

        [Fact]
        public void ResolveVariantBuildNpc_StepModeWithoutStepNpcFallsBackToCurrent()
        {
            Assert.Equal("Abigail",
                NpcSelection.ResolveVariantBuildNpc(true, null, "Abigail"));
            Assert.Equal("Abigail",
                NpcSelection.ResolveVariantBuildNpc(true, string.Empty, "Abigail"));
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
