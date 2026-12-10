using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Правило скрытия жителя: одно для «Обзора» и вкладки NPC.</summary>
    public class NpcVisibilityTests
    {
        private sealed class Villagers : IVillagerData
        {
            public readonly HashSet<string> Schedules = new HashSet<string>();
            public readonly HashSet<string> Routes = new HashSet<string>();

            public bool HasScheduleData(string npcName) => Schedules.Contains(npcName);
            public bool HasRoute(string npcName) => Routes.Contains(npcName);
        }

        [Fact]
        public void HidesVillager_KeepsVillagerWithScheduleButNoRoute()
        {
            var data = new Villagers();
            data.Schedules.Add("Abigail");

            Assert.False(NpcVisibility.HidesVillager(data, "Abigail", null));
        }

        [Fact]
        public void HidesVillager_KeepsVillagerWithRouteButNoSchedule()
        {
            var data = new Villagers();
            data.Routes.Add("Abigail");

            Assert.False(NpcVisibility.HidesVillager(data, "Abigail", null));
        }

        [Fact]
        public void HidesVillager_HidesVillagerWithoutScheduleAndRoute()
        {
            var data = new Villagers();
            data.Schedules.Add("Abigail");

            Assert.True(NpcVisibility.HidesVillager(data, "Sebastian", null));
            Assert.True(NpcVisibility.HidesVillager(data, "Sebastian", new HashSet<string>()));
        }

        [Fact]
        public void HidesVillager_KeepsSelectedVillagerWithoutData()
        {
            // Вкладка NPC показывает выбранного жителя даже без данных: иначе выбор выглядит пустым.
            var data = new Villagers();
            var selected = new HashSet<string> { "Sebastian" };

            Assert.False(NpcVisibility.HidesVillager(data, "Sebastian", selected));
        }

        [Fact]
        public void HidesVillager_KeepsUnknownInput()
        {
            Assert.False(NpcVisibility.HidesVillager(null, "Abigail", null));
            Assert.False(NpcVisibility.HidesVillager(new Villagers(), "", null));
        }
    }
}
