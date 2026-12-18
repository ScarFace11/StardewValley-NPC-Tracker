using System;
using System.Collections.Generic;

namespace NpcTrackerMod.UI
{
    /// <summary>Чистая раскладка окна инспектора: высота окна, область карточек и место пустой подсказки.</summary>
    public static class InspectLayoutRules
    {
        public const int EmptyBodyMin = 40;
        public const int EmptyBodyPad = 14;

        /// <summary>Высота тела пустого инспектора: сообщение не залезает в нижнюю полосу.</summary>
        public static int EmptyBodyHeight(int lineHeight) =>
            Math.Max(EmptyBodyMin, Math.Max(0, lineHeight) + EmptyBodyPad);

        /// <summary>Высота окна: у пустого инспектора есть строка сообщения, у списка — видимые слоты.</summary>
        public static int BoxHeight(int headerH, int gap, int visibleSlotHeight, int footerH,
            bool empty, int lineHeight) =>
            Math.Max(0, headerH) + Math.Max(0, gap)
            + (empty ? EmptyBodyHeight(lineHeight) : Math.Max(0, visibleSlotHeight))
            + Math.Max(0, footerH);

        /// <summary>Высота области карточек: она кончается над нижней полосой с кнопкой сброса.</summary>
        public static int ContentHeight(int visibleSlotHeight, int boxHeight, int headerH,
            int footerH) =>
            Math.Max(1, Math.Min(Math.Max(0, visibleSlotHeight),
                boxHeight - Math.Max(0, headerH) - Math.Max(0, footerH)));

        /// <summary>Верх строки пустого сообщения: по центру тела над нижней полосой.</summary>
        public static int EmptyTextTop(int headerH, int gap, int lineHeight) =>
            Math.Max(0, headerH) + Math.Max(0, gap)
            + Math.Max(0, (EmptyBodyHeight(lineHeight) - Math.Max(0, lineHeight)) / 2);
    }

    /// <summary>Ширины четырёх кнопок нижнего ряда карточки: колокол, «Шаги», «Меню», «Выбрать».</summary>
    public readonly struct InspectRowWidths
    {
        public InspectRowWidths(int w0, int w1, int w2, int w3)
        {
            W0 = w0;
            W1 = w1;
            W2 = w2;
            W3 = w3;
        }

        public int W0 { get; }
        public int W1 { get; }
        public int W2 { get; }
        public int W3 { get; }
    }

    /// <summary>Чистые правила нижнего ряда кнопок: в узком окне кнопки сжимаются, а не выходят за карточку.</summary>
    public static class InspectCardRowRules
    {
        /// <summary>Подбирает ширины так, чтобы ряд с промежутками целиком поместился в доступную ширину.</summary>
        public static InspectRowWidths Fit(int available, int gap, int count,
            int d0, int d1, int d2, int d3)
        {
            count = Math.Clamp(count, 0, 4);
            if (count == 0) return new InspectRowWidths(0, 0, 0, 0);

            var desired = new[] { Math.Max(0, d0), Math.Max(0, d1), Math.Max(0, d2), Math.Max(0, d3) };
            var widths = new int[4];
            int avail = Math.Max(0, available);
            int space = Math.Max(0, gap);
            int gaps = count > 1 ? space * (count - 1) : 0;
            long sum = 0;
            for (int i = 0; i < count; i++) sum += desired[i];

            if (sum + gaps <= avail)
            {
                for (int i = 0; i < count; i++) widths[i] = Math.Max(1, desired[i]);
            }
            else
            {
                // Промежутки остаются прежними: сжимаются только сами кнопки.
                int budget = Math.Max(0, avail - gaps);
                if (budget < count)
                {
                    for (int i = 0; i < count; i++) widths[i] = i < budget ? 1 : 0;
                }
                else
                {
                    int used = 0;
                    for (int i = 0; i < count; i++)
                    {
                        int w = sum > 0 ? (int)(desired[i] * budget / sum) : 0;
                        widths[i] = Math.Min(budget, Math.Max(1, w));
                        used += widths[i];
                    }

                    for (int i = count - 1; used > budget && i >= 0; i--)
                    {
                        int take = Math.Min(widths[i] - 1, used - budget);
                        widths[i] -= take;
                        used -= take;
                    }

                    if (used < budget) widths[count - 1] += budget - used;
                }
            }

            return new InspectRowWidths(widths[0], widths[1], widths[2], widths[3]);
        }
    }

    /// <summary>Чистые правила состояния карточек после пересборки списка.</summary>
    public static class InspectCardStateRules
    {
        /// <summary>Новый индекс карточки по имени; -1 — карточки в списке больше нет.</summary>
        public static int Reindex(IReadOnlyList<string> cardNames, string npcName)
        {
            if (cardNames == null || string.IsNullOrEmpty(npcName)) return -1;
            for (int i = 0; i < cardNames.Count; i++)
            {
                if (string.Equals(cardNames[i], npcName, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        /// <summary>Строка подсписка остаётся, только если она ещё есть в расписании.</summary>
        public static int ValidRow(int row, int rowCount) =>
            row >= 0 && row < rowCount ? row : -1;
    }

    /// <summary>Чистая геометрия выпадающей плашки оформления: строки остаются внутри плашки и окна.</summary>
    public static class InspectStyleRules
    {
        public const int BottomGap = 8;

        public static int PlateHeight(int buttonHeight, int optionRows, int rowHeight,
            int chevronHeight, int chevronPad) =>
            Math.Max(0, buttonHeight) + Math.Max(0, optionRows) * Math.Max(0, rowHeight)
            + Math.Max(0, chevronHeight) + Math.Max(0, chevronPad);

        /// <summary>Верх плашки: у нижней кромки она сдвигается вверх, но не выходит за шапку.</summary>
        public static int PlateTop(int buttonTop, int plateHeight, int boxBottom, int headerBottom) =>
            Math.Max(headerBottom, Math.Min(buttonTop, boxBottom - BottomGap - plateHeight));

        /// <summary>Верх строки варианта: отсчёт от верха плашки, а не от сдвинутой кнопки.</summary>
        public static int RowTop(int plateTop, int buttonHeight, int option, int rowHeight) =>
            plateTop + Math.Max(0, buttonHeight) + Math.Max(0, option) * Math.Max(0, rowHeight);
    }
}
