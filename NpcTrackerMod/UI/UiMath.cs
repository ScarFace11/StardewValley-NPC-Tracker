using System;
using System.Collections.Generic;

namespace NpcTrackerMod.UI
{
    /// <summary>Прямоугольник без XNA: используется чистой геометрией интерфейса.</summary>
    public readonly struct UiRect
    {
        public UiRect(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public int Right => X + Width;
        public int Bottom => Y + Height;

        /// <summary>Полуоткрытая проверка попадания: правая и нижняя границы не входят.</summary>
        public bool Contains(int x, int y) =>
            x >= X && x < Right && y >= Y && y < Bottom;
    }

    /// <summary>Целочисленная геометрия меню: ползунки, прокрутка, чипы и размеры окна.</summary>
    public static class UiMath
    {
        /// <summary>Зажимает значение в отрезок; при перевёрнутых границах возвращает min.</summary>
        public static int Clamp(int value, int min, int max) =>
            max < min ? min : Math.Min(Math.Max(value, min), max);

        /// <summary>Индекс положения ползунка по координате X внутри жёлоба.</summary>
        public static int SliderIndex(int x, int trackX, int trackWidth, int steps)
        {
            if (steps <= 0 || trackWidth <= 0) return 0;

            float t = (float)(x - trackX) / trackWidth;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;

            return Clamp((int)(t * steps + 0.5f), 0, steps);
        }

        /// <summary>Координата бегунка ползунка по индексу шага.</summary>
        public static int SliderThumbX(int trackX, int trackWidth, int index, int steps)
        {
            if (steps <= 0 || trackWidth <= 0) return trackX;

            int i = Clamp(index, 0, steps);
            return trackX + (int)((long)i * trackWidth / steps);
        }

        /// <summary>Центр бегунка: крайние шаги стоят внутри жёлоба на половину его ширины.</summary>
        public static int SliderThumbCenterX(int trackX, int trackWidth, int knobWidth, int index,
            int steps)
        {
            int knob = Math.Max(0, knobWidth);
            int span = trackWidth - knob;
            if (steps <= 0 || span <= 0) return trackX + knob / 2;

            int i = Clamp(index, 0, steps);
            return trackX + knob / 2 + (int)((long)i * span / steps);
        }

        /// <summary>Шаг под курсором с учётом ширины бегунка — обратное к SliderThumbCenterX.</summary>
        public static int SliderIndexAt(int x, int trackX, int trackWidth, int knobWidth, int steps)
        {
            int knob = Math.Max(0, knobWidth);
            int span = Math.Max(1, trackWidth - knob);
            return SliderIndex(x - knob / 2, trackX, span, steps);
        }

        /// <summary>Отступ группы: предпочтительный, сжатый по остатку высоты, но не ниже минимума.</summary>
        public static int GroupOffset(int space, int preferred, int minimum) =>
            space >= preferred * 2 ? preferred : Math.Max(minimum, Math.Max(0, space) / 2);

        /// <summary>Индекс фокуса после пересборки списка: не выходит за его границы.</summary>
        public static int FocusIndex(int index, int count) =>
            Math.Max(0, Math.Min(index, count - 1));

        /// <summary>Соседний регион для WASD: сначала в той же полосе/колонке, иначе ближайший в сторону.</summary>
        public static int SpatialFocusIndex(IReadOnlyList<UiRect> rects, int current, int dx, int dy)
        {
            if (rects == null || rects.Count == 0) return 0;

            int index = FocusIndex(current, rects.Count);
            if (dx == 0 && dy == 0) return index;

            bool horizontal = dx != 0;
            int direction = Math.Sign(horizontal ? dx : dy);
            var origin = rects[index];
            long originAxis = horizontal
                ? origin.X * 2L + origin.Width
                : origin.Y * 2L + origin.Height;
            long originCross = horizontal
                ? origin.Y * 2L + origin.Height
                : origin.X * 2L + origin.Width;

            int best = index;
            bool hasBest = false;
            bool bestAligned = false;
            long bestScore = long.MaxValue;

            for (int i = 0; i < rects.Count; i++)
            {
                if (i == index) continue;

                var candidate = rects[i];
                long axis = horizontal
                    ? candidate.X * 2L + candidate.Width
                    : candidate.Y * 2L + candidate.Height;
                long side = (axis - originAxis) * direction;
                if (side <= 0) continue;

                long cross = horizontal
                    ? candidate.Y * 2L + candidate.Height
                    : candidate.X * 2L + candidate.Width;
                long crossDistance = Math.Abs(cross - originCross);
                bool aligned = horizontal
                    ? Math.Min(origin.Bottom, candidate.Bottom) > Math.Max(origin.Y, candidate.Y)
                    : Math.Min(origin.Right, candidate.Right) > Math.Max(origin.X, candidate.X);
                long score = side * 4 + crossDistance;

                if (!hasBest || (aligned && !bestAligned)
                    || (aligned == bestAligned && score < bestScore))
                {
                    best = i;
                    hasBest = true;
                    bestAligned = aligned;
                    bestScore = score;
                }
            }

            return best;
        }

        /// <summary>Прокрутка окна, при которой элемент виден во вьюпорте целиком.</summary>
        public static int FocusScroll(int localTop, int localHeight, int scroll,
            int maxScroll, int viewportHeight)
        {
            if (maxScroll <= 0 || viewportHeight <= 0) return 0;

            const int margin = 16;
            int topLimit    = localTop - margin + 8;
            int bottomLimit = localTop + localHeight - viewportHeight + margin + 8;
            int low  = Math.Max(0, Math.Min(bottomLimit, maxScroll));
            int high = Math.Min(maxScroll, Math.Max(low, topLimit));

            return Clamp(scroll, low, high);
        }

        /// <summary>Сколько позиций прокрутки есть при данном числе строк и видимых строк.</summary>
        public static int ScrollMax(int itemCount, int visible) =>
            Math.Max(0, itemCount - Math.Max(1, visible));

        /// <summary>Зажимает смещение прокрутки в допустимый диапазон.</summary>
        public static int ClampScroll(int offset, int itemCount, int visible) =>
            Clamp(offset, 0, ScrollMax(itemCount, visible));

        /// <summary>Смещение прокрутки, при котором элемент с индексом index попадает в видимое окно.</summary>
        public static int EnsureVisible(int offset, int index, int visible, int itemCount)
        {
            int rows = Math.Max(1, visible);
            int max  = ScrollMax(itemCount, rows);

            if (index < 0) return Clamp(offset, 0, max);

            int next = offset;
            if (index < next) next = index;
            else if (index >= next + rows) next = index - rows + 1;

            return Clamp(next, 0, max);
        }

        /// <summary>Высота бегунка пропорциональна видимой части, но не меньше minThumb.</summary>
        public static int ThumbHeight(int trackHeight, int itemCount, int visible, int minThumb)
        {
            if (trackHeight <= 0) return 0;
            if (itemCount <= 0) return trackHeight;

            int h = (int)((long)trackHeight * Math.Max(1, visible) / itemCount);
            return Math.Min(trackHeight, Math.Max(minThumb, h));
        }

        /// <summary>Смещение бегунка внутри полосы прокрутки.</summary>
        public static int ThumbY(int trackY, int trackHeight, int thumbHeight, int offset, int maxOffset)
        {
            if (maxOffset <= 0) return trackY;

            int range = Math.Max(0, trackHeight - thumbHeight);
            return trackY + (int)((long)range * Clamp(offset, 0, maxOffset) / maxOffset);
        }

        /// <summary>Позиция прокрутки по Y курсора: центр бегунка идёт за мышью.</summary>
        public static int ScrollFromThumbY(int y, int trackY, int trackHeight, int thumbHeight, int maxOffset)
        {
            if (maxOffset <= 0) return 0;

            int range = trackHeight - thumbHeight;
            if (range <= 0) return 0;

            float t = (y - trackY - thumbHeight / 2f) / range;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;

            return Clamp((int)Math.Round(t * maxOffset), 0, maxOffset);
        }

        /// <summary>Сколько строк помещается между верхом списка и нижней границей.</summary>
        public static int VisibleRows(int listTop, int listBottom, int rowHeight, int minRows, int maxRows)
        {
            if (rowHeight <= 0) return minRows;

            int rows = (listBottom - listTop) / rowHeight;
            return Clamp(rows, minRows, Math.Max(minRows, maxRows));
        }

        /// <summary>Координата отметки на шкале из total позиций.</summary>
        public static int TimelineX(int trackX, int trackWidth, int index, int total)
        {
            if (total <= 1 || trackWidth <= 0) return trackX + trackWidth / 2;

            int i = Clamp(index, 0, total - 1);
            return trackX + (int)((long)i * trackWidth / (total - 1));
        }

        /// <summary>Ширина окна меню: не шире предела и не шире места слева от вкладок.</summary>
        public static int PanelWidth(int viewportWidth, int tabWidth, int maxWidth, int padding)
        {
            int available = viewportWidth - tabWidth - padding;
            return Math.Max(0, Math.Min(maxWidth, available));
        }

        /// <summary>Верх блока вкладок по центру панели, но не выше minOffset.</summary>
        public static int TabBlockTop(int panelTop, int panelHeight, int count, int tabHeight, int gap, int minOffset)
        {
            int blockHeight = count * tabHeight + Math.Max(0, count - 1) * gap;
            return panelTop + Math.Max(minOffset, (panelHeight - blockHeight) / 2);
        }

        /// <summary>Индекс по кругу для любого направления сдвига.</summary>
        public static int WrapIndex(int index, int delta, int count) =>
            count <= 0 ? 0 : ((index + delta) % count + count) % count;

        /// <summary>Раскладка чипов по строкам с переносом и отбрасыванием не влезших по высоте.</summary>
        public static List<UiRect> LayoutChips(int startX, int startY, int maxWidth, int bottomY,
            int chipHeight, int gap, IReadOnlyList<int> widths)
        {
            var result = new List<UiRect>();
            if (widths == null || chipHeight <= 0 || maxWidth <= 0) return result;

            int x = startX;
            int y = startY;
            int rightEdge = startX + maxWidth;

            for (int i = 0; i < widths.Count; i++)
            {
                int w = Math.Min(Math.Max(0, widths[i]), maxWidth);

                // Чип не влезает в остаток строки — переносим, кроме случая первого в строке.
                if (x > startX && x + w > rightEdge)
                {
                    x = startX;
                    y += chipHeight + gap;
                }

                if (y + chipHeight > bottomY) break;

                result.Add(new UiRect(x, y, w, chipHeight));
                x += w + gap;
            }

            return result;
        }
    }
}
