using System.Collections.Generic;
using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Проверяет настройку FestivalRoutesGlobal: что попадает в глобальный маршрут и шаги.</summary>
    public class FestivalRouteRulesTests
    {
        [Theory]
        [InlineData(true, false, true)]
        [InlineData(true, true, true)]
        [InlineData(false, true, true)]
        [InlineData(false, false, false)]
        public void FestivalAllowed_UsesGlobalSettingOrActiveFestival(
            bool showGlobally, bool activeFestival, bool expected)
        {
            Assert.Equal(expected, FestivalRouteRules.FestivalAllowed(showGlobally, activeFestival));
        }

        [Theory]
        [InlineData("NightMarket_3", true, true)]
        [InlineData("NightMarket", true, true)]
        [InlineData("NightMarket_3", false, false)]
        [InlineData("NightMarket", false, false)]
        [InlineData("spring_1", false, true)]
        [InlineData("winter_17", false, true)]
        public void KeyAllowed_HidesOnlyFestivalKeysWhenFestivalsAreNotAllowed(
            string key, bool festivalAllowed, bool expected)
        {
            Assert.Equal(expected, FestivalRouteRules.KeyAllowed(key, festivalAllowed));
        }

        [Fact]
        public void FilterVariants_FestivalDayOnlyDropsFestivalVariantsWithoutFestival()
        {
            var variants = new List<(string Key, string Raw)>
            {
                ("winter_17", "900 Beach 10 10"),
                ("NightMarket_3", "1700 Beach 20 20"),
                ("NightMarket", "1700 Beach 30 30"),
            };

            var filtered = FestivalRouteRules.FilterVariants(variants,
                showGlobally: false, hasActivePassiveFestival: false);

            Assert.Single(filtered);
            Assert.Equal("winter_17", filtered[0].Key);
        }

        [Fact]
        public void FilterVariants_GlobalSettingKeepsFestivalVariantsForSteps()
        {
            var variants = new List<(string Key, string Raw)>
            {
                ("NightMarket_3", "1700 Beach 20 20"),
                ("spring_1", "800 Town 5 5"),
            };

            var filtered = FestivalRouteRules.FilterVariants(variants,
                showGlobally: true, hasActivePassiveFestival: false);

            Assert.Equal(new[] { "NightMarket_3", "spring_1" },
                filtered.ConvertAll(variant => variant.Key));
        }

        [Theory]
        [InlineData("MyFestival_2")]
        [InlineData("MyFestival")]
        [InlineData("marriage_MyFestival_1")]
        [InlineData("roommate_MyFestival")]
        public void KeyAllowed_HidesModFestivalKeysByGameDataId(string key)
        {
            var known = new[] { "MyFestival" };

            Assert.False(FestivalRouteRules.KeyAllowed(key, false, known));
        }

        [Fact]
        public void FilterVariants_DropsModFestivalVariantByGameDataId()
        {
            var variants = new List<(string Key, string Raw)>
            {
                ("MyFestival_2", "1700 Beach 20 20"),
                ("spring_1", "800 Town 5 5"),
            };

            var filtered = FestivalRouteRules.FilterVariants(variants,
                showGlobally: false, hasActivePassiveFestival: false,
                knownFestivalIds: new[] { "MyFestival" });

            Assert.Single(filtered);
            Assert.Equal("spring_1", filtered[0].Key);
        }

        [Fact]
        public void FilterGlobalEntries_Null_ReturnsEmpty()
        {
            Assert.Empty(FestivalRouteRules.FilterVariants(null, true, true));
        }
    }
}
