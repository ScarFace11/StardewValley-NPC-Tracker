using System;
using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Список вариантов расписания идёт по подписи, а не по порядку загрузки.</summary>
    public class VariantKeyOrderTests
    {
        private static string Label(string key) => key.Replace('_', ' ');

        [Fact]
        public void Sort_UsesShownLabel()
        {
            var keys = new[] { "winter_Tue", "spring_Mon", "fall_Wed" };

            Assert.Equal(new[] { "fall_Wed", "spring_Mon", "winter_Tue" },
                VariantKeyOrder.Sort(keys, Label));
        }

        [Fact]
        public void Sort_EmptyAndNullKeys_AreSkipped()
        {
            var keys = new[] { "spring_Mon", null, "", "fall_Wed" };

            Assert.Equal(new[] { "fall_Wed", "spring_Mon" },
                VariantKeyOrder.Sort(keys, Label));
        }

        [Fact]
        public void Sort_EqualLabels_FallBackToKey()
        {
            var keys = new[] { "B", "A" };

            Assert.Equal(new[] { "A", "B" }, VariantKeyOrder.Sort(keys, _ => "variant"));
        }

        [Fact]
        public void Sort_NullLabelAndNullInput_DoNotThrow()
        {
            Assert.Equal(new[] { "fall_Wed", "spring_Mon" },
                VariantKeyOrder.Sort(new[] { "spring_Mon", "fall_Wed" }, null));
            Assert.Empty(VariantKeyOrder.Sort(null, Label));
            Assert.Empty(VariantKeyOrder.Sort(Array.Empty<string>(), Label));
        }
    }
}
