namespace NpcTrackerMod.Core
{
    /// <summary>Единый флаг подробного логирования: включается вместе с диагностикой производительности.</summary>
    public static class LogSettings
    {
        /// <summary>True — писать в лог построчные подробности загрузки расписаний и маршрутов.</summary>
        public static bool Verbose { get; set; }
    }
}
