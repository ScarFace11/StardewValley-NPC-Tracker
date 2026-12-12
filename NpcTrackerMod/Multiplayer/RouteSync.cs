using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace NpcTrackerMod.Multiplayer
{
    /// <summary>Синхронизация маршрутов: handshake, снимок частями и локальный fallback.</summary>
    public class RouteSync
    {
        /// <summary>Идентификатор старого цельного сообщения — оставлен для совместимости приёма.</summary>
        public const string MessageType = "RouteSnapshot";

        // Сколько тиков ждать снапшот хоста, прежде чем строить маршруты локально (~5 сек).
        private const int FallbackTicks = 300;

        /// <summary>Текущее состояние синхронизации — по нему меню показывает, откуда маршруты.</summary>
        public RouteSyncState State { get; private set; } = RouteSyncState.Singleplayer;

        private readonly IMonitor _monitor;
        private readonly IModHelper _helper;
        private readonly string _modId;
        private readonly string _modVersion;
        private readonly NpcPathStore _store;
        private readonly NpcRegistry _registry;
        private readonly Action _refreshScreenVisuals;
        private readonly Action _populateModSources;
        private readonly Action _cancelLocalBuild;

        private RouteSnapshot _pendingSnapshot;
        private bool _awaitingSync;
        private int _fallbackTicksLeft;
        private Action _fallbackBuild;

        // Собственный флаг дня: снапшот, пришедший до DayStarted, откладывается и применяется в DayStarted.
        private bool _dayActive;

        // Причина принудительного локального построения: несовместимость версий или слишком большой снимок.
        private bool _forceFallback;
        private string _fallbackProblem;

        // Сборка частей одного снимка.
        private string _incomingTransferId;
        private string _incomingChecksum;
        private int _incomingCount;
        private int _incomingTotalBytes;
        private int _incomingSnapshotVersion;
        private byte[][] _incomingChunks;

        public RouteSync(
            IMonitor monitor,
            IModHelper helper,
            string modId,
            string modVersion,
            NpcPathStore store,
            NpcRegistry registry,
            Action refreshScreenVisuals,
            Action populateModSources,
            Action cancelLocalBuild = null)
        {
            _monitor = monitor;
            _helper = helper;
            _modId = modId;
            _modVersion = modVersion ?? string.Empty;
            _store = store;
            _registry = registry;
            _refreshScreenVisuals = refreshScreenVisuals;
            _populateModSources = populateModSources;
            _cancelLocalBuild = cancelLocalBuild;
        }

        /// <summary>Фарм-хэнд в мультиплеере не строит маршруты локально — ждёт снапшот хоста.</summary>
        public bool ShouldSkipLocalBuild => Context.IsMultiplayer && !Context.IsMainPlayer;

        /// <summary>Вызывается в DayStarted на фарм-хэнде. Применяет снапшот или начинает ожидание с фолбэком.</summary>
        public void WaitForHostRoutes(Action buildLocalRoutes)
        {
            _dayActive = true;
            _fallbackBuild = buildLocalRoutes;

            if (_forceFallback)
            {
                StartForcedFallback();
                return;
            }

            if (_pendingSnapshot != null)
            {
                var snapshot = _pendingSnapshot;
                _pendingSnapshot = null;
                ApplySnapshot(snapshot);
                return;
            }

            _awaitingSync = true;
            _fallbackTicksLeft = FallbackTicks;
            State = RouteSyncState.WaitingForHost;
            _monitor.Log("Ожидание маршрутов от хоста...", LogLevel.Trace);
        }

        /// <summary>Хост: строит снапшот дня и рассылает его фарм-хэндам.</summary>
        public void BroadcastDayRoutes(bool includeGlobalPaths = false)
        {
            if (!Context.IsMultiplayer || !Context.IsMainPlayer) return;
            _dayActive = true;

            State = RouteSyncState.Synced;
            SendSnapshot(RouteSnapshot.Capture(_store, _registry, includeGlobalPaths), null);
        }

        /// <summary>Вызывается при завершении дня: отменяет ожидание и фолбэк.</summary>
        public void OnDayEnding()
        {
            _dayActive = false;
            _awaitingSync = false;
            _fallbackBuild = null;
            _forceFallback = false;
            _fallbackProblem = null;
            _pendingSnapshot = null;
            ResetIncoming();
            State = Context.IsMultiplayer ? RouteSyncState.WaitingForHost : RouteSyncState.Singleplayer;
        }

        /// <summary>Хост: отправляет игроку, подключившемуся посреди дня, полный снапшот.</summary>
        public void SendSnapshotToPeer(long playerId)
        {
            if (!Context.IsMultiplayer || !Context.IsMainPlayer) return;

            SendSnapshot(RouteSnapshot.Capture(_store, _registry), new[] { playerId });
        }

        /// <summary>Тикает каждый апдейт: запускает фолбэк, если снапшот так и не пришёл.</summary>
        public void Tick()
        {
            if (!_awaitingSync) return;

            if (--_fallbackTicksLeft <= 0)
                TriggerFallback();
        }

        /// <summary>Обработчик ModMessageReceived: handshake, части снимка, служебный статус или старый цельный снимок.</summary>
        public void HandleModMessageReceived(ModMessageReceivedEventArgs e)
        {
            if (e.FromModID != _modId) return;

            // Хост ещё не загружен (титульный экран, выход из сохранения): сравнивать не с чем,
            // а long? со значением null не равен ни одному отправителю.
            if (Game1.MasterPlayer?.UniqueMultiplayerID != e.FromPlayerID) return;

            if (e.Type == RouteSyncProtocol.HelloType)
            {
                HandleHello(e);
                return;
            }

            if (e.Type == RouteSyncProtocol.StatusType)
            {
                HandleStatus(e);
                return;
            }

            if (e.Type == RouteSyncProtocol.ChunkType)
            {
                HandleChunk(e);
                return;
            }

            if (e.Type == MessageType)
                HandleLegacySnapshot(e);
        }

        // ── Внутреннее: отправка ──────────────────────────────────────────────────

        private void SendSnapshot(RouteSnapshot snapshot, long[] recipients)
        {
            try
            {
                var envelope = RouteSyncEnvelope.Pack(snapshot);

                if (envelope.Data.Length > RouteSyncProtocol.MaxSnapshotBytes)
                {
                    _monitor.Log(
                        $"Снимок маршрутов слишком большой: {envelope.Data.Length} байт.",
                        LogLevel.Warn);
                    State = RouteSyncState.SnapshotTooLarge;
                    SendStatus("too-large", recipients);
                    return;
                }

                SendHello(recipients);

                string transferId = Guid.NewGuid().ToString("N");
                string checksum = ComputeChecksum(envelope.Data);
                int count = Math.Max(1,
                    (envelope.Data.Length + RouteSyncProtocol.ChunkBytes - 1)
                    / RouteSyncProtocol.ChunkBytes);

                for (int i = 0; i < count; i++)
                {
                    int offset = i * RouteSyncProtocol.ChunkBytes;
                    int length = Math.Min(RouteSyncProtocol.ChunkBytes,
                        envelope.Data.Length - offset);
                    var data = new byte[length];
                    Buffer.BlockCopy(envelope.Data, offset, data, 0, length);

                    _helper.Multiplayer.SendMessage(
                        new RouteSyncChunk
                        {
                            ProtocolVersion = RouteSyncProtocol.Version,
                            TransferId = transferId,
                            Index = i,
                            Count = count,
                            TotalBytes = envelope.Data.Length,
                            SnapshotVersion = RouteSnapshot.CurrentVersion,
                            Checksum = checksum,
                            Data = data
                        },
                        RouteSyncProtocol.ChunkType,
                        new[] { _modId },
                        recipients);
                }

                _monitor.Log(
                    $"Отправлен снапшот маршрутов: {envelope.Data.Length} байт, частей: {count}.",
                    LogLevel.Debug);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Не удалось отправить снапшот маршрутов: {ex.Message}", LogLevel.Error);
                State = RouteSyncState.SendFailed;
            }
        }

        private void SendHello(long[] recipients)
        {
            _helper.Multiplayer.SendMessage(
                new RouteSyncHello
                {
                    ProtocolVersion = RouteSyncProtocol.Version,
                    SnapshotVersion = RouteSnapshot.CurrentVersion,
                    ModVersion = _modVersion,
                    Capabilities = RouteSyncProtocol.Capabilities
                },
                RouteSyncProtocol.HelloType,
                new[] { _modId },
                recipients);
        }

        private void SendStatus(string reason, long[] recipients)
        {
            _helper.Multiplayer.SendMessage(
                new RouteSyncStatus
                {
                    ProtocolVersion = RouteSyncProtocol.Version,
                    Reason = reason
                },
                RouteSyncProtocol.StatusType,
                new[] { _modId },
                recipients);
        }

        // ── Внутреннее: приём ─────────────────────────────────────────────────────

        private void HandleHello(ModMessageReceivedEventArgs e)
        {
            RouteSyncHello hello;
            try { hello = e.ReadAs<RouteSyncHello>(); }
            catch (Exception ex)
            {
                _monitor.Log($"Не удалось прочитать handshake маршрутов: {ex.Message}", LogLevel.Warn);
                return;
            }

            if (hello == null) return;

            bool incompatible = hello.ProtocolVersion != RouteSyncProtocol.Version
                || hello.SnapshotVersion != RouteSnapshot.CurrentVersion
                || (!string.IsNullOrEmpty(hello.ModVersion)
                    && !string.Equals(hello.ModVersion, _modVersion, StringComparison.Ordinal))
                || !HasCapability(hello.Capabilities, "chunked")
                || !HasCapability(hello.Capabilities, "gzip");

            if (!incompatible)
            {
                // Handshake подтвердил, что хост жив: не запускаем fallback во время большой передачи.
                if (_awaitingSync) _fallbackTicksLeft = FallbackTicks;
                return;
            }

            _forceFallback = true;
            _fallbackProblem = "version";
            State = RouteSyncState.VersionMismatch;
            _monitor.Log("Версии мода или протокола маршрутов не совпадают — нужен локальный маршрут.",
                LogLevel.Warn);

            if (_awaitingSync) TriggerFallback();
        }

        private static bool HasCapability(string capabilities, string name)
        {
            if (string.IsNullOrEmpty(capabilities)) return false;

            foreach (string part in capabilities.Split(','))
            {
                if (string.Equals(part.Trim(), name, StringComparison.Ordinal)) return true;
            }

            return false;
        }

        private void HandleStatus(ModMessageReceivedEventArgs e)
        {
            RouteSyncStatus status;
            try { status = e.ReadAs<RouteSyncStatus>(); }
            catch { return; }

            if (status == null || status.ProtocolVersion != RouteSyncProtocol.Version
                || status.Reason != "too-large") return;

            // Поздний отказ от полного снимка не должен выбрасывать уже полученные маршруты дня.
            bool keepSyncedRoutes = State == RouteSyncState.Synced && !_awaitingSync;
            ResetIncoming();
            if (keepSyncedRoutes) return;

            _forceFallback = true;
            _fallbackProblem = "too-large";
            State = RouteSyncState.SnapshotTooLarge;
            ResetIncoming();

            if (_awaitingSync) TriggerFallback();
        }

        private void HandleChunk(ModMessageReceivedEventArgs e)
        {
            // После явного отказа handshake/размера хост больше не авторитетен до следующего дня.
            if (_forceFallback)
            {
                ResetIncoming();
                return;
            }

            RouteSyncChunk chunk;
            try { chunk = e.ReadAs<RouteSyncChunk>(); }
            catch (Exception ex)
            {
                _monitor.Log($"Не удалось прочитать часть снимка маршрутов: {ex.Message}", LogLevel.Warn);
                return;
            }

            if (chunk == null || chunk.ProtocolVersion != RouteSyncProtocol.Version)
            {
                FailIncoming("version");
                return;
            }

            if (chunk.SnapshotVersion != RouteSnapshot.CurrentVersion
                || string.IsNullOrEmpty(chunk.TransferId)
                || chunk.Count <= 0 || chunk.Count > RouteSyncProtocol.MaxChunks
                || chunk.Index < 0 || chunk.Index >= chunk.Count
                || chunk.TotalBytes <= 0
                || chunk.TotalBytes > RouteSyncProtocol.MaxSnapshotBytes
                || chunk.Data == null
                || chunk.Data.Length == 0
                || chunk.Data.Length > RouteSyncProtocol.ChunkBytes)
            {
                FailIncoming(chunk.TotalBytes > RouteSyncProtocol.MaxSnapshotBytes
                    ? "too-large" : "version");
                return;
            }

            if (_awaitingSync) _fallbackTicksLeft = FallbackTicks;

            if (_incomingTransferId != chunk.TransferId)
            {
                _incomingTransferId = chunk.TransferId;
                _incomingChecksum = chunk.Checksum;
                _incomingCount = chunk.Count;
                _incomingTotalBytes = chunk.TotalBytes;
                _incomingSnapshotVersion = chunk.SnapshotVersion;
                _incomingChunks = new byte[chunk.Count][];
            }

            if (chunk.Count != _incomingCount
                || chunk.TotalBytes != _incomingTotalBytes
                || chunk.SnapshotVersion != _incomingSnapshotVersion
                || chunk.Checksum != _incomingChecksum)
            {
                ResetIncoming();
                return;
            }

            _incomingChunks[chunk.Index] = chunk.Data;
            if (_incomingChunks.Any(part => part == null)) return;

            int total = _incomingChunks.Sum(part => part.Length);
            if (total != _incomingTotalBytes)
            {
                FailIncoming("corrupt");
                return;
            }

            var data = new byte[total];
            int offset = 0;
            foreach (var part in _incomingChunks)
            {
                Buffer.BlockCopy(part, 0, data, offset, part.Length);
                offset += part.Length;
            }

            if (!string.Equals(ComputeChecksum(data), _incomingChecksum,
                StringComparison.OrdinalIgnoreCase))
            {
                FailIncoming("corrupt");
                return;
            }

            int snapshotVersion = _incomingSnapshotVersion;
            ResetIncoming();

            if (!RouteSyncEnvelope.TryUnpack(
                new RouteSyncEnvelope
                {
                    Version = snapshotVersion,
                    Data = data
                }, out var snapshot))
            {
                FailIncoming("corrupt");
                return;
            }

            ReceiveSnapshot(snapshot);
        }

        private void HandleLegacySnapshot(ModMessageReceivedEventArgs e)
        {
            if (_forceFallback) return;

            RouteSyncEnvelope envelope;
            try { envelope = e.ReadAs<RouteSyncEnvelope>(); }
            catch (Exception ex)
            {
                _monitor.Log($"Не удалось прочитать сетевое сообщение маршрутов: {ex.Message}", LogLevel.Error);
                return;
            }

            if (!RouteSyncEnvelope.TryUnpack(envelope, out var snapshot))
            {
                _monitor.Log("Снапшот маршрутов несовместим или повреждён — используется локальное построение.",
                    LogLevel.Warn);
                TriggerFallback();
                return;
            }

            ReceiveSnapshot(snapshot);
        }

        private void ReceiveSnapshot(RouteSnapshot snapshot)
        {
            if (_forceFallback) return;

            if (!Context.IsWorldReady || !_dayActive)
            {
                // Полный снимок с глобальными путями не должен затираться более поздним дневным.
                bool pendingHasGlobal = _pendingSnapshot != null
                    && _pendingSnapshot.IncludeGlobalPaths
                    && _pendingSnapshot.GlobalPaths != null
                    && _pendingSnapshot.GlobalPaths.Count > 0;
                if (!pendingHasGlobal || snapshot.IncludeGlobalPaths)
                    _pendingSnapshot = snapshot;
                return;
            }

            ApplySnapshot(snapshot);
        }

        private void FailIncoming(string reason)
        {
            // Поздний повреждённый снимок не должен ломать уже применённые маршруты хоста.
            bool keepSyncedRoutes = State == RouteSyncState.Synced && !_awaitingSync;
            ResetIncoming();
            if (keepSyncedRoutes) return;

            _forceFallback = true;
            _fallbackProblem = reason;
            State = reason == "too-large"
                ? RouteSyncState.SnapshotTooLarge
                : RouteSyncState.VersionMismatch;

            _monitor.Log(reason == "too-large"
                ? "Снимок маршрутов слишком большой — используется локальный маршрут."
                : "Снимок маршрутов повреждён или несовместим — используется локальный маршрут.",
                LogLevel.Warn);

            if (_awaitingSync) TriggerFallback();
        }

        private void ApplySnapshot(RouteSnapshot snapshot)
        {
            // Применённый снимок делает незавершённую сборку чанков ненужной.
            ResetIncoming();

            try
            {
                snapshot.ApplyTo(_store, _registry);
                _cancelLocalBuild?.Invoke();
                _populateModSources?.Invoke();
                _refreshScreenVisuals?.Invoke();

                _awaitingSync = false;
                _fallbackBuild = null;
                _pendingSnapshot = null;
                _forceFallback = false;
                _fallbackProblem = null;
                State = RouteSyncState.Synced;

                _monitor.Log("Маршруты хоста применены.", LogLevel.Debug);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Не удалось применить маршруты хоста: {ex.Message}", LogLevel.Error);
                TriggerFallback();
            }
        }

        private void StartForcedFallback()
        {
            _awaitingSync = true;
            _fallbackTicksLeft = 0;
            TriggerFallback();
        }

        private void TriggerFallback()
        {
            if (!_awaitingSync || _fallbackBuild == null) return;

            _awaitingSync = false;
            State = _fallbackProblem == "too-large"
                ? RouteSyncState.SnapshotTooLarge
                : _fallbackProblem == "version"
                    ? RouteSyncState.VersionMismatch
                    : RouteSyncState.Fallback;
            _fallbackProblem = null;

            var build = _fallbackBuild;
            _fallbackBuild = null;

            _monitor.Log("Снапшот хоста недоступен — строим маршруты локально.", LogLevel.Warn);
            build();
        }

        private void ResetIncoming()
        {
            _incomingTransferId = null;
            _incomingChecksum = null;
            _incomingCount = 0;
            _incomingTotalBytes = 0;
            _incomingSnapshotVersion = 0;
            _incomingChunks = null;
        }

        private static string ComputeChecksum(byte[] data)
        {
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(data).Select(b => b.ToString("x2")));
        }
    }
}
