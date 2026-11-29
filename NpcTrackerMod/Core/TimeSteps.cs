namespace NpcTrackerMod.Core
{
    /// <summary>Шаги фильтра времени: «весь день», затем каждый час с 6:00 до 26:00.</summary>
    public static class TimeSteps
    {
        public static readonly int[] Values =
        {
            -1,
            600, 700, 800, 900, 1000, 1100, 1200,
            1300, 1400, 1500, 1600, 1700, 1800,
            1900, 2000, 2100, 2200, 2300, 2400, 2500, 2600
        };
    }
}
