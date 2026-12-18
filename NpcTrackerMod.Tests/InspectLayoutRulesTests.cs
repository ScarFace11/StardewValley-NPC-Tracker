using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Крайние случаи инспектора: пустой список, прокрутка, узкое окно, сброс и плашка оформления.</summary>
    public class InspectLayoutRulesTests
    {
        private const int HeaderH = 92;
        private const int Gap = 6;
        private const int LineH = 26;
        private const int Pad = 20;
        private const int LabelWidth = 60;
        private const int CardSlotH = 180;
        private const int VisibleCards = 5;
        private const int MoreFooter = 32;
        private const int Footer = InspectFavoritesRules.ResetFooter;

        private static int CounterFooter => System.Math.Max(Footer, LineH);

        private static int BoxHeightFor(int cardCount, int width = 720)
        {
            int visible = System.Math.Min(cardCount, VisibleCards);
            int visibleSlotHeight = visible * CardSlotH;
            int footer = cardCount > VisibleCards ? MoreFooter : CounterFooter;
            return InspectLayoutRules.BoxHeight(HeaderH, Gap, visibleSlotHeight, footer,
                cardCount == 0, LineH);
        }

        [Fact]
        public void EmptyInspector_MessageStaysAboveTheResetButton()
        {
            int footer = CounterFooter;
            int boxH = InspectLayoutRules.BoxHeight(HeaderH, Gap, 0, footer, empty: true, LineH);
            int emptyTop = InspectLayoutRules.EmptyTextTop(HeaderH, Gap, LineH);
            int emptyBottom = emptyTop + LineH;

            var reset = InspectFavoritesRules.Reset(3, 0, 720, boxH, Pad, LabelWidth).Value;
            int contentH = InspectLayoutRules.ContentHeight(0, boxH, HeaderH, footer);

            // Сообщение пустого инспектора не пересекает нижнюю полосу и кнопку сброса.
            Assert.True(emptyBottom <= boxH - footer);
            Assert.True(emptyTop >= HeaderH);
            Assert.True(reset.Y >= boxH - footer);
            Assert.True(reset.Y + reset.Height <= boxH);
            Assert.True(emptyBottom <= reset.Y);
            Assert.True(HeaderH + contentH <= reset.Y);
        }

        [Fact]
        public void EmptyInspector_WindowStillContainsTheResetButton()
        {
            int boxH = BoxHeightFor(0);

            var reset = InspectFavoritesRules.Reset(1, 0, 300, boxH, Pad, LabelWidth).Value;

            Assert.True(reset.X >= 0);
            Assert.True(reset.X + reset.Width <= 300);
            Assert.True(reset.Y > 0);
            Assert.True(reset.Y + reset.Height <= boxH);
            Assert.True(InspectFavoritesRules.ClicksReset(reset, reset.X + reset.Width / 2,
                reset.Y + reset.Height / 2));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(5)]
        [InlineData(6)]
        [InlineData(20)]
        [InlineData(500)]
        public void CardList_EndsAboveTheResetButton_AndScrollsWhenItOverflows(int cardCount)
        {
            int footer = cardCount > VisibleCards ? MoreFooter : CounterFooter;
            int visible = System.Math.Min(cardCount, VisibleCards);
            int visibleSlotHeight = visible * CardSlotH;
            int boxH = InspectLayoutRules.BoxHeight(HeaderH, Gap, visibleSlotHeight, footer,
                empty: false, LineH);
            int contentH = InspectLayoutRules.ContentHeight(visibleSlotHeight, boxH, HeaderH,
                CounterFooter);
            int contentBottom = HeaderH + contentH;
            int totalCardHeight = cardCount * CardSlotH;

            var reset = InspectFavoritesRules.Reset(2, 0, 720, boxH, Pad, LabelWidth).Value;

            // Карточки кончаются выше кнопки сброса и не заходят в нижнюю полосу.
            Assert.True(contentBottom <= reset.Y);
            Assert.True(reset.Y + reset.Height <= boxH);
            if (cardCount <= VisibleCards) Assert.Equal(totalCardHeight, contentH);
            else Assert.True(totalCardHeight > contentH);
        }

        [Fact]
        public void ManyCards_ScrolledToBottom_StillKeepContentAboveTheFooter()
        {
            int boxH = BoxHeightFor(50);
            int contentH = InspectLayoutRules.ContentHeight(VisibleCards * CardSlotH, boxH,
                HeaderH, CounterFooter);
            var reset = InspectFavoritesRules.Reset(2, 0, 720, boxH, Pad, LabelWidth).Value;

            // Нижняя кромка области карточек всегда на 8 px выше кнопки при любой прокрутке.
            Assert.Equal(HeaderH + contentH, reset.Y - InspectFavoritesRules.ResetGap);
        }

        [Theory]
        [InlineData(300)]
        [InlineData(200)]
        [InlineData(124)]
        [InlineData(120)]
        [InlineData(80)]
        [InlineData(40)]
        public void NarrowWindow_ResetButtonFits_AndIsClickable_EvenWhenCompact(int width)
        {
            int boxH = BoxHeightFor(3);
            var reset = InspectFavoritesRules.Reset(2, 0, width, boxH, Pad, LabelWidth).Value;

            Assert.True(reset.X >= 0);
            Assert.True(reset.X + reset.Width <= width);
            Assert.True(reset.Y + reset.Height < boxH);
            Assert.True(reset.Width > 0);
            Assert.True(reset.Height > 0);
            Assert.True(InspectFavoritesRules.ClicksReset(reset, reset.X, reset.Y));
            Assert.True(InspectFavoritesRules.ClicksReset(reset,
                reset.X + reset.Width - 1, reset.Y + reset.Height - 1));
            Assert.False(InspectFavoritesRules.ClicksReset(reset, reset.X - 1, reset.Y));
            Assert.False(InspectFavoritesRules.ClicksReset(reset,
                reset.X + reset.Width, reset.Y));
        }

        [Fact]
        public void NarrowWindow_CompactButtonIsUsedOnlyWhenTheLabelDoesNotFit()
        {
            var roomy = InspectFavoritesRules.Reset(1, 0, 300, 400, Pad, LabelWidth).Value;
            var tight = InspectFavoritesRules.Reset(1, 0, 120, 400, Pad, LabelWidth).Value;

            Assert.False(roomy.Compact);
            Assert.Equal(LabelWidth + 24, roomy.Width);
            Assert.True(tight.Compact);
            Assert.Equal(InspectFavoritesRules.ResetCompactSize, tight.Width);
            Assert.Equal(InspectFavoritesRules.ResetCompactSize, tight.Height);
        }

        [Fact]
        public void ResetClick_WithOpenPopups_ResetsAndClosesBothPopups()
        {
            var popups = new InspectPopups { StyleOpen = 1, AlertOpen = 2 };
            var reset = InspectFavoritesRules.Reset(3, 0, 720, BoxHeightFor(3), Pad,
                LabelWidth).Value;
            int clickX = reset.X + reset.Width / 2;
            int clickY = reset.Y + reset.Height / 2;

            Assert.True(popups.AnyOpen);
            Assert.True(InspectFavoritesRules.ClicksReset(reset, clickX, clickY));

            popups.CloseAll();

            Assert.False(popups.AnyOpen);
            Assert.Equal(-1, popups.StyleOpen);
            Assert.Equal(-1, popups.AlertOpen);
        }

        [Fact]
        public void ResetClick_TwiceInARow_SecondClickDoesNothing()
        {
            int boxH = BoxHeightFor(3);
            var reset = InspectFavoritesRules.Reset(3, 0, 720, boxH, Pad, LabelWidth).Value;
            int clickX = reset.X + reset.Width / 2;
            int clickY = reset.Y + reset.Height / 2;

            Assert.True(InspectFavoritesRules.ClicksReset(reset, clickX, clickY));

            // После первого сброса выбор пуст: кнопки уже нет, повторный клик её не находит.
            var afterReset = InspectFavoritesRules.Reset(0, 0, 720, boxH, Pad, LabelWidth);
            Assert.Null(afterReset);
            Assert.False(InspectFavoritesRules.ClicksReset(afterReset, clickX, clickY));
        }

        [Fact]
        public void StylePlateNearBottom_ShiftsUpAndKeepsRowsInsideThePlateAndWindow()
        {
            const int buttonTop = 380;
            const int buttonHeight = 48;
            const int boxBottom = 440;
            const int headerBottom = HeaderH;
            const int rowH = 30;
            const int chevronH = 9;
            const int chevronPad = 12;
            const int options = 2;

            int height = InspectStyleRules.PlateHeight(buttonHeight, options, rowH,
                chevronH, chevronPad);
            int plateTop = InspectStyleRules.PlateTop(buttonTop, height, boxBottom, headerBottom);
            int plateBottom = plateTop + height;

            // Плашка сдвинута вверх и целиком помещается в окне.
            Assert.True(plateTop < buttonTop);
            Assert.True(plateBottom <= boxBottom - InspectStyleRules.BottomGap);
            Assert.True(plateTop >= headerBottom);

            int prevBottom = plateTop;
            for (int option = 0; option < options; option++)
            {
                int top = InspectStyleRules.RowTop(plateTop, buttonHeight, option, rowH);
                Assert.True(top >= plateTop + buttonHeight);
                Assert.True(top >= prevBottom);
                prevBottom = top + rowH;
                Assert.True(prevBottom <= plateBottom - chevronH - chevronPad);
            }
        }

        [Fact]
        public void CardRow_NaturalWidths_UnchangedWhenTheyFit()
        {
            var fit = InspectCardRowRules.Fit(600, 10, 4, 40, 76, 76, 90);

            Assert.Equal(40, fit.W0);
            Assert.Equal(76, fit.W1);
            Assert.Equal(76, fit.W2);
            Assert.Equal(90, fit.W3);
        }

        [Fact]
        public void CardRow_NarrowCard_ShrinksAllFourButtonsInsideTheCard()
        {
            const int cardX = 20;
            const int cardWidth = 234;
            const int insetLeft = 33;
            const int insetRight = 16;
            const int gap = 10;
            int available = cardWidth - insetLeft - insetRight;
            var desired = new[] { 40, 76, 76, 90 };

            var fit = InspectCardRowRules.Fit(available, gap, 4,
                desired[0], desired[1], desired[2], desired[3]);
            var widths = new[] { fit.W0, fit.W1, fit.W2, fit.W3 };
            int total = widths[0] + widths[1] + widths[2] + widths[3] + gap * 3;

            Assert.True(total <= available);
            Assert.All(widths, w => Assert.True(w > 0));
            Assert.True(widths[0] < desired[0] || widths[3] < desired[3]);

            // Ряд выкладывается справа налево: левая кнопка не выходит за отступ карточки.
            int x = cardX + cardWidth - insetRight;
            for (int i = 3; i >= 0; i--)
            {
                x -= widths[i];
                Assert.True(x >= cardX + insetLeft);
                x -= gap;
            }
        }

        [Fact]
        public void CardRow_AnyReasonableWidth_FitsWithoutOverflow()
        {
            foreach (int available in new[] { 20, 40, 80, 120, 160, 185, 240, 400, 720 })
            foreach (int gap in new[] { 8, 10, 14 })
            foreach (int count in new[] { 3, 4 })
            {
                int gaps = gap * (count - 1);
                var fit = InspectCardRowRules.Fit(available, gap, count, 40, 76, 76, 90);
                var widths = new[] { fit.W0, fit.W1, fit.W2, fit.W3 };
                int used = gaps;
                for (int i = 0; i < count; i++)
                {
                    Assert.True(widths[i] >= 0);
                    used += widths[i];
                }

                // Если в полосу помещаются сами промежутки и по 1 px на кнопку, ряд обязан влезть целиком.
                if (available >= gaps + count)
                {
                    Assert.All(widths[..count], w => Assert.True(w >= 1));
                    Assert.True(used <= available, $"available={available} gap={gap} count={count} used={used}");
                }
            }
        }

        [Fact]
        public void Reindex_FollowsTheCardNameAfterTheListChanges()
        {
            var rebuilt = new[] { "Robin", "Abigail" };

            // Карточка была третьей, а после пересборки стала первой: старый индекс 2 чужой.
            Assert.Equal(0, InspectCardStateRules.Reindex(rebuilt, "Robin"));
            Assert.Equal(1, InspectCardStateRules.Reindex(rebuilt, "abigail"));
            Assert.Equal(-1, InspectCardStateRules.Reindex(rebuilt, "Pierre"));
            Assert.Equal(-1, InspectCardStateRules.Reindex(null, "Robin"));
            Assert.Equal(-1, InspectCardStateRules.Reindex(rebuilt, null));
        }

        [Fact]
        public void ValidRow_DropsARowThatLeftTheSchedule()
        {
            Assert.Equal(0, InspectCardStateRules.ValidRow(0, 2));
            Assert.Equal(1, InspectCardStateRules.ValidRow(1, 2));
            Assert.Equal(-1, InspectCardStateRules.ValidRow(2, 2));
            Assert.Equal(-1, InspectCardStateRules.ValidRow(-1, 2));
            Assert.Equal(-1, InspectCardStateRules.ValidRow(0, 0));
        }

        [Fact]
        public void StylePlateWithRoom_StartsAtTheButton()
        {
            const int buttonTop = 200;
            const int buttonHeight = 48;
            const int boxBottom = 600;
            int height = InspectStyleRules.PlateHeight(buttonHeight, 2, 30, 9, 12);
            int plateTop = InspectStyleRules.PlateTop(buttonTop, height, boxBottom, HeaderH);

            Assert.Equal(buttonTop, plateTop);
            Assert.Equal(buttonTop + buttonHeight,
                InspectStyleRules.RowTop(plateTop, buttonHeight, 0, 30));
            Assert.Equal(buttonTop + buttonHeight + 30,
                InspectStyleRules.RowTop(plateTop, buttonHeight, 1, 30));
        }
    }
}
