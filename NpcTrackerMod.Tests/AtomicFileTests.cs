using System;
using System.IO;
using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class AtomicFileTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(),
            "npctracker-atomic-" + Guid.NewGuid().ToString("N"));

        public AtomicFileTests()
        {
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch { }
        }

        [Fact]
        public void WriteAllText_ReplacesExistingFileAndLeavesNoTempFile()
        {
            string path = Path.Combine(_dir, "route-cache.json");
            File.WriteAllText(path, "old");

            AtomicFile.WriteAllText(path, "new");

            Assert.Equal("new", File.ReadAllText(path));
            Assert.False(File.Exists(path + ".tmp"));
        }

        [Fact]
        public void WriteAllText_CreatesMissingFile()
        {
            string path = Path.Combine(_dir, "route-cache.json");

            AtomicFile.WriteAllText(path, "data");

            Assert.Equal("data", File.ReadAllText(path));
            Assert.False(File.Exists(path + ".tmp"));
        }

        // Запись временного файла падает (на его месте каталог): прежний кэш обязан остаться целым.
        [Fact]
        public void WriteAllText_FailedWrite_KeepsPreviousFile()
        {
            string path = Path.Combine(_dir, "route-cache.json");
            File.WriteAllText(path, "old");
            Directory.CreateDirectory(path + ".tmp");

            Assert.ThrowsAny<Exception>(() => AtomicFile.WriteAllText(path, "new"));

            Assert.Equal("old", File.ReadAllText(path));
        }

        // Того же сбоя без прежнего файла достаточно: половинчатого route-cache.json быть не должно.
        [Fact]
        public void WriteAllText_FailedWrite_LeavesNoFile()
        {
            string path = Path.Combine(_dir, "route-cache.json");
            Directory.CreateDirectory(path + ".tmp");

            Assert.ThrowsAny<Exception>(() => AtomicFile.WriteAllText(path, "new"));

            Assert.False(File.Exists(path));
        }
    }
}
