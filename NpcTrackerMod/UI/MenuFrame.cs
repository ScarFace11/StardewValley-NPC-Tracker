using System;
using Microsoft.Xna.Framework;

namespace NpcTrackerMod.UI
{
    /// <summary>Общая рамка контента вкладок: один верх, один низ и одни боковые края для всех вкладок.</summary>
    internal readonly struct MenuFrame
    {
        /// <summary>Место справа под полосу прокрутки контента.</summary>
        public const int ScrollReserve = 26;

        public MenuFrame(Rectangle panel, int pad)
        {
            Panel = panel;
            Pad = pad;
            Left = panel.X + pad + 6;
            Right = panel.Right - pad - ScrollReserve;
            Top = panel.Y + Math.Max(44, pad * 2);
            Bottom = panel.Bottom - pad;
        }

        /// <summary>Рамка панели меню в экранных координатах.</summary>
        public Rectangle Panel { get; }

        /// <summary>Внутренний отступ панели, из которого считаются края контента.</summary>
        public int Pad { get; }

        public int Left { get; }
        public int Right { get; }
        public int Top { get; }
        public int Bottom { get; }
        public int Width => Math.Max(1, Right - Left);
        public int Height => Math.Max(1, Bottom - Top);

        /// <summary>Смещение контента внутри панели: от верхней кромки панели до контента.</summary>
        public int OffsetY => Top - Panel.Y;

        /// <summary>Заголовок секции помещается в области контента целиком.</summary>
        public bool HeaderVisible(int y, int height) =>
            y >= Top && y + height <= Bottom;

        /// <summary>Строка помещается в области контента целиком.</summary>
        public bool RowVisible(Rectangle rect) =>
            rect.Width > 0 && rect.Height > 0 && rect.Y >= Top && rect.Bottom <= Bottom;
    }
}
