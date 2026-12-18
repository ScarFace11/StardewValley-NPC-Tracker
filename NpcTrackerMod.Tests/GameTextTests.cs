using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Отсутствующий перевод игры и модов: «(no translation:key)» не показывается как имя.</summary>
    public class GameTextTests
    {
        [Theory]
        [InlineData("(no translation:Custom_Ridgeside_RSVHiddenWarp2.Name)")]
        [InlineData("  (no translation:Abigail)")]
        [InlineData("(No Translation:Strings\\Locations:Town)")]
        [InlineData("Ridgeside (no translation:Custom_Ridgeside_RSVHiddenWarp2.Name)")]
        public void IsMissingTranslation_RecognisesPlaceholder(string text)
            => Assert.True(GameText.IsMissingTranslation(text));

        [Theory]
        [InlineData("Ridgeside Village")]
        [InlineData("Abigail")]
        [InlineData("(no translation)")]
        [InlineData("")]
        [InlineData(null)]
        public void IsMissingTranslation_LeavesRealText(string text)
            => Assert.False(GameText.IsMissingTranslation(text));

        [Fact]
        public void WithoutMissingTranslation_ReturnsNullForPlaceholder()
        {
            Assert.Null(GameText.WithoutMissingTranslation("(no translation:Key)"));
            Assert.Equal("Ridgeside Village",
                GameText.WithoutMissingTranslation("Ridgeside Village"));
            Assert.Null(GameText.WithoutMissingTranslation(null));
        }

        [Theory]
        [InlineData("Custom_Ridgeside_RSVHiddenWarp2", "(no translation:Custom_Ridgeside_RSVHiddenWarp2.Name)", "Ridgeside RSVHidden Warp2")]
        [InlineData("Custom_Ridgeside_RSVHiddenWarp2", null, "Ridgeside RSVHidden Warp2")]
        [InlineData("Custom_Ridgeside_Ridge", "Ridgeside Village", "Ridgeside Village")]
        [InlineData("Town", "Town", "Town")]
        [InlineData("Town", "   ", "Town")]
        [InlineData("Custom_Ridgeside_Ridge", " \t ", "Ridgeside Ridge")]
        [InlineData("", "   ", "")]
        public void LocationName_SkipsMissingTranslationAndCleansInternalName(
            string internalName, string displayName, string expected)
            => Assert.Equal(expected, GameText.LocationName(internalName, displayName));

        [Fact]
        public void SourceName_SkipsMissingTranslationAndBlankDisplayName()
        {
            Assert.Equal("Some Mod", GameText.SourceName("Some_Mod", "(no translation:Manifest.Name)"));
            Assert.Equal("Some Mod", GameText.SourceName("Some_Mod", "   "));
            Assert.Equal("Ridgeside Village", GameText.SourceName("Some_Mod", "Ridgeside Village"));
            Assert.Equal(string.Empty, GameText.SourceName(null, "   "));
        }

        // Имя NPC из сломанного перевода не должно попасть в список: остаётся внутреннее имя.
        [Fact]
        public void NpcRow_MissingTranslationDisplayName_FallsBackToInternalName()
        {
            var row = new NpcRow("LilAcorn", "Ridgeside Village", "Custom_Ridgeside_Ridge",
                "Ridgeside Village", 0, "Ridgeside Village",
                displayName: "(no translation:Custom_LilAcorn_Name)");

            Assert.Equal("LilAcorn", row.DisplayName);
        }

        [Fact]
        public void VillagerRoster_MissingTranslationDisplay_UsesInternalName()
        {
            var villagers = VillagerRoster.Build(
                new[] { "LilAcorn" },
                _ => "(no translation:Custom_LilAcorn_Name)",
                _ => 0,
                out _);

            Assert.Single(villagers);
            Assert.Equal("LilAcorn", villagers[0].DisplayName);
        }
    }
}
