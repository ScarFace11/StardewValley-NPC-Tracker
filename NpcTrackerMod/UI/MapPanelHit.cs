namespace NpcTrackerMod.UI
{
    /// <summary>Попадание клика в открытое избранное карты: такой клик не доходит до строк под ним.</summary>
    public static class MapPanelHit
    {
        /// <summary>Клик внутри раскрытого списка избранного забирает нажатие целиком.</summary>
        public static bool SwallowsClick(bool favouritesOpen, int left, int top,
            int width, int height, int x, int y) =>
            favouritesOpen && width > 0 && height > 0
            && new UiRect(left, top, width, height).Contains(x, y);
    }
}
