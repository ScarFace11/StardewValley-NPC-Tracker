using Microsoft.Xna.Framework;

namespace NpcTrackerMod.UI
{
    /// <summary>Цвета текста на светлых карточках инспектора.</summary>
    internal static class UiColors
    {
        // Природная палитра: дерево, золото, листва и пергамент ванильных меню.
        public static readonly Color Wood      = new Color(149, 85, 14);
        public static readonly Color Gold      = new Color(176, 135, 22);
        public static readonly Color Leaf      = new Color(21, 84, 11);
        public static readonly Color Parchment = new Color(246, 238, 219);

        public static readonly Color Ink      = new Color(72, 44, 20);
        public static readonly Color InkSoft  = new Color(126, 94, 56);
        public static readonly Color Time     = new Color(132, 60, 8);
        public static readonly Color Dim      = new Color(158, 142, 118);
        public static readonly Color Muted    = new Color(128, 108, 82);
        public static readonly Color Neutral  = new Color(116, 78, 40);
        public static readonly Color Positive = new Color(64, 132, 46);
        public static readonly Color Negative = new Color(178, 56, 38);

        // Сильное, но ванильное выделение строки: пшеничный тон поверх пергамента.
        public static readonly Color RowCurrent = new Color(255, 231, 155);
        public static readonly Color RowSelected = new Color(255, 216, 120);
        public static readonly Color RowHover   = new Color(255, 241, 199);
        public static readonly Color RowFrame   = new Color(214, 164, 50);
    }
}
