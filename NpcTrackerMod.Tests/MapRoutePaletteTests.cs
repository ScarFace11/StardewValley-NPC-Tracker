using System;
using System.Linq;
using NpcTrackerMod.Rendering;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Проверяет, что несколько NPC на карте получают разные цвета.</summary>
    public class MapRoutePaletteTests
    {
        [Fact]
        public void Assign_GivesSeveralNpcsDistinctColors()
        {
            string[] names = { "Abigail", "Haley", "Penny", "Sebastian" };

            var slots = MapRoutePalette.Assign(names);

            Assert.Equal(names.Length, slots.Values.Distinct().Count());
            Assert.Equal(names.Length, names
                .Select(name => MapRoutePalette.ColorAt(slots[name]).Packed)
                .Distinct()
                .Count());
        }

        [Fact]
        public void Assign_IsStableRegardlessOfInputOrder()
        {
            string[] first = { "Abigail", "Haley", "Penny", "Sebastian" };
            string[] reversed = first.Reverse().ToArray();

            var a = MapRoutePalette.Assign(first);
            var b = MapRoutePalette.Assign(reversed);

            foreach (string name in first)
                Assert.Equal(a[name], b[name]);
        }

        [Fact]
        public void Assign_KeepsOverflowColorsDistinct()
        {
            var names = Enumerable.Range(0, 32).Select(i => "NPC" + i).ToArray();

            var slots = MapRoutePalette.Assign(names);
            var colors = names.Select(name => MapRoutePalette.ColorAt(slots[name]).Packed).ToArray();

            Assert.Equal(names.Length, slots.Values.Distinct().Count());
            Assert.Equal(names.Length, colors.Distinct().Count());
        }
    }
}
