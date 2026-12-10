using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class RouteRebuildPlanTests
    {
        private static Dictionary<string, HashSet<TilePoint>> Route(params TilePoint[] tiles) =>
            new Dictionary<string, HashSet<TilePoint>>
            {
                ["Farm"] = new HashSet<TilePoint>(tiles),
            };

        [Fact]
        public void Reset_LetsTheSameNpcIntoTheQueueAgain()
        {
            var dayQueued = new HashSet<string> { "Abigail" };
            var globalQueued = new HashSet<string> { "Abigail" };

            RouteRebuildPlan.Reset(dayQueued, globalQueued, new NpcPathStore(),
                new RouteBuildStatus());

            Assert.Empty(dayQueued);
            Assert.Empty(globalQueued);
            // Именно из-за оставшейся отметки кнопка раньше не ставила NPC в очередь.
            Assert.True(dayQueued.Add("Abigail"));
            Assert.True(globalQueued.Add("Abigail"));
        }

        [Fact]
        public void Reset_DropsOldRoutesAndTheDayReport()
        {
            var store = new NpcPathStore();
            store.AddPath("Abigail", store.DayPaths, Route(new TilePoint(1, 2)));
            store.AddPath("Abigail", store.GlobalPaths, Route(new TilePoint(3, 4)));
            int revision = store.Revision;

            var status = new RouteBuildStatus();
            status.Begin();
            status.Queue("Abigail");
            status.Complete("Abigail", hasRoute: true);
            status.Finish();
            Assert.True(status.WasQueued("Abigail"));

            RouteRebuildPlan.Reset(new HashSet<string> { "Abigail" },
                new HashSet<string> { "Abigail" }, store, status);

            Assert.False(store.HasDayRoute("Abigail"));
            Assert.False(store.HasGlobalRoute("Abigail"));
            Assert.True(store.Revision > revision);
            // Отчёт тоже забыт: иначе «маршрут не построен» остался бы от прошлой сборки.
            Assert.False(status.WasQueued("Abigail"));
            Assert.Empty(status.Issues);
            Assert.False(status.IsRunning);
        }

        [Fact]
        public void Reset_ToleratesMissingParts()
        {
            RouteRebuildPlan.Reset(null, null, null, null);
        }
    }
}
