using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NpcTrackerMod.Core;

namespace NpcTrackerMod.Multiplayer
{
    /// <summary>Сетевая обёртка снапшота маршрутов: версия формата + gzip-сжатый JSON.</summary>
    public class RouteSyncEnvelope
    {
        // Сжатый и распакованный снимок не должны раздувать память при злом сообщении.
        private const int MaxJsonBytes = 64 * 1024 * 1024;

        /// <summary>Версия формата сообщения.</summary>
        public int Version { get; set; }

        /// <summary>gzip-сжатый JSON снапшота (RouteSnapshot).</summary>
        public byte[] Data { get; set; }

        /// <summary>Сжимает снапшот в сообщение для отправки.</summary>
        public static RouteSyncEnvelope Pack(RouteSnapshot snapshot)
        {
            string json = JsonConvert.SerializeObject(snapshot);
            byte[] raw = Encoding.UTF8.GetBytes(json);

            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, CompressionMode.Compress, leaveOpen: true))
                    gzip.Write(raw, 0, raw.Length);

                return new RouteSyncEnvelope
                {
                    Version = RouteSnapshot.CurrentVersion,
                    Data = output.ToArray()
                };
            }
        }

        /// <summary>Распаковывает и десериализует сообщение. Возвращает false при несовместимой версии, повреждённых или пустых данных.</summary>
        public static bool TryUnpack(RouteSyncEnvelope envelope, out RouteSnapshot snapshot)
        {
            snapshot = null;
            if (envelope == null ||
                envelope.Version != RouteSnapshot.CurrentVersion ||
                envelope.Data == null ||
                envelope.Data.Length == 0)
            {
                return false;
            }

            if (envelope.Data.Length > RouteSyncProtocol.MaxSnapshotBytes)
                return false;

            try
            {
                string json;
                using (var input = new MemoryStream(envelope.Data))
                using (var gzip = new GZipStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    var buffer = new byte[8192];
                    int read;
                    while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (output.Length + read > MaxJsonBytes) return false;
                        output.Write(buffer, 0, read);
                    }

                    json = Encoding.UTF8.GetString(output.GetBuffer(), 0, (int)output.Length);
                }

                // Отсутствующая Version раньше подменялась значением по умолчанию.
                var root = JObject.Parse(json);
                if (root["Version"] == null || root["Version"].Type == JTokenType.Null)
                    return false;

                snapshot = root.ToObject<RouteSnapshot>();
                return snapshot != null && snapshot.Version == RouteSnapshot.CurrentVersion;
            }
            catch
            {
                snapshot = null;
                return false;
            }
        }
    }
}
