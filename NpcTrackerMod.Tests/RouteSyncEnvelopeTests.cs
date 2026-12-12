using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>
    /// Сетевой конверт должен молча отклонять всё, что пришло не от хоста
    /// и не в ожидаемом формате: битый gzip, чужую версию, пустые данные.
    /// </summary>
    public class RouteSyncEnvelopeTests
    {
        [Fact]
        public void Pack_StampsCurrentVersion()
        {
            RouteSyncEnvelope envelope = RouteSyncEnvelope.Pack(new RouteSnapshot());

            Assert.Equal(RouteSnapshot.CurrentVersion, envelope.Version);
            Assert.NotEmpty(envelope.Data);
        }

        [Fact]
        public void TryUnpack_NullEnvelope_ReturnsFalse()
        {
            Assert.False(RouteSyncEnvelope.TryUnpack(null, out RouteSnapshot snapshot));
            Assert.Null(snapshot);
        }

        [Fact]
        public void TryUnpack_NullData_ReturnsFalse()
        {
            var envelope = new RouteSyncEnvelope
            {
                Version = RouteSnapshot.CurrentVersion,
                Data = null
            };

            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        [Fact]
        public void TryUnpack_EmptyData_ReturnsFalse()
        {
            var envelope = new RouteSyncEnvelope
            {
                Version = RouteSnapshot.CurrentVersion,
                Data = new byte[0]
            };

            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        [Fact]
        public void TryUnpack_RejectsWrongVersionInsideSnapshot()
        {
            var snapshot = new RouteSnapshot { Version = RouteSnapshot.CurrentVersion + 1 };
            var envelope = RouteSyncEnvelope.Pack(snapshot);

            Assert.Equal(RouteSnapshot.CurrentVersion, envelope.Version);
            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        // Подъём версии несовместим с прежним форматом: старый снимок отклоняется, а не применяется вслепую.
        [Fact]
        public void TryUnpack_PreviousVersion_ReturnsFalse()
        {
            var envelope = new RouteSyncEnvelope
            {
                Version = RouteSnapshot.CurrentVersion - 1,
                Data = RouteSyncEnvelope.Pack(new RouteSnapshot()).Data
            };

            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(999)]
        public void TryUnpack_OtherVersion_ReturnsFalse(int version)
        {
            RouteSyncEnvelope valid = RouteSyncEnvelope.Pack(new RouteSnapshot());
            var envelope = new RouteSyncEnvelope
            {
                Version = version,
                Data = valid.Data
            };

            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        [Fact]
        public void TryUnpack_CorruptedGzip_ReturnsFalse()
        {
            var envelope = new RouteSyncEnvelope
            {
                Version = RouteSnapshot.CurrentVersion,
                Data = new byte[] { 0x1f, 0x8b, 0x08, 0x00, 0x01, 0x02, 0x03 }
            };

            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        [Fact]
        public void TryUnpack_GzipOfInvalidJson_ReturnsFalse()
        {
            var envelope = new RouteSyncEnvelope
            {
                Version = RouteSnapshot.CurrentVersion,
                Data = Gzip("this is not json")
            };

            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        [Fact]
        public void TryUnpack_GzipOfWrongJsonShape_ReturnsFalse()
        {
            var envelope = new RouteSyncEnvelope
            {
                Version = RouteSnapshot.CurrentVersion,
                Data = Gzip("[1, 2, 3]")
            };

            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        [Fact]
        public void Pack_NullSnapshot_ProducesEnvelopeThatCannotBeUnpacked()
        {
            RouteSyncEnvelope envelope = RouteSyncEnvelope.Pack(null);

            Assert.NotNull(envelope);
            Assert.False(RouteSyncEnvelope.TryUnpack(envelope, out _));
        }

        [Fact]
        public void PackUnpack_PreservesUnicodeNamesAndCoordinates()
        {
            var snapshot = new RouteSnapshot
            {
                DayPaths = new Dictionary<string, Dictionary<string, List<TilePoint>>>
                {
                    ["Себастиан"] = new Dictionary<string, List<TilePoint>>
                    {
                        ["Пляж"] = new List<TilePoint> { new TilePoint(10, 20), new TilePoint(-1, 3) }
                    }
                },
                ActiveScheduleKeys = new Dictionary<string, string> { ["Себастиан"] = "весна_Пн" }
            };

            RouteSyncEnvelope envelope = RouteSyncEnvelope.Pack(snapshot);
            Assert.True(RouteSyncEnvelope.TryUnpack(envelope, out RouteSnapshot restored));

            Assert.Equal(new[] { new TilePoint(10, 20), new TilePoint(-1, 3) },
                restored.DayPaths["Себастиан"]["Пляж"]);
            Assert.Equal("весна_Пн", restored.ActiveScheduleKeys["Себастиан"]);
        }

        [Fact]
        public void PackUnpack_EmptySnapshot_ReturnsObjectWithDefaults()
        {
            RouteSyncEnvelope envelope = RouteSyncEnvelope.Pack(new RouteSnapshot());
            Assert.True(RouteSyncEnvelope.TryUnpack(envelope, out RouteSnapshot restored));

            Assert.Empty(restored.DayPaths);
            Assert.Empty(restored.GlobalPaths);
            Assert.Empty(restored.TimedDayPaths);
            Assert.Empty(restored.TotalNpcList);
            Assert.Equal(RouteSnapshot.CurrentVersion, restored.Version);
        }

        private static byte[] Gzip(string text)
        {
            byte[] raw = Encoding.UTF8.GetBytes(text);
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, CompressionMode.Compress, leaveOpen: true))
                    gzip.Write(raw, 0, raw.Length);
                return output.ToArray();
            }
        }
    }
}
