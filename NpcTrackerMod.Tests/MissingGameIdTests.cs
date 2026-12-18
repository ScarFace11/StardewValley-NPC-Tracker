using System;
using System.Collections.Generic;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Строковые ID игры, которых уже нет: имя NPC, имя локации, удалённый житель.</summary>
    public class MissingGameIdTests
    {
        private sealed class FakeVillagerData : IVillagerData
        {
            private readonly HashSet<string> _known;

            public FakeVillagerData(params string[] known) =>
                _known = new HashSet<string>(known, StringComparer.OrdinalIgnoreCase);

            public bool HasScheduleData(string npcName) => _known.Contains(npcName);

            public bool HasRoute(string npcName) => false;
        }

        [Fact]
        public void StepNpc_RemovedNpc_FallsBackToSelected()
        {
            var selected = new HashSet<string> { "Abigail" };

            Assert.Equal("Abigail",
                NpcSelection.ResolveStepNpc(selected, "Removed", currentNpcName: null));
            Assert.Equal("Abigail",
                NpcSelection.ResolveStepNpc(selected, null, currentNpcName: "Removed"));
            Assert.Null(NpcSelection.ResolveStepNpc(null, "Removed", "Removed"));
            Assert.Null(NpcSelection.ResolveStepNpc(new HashSet<string>(), "Removed", "Removed"));
        }

        [Fact]
        public void HidesVillager_RemovedNpc_IsHiddenUnlessSelected()
        {
            var data = new FakeVillagerData("Abigail");

            Assert.True(NpcVisibility.HidesVillager(data, "Removed", new List<string>()));
            Assert.False(NpcVisibility.HidesVillager(data, "Removed", new List<string> { "Removed" }));
            Assert.False(NpcVisibility.HidesVillager(data, "Abigail", null));
            Assert.False(NpcVisibility.HidesVillager(null, "Removed", null));
        }

        // Имя из кэша или панели, которого больше нет в мире: строка остаётся, исключения нет.
        [Fact]
        public void VillagerRoster_RemovedNpcWithoutDisplayOrRank_IsKeptOnce()
        {
            var villagers = VillagerRoster.Build(
                new[] { "Removed", "Removed", null, "", "Abigail" },
                displayNameOf: name => null,
                rankOf: name => name == "Abigail" ? 2 : 0,
                out var canonicalByName);

            Assert.Equal(2, villagers.Count);
            Assert.Equal("Abigail", villagers[0].Name);
            Assert.Equal("Removed", villagers[1].DisplayName);
            Assert.Equal("Removed", canonicalByName["Removed"]);
            Assert.Equal("Abigail", canonicalByName["Abigail"]);
        }

        [Fact]
        public void VillagerRoster_UnknownNamesDoNotCollide()
        {
            var villagers = VillagerRoster.Build(
                new[] { "GhostA", "GhostB" },
                displayNameOf: null,
                rankOf: null,
                out var canonicalByName);

            Assert.Equal(2, villagers.Count);
            Assert.Equal("GhostA", canonicalByName["GhostA"]);
            Assert.NotEqual(canonicalByName["GhostA"], canonicalByName["GhostB"]);
        }
    }
}
