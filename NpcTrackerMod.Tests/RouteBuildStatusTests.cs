using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class RouteBuildStatusTests
    {
        [Fact]
        public void QueueAndComplete_CountsNpcsAndMarksNoSchedule()
        {
            var status = new RouteBuildStatus();

            status.Begin();
            status.Queue("Abigail");
            status.Queue("Marnie");
            status.Complete("Abigail", hasRoute: true);
            status.Complete("Marnie", hasRoute: false);
            status.Finish();

            Assert.False(status.IsRunning);
            Assert.Equal(2, status.Total);
            Assert.Equal(2, status.Completed);
            Assert.Equal(NpcScheduleIssue.None, status.Issues["Abigail"]);
            Assert.True((status.Issues["Marnie"] & NpcScheduleIssue.NoSchedule) != 0);
        }

        [Fact]
        public void Queue_CountsSameNpcOnceAcrossGlobalEntries()
        {
            var status = new RouteBuildStatus();

            status.Begin();
            status.Queue("Abigail");
            status.Queue("Abigail");
            status.Complete("Abigail", hasRoute: true);
            status.Finish();

            Assert.Equal(1, status.Total);
            Assert.Equal(1, status.Completed);
        }

        [Fact]
        public void Fail_KeepsLastErrorAndMarksNpc()
        {
            var status = new RouteBuildStatus();

            status.Begin();
            status.Queue("Abigail");
            status.Fail("Abigail", "boom");

            Assert.Equal("boom", status.LastError);
            Assert.Equal("Abigail", status.LastErrorNpc);
            Assert.True((status.Issues["Abigail"] & NpcScheduleIssue.BuildError) != 0);
        }

        [Fact]
        public void Begin_KeepsQueuedReportWhenNothingIsRequeued()
        {
            var status = new RouteBuildStatus();

            status.Begin();
            status.Queue("Marnie");
            status.Complete("Marnie", hasRoute: false);
            status.Finish();

            // Пересборка дня: NPC уже в _dayRoutesQueued и в новую очередь не попадёт.
            status.Begin();
            status.Finish();

            Assert.True(status.WasQueued("Marnie"));
            Assert.True((status.Issues["Marnie"] & NpcScheduleIssue.NoSchedule) != 0);
        }

        [Fact]
        public void Resume_KeepsReportsFromEarlierWave()
        {
            var status = new RouteBuildStatus();

            status.Begin();
            status.Queue("Marnie");
            status.Complete("Marnie", hasRoute: false);
            status.Finish();

            status.Resume();
            status.Queue("Abigail");
            status.Complete("Abigail", hasRoute: true);
            status.Finish();

            Assert.True(status.WasQueued("Marnie"));
            Assert.True((status.Issues["Marnie"] & NpcScheduleIssue.NoSchedule) != 0);
            Assert.Equal(NpcScheduleIssue.None, status.Issues["Abigail"]);
        }

        [Fact]
        public void Complete_WithRouteClearsPreviousBuildError()
        {
            var status = new RouteBuildStatus();

            status.Begin();
            status.Queue("Marnie");
            status.Fail("Marnie", "boom");

            status.Resume();
            status.Queue("Marnie");
            status.Complete("Marnie", hasRoute: true);

            Assert.Equal(NpcScheduleIssue.None, status.Issues["Marnie"]);
        }

        [Fact]
        public void Clear_DropsTheReportForTheNextDay()
        {
            var status = new RouteBuildStatus();

            status.Begin();
            status.Queue("Marnie");
            status.Complete("Marnie", hasRoute: false);
            status.Clear();

            Assert.False(status.WasQueued("Marnie"));
            Assert.Empty(status.Issues);
        }

        [Fact]
        public void Finish_RemovesBuildingFlag()
        {
            var status = new RouteBuildStatus();

            status.Begin();
            status.Queue("Abigail");
            status.Finish();

            Assert.True((status.Issues["Abigail"] & NpcScheduleIssue.Building) == 0);
        }
    }
}
