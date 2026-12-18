using System.Collections.Generic;
using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class MenuInputTests
    {
        private static List<UiRect> Grid2x2() => new List<UiRect>
        {
            new UiRect(10, 10, 100, 30),
            new UiRect(150, 10, 100, 30),
            new UiRect(10, 80, 100, 30),
            new UiRect(150, 80, 100, 30)
        };

        [Fact]
        public void Focus_FirstWasdShowsFocusWithoutMoving()
        {
            var decision = MenuInput.Focus(MenuKey.D, active: false, arrowsMoveFocus: true);

            Assert.Equal(MenuFocusAction.ShowFocus, decision.Action);
            Assert.Equal(0, decision.Dx);
            Assert.Equal(0, decision.Dy);
        }

        [Fact]
        public void Focus_WasdMovesSpatiallyAndStaysAtEdge()
        {
            var rects = Grid2x2();
            bool active = false;
            int index = 0;

            void Press(MenuKey key)
            {
                var decision = MenuInput.Focus(key, active, arrowsMoveFocus: true);
                if (decision.Action == MenuFocusAction.ShowFocus)
                {
                    active = true;
                    return;
                }
                if (decision.Action == MenuFocusAction.MoveSpatial)
                    index = UiMath.SpatialFocusIndex(rects, index, decision.Dx, decision.Dy);
            }

            Press(MenuKey.D);
            Assert.True(active);
            Assert.Equal(0, index);

            Press(MenuKey.D);
            Assert.Equal(1, index);
            Press(MenuKey.D);
            Assert.Equal(1, index);
            Press(MenuKey.S);
            Assert.Equal(3, index);
            Press(MenuKey.A);
            Assert.Equal(2, index);
            Press(MenuKey.W);
            Assert.Equal(0, index);
            Press(MenuKey.A);
            Assert.Equal(0, index);
        }

        [Fact]
        public void Focus_TabNeverMovesOrActivates()
        {
            Assert.Equal(MenuFocusAction.None,
                MenuInput.Focus(MenuKey.Tab, active: false, arrowsMoveFocus: true).Action);
            Assert.Equal(MenuFocusAction.None,
                MenuInput.Focus(MenuKey.Tab, active: true, arrowsMoveFocus: true).Action);
        }

        [Fact]
        public void Focus_ArrowsStayLinearAndCanBeDisabledForNpcList()
        {
            var down = MenuInput.Focus(MenuKey.Down, active: true, arrowsMoveFocus: true);
            Assert.Equal(MenuFocusAction.MoveLinear, down.Action);
            Assert.Equal(1, down.Delta);

            var up = MenuInput.Focus(MenuKey.Up, active: true, arrowsMoveFocus: true);
            Assert.Equal(MenuFocusAction.MoveLinear, up.Action);
            Assert.Equal(-1, up.Delta);

            Assert.Equal(MenuFocusAction.ShowFocus,
                MenuInput.Focus(MenuKey.Down, active: false, arrowsMoveFocus: true).Action);
            Assert.Equal(MenuFocusAction.None,
                MenuInput.Focus(MenuKey.Down, active: true, arrowsMoveFocus: false).Action);
            Assert.Equal(MenuFocusAction.None,
                MenuInput.Focus(MenuKey.Up, active: false, arrowsMoveFocus: false).Action);
        }

        [Fact]
        public void Focus_EnterAndSpaceActivateOnlyWhenActive()
        {
            Assert.Equal(MenuFocusAction.None,
                MenuInput.Focus(MenuKey.Enter, active: false, arrowsMoveFocus: true).Action);
            Assert.Equal(MenuFocusAction.None,
                MenuInput.Focus(MenuKey.Space, active: false, arrowsMoveFocus: true).Action);
            Assert.Equal(MenuFocusAction.Activate,
                MenuInput.Focus(MenuKey.Enter, active: true, arrowsMoveFocus: true).Action);
            Assert.Equal(MenuFocusAction.Activate,
                MenuInput.Focus(MenuKey.Space, active: true, arrowsMoveFocus: true).Action);
        }

        [Fact]
        public void Focus_InfoScrollOverridesArrowsEvenWhenInactive()
        {
            var up = MenuInput.Focus(MenuKey.Up, active: false, arrowsMoveFocus: true, infoScroll: true);
            Assert.Equal(MenuFocusAction.ScrollInfo, up.Action);
            Assert.Equal(-1, up.Delta);

            var down = MenuInput.Focus(MenuKey.Down, active: true, arrowsMoveFocus: true, infoScroll: true);
            Assert.Equal(MenuFocusAction.ScrollInfo, down.Action);
            Assert.Equal(1, down.Delta);
        }

        [Fact]
        public void List_WasdMovesRowsAndConsumesHorizontal()
        {
            Assert.Equal(MenuListAction.MovePrevious, MenuInput.List(MenuKey.W));
            Assert.Equal(MenuListAction.MovePrevious, MenuInput.List(MenuKey.Up));
            Assert.Equal(MenuListAction.MoveNext, MenuInput.List(MenuKey.S));
            Assert.Equal(MenuListAction.MoveNext, MenuInput.List(MenuKey.Down));
            Assert.Equal(MenuListAction.Consume, MenuInput.List(MenuKey.A));
            Assert.Equal(MenuListAction.Consume, MenuInput.List(MenuKey.D));
        }

        [Fact]
        public void List_EnterSpaceApplyEscapeCloseAndTabIsIgnored()
        {
            Assert.Equal(MenuListAction.Apply, MenuInput.List(MenuKey.Enter));
            Assert.Equal(MenuListAction.Apply, MenuInput.List(MenuKey.Space));
            Assert.Equal(MenuListAction.Close, MenuInput.List(MenuKey.Escape));
            Assert.Equal(MenuListAction.Ignore, MenuInput.List(MenuKey.Tab));
            Assert.Equal(MenuListAction.Ignore, MenuInput.List(MenuKey.None));
        }

        [Fact]
        public void List_Simulation_KeepsIndexAndFocusInsideOpenList()
        {
            int index = 1;
            int count = 3;
            bool focusActive = true;

            void Press(MenuKey key)
            {
                switch (MenuInput.List(key))
                {
                    case MenuListAction.MovePrevious:
                        index = UiMath.WrapIndex(index, -1, count);
                        break;
                    case MenuListAction.MoveNext:
                        index = UiMath.WrapIndex(index, +1, count);
                        break;
                    case MenuListAction.Consume:
                    case MenuListAction.Ignore:
                        break;
                    default:
                        focusActive = false;
                        break;
                }
            }

            Press(MenuKey.W);
            Assert.Equal(0, index);
            Press(MenuKey.S);
            Press(MenuKey.S);
            Assert.Equal(2, index);
            Press(MenuKey.A);
            Press(MenuKey.D);
            Assert.Equal(2, index);
            Press(MenuKey.Tab);
            Assert.Equal(2, index);
            Assert.True(focusActive);
            Press(MenuKey.Enter);
            Assert.False(focusActive);
        }
    }
}
