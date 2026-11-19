using System;
using StardewValley;

namespace NpcTrackerMod.UI
{
    /// <summary>Кнопка, ширина которой считается по подписи.</summary>
    internal static class UiButton
    {
        public static int Width(string label, int minWidth = 76, int padding = 28) =>
            Math.Max(minWidth, (int)Game1.smallFont.MeasureString(label).X + padding);
    }
}
