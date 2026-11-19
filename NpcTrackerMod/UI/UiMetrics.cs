using System;
using StardewValley;

namespace NpcTrackerMod.UI
{
    /// <summary>Размеры раскладки от нативных шрифтов: шрифты не масштабируются, растут только отступы и строки.</summary>
    internal static class UiMetrics
    {
        public static int SmallH =>
            (int)Math.Ceiling(Game1.smallFont.MeasureString("A").Y);

        public static int SmallLineH =>
            (int)Math.Ceiling(Game1.smallFont.MeasureString("Ag").Y);

        public static int DialogueH =>
            (int)Math.Ceiling(Game1.dialogueFont.MeasureString("A").Y);

        public static int DialogueLineH =>
            (int)Math.Ceiling(Game1.dialogueFont.MeasureString("Ag").Y);

        /// <summary>Базовый отступ окна; на стандартном UI остаётся прежним.</summary>
        public static int Pad => Math.Max(18, SmallH + 2);

        public static int Gap => Math.Max(6, Pad / 3);

        public static int TabH => Math.Max(54, DialogueH + 18);

        public static int TabGap => Math.Max(6, Gap);

        public static int MainRowH => Math.Max(54, SmallH + 30);

        public static int NpcRowH => Math.Max(52, SmallH + 28);

        public static int ControlH => Math.Max(44, SmallH + 18);

        public static int FooterH => Math.Max(40, SmallH + 14);

        public static int AvatarSize => Math.Max(40, SmallH + 12);

        public static int InfoRowH => Math.Max(46, SmallLineH + 16);

        public static int InfoHeaderH => Math.Max(56, DialogueLineH + 14);

        public static int InfoGapH => Math.Max(64, SmallLineH + 36);

        public static int InspectPad => Math.Max(20, Pad);

        public static int InspectHeaderH => Math.Max(92, DialogueH + SmallLineH + 32);

        public static int InspectRowH => Math.Max(28, SmallLineH + 2);

        public static int InspectDetailH => Math.Max(26, SmallLineH);

        public static int InspectButtonH => Math.Max(32, SmallLineH + 6);

        public static int InspectRowsTop => Math.Max(100,
            14 + InspectButtonH + SmallLineH * 2 + Gap);

        public static int InspectCardH => Math.Max(210,
            InspectRowsTop + InspectRowH + InspectButtonH + 44);

    }
}
