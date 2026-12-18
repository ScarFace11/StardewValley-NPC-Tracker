using System.Collections.Generic;
using NpcTrackerMod.UI;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Правила инспектора: колокол только у избранных и кнопка сброса в нижней полосе.</summary>
    public class InspectFavoritesRulesTests
    {
        private const int BoxX = 0;
        private const int Pad = 20;
        private const int BoxBottom = 460;
        private const int LabelWidth = 60;

        private static HashSet<string> Set(params string[] names) =>
            new HashSet<string>(names);

        // Плашка алерта помнит индекс карточки: после сужения списка он может стать чужим.
        [Fact]
        public void IsCardIndex_RejectsStaleIndexes()
        {
            Assert.False(InspectFavoritesRules.IsCardIndex(-1, 3));
            Assert.False(InspectFavoritesRules.IsCardIndex(0, 0));
            Assert.False(InspectFavoritesRules.IsCardIndex(3, 3));
            Assert.True(InspectFavoritesRules.IsCardIndex(0, 3));
            Assert.True(InspectFavoritesRules.IsCardIndex(2, 3));
            Assert.True(InspectFavoritesRules.IsCardIndex(0, int.MaxValue));
        }

        [Fact]
        public void IsFavourite_NullSetOrEmptyName_IsFalse()
        {
            Assert.False(InspectFavoritesRules.IsFavourite(null, "Abigail"));
            Assert.False(InspectFavoritesRules.IsFavourite(Set("Abigail"), null));
            Assert.False(InspectFavoritesRules.IsFavourite(Set("Abigail"), string.Empty));
            Assert.False(InspectFavoritesRules.IsFavourite(Set(), "Abigail"));
            Assert.True(InspectFavoritesRules.IsFavourite(Set("Abigail"), "Abigail"));
        }

        [Fact]
        public void Bell_NeedsBothTheConfigAndTheFavouriteFlag()
        {
            Assert.False(InspectFavoritesRules.BellVisible(false, Set("Abigail"), "Abigail"));
            Assert.False(InspectFavoritesRules.BellVisible(true, Set(), "Abigail"));
            Assert.False(InspectFavoritesRules.BellVisible(true, Set("Pierre"), "Abigail"));
            Assert.True(InspectFavoritesRules.BellVisible(true, Set("Abigail"), "Abigail"));
        }

        [Fact]
        public void BellFlags_FollowFavouritesForEveryCard()
        {
            var cards = new[] { "Abigail", "Pierre", "Robin" };

            Assert.Equal(new[] { false, false, false },
                InspectFavoritesRules.BellFlags(true, Set(), cards));
            Assert.Equal(new[] { true, false, false },
                InspectFavoritesRules.BellFlags(true, Set("Abigail"), cards));
            Assert.Equal(new[] { true, true, true },
                InspectFavoritesRules.BellFlags(true, Set(cards), cards));
            Assert.Equal(new[] { false, false, false },
                InspectFavoritesRules.BellFlags(false, Set(cards), cards));
        }

        [Fact]
        public void BellFlags_EmptyOrMissingCards_GiveNoRegions()
        {
            Assert.Empty(InspectFavoritesRules.BellFlags(true, Set("Abigail"), null));
            Assert.Empty(InspectFavoritesRules.BellFlags(true, Set("Abigail"), new string[0]));
            Assert.Equal(new[] { false }, InspectFavoritesRules.BellFlags(true, null, new[] { "Abigail" }));
        }

        [Fact]
        public void Bell_DisappearsWhenTheLastFavouriteIsRemoved()
        {
            var cards = new[] { "Abigail", "Pierre" };
            var favourites = Set("Abigail");
            Assert.Equal(new[] { true, false }, InspectFavoritesRules.BellFlags(true, favourites, cards));

            favourites.Remove("Abigail");
            Assert.Equal(new[] { false, false }, InspectFavoritesRules.BellFlags(true, favourites, cards));

            favourites.Add("Pierretje");
            Assert.Equal(new[] { false, false }, InspectFavoritesRules.BellFlags(true, favourites, cards));
        }

        [Fact]
        public void Reset_IsMissingWithoutFavouritesOrWidth()
        {
            Assert.Null(InspectFavoritesRules.Reset(0, BoxX, 720, BoxBottom, Pad, LabelWidth));
            Assert.Null(InspectFavoritesRules.Reset(-1, BoxX, 720, BoxBottom, Pad, LabelWidth));
            Assert.Null(InspectFavoritesRules.Reset(3, BoxX, 0, BoxBottom, Pad, LabelWidth));
        }

        [Fact]
        public void Reset_WorksForOneFavouriteAndForMany()
        {
            var one = InspectFavoritesRules.Reset(1, BoxX, 720, BoxBottom, Pad, LabelWidth);
            var many = InspectFavoritesRules.Reset(12, BoxX, 720, BoxBottom, Pad, LabelWidth);

            Assert.NotNull(one);
            Assert.NotNull(many);
            Assert.Equal(one, many);
        }

        [Fact]
        public void Reset_WideWindow_SitsBottomLeftInsideTheWindow()
        {
            var button = InspectFavoritesRules.Reset(2, BoxX, 720, BoxBottom, Pad,
                LabelWidth).Value;

            Assert.False(button.Compact);
            Assert.Equal(LabelWidth + 24, button.Width);
            Assert.Equal(InspectFavoritesRules.ResetHeight, button.Height);
            Assert.Equal(BoxX + Pad, button.X);
            Assert.Equal(BoxBottom - InspectFavoritesRules.ResetHeight - InspectFavoritesRules.ResetGap,
                button.Y);
            // Кнопка внутри окна и не заходит на верхнюю шапку.
            Assert.True(button.Y > BoxBottom / 2);
        }

        [Fact]
        public void Reset_NarrowWindow_KeepsACompactButtonAtTheSameCorner()
        {
            var button = InspectFavoritesRules.Reset(1, BoxX, 100, BoxBottom, Pad,
                LabelWidth).Value;

            Assert.True(button.Compact);
            Assert.Equal(InspectFavoritesRules.ResetCompactSize, button.Width);
            Assert.Equal(InspectFavoritesRules.ResetCompactSize, button.Height);
            Assert.Equal(BoxX + Pad, button.X);
            Assert.Equal(BoxBottom - InspectFavoritesRules.ResetCompactSize
                - InspectFavoritesRules.ResetGap, button.Y);
        }

        [Fact]
        public void Reset_VeryNarrowWindow_StillReturnsAClickableButton()
        {
            var button = InspectFavoritesRules.Reset(4, BoxX, 20, BoxBottom, Pad,
                LabelWidth).Value;

            Assert.True(button.Compact);
            Assert.True(button.X >= BoxX);
            Assert.True(button.X + button.Width <= BoxX + 20);
            Assert.True(button.Width > 0);
            Assert.True(button.Height > 0);
        }

        [Fact]
        public void Reset_ButtonNeverLeavesTheWindow()
        {
            for (int width = 1; width <= 900; width += 7)
            {
                var button = InspectFavoritesRules.Reset(1, BoxX, width, BoxBottom, Pad,
                    LabelWidth);
                if (button == null) continue;

                Assert.InRange(button.Value.X, BoxX, BoxX + width);
                Assert.True(button.Value.X + button.Value.Width <= BoxX + width);
                Assert.True(button.Value.Y + button.Value.Height < BoxBottom);
                Assert.True(button.Value.Width > 0);
                Assert.True(button.Value.Height > 0);
            }
        }
    }
}
