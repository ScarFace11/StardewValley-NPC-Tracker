namespace NpcTrackerMod.Multiplayer
{
    /// <summary>Версии и лимиты протокола передачи маршрутов между игроками.</summary>
    public static class RouteSyncProtocol
    {
        public const string HelloType = "RouteSnapshotHello";
        public const string ChunkType = "RouteSnapshotChunk";
        public const string StatusType = "RouteSnapshotStatus";

        public const int Version = 2;
        public const int ChunkBytes = 64 * 1024;
        public const int MaxSnapshotBytes = 2 * 1024 * 1024;
        public const int MaxChunks = 128;
        public const string Capabilities = "chunked,gzip";
    }

    /// <summary>Handshake: версия протокола, версия снимка, версия мода и возможности отправителя.</summary>
    public class RouteSyncHello
    {
        public int ProtocolVersion { get; set; }
        public int SnapshotVersion { get; set; }
        public string ModVersion { get; set; }
        public string Capabilities { get; set; }
    }

    /// <summary>Одна часть снимка; Checksum относится ко всему снимку.</summary>
    public class RouteSyncChunk
    {
        public int ProtocolVersion { get; set; }
        public string TransferId { get; set; }
        public int Index { get; set; }
        public int Count { get; set; }
        public int TotalBytes { get; set; }
        public int SnapshotVersion { get; set; }
        public string Checksum { get; set; }
        public byte[] Data { get; set; }
    }

    /// <summary>Служебный статус хоста, например отказ от слишком большого снимка.</summary>
    public class RouteSyncStatus
    {
        public int ProtocolVersion { get; set; }
        public string Reason { get; set; }
    }
}
