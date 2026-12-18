using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>
    /// Проверка части снимка отсекает чужие версии, неверное число частей и размеры
    /// до выделения памяти под сборку снимка.
    /// </summary>
    public class RouteSyncProtocolTests
    {
        private const int Chunk = RouteSyncProtocol.ChunkBytes;

        [Fact]
        public void MaxChunks_CoversExactlyMaxSnapshot()
        {
            Assert.Equal(32, RouteSyncProtocol.MaxChunks);
            Assert.True(RouteSyncProtocol.MaxChunks * Chunk >= RouteSyncProtocol.MaxSnapshotBytes);
            Assert.True((RouteSyncProtocol.MaxChunks - 1) * Chunk < RouteSyncProtocol.MaxSnapshotBytes);
        }

        [Fact]
        public void CheckChunk_AcceptsFullPartialAndSingleByteChunks()
        {
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Ok, RouteSyncProtocol.CheckChunk(ChunkOf(Chunk, 0, Chunk)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Ok, RouteSyncProtocol.CheckChunk(ChunkOf(Chunk + 1, 0, Chunk)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Ok, RouteSyncProtocol.CheckChunk(ChunkOf(Chunk + 1, 1, 1)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Ok, RouteSyncProtocol.CheckChunk(ChunkOf(1, 0, 1)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Ok, RouteSyncProtocol.CheckChunk(
                ChunkOf(RouteSyncProtocol.MaxSnapshotBytes, 0, Chunk)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Ok, RouteSyncProtocol.CheckChunk(
                ChunkOf(RouteSyncProtocol.MaxSnapshotBytes, RouteSyncProtocol.MaxChunks - 1, Chunk)));
        }

        [Fact]
        public void CheckChunk_ClassifiesNullVersionsAndOversize()
        {
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(null));

            var protocol = ChunkOf(Chunk, 0, Chunk);
            protocol.ProtocolVersion = RouteSyncProtocol.Version + 1;
            Assert.Equal(RouteSyncProtocol.ChunkCheck.VersionMismatch, RouteSyncProtocol.CheckChunk(protocol));

            var snapshot = ChunkOf(Chunk, 0, Chunk);
            snapshot.SnapshotVersion = RouteSnapshot.CurrentVersion + 1;
            Assert.Equal(RouteSyncProtocol.ChunkCheck.VersionMismatch, RouteSyncProtocol.CheckChunk(snapshot));

            var tooLarge = ChunkOf(Chunk, 0, Chunk);
            tooLarge.TotalBytes = RouteSyncProtocol.MaxSnapshotBytes + 1;
            Assert.Equal(RouteSyncProtocol.ChunkCheck.TooLarge, RouteSyncProtocol.CheckChunk(tooLarge));
        }

        [Fact]
        public void CheckChunk_RejectsEmptyTransferIdOrBadChecksum()
        {
            var emptyId = ChunkOf(Chunk, 0, Chunk);
            emptyId.TransferId = string.Empty;
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(emptyId));

            var nullChecksum = ChunkOf(Chunk, 0, Chunk);
            nullChecksum.Checksum = null;
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(nullChecksum));

            var shortChecksum = ChunkOf(Chunk, 0, Chunk);
            shortChecksum.Checksum = new string('a', 63);
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(shortChecksum));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void CheckChunk_RejectsNonPositiveTotalBytes(int totalBytes)
        {
            var chunk = ChunkOf(Chunk, 0, Chunk);
            chunk.TotalBytes = totalBytes;

            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(chunk));
        }

        [Fact]
        public void CheckChunk_RejectsCountThatDoesNotMatchTotalBytes()
        {
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt,
                RouteSyncProtocol.CheckChunk(ChunkOf(Chunk, 0, Chunk, count: 2)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt,
                RouteSyncProtocol.CheckChunk(ChunkOf(Chunk + 1, 0, Chunk, count: 1)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt,
                RouteSyncProtocol.CheckChunk(ChunkOf(Chunk, 0, Chunk, count: 0)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt,
                RouteSyncProtocol.CheckChunk(ChunkOf(RouteSyncProtocol.MaxSnapshotBytes, 0, Chunk,
                    count: RouteSyncProtocol.MaxChunks + 1)));
        }

        [Fact]
        public void CheckChunk_RejectsIndexOutsideCount()
        {
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt,
                RouteSyncProtocol.CheckChunk(ChunkOf(Chunk, -1, Chunk)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt,
                RouteSyncProtocol.CheckChunk(ChunkOf(Chunk, 1, Chunk)));
        }

        [Fact]
        public void CheckChunk_RejectsWrongDataLengthOrNullData()
        {
            var noData = ChunkOf(Chunk, 0, Chunk);
            noData.Data = null;
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(noData));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(ChunkOf(Chunk, 0, 0)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(ChunkOf(Chunk + 1, 0, Chunk - 1)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(ChunkOf(Chunk + 1, 1, 2)));
            Assert.Equal(RouteSyncProtocol.ChunkCheck.Corrupt, RouteSyncProtocol.CheckChunk(ChunkOf(Chunk, 0, Chunk + 1)));
        }

        [Fact]
        public void TryUnpack_OversizedEnvelope_ReturnsFalseBeforeDecompression()
        {
            var envelope = new RouteSyncEnvelope
            {
                Version = RouteSnapshot.CurrentVersion,
                Data = new byte[RouteSyncProtocol.MaxSnapshotBytes + 1]
            };

            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        private static RouteSyncChunk ChunkOf(int totalBytes, int index, int dataLength, int? count = null)
        {
            int expectedCount = (totalBytes + Chunk - 1) / Chunk;
            return new RouteSyncChunk
            {
                ProtocolVersion = RouteSyncProtocol.Version,
                SnapshotVersion = RouteSnapshot.CurrentVersion,
                TransferId = "transfer",
                Index = index,
                Count = count ?? expectedCount,
                TotalBytes = totalBytes,
                Checksum = new string('a', 64),
                Data = new byte[dataLength]
            };
        }
    }
}
