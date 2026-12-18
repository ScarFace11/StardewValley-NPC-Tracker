using System;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Порог уведомлений из config.json сводится к диапазону 30–120 минут.</summary>
    public class AlertLimitsTests
    {
        [Theory]
        [InlineData(100000, 60, 120)]      // огромное значение из config.json
        [InlineData(int.MaxValue, 30, 120)]
        [InlineData(240, 30, 120)]
        [InlineData(121, 30, 120)]
        [InlineData(120, 30, 120)]
        [InlineData(45, 30, 45)]           // внутри диапазона остаётся как есть
        [InlineData(30, 90, 30)]
        [InlineData(10, 60, 30)]
        [InlineData(int.MinValue, 60, 60)] // ≤ 0 — действует общий порог
        [InlineData(-5, 60, 60)]
        [InlineData(0, 60, 60)]
        [InlineData(0, 100000, 120)]       // общий порог тоже зажимается
        [InlineData(0, -5, 30)]
        public void Resolve_ClampsPersonalAndGlobal(int personal, int fallback, int expected)
            => Assert.Equal(expected, AlertLimits.Resolve(personal, fallback));

        [Theory]
        [InlineData(-1, 30)]
        [InlineData(0, 30)]
        [InlineData(29, 30)]
        [InlineData(30, 30)]
        [InlineData(90, 90)]
        [InlineData(120, 120)]
        [InlineData(121, 120)]
        [InlineData(int.MaxValue, 120)]
        public void Clamp_StaysInsideRange(int minutes, int expected)
            => Assert.Equal(expected, AlertLimits.Clamp(minutes));

        private static readonly int[] Steps = { 30, 60, 90, 120 };

        [Theory]
        [InlineData(int.MinValue, 30)]
        [InlineData(-30, 30)]
        [InlineData(45, 30)]
        [InlineData(50, 60)]
        [InlineData(120, 120)]
        [InlineData(int.MaxValue, 120)]
        public void Nearest_UsesClosestStepWithoutOverflow(int minutes, int expected) =>
            Assert.Equal(expected, AlertLimits.Nearest(minutes, Steps));

        [Theory]
        [InlineData(30, true)]
        [InlineData(120, true)]
        [InlineData(29, false)]
        [InlineData(121, false)]
        [InlineData(-1, false)]
        public void IsSupported_ChecksRange(int minutes, bool expected)
            => Assert.Equal(expected, AlertLimits.IsSupported(minutes));
    }
}
