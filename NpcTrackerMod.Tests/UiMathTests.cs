using System.Collections.Generic;
using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class UiMathTests
    {
        // ── Ползунок ─────────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(100, 0)]
        [InlineData(150, 1)]
        [InlineData(200, 2)]
        [InlineData(250, 3)]
        [InlineData(300, 4)]
        public void SliderIndex_MapsTrackToSteps(int mouseX, int expected) =>
            Assert.Equal(expected, UiMath.SliderIndex(mouseX, 100, 200, 4));

        [Theory]
        [InlineData(-500, 0)]
        [InlineData(5000, 4)]
        public void SliderIndex_ClampsOutsideTrack(int mouseX, int expected) =>
            Assert.Equal(expected, UiMath.SliderIndex(mouseX, 100, 200, 4));

        [Fact]
        public void SliderIndex_RoundsToNearestStep()
        {
            // 4 шага на 200 px — шаг 50 px; 170 ближе к 150, 180 — к 200.
            Assert.Equal(1, UiMath.SliderIndex(170, 100, 200, 4));
            Assert.Equal(2, UiMath.SliderIndex(180, 100, 200, 4));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public void SliderIndex_SingleStepOrEmptyTrackStaysAtZero(int steps) =>
            Assert.Equal(0, UiMath.SliderIndex(250, 100, 200, steps));

        [Fact]
        public void SliderIndex_ZeroWidthTrackStaysAtZero() =>
            Assert.Equal(0, UiMath.SliderIndex(250, 100, 0, 4));

        [Fact]
        public void SliderThumbX_SpansWholeTrack()
        {
            Assert.Equal(100, UiMath.SliderThumbX(100, 200, 0, 4));
            Assert.Equal(200, UiMath.SliderThumbX(100, 200, 2, 4));
            Assert.Equal(300, UiMath.SliderThumbX(100, 200, 4, 4));
        }

        [Fact]
        public void SliderThumbX_ClampsOutOfRangeIndex()
        {
            Assert.Equal(100, UiMath.SliderThumbX(100, 200, -5, 4));
            Assert.Equal(300, UiMath.SliderThumbX(100, 200, 99, 4));
        }

        [Fact]
        public void SliderThumbX_HandlesSingleStepAndEmptyTrack()
        {
            Assert.Equal(100, UiMath.SliderThumbX(100, 200, 3, 0));
            Assert.Equal(100, UiMath.SliderThumbX(100, 0, 3, 4));
        }

        [Fact]
        public void SliderIndexAndThumb_RoundTrip()
        {
            for (int index = 0; index <= 20; index++)
            {
                int thumb = UiMath.SliderThumbX(40, 500, index, 20);
                Assert.Equal(index, UiMath.SliderIndex(thumb, 40, 500, 20));
            }
        }

        [Fact]
        public void SliderThumbCenter_KeepsKnobInsideTheTrack()
        {
            // Жёлоб 200 px, бегунок 40 px: центр ходит от 120 до 280.
            Assert.Equal(120, UiMath.SliderThumbCenterX(100, 200, 40, 0, 4));
            Assert.Equal(200, UiMath.SliderThumbCenterX(100, 200, 40, 2, 4));
            Assert.Equal(280, UiMath.SliderThumbCenterX(100, 200, 40, 4, 4));
        }

        [Fact]
        public void SliderThumbCenter_MovesFromTheFirstStep()
        {
            // Каждый шаг времени сдвигает бегунок: в начале шкалы нет «мёртвой зоны».
            int previous = UiMath.SliderThumbCenterX(40, 500, 40, 0, 120);
            for (int index = 1; index <= 120; index++)
            {
                int current = UiMath.SliderThumbCenterX(40, 500, 40, index, 120);
                Assert.True(current > previous, $"шаг {index} не сдвинул бегунок");
                previous = current;
            }
        }

        [Fact]
        public void SliderThumbCenterAndIndexAt_RoundTrip()
        {
            for (int index = 0; index <= 120; index++)
            {
                int thumb = UiMath.SliderThumbCenterX(40, 500, 40, index, 120);
                Assert.Equal(index, UiMath.SliderIndexAt(thumb, 40, 500, 40, 120));
            }
        }

        [Fact]
        public void SliderIndexAt_ClampsOutsideTheKnobTravel()
        {
            Assert.Equal(0, UiMath.SliderIndexAt(-500, 100, 200, 40, 4));
            Assert.Equal(4, UiMath.SliderIndexAt(5000, 100, 200, 40, 4));
        }

        // ── Прокрутка ────────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(10, 7, 3)]
        [InlineData(7, 7, 0)]
        [InlineData(5, 7, 0)]
        [InlineData(0, 7, 0)]
        public void ScrollMax_MatchesHiddenRows(int items, int visible, int expected) =>
            Assert.Equal(expected, UiMath.ScrollMax(items, visible));

        [Fact]
        public void ScrollMax_TreatsNonPositiveVisibleAsOne() =>
            Assert.Equal(9, UiMath.ScrollMax(10, 0));

        [Theory]
        [InlineData(-5, 0)]
        [InlineData(0, 0)]
        [InlineData(2, 2)]
        [InlineData(99, 3)]
        public void ClampScroll_StaysInRange(int offset, int expected) =>
            Assert.Equal(expected, UiMath.ClampScroll(offset, 10, 7));

        [Fact]
        public void ThumbHeight_ShrinksForLongLists()
        {
            Assert.Equal(70, UiMath.ThumbHeight(100, 10, 7, 24));
            Assert.Equal(24, UiMath.ThumbHeight(100, 1000, 7, 24));
        }

        [Fact]
        public void ThumbHeight_NeverExceedsTrack()
        {
            Assert.Equal(100, UiMath.ThumbHeight(100, 10, 10, 24));
            Assert.Equal(100, UiMath.ThumbHeight(100, 5, 10, 24));
            Assert.Equal(100, UiMath.ThumbHeight(100, 0, 0, 24));
            Assert.Equal(0, UiMath.ThumbHeight(0, 10, 7, 24));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 30)]
        [InlineData(2, 60)]
        [InlineData(3, 90)]
        public void ThumbY_FollowsOffset(int offset, int expected) =>
            Assert.Equal(200 + expected, UiMath.ThumbY(200, 120, 30, offset, 3));

        [Fact]
        public void ThumbY_NoScrollStaysAtTop()
        {
            Assert.Equal(200, UiMath.ThumbY(200, 120, 30, 5, 0));
            Assert.Equal(200, UiMath.ThumbY(200, 120, 30, -5, 0));
        }

        [Fact]
        public void ScrollFromThumbY_HitsEndsAndMiddle()
        {
            // Полоса 300 px, бегунок 60 px: ход 240 px, центр бегунка идёт за курсором.
            Assert.Equal(0, UiMath.ScrollFromThumbY(200, 200, 300, 60, 10));
            Assert.Equal(10, UiMath.ScrollFromThumbY(470, 200, 300, 60, 10));
            Assert.Equal(5, UiMath.ScrollFromThumbY(350, 200, 300, 60, 10));
        }

        [Fact]
        public void ScrollFromThumbY_ClampsOutsideTrack()
        {
            Assert.Equal(0, UiMath.ScrollFromThumbY(-100, 200, 300, 60, 10));
            Assert.Equal(10, UiMath.ScrollFromThumbY(9000, 200, 300, 60, 10));
        }

        [Fact]
        public void ScrollFromThumbY_NothingToScroll()
        {
            Assert.Equal(0, UiMath.ScrollFromThumbY(250, 200, 300, 60, 0));
            Assert.Equal(0, UiMath.ScrollFromThumbY(250, 200, 300, 300, 10));
        }

        [Fact]
        public void ScrollDrag_RoundTripsForEveryOffset()
        {
            for (int offset = 0; offset <= 12; offset++)
            {
                int thumbY = UiMath.ThumbY(20, 200, 40, offset, 12);
                int back = UiMath.ScrollFromThumbY(thumbY + 20, 20, 200, 40, 12);
                Assert.Equal(offset, back);
            }
        }

        // ── Видимые строки и шкала ───────────────────────────────────────────────────

        [Theory]
        [InlineData(200, 600, 54, 7)]
        [InlineData(590, 600, 54, 3)]
        [InlineData(0, 600, 54, 11)]
        [InlineData(0, 10, 54, 3)]
        public void VisibleRows_FitsBetweenBounds(int top, int bottom, int rowHeight, int expected) =>
            Assert.Equal(expected, UiMath.VisibleRows(top, bottom, rowHeight, 3, 14));

        [Fact]
        public void VisibleRows_RespectsUpperBound() =>
            Assert.Equal(14, UiMath.VisibleRows(0, 5000, 54, 3, 14));

        [Fact]
        public void VisibleRows_ZeroRowHeightFallsBackToMinimum() =>
            Assert.Equal(3, UiMath.VisibleRows(0, 600, 0, 3, 14));

        [Fact]
        public void TimelineX_HitsEndsAndCenter()
        {
            Assert.Equal(100, UiMath.TimelineX(100, 200, 0, 5));
            Assert.Equal(200, UiMath.TimelineX(100, 200, 2, 5));
            Assert.Equal(300, UiMath.TimelineX(100, 200, 4, 5));
        }

        [Fact]
        public void TimelineX_SingleStepSitsInTheMiddle()
        {
            Assert.Equal(200, UiMath.TimelineX(100, 200, 0, 1));
            Assert.Equal(100, UiMath.TimelineX(100, 0, 0, 1));
        }

        [Fact]
        public void TimelineX_ClampsStepIndex() =>
            Assert.Equal(300, UiMath.TimelineX(100, 200, 99, 5));

        // ── Окно и вкладки ───────────────────────────────────────────────────────────

        [Theory]
        [InlineData(1920, 580)]
        [InlineData(760, 580)]
        [InlineData(500, 330)]
        [InlineData(160, 0)]
        public void PanelWidth_NeverExceedsViewport(int viewport, int expected) =>
            Assert.Equal(expected, UiMath.PanelWidth(viewport, 150, 580, 20));

        [Fact]
        public void TabBlockTop_CentersBlock()
        {
            // 5 вкладок по 46 + 4 зазора по 6 = 254; в панели 660 остаётся 406.
            Assert.Equal(203, UiMath.TabBlockTop(0, 660, 5, 46, 6, 8));
        }

        [Fact]
        public void TabBlockTop_FallsBackToOffsetWhenBlockDoesNotFit()
        {
            Assert.Equal(20, UiMath.TabBlockTop(10, 100, 4, 46, 6, 10));
        }

        [Theory]
        [InlineData(5, 3, 2)]
        [InlineData(2, 3, 2)]
        [InlineData(-2, 4, 0)]
        [InlineData(7, 0, 0)]
        public void FocusIndex_StaysInsideTheList(int index, int count, int expected) =>
            Assert.Equal(expected, UiMath.FocusIndex(index, count));

        // ── Пространственный фокус WASD ─────────────────────────────────────────────

        private static List<UiRect> Grid2x2() => new List<UiRect>
        {
            new UiRect(10, 10, 100, 30),   // 0: левый верх
            new UiRect(150, 10, 100, 30),  // 1: правый верх
            new UiRect(10, 80, 100, 30),   // 2: левый низ
            new UiRect(150, 80, 100, 30)   // 3: правый низ
        };

        [Fact]
        public void SpatialFocus_MovesWithinRowsAndColumns()
        {
            var rects = Grid2x2();

            Assert.Equal(1, UiMath.SpatialFocusIndex(rects, 0, +1, 0));
            Assert.Equal(0, UiMath.SpatialFocusIndex(rects, 1, -1, 0));
            Assert.Equal(2, UiMath.SpatialFocusIndex(rects, 0, 0, +1));
            Assert.Equal(0, UiMath.SpatialFocusIndex(rects, 2, 0, -1));
            Assert.Equal(3, UiMath.SpatialFocusIndex(rects, 2, +1, 0));
            Assert.Equal(2, UiMath.SpatialFocusIndex(rects, 3, -1, 0));
            Assert.Equal(3, UiMath.SpatialFocusIndex(rects, 1, 0, +1));
            Assert.Equal(1, UiMath.SpatialFocusIndex(rects, 3, 0, -1));
        }

        [Fact]
        public void SpatialFocus_PrefersSameRowOverCloserDiagonal()
        {
            var rects = new List<UiRect>
            {
                new UiRect(10, 100, 100, 30),
                new UiRect(300, 100, 100, 30),
                new UiRect(150, 60, 100, 30)
            };

            Assert.Equal(1, UiMath.SpatialFocusIndex(rects, 0, +1, 0));
        }

        [Fact]
        public void SpatialFocus_StaysAtEdgeAndClampsInvalidIndex()
        {
            var rects = Grid2x2();

            Assert.Equal(1, UiMath.SpatialFocusIndex(rects, 1, +1, 0));
            Assert.Equal(0, UiMath.SpatialFocusIndex(rects, 0, -1, 0));
            Assert.Equal(2, UiMath.SpatialFocusIndex(rects, -5, 0, +1));
            Assert.Equal(3, UiMath.SpatialFocusIndex(rects, 99, 0, +1));
            Assert.Equal(0, UiMath.SpatialFocusIndex(null, 0, +1, 0));
            Assert.Equal(0, UiMath.SpatialFocusIndex(new List<UiRect>(), 0, +1, 0));
        }

        [Theory]
        [InlineData(600, 40, 0, 400, 500, 164)]
        [InlineData(0, 40, 300, 400, 500, 0)]
        [InlineData(200, 40, 100, 400, 500, 100)]
        [InlineData(200, 40, 100, 0, 500, 0)]
        public void FocusScroll_KeepsFocusedElementInViewport(
            int localTop, int height, int scroll, int maxScroll, int viewport, int expected) =>
            Assert.Equal(expected,
                UiMath.FocusScroll(localTop, height, scroll, maxScroll, viewport));

        [Fact]
        public void GroupOffset_KeepsPreferredRhythmWhenThereIsRoom() =>
            Assert.Equal(72, UiMath.GroupOffset(200, 72, 48));

        [Fact]
        public void GroupOffset_SharesTheRemainingHeight() =>
            Assert.Equal(60, UiMath.GroupOffset(120, 72, 48));

        [Fact]
        public void GroupOffset_NeverDropsBelowMinimum() =>
            Assert.Equal(48, UiMath.GroupOffset(40, 72, 48));

        [Fact]
        public void GroupOffset_NegativeSpaceStillReturnsMinimum() =>
            Assert.Equal(48, UiMath.GroupOffset(-90, 72, 48));

        [Theory]
        [InlineData(0, -1, 3)]
        [InlineData(0, 1, 1)]
        [InlineData(3, 1, 0)]
        [InlineData(0, -9, 3)]
        public void WrapIndex_WrapsBothDirections(int index, int delta, int expected) =>
            Assert.Equal(expected, UiMath.WrapIndex(index, delta, 4));

        [Fact]
        public void WrapIndex_EmptyCollectionStaysZero() =>
            Assert.Equal(0, UiMath.WrapIndex(5, 1, 0));

        // ── Чипы ─────────────────────────────────────────────────────────────────────

        [Fact]
        public void LayoutChips_KeepsSingleRowWhenItFits()
        {
            var rects = UiMath.LayoutChips(0, 10, 400, 500, 34, 5, new List<int> { 100, 120 });

            Assert.Equal(2, rects.Count);
            Assert.Equal(new UiRect(0, 10, 100, 34), rects[0]);
            Assert.Equal(new UiRect(105, 10, 120, 34), rects[1]);
        }

        [Fact]
        public void LayoutChips_WrapsToNextRow()
        {
            var rects = UiMath.LayoutChips(0, 10, 260, 500, 34, 5,
                new List<int> { 100, 100, 100 });

            Assert.Equal(3, rects.Count);
            Assert.Equal(new UiRect(0, 49, 100, 34), rects[2]);
        }

        [Fact]
        public void LayoutChips_DropsChipsBelowBottom()
        {
            var rects = UiMath.LayoutChips(0, 10, 260, 60, 34, 5,
                new List<int> { 100, 100, 100 });

            Assert.Equal(2, rects.Count);
        }

        [Fact]
        public void LayoutChips_ClampsChipWiderThanRow()
        {
            var rects = UiMath.LayoutChips(0, 0, 80, 500, 34, 5, new List<int> { 500 });

            Assert.Single(rects);
            Assert.Equal(80, rects[0].Width);
        }

        [Fact]
        public void LayoutChips_EmptyInputProducesNothing()
        {
            Assert.Empty(UiMath.LayoutChips(0, 0, 100, 100, 34, 5, new List<int>()));
            Assert.Empty(UiMath.LayoutChips(0, 0, 100, 100, 34, 5, null));
        }

        // ── Прямоугольник ────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(0, 0, true)]
        [InlineData(9, 9, true)]
        [InlineData(10, 5, false)]
        [InlineData(5, 10, false)]
        [InlineData(-1, 5, false)]
        public void UiRect_ContainsIsHalfOpen(int x, int y, bool expected)
        {
            var rect = new UiRect(0, 0, 10, 10);
            Assert.Equal(expected, rect.Contains(x, y));
        }

        [Fact]
        public void UiRect_ExposesEdges()
        {
            var rect = new UiRect(5, 7, 10, 20);

            Assert.Equal(15, rect.Right);
            Assert.Equal(27, rect.Bottom);
        }
    }
}
