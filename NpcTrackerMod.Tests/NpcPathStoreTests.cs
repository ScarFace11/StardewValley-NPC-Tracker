using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class NpcPathStoreTests
    {
        private static Dictionary<string, HashSet<TilePoint>> Tiles(params TilePoint[] tiles)
            => new Dictionary<string, HashSet<TilePoint>>
            {
                ["Town"] = new HashSet<TilePoint>(tiles)
            };

        private static Dictionary<int, Dictionary<string, HashSet<TilePoint>>> Timed(int time)
            => new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
            {
                [time] = Tiles(new TilePoint(1, time))
            };

        [Fact]
        public void AddPath_MergesTilesForSameNpcAndLocation()
        {
            var store = new NpcPathStore();
            var target = new Dictionary<string, Dictionary<string, HashSet<TilePoint>>>();

            store.AddPath("Abigail", target, Tiles(new TilePoint(1, 1)));
            store.AddPath("Abigail", target, Tiles(new TilePoint(1, 1), new TilePoint(2, 2)));

            Assert.Equal(2, target["Abigail"]["Town"].Count);
            Assert.Contains(new TilePoint(2, 2), target["Abigail"]["Town"]);
        }

        [Fact]
        public void Revision_ChangesWhenRoutesAreWrittenOrCleared()
        {
            var store = new NpcPathStore();
            int start = store.Revision;

            store.AddPath("Abigail", store.DayPaths, Tiles(new TilePoint(1, 1)));
            Assert.True(store.Revision > start);

            int afterAdd = store.Revision;
            store.ClearDay();
            Assert.True(store.Revision > afterAdd);
        }

        [Fact]
        public void ClearDay_KeepsGlobalPathsAndClearsDayData()
        {
            var store = new NpcPathStore();
            store.GlobalPaths["Abigail"] = Tiles(new TilePoint(5, 5));
            store.DayPaths["Abigail"] = Tiles(new TilePoint(1, 1));
            store.TimedDayPaths["Abigail"] = Timed(900);

            store.ClearDay();

            Assert.True(store.GlobalPaths.ContainsKey("Abigail"));
            Assert.False(store.DayPaths.ContainsKey("Abigail"));
            Assert.False(store.TimedDayPaths.ContainsKey("Abigail"));
        }

        [Fact]
        public void ClearDayForNpc_RemovesDayDataAndKeepsGlobalPath()
        {
            var store = new NpcPathStore();
            store.GlobalPaths["Abigail"] = Tiles(new TilePoint(5, 5));
            store.DayPaths["Abigail"] = Tiles(new TilePoint(1, 1));
            store.TimedDayPaths["Abigail"] = Timed(900);
            store.ActiveScheduleKeys["Abigail"] = "spring_Mon";

            store.ClearDayForNpc("Abigail");

            Assert.False(store.HasDayRoute("Abigail"));
            Assert.True(store.HasGlobalRoute("Abigail"));
            Assert.False(store.TimedDayPaths.ContainsKey("Abigail"));
            Assert.False(store.ActiveScheduleKeys.ContainsKey("Abigail"));
        }

        [Fact]
        public void ClearAll_ClearsGlobalPaths()
        {
            var store = new NpcPathStore();
            store.GlobalPaths["Abigail"] = Tiles(new TilePoint(5, 5));

            store.ClearAll();

            Assert.Empty(store.GlobalPaths);
        }

        [Fact]
        public void AddBreak_IgnoresTheSameWarpFromOtherSlots()
        {
            var store = new NpcPathStore();
            var from = new TilePoint(10, 20);
            var to = new TilePoint(3, 4);

            store.AddBreak("Abigail", "Town", from, to, "SeedShop", false);
            store.AddBreak("Abigail", "Town", from, to, "SeedShop", false);
            store.AddBreak("Abigail", "Town", from, to, "SeedShop", false);

            Assert.Single(store.Breaks["Abigail"]);

            // Тот же выход в другую цель — уже другой переход.
            store.AddBreak("Abigail", "Town", from, to, "Museum", false);
            Assert.Equal(2, store.Breaks["Abigail"].Count);
        }

        [Fact]
        public void AddBreak_IsRecordedAgainAfterDayReset()
        {
            var store = new NpcPathStore();
            var from = new TilePoint(10, 20);
            var to = new TilePoint(3, 4);

            store.AddBreak("Abigail", "Town", from, to, "SeedShop", false);
            store.ClearDay();
            store.AddBreak("Abigail", "Town", from, to, "SeedShop", false);

            Assert.Single(store.Breaks["Abigail"]);
        }

        [Fact]
        public void GetStepKeys_CacheIsInvalidatedAfterNewTime()
        {
            var store = new NpcPathStore();
            store.TimedDayPaths["Abigail"] = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
            {
                [1200] = Tiles(new TilePoint(2, 2)),
                [900] = Tiles(new TilePoint(1, 1))
            };

            Assert.Equal(new[] { 900, 1200 }, store.GetStepKeys("Abigail"));

            store.TimedDayPaths["Abigail"][1500] = Tiles(new TilePoint(3, 3));
            store.InvalidateStepKeys("Abigail");

            Assert.Equal(new[] { 900, 1200, 1500 }, store.GetStepKeys("Abigail"));
        }

        [Fact]
        public void GetVariantStepKeys_CacheIsInvalidatedAfterNewTime()
        {
            var store = new NpcPathStore();
            store.VariantTimedPaths["Abigail"] = new Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>
            {
                ["rain"] = Timed(900)
            };

            Assert.Equal(new[] { 900 }, store.GetVariantStepKeys("Abigail", "rain"));

            store.VariantTimedPaths["Abigail"]["rain"][1000] = Tiles(new TilePoint(2, 2));
            store.InvalidateVariantStepKeys("Abigail", "rain");

            Assert.Equal(new[] { 900, 1000 }, store.GetVariantStepKeys("Abigail", "rain"));
        }
    }
}
