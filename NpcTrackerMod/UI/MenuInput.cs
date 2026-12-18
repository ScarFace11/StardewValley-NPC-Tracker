using System;

namespace NpcTrackerMod.UI
{
    /// <summary>Клавиши меню, не зависящие от XNA/SMAPI: мапятся из Keys в TrackingMenu.</summary>
    public enum MenuKey
    {
        None,
        W,
        A,
        S,
        D,
        Up,
        Down,
        Enter,
        Space,
        Escape,
        Tab
    }

    public enum MenuFocusAction
    {
        None,
        ShowFocus,
        MoveLinear,
        MoveSpatial,
        Activate,
        ScrollInfo
    }

    public readonly struct MenuFocusDecision
    {
        public MenuFocusDecision(MenuFocusAction action, int delta = 0, int dx = 0, int dy = 0)
        {
            Action = action;
            Delta = delta;
            Dx = dx;
            Dy = dy;
        }

        public MenuFocusAction Action { get; }
        public int Delta { get; }
        public int Dx { get; }
        public int Dy { get; }
    }

    public enum MenuListAction
    {
        Ignore,
        Consume,
        MovePrevious,
        MoveNext,
        Apply,
        Close
    }

    /// <summary>Чистое решение по клавише для фокуса панели и открытых выпадающих списков.</summary>
    public static class MenuInput
    {
        public static MenuFocusDecision Focus(MenuKey key, bool active, bool arrowsMoveFocus,
            bool infoScroll = false)
        {
            bool up = key == MenuKey.Up;
            bool down = key == MenuKey.Down;
            if (infoScroll && (up || down))
                return new MenuFocusDecision(MenuFocusAction.ScrollInfo, delta: up ? -1 : 1);

            bool w = key == MenuKey.W;
            bool a = key == MenuKey.A;
            bool s = key == MenuKey.S;
            bool d = key == MenuKey.D;
            bool wasd = w || a || s || d;
            bool move = wasd || ((up || down) && arrowsMoveFocus);
            if (move)
            {
                if (!active) return new MenuFocusDecision(MenuFocusAction.ShowFocus);
                if (wasd)
                    return new MenuFocusDecision(MenuFocusAction.MoveSpatial,
                        dx: a ? -1 : d ? 1 : 0, dy: w ? -1 : s ? 1 : 0);
                return new MenuFocusDecision(MenuFocusAction.MoveLinear, delta: up ? -1 : 1);
            }

            if (!active) return new MenuFocusDecision(MenuFocusAction.None);
            if (key == MenuKey.Enter || key == MenuKey.Space)
                return new MenuFocusDecision(MenuFocusAction.Activate);
            return new MenuFocusDecision(MenuFocusAction.None);
        }

        public static MenuListAction List(MenuKey key)
        {
            switch (key)
            {
                case MenuKey.Up:
                case MenuKey.W:
                    return MenuListAction.MovePrevious;
                case MenuKey.Down:
                case MenuKey.S:
                    return MenuListAction.MoveNext;
                case MenuKey.A:
                case MenuKey.D:
                    return MenuListAction.Consume;
                case MenuKey.Enter:
                case MenuKey.Space:
                    return MenuListAction.Apply;
                case MenuKey.Escape:
                    return MenuListAction.Close;
                default:
                    return MenuListAction.Ignore;
            }
        }
    }
}
