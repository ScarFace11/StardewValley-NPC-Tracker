using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace NpcTrackerMod.UI
{
    /// <summary>Одна прокручиваемая область вкладки: общая ширина, инсет, шаг и минимальный бегунок.</summary>
    internal sealed class ScrollPane
    {
        public const int Width = 18;
        public const int Inset = 18;
        public const int MinThumb = 24;
        private const int TrackInsetY = 4;

        /// <summary>Шаг колеса и клавиш: страница текста на нажатие.</summary>
        public static int Step => Math.Max(48, UiMetrics.SmallLineH * 2);

        /// <summary>Один шаг колеса для всех вкладок и скролла окна: вверх — минус, вниз — плюс.</summary>
        public static int WheelDelta(int direction) => direction > 0 ? -Step : Step;

        private int _offset;
        private int _contentHeight;
        private int _viewportHeight = 1;

        public int Offset => _offset;
        public int ContentHeight => _contentHeight;
        public int ViewportHeight => _viewportHeight;
        public bool Dragging { get; set; }
        public int MaxOffset => Math.Max(0, _contentHeight - Math.Max(1, _viewportHeight));
        public bool Scrollable => MaxOffset > 0;

        /// <summary>Меряет контент в update и подрезает смещение; true — смещение изменилось.</summary>
        public bool Measure(int contentHeight, int viewportHeight)
        {
            _contentHeight = Math.Max(0, contentHeight);
            _viewportHeight = Math.Max(1, viewportHeight);

            return SetOffset(_offset);
        }

        public bool SetOffset(int value)
        {
            int next = UiMath.Clamp(value, 0, MaxOffset);
            if (next == _offset) return false;

            _offset = next;
            return true;
        }

        public bool ScrollBy(int delta) => SetOffset(_offset + delta);

        public void Reset() => _offset = 0;

        /// <summary>Область вкладки: жёлоб прижат к правому краю панели, а не контента.</summary>
        public static Rectangle AreaOf(MenuFrame frame) =>
            new Rectangle(frame.Panel.X, frame.Top, frame.Panel.Width, frame.Height);

        /// <summary>Жёлоб внутри области: прижат к её правому краю, отступы сверху и снизу одинаковые.</summary>
        public Rectangle Track(Rectangle area) =>
            new Rectangle(area.Right - Inset - Width, area.Y + TrackInsetY,
                Width, Math.Max(20, area.Height - TrackInsetY * 2));

        public Rectangle Track(MenuFrame frame) => Track(AreaOf(frame));

        /// <summary>Высота бегунка для любого списка меню: общий минимум и та же формула.</summary>
        public static int ThumbHeight(Rectangle track, int itemCount, int visible) =>
            UiMath.ThumbHeight(track.Height, itemCount, visible, MinThumb);

        public int ThumbHeight(Rectangle track) =>
            UiMath.ThumbHeight(track.Height, _contentHeight, _viewportHeight, MinThumb);

        public int ThumbY(Rectangle track) =>
            UiMath.ThumbY(track.Y, track.Height, ThumbHeight(track), _offset, MaxOffset);

        public void Draw(SpriteBatch b, MenuFrame frame) => Draw(b, AreaOf(frame));

        public void Draw(SpriteBatch b, Rectangle area)
        {
            if (!Scrollable) return;

            var track = Track(area);
            UiTheme.DrawScrollbar(b, track, ThumbY(track), ThumbHeight(track));
        }

        /// <summary>Ставит бегунок под курсор; true — смещение изменилось.</summary>
        public bool ApplyFromY(int y, MenuFrame frame) => ApplyFromY(y, AreaOf(frame));

        public bool ApplyFromY(int y, Rectangle area)
        {
            if (!Scrollable) return false;

            var track = Track(area);
            return SetOffset(UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                ThumbHeight(track), MaxOffset));
        }
    }
}
