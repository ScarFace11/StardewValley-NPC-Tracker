namespace NpcTrackerMod.Multiplayer
{
    /// <summary>Откуда взялись маршруты: одиночная игра, ожидание хоста, снимок хоста или локальный фолбэк.</summary>
    public enum RouteSyncState
    {
        Singleplayer,
        WaitingForHost,
        Synced,
        Fallback,
        SendFailed,
        VersionMismatch,
        SnapshotTooLarge
    }
}
