using System;
using NpcTrackerMod.Core;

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
        public const int MaxChunks = (MaxSnapshotBytes + ChunkBytes - 1) / ChunkBytes;
        public const string Capabilities = "chunked,gzip";

        /// <summary>Результат проверки части снимка до выделения буферов.</summary>
        public enum ChunkCheck
        {
            Ok,
            VersionMismatch,
            TooLarge,
            Corrupt
        }

        /// <summary>Проверяет часть снимка: версии, лимиты, число частей, длину Data и контрольную сумму.</summary>
        public static ChunkCheck CheckChunk(RouteSyncChunk chunk)
        {
            if (chunk == null) return ChunkCheck.Corrupt;
            if (chunk.ProtocolVersion != Version
                || chunk.SnapshotVersion != RouteSnapshot.CurrentVersion)
                return ChunkCheck.VersionMismatch;
            if (chunk.TotalBytes > MaxSnapshotBytes)
                return ChunkCheck.TooLarge;
            if (chunk.TotalBytes <= 0
                || chunk.Count != (chunk.TotalBytes + ChunkBytes - 1) / ChunkBytes
                || chunk.Index < 0 || chunk.Index >= chunk.Count
                || string.IsNullOrEmpty(chunk.TransferId)
                || string.IsNullOrEmpty(chunk.Checksum) || chunk.Checksum.Length != 64
                || chunk.Data == null
                || chunk.Data.Length != Math.Min(ChunkBytes, chunk.TotalBytes - chunk.Index * ChunkBytes))
                return ChunkCheck.Corrupt;
            return ChunkCheck.Ok;
        }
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
