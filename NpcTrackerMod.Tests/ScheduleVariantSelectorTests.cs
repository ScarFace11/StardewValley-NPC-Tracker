using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>
    /// Выбор ключа расписания — самая ветвистая логика мода. Класс чистый,
    /// поэтому проверяем и порядок приоритетов, и фолбэки.
    /// </summary>
    public class ScheduleVariantSelectorTests
    {
        [Theory]
        [InlineData(1, "Mon")]
        [InlineData(2, "Tue")]
        [InlineData(3, "Wed")]
        [InlineData(4, "Thu")]
        [InlineData(5, "Fri")]
        [InlineData(6, "Sat")]
        [InlineData(7, "Sun")]
        [InlineData(8, "Mon")]
        [InlineData(14, "Sun")]
        [InlineData(28, "Sun")]
        [InlineData(0, "Sun")]   // нулевой день раньше давал индекс -1
        [InlineData(-1, "Sat")]
        [InlineData(-7, "Sun")]
        public void GetDayOfWeek_MapsMonthDays(int day, string expected)
        {
            Assert.Equal(expected, ScheduleVariantSelector.GetDayOfWeek(day));
        }

        [Fact]
        public void CandidateKeys_NonMarriedDryDay_HasNoMarriageOrRainKeys()
        {
            var keys = Candidates();

            Assert.DoesNotContain(keys, k => k.StartsWith("marriage"));
            Assert.DoesNotContain(keys, k => k.Contains("rain"));
            Assert.DoesNotContain("male", keys);
        }

        [Fact]
        public void CandidateKeys_Male_ContainsSpecificGenderKeysBeforeSeason()
        {
            var keys = Candidates(gender: "male", raining: true);

            Assert.Equal("male_spring_rain", keys[0]);
            Assert.Contains("male_rain", keys);
            Assert.Contains("male_spring_1", keys);
            Assert.Contains("male_spring_Mon", keys);
            Assert.Contains("male_spring", keys);
            Assert.Contains("male", keys);
            Assert.True(keys.ToList().IndexOf("male") < keys.ToList().IndexOf("spring_1"));
        }

        [Fact]
        public void CandidateKeys_Female_DoesNotContainMaleKeys()
        {
            var keys = Candidates(gender: "female");

            Assert.Contains("female", keys);
            Assert.DoesNotContain("male", keys);
        }

        [Fact]
        public void CandidateKeys_MarriedDryDay_UsesDateThenDayOfWeek()
        {
            var keys = Candidates(married: true, npcName: "Abigail");

            Assert.Equal(new[] { "marriage_spring_1", "marriage_Mon" }, keys);
        }

        [Fact]
        public void CandidateKeys_MarriedGreenRain_PutsSpecialAndFestivalKeysBeforeMarriageDate()
        {
            var festivals = new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("NightMarket", 3)
            };

            var keys = Candidates(
                married: true, greenRain: true, passiveFestivals: festivals, npcName: "Abigail");

            Assert.Equal(new[]
            {
                "GreenRain",
                "marriage_NightMarket_3",
                "marriage_NightMarket",
                "marriage_spring_1",
                "marriage_Mon"
            }, keys);
        }

        [Fact]
        public void CandidateKeys_NonMarriedPassiveFestival_PutsFestivalKeysBeforeGenderAndSeason()
        {
            var festivals = new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("NightMarket", 3)
            };

            var keys = Candidates(
                season: "winter", day: 17, gender: "male",
                passiveFestivals: festivals).ToList();

            Assert.Equal("NightMarket_3", keys[0]);
            Assert.Equal("NightMarket", keys[1]);
            Assert.True(keys.IndexOf("NightMarket") < keys.IndexOf("male_winter_17"));
        }

        [Fact]
        public void FindCandidateKey_NonMarriedNpcPrefersPassiveFestivalDateOverSeasonDay()
        {
            var available = new[] { "winter_17", "winter_Wed", "NightMarket", "NightMarket_3" }.ToHashSet();
            var festivals = new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("NightMarket", 3)
            };

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "winter", 17, "Wed", false, false, 0, "male", "Abigail",
                passiveFestivals: festivals);

            Assert.Equal("NightMarket_3", key);
        }

        [Fact]
        public void FindCandidateKey_NonMarriedNpcUsesPassiveFestivalFallback()
        {
            var available = new[] { "winter_17", "NightMarket" }.ToHashSet();
            var festivals = new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("NightMarket", 3)
            };

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "winter", 17, "Wed", false, false, 0, null, "Abigail",
                passiveFestivals: festivals);

            Assert.Equal("NightMarket", key);
        }

        [Fact]
        public void FindCandidateKey_NonMarriedNpcWithoutActiveFestivalIgnoresFestivalKeys()
        {
            var available = new[] { "NightMarket_3", "NightMarket", "winter_17" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "winter", 17, "Wed", false, false, 0, null, "Abigail");

            Assert.Equal("winter_17", key);
        }

        [Theory]
        [InlineData("NightMarket_3", true)]
        [InlineData("NightMarket", true)]
        [InlineData("DesertFestival", true)]
        [InlineData("FestivalOfIce", true)]
        [InlineData("TroutDerby_2", true)]
        [InlineData("SquidFest", true)]
        [InlineData("spring_1", false)]
        [InlineData("winter_Wed", false)]
        [InlineData(null, false)]
        public void IsFestivalKey_DetectsFestivalScheduleKeys(string key, bool expected)
        {
            Assert.Equal(expected, ScheduleVariantSelector.IsFestivalKey(key));
        }

        [Theory]
        [InlineData("MyFestival_2")]
        [InlineData("MyFestival")]
        [InlineData("marriage_MyFestival_1")]
        [InlineData("roommate_MyFestival")]
        public void IsFestivalKey_DetectsModFestivalByKnownId(string key)
        {
            Assert.True(ScheduleVariantSelector.IsFestivalKey(key, new[] { "MyFestival" }));
        }

        [Fact]
        public void CandidateKeys_ModPassiveFestival_IsIncludedWithoutHardcoding()
        {
            var keys = Candidates(passiveFestivals: new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("MyFestival", 2),
            });

            Assert.Contains("MyFestival_2", keys);
            Assert.Contains("MyFestival", keys);
        }

        [Fact]
        public void CandidateKeys_GreenRainInLaterYear_IsNotIncluded()
        {
            var keys = Candidates(greenRain: true, year: 2);

            Assert.DoesNotContain("GreenRain", keys);
        }

        [Fact]
        public void CandidateKeys_RoommateDryDay_PutsRoommateKeysBeforeMarriageFallback()
        {
            var keys = Candidates(married: true, roommate: true, npcName: "Krobus");

            Assert.Equal(new[]
            {
                "roommate_spring_1",
                "roommate_Mon",
                "roommate",
                "marriage_spring_1",
                "marriage_Mon"
            }, keys);
        }

        [Fact]
        public void CandidateKeys_RoommateAndRaining_HasNoWeekdayKeys()
        {
            var keys = Candidates(married: true, roommate: true, raining: true, npcName: "Krobus");

            Assert.Equal(new[]
            {
                "roommate_spring_1",
                "roommate",
                "marriage_spring_1"
            }, keys);
        }

        [Fact]
        public void CandidateKeys_RoommatePassiveFestival_PutsRoommateFestivalKeysBeforeMarriage()
        {
            var festivals = new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("NightMarket", 3)
            };

            var keys = Candidates(
                married: true, roommate: true, passiveFestivals: festivals, npcName: "Krobus");

            Assert.Equal(new[]
            {
                "roommate_NightMarket_3",
                "roommate_NightMarket",
                "roommate_spring_1",
                "roommate_Mon",
                "roommate",
                "marriage_NightMarket_3",
                "marriage_NightMarket",
                "marriage_spring_1",
                "marriage_Mon"
            }, keys);
        }

        [Fact]
        public void CandidateKeys_MarriedAndRaining_HasNoMarriageDayOfWeekOrNormalKeys()
        {
            var keys = Candidates(married: true, raining: true, npcName: "Abigail");

            Assert.Equal(new[] { "marriage_spring_1" }, keys);
        }

        [Fact]
        public void CandidateKeys_Married_DoesNotIncludeGenderOrNormalKeys()
        {
            var keys = Candidates(married: true, gender: "female", npcName: "Abigail");

            Assert.DoesNotContain("female", keys);
            Assert.DoesNotContain("spring", keys);
            Assert.DoesNotContain("default", keys);
        }

        [Fact]
        public void CandidateKeys_Raining_PrefersRainBeforeSeasonDay()
        {
            var keys = Candidates(raining: true);

            Assert.Contains("spring_rain", keys);
            Assert.Contains("rain_1", keys);
            Assert.Contains("rain", keys);
            Assert.True(keys.ToList().IndexOf("spring_rain")
                        < keys.ToList().IndexOf("spring_1"));
        }

        [Fact]
        public void CandidateKeys_HeartTiers_DescendFromHighestEvenLevel()
        {
            var keys = Candidates(hearts: 7).ToList();

            Assert.Contains("spring_1_6", keys);
            Assert.Contains("spring_1_4", keys);
            Assert.Contains("spring_1_2", keys);
            Assert.DoesNotContain("spring_1_8", keys);
            Assert.True(keys.IndexOf("spring_1_6") < keys.IndexOf("spring_1_4"));
            Assert.True(keys.IndexOf("spring_1_4") < keys.IndexOf("spring_1_2"));
        }

        [Fact]
        public void CandidateKeys_HeartsBelowTwo_HaveNoHeartKeys()
        {
            var keys = Candidates(hearts: 1).ToList();

            Assert.DoesNotContain(keys, k => k.StartsWith("spring_1_"));
        }

        [Fact]
        public void CandidateKeys_AlwaysEndWithDefaultVariants()
        {
            var keys = Candidates(season: "fall", day: 12).ToList();

            Assert.Equal("default", keys[keys.Count - 2]);
            Assert.Equal("Default", keys[keys.Count - 1]);
        }

        [Fact]
        public void CandidateKeys_NonSpring_IncludesSpringBeforeDefault()
        {
            var keys = Candidates(season: "fall", day: 12).ToList();

            int springIndex = keys.IndexOf("spring");
            Assert.True(springIndex >= 0);
            Assert.True(springIndex < keys.IndexOf("default"));
        }

        [Fact]
        public void CandidateKeys_Spring_DoesNotDuplicateSeasonKey()
        {
            var keys = Candidates(season: "spring").ToList();

            Assert.Single(keys, k => k == "spring");
        }

        [Fact]
        public void FindCandidateKey_PicksHighestPriorityMatch()
        {
            var available = new[] { "default", "spring", "spring_Mon" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", false, false, 0);

            Assert.Equal("spring_Mon", key);
        }

        [Fact]
        public void FindCandidateKey_MatchesSeasonKeyInOtherCase()
        {
            // Мод может написать ключ как «Spring»: игра его принимает, трекер должен тоже.
            var available = new[] { "Spring" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", false, false, 0);

            Assert.Equal("Spring", key);
        }

        [Fact]
        public void FindCandidateKey_MatchesRainKeyInOtherCase()
        {
            var available = new[] { "Rain", "Summer" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "summer", 3, "Wed", false, true, 0);

            Assert.Equal("Rain", key);
        }

        [Fact]
        public void FindCandidateKey_GreenRainWinsOverPassiveFestivalAndMarriageKeys()
        {
            var available = new[]
            {
                "marriage_NightMarket_3", "marriage_spring_1", "GreenRain"
            }.ToHashSet();
            var festivals = new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("NightMarket", 3)
            };

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, false, 6, null, "Abigail",
                isGreenRain: true, year: 1, passiveFestivals: festivals);

            Assert.Equal("GreenRain", key);
        }

        [Fact]
        public void FindCandidateKey_MarriedNpcPrefersPassiveFestivalDateOverFestivalAndMarriageDate()
        {
            var available = new[]
            {
                "marriage_spring_1", "marriage_NightMarket", "marriage_NightMarket_3"
            }.ToHashSet();
            var festivals = new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("NightMarket", 3)
            };

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, false, 6, null, "Abigail",
                passiveFestivals: festivals);

            Assert.Equal("marriage_NightMarket_3", key);
        }

        [Fact]
        public void FindCandidateKey_MarriedNpcPrefersPassiveFestivalFallbackOverMarriageDate()
        {
            var available = new[]
            {
                "marriage_spring_1", "marriage_NightMarket"
            }.ToHashSet();
            var festivals = new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("NightMarket", 3)
            };

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, false, 6, null, "Abigail",
                passiveFestivals: festivals);

            Assert.Equal("marriage_NightMarket", key);
        }

        [Fact]
        public void FindCandidateKey_MarriedNpcIgnoresUnprefixedPassiveFestivalKey()
        {
            var available = new[]
            {
                "NightMarket_3", "NightMarket", "marriage_spring_1"
            }.ToHashSet();
            var festivals = new[]
            {
                new ScheduleVariantSelector.PassiveFestivalState("NightMarket", 3)
            };

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, false, 6, null, "Abigail",
                passiveFestivals: festivals);

            Assert.Equal("marriage_spring_1", key);
        }

        [Fact]
        public void FindCandidateKey_RoommatePrefersRoommateDateOverMarriageDate()
        {
            var available = new[] { "marriage_spring_1", "roommate_spring_1" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, false, 0, null, "Krobus", isRoommate: true);

            Assert.Equal("roommate_spring_1", key);
        }

        [Fact]
        public void FindCandidateKey_RoommateFallsBackToMarriageWhenNoRoommateKeyApplies()
        {
            var available = new[] { "marriage_spring_1" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, false, 0, null, "Krobus", isRoommate: true);

            Assert.Equal("marriage_spring_1", key);
        }

        [Fact]
        public void FindCandidateKey_RoommateFallbackKeyWinsOverMarriageDate()
        {
            var available = new[] { "roommate", "marriage_spring_1" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, false, 0, null, "Krobus", isRoommate: true);

            Assert.Equal("roommate", key);
        }

        [Fact]
        public void FindCandidateKey_RoommateJobSelectedOnGameDay()
        {
            var available = new[] { "roommateJob" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 2, "Tue", true, false, 0, null, "Penny", isRoommate: true);

            Assert.Equal("roommateJob", key);
        }

        [Fact]
        public void FindCandidateKey_MarriedNpcPrefersMarriageKeyOverRain()
        {
            var available = new[] { "spring_rain", "marriage_spring_1", "default" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, true, 6);

            Assert.Equal("marriage_spring_1", key);
        }

        [Fact]
        public void FindCandidateKey_MarriedNpcDoesNotFallBackToNormalKeys()
        {
            var available = new[] { "spring_rain", "spring", "default" }.ToHashSet();

            Assert.Null(ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, true, 6));
        }

        [Fact]
        public void FindCandidateKey_MarriedNpcSkipsDayOfWeekKeyWhenRaining()
        {
            var available = new[] { "marriage_Mon" }.ToHashSet();

            Assert.Null(ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, true, 6));
        }

        [Theory]
        [InlineData("Harvey", 2, "Tue", true)]
        [InlineData("Harvey", 4, "Thu", true)]
        [InlineData("Maru", 2, "Tue", true)]
        [InlineData("Penny", 2, "Tue", true)]
        [InlineData("Penny", 3, "Wed", true)]
        [InlineData("Penny", 5, "Fri", true)]
        [InlineData("Penny", 1, "Mon", false)]
        [InlineData("Abigail", 2, "Tue", false)]
        public void FindCandidateKey_MarriageJob_OnlyOnGameDays(
            string npcName, int day, string dayOfWeek, bool expected)
        {
            var available = new[] { "marriageJob" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", day, dayOfWeek, true, false, 0, null, npcName);

            Assert.Equal(expected ? "marriageJob" : null, key);
        }

        [Fact]
        public void FindCandidateKey_GenderKeyWinsOverGenericSeasonDay()
        {
            var available = new[] { "spring_1", "male" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", false, false, 0, "male");

            Assert.Equal("male", key);
        }

        [Fact]
        public void FindCandidateKey_FemaleDoesNotMatchMaleKey()
        {
            var available = new[] { "male", "spring" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", false, false, 0, "female");

            Assert.Equal("spring", key);
        }

        [Fact]
        public void FindCandidateKey_NoMatch_ReturnsNull()
        {
            var available = new[] { "festival_only", "special_2026" }.ToHashSet();

            Assert.Null(ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", false, false, 0));
        }

        [Fact]
        public void FindCandidateKey_NullKeys_ReturnsNull()
        {
            Assert.Null(ScheduleVariantSelector.FindCandidateKey(
                null, "spring", 1, "Mon", false, false, 0));
        }

        [Fact]
        public void SelectFallback_PrefersSimpleDayKey()
        {
            var keys = new[] { "marriage_Mon", "Sat", "fall_6_8" };

            Assert.Equal("Sat", ScheduleVariantSelector.SelectFallback(keys));
        }

        [Fact]
        public void SelectFallback_ThenPrefersKeyWithoutUnderscore()
        {
            var keys = new[] { "marriage_Mon", "fall_6_8", "weird" };

            Assert.Equal("weird", ScheduleVariantSelector.SelectFallback(keys));
        }

        [Fact]
        public void SelectFallback_LastResortIsFirstKey()
        {
            var keys = new[] { "marriage_Mon", "fall_6_8" };

            Assert.Equal("marriage_Mon", ScheduleVariantSelector.SelectFallback(keys));
        }

        [Fact]
        public void SelectFallback_EmptyOrNull_ReturnsNull()
        {
            Assert.Null(ScheduleVariantSelector.SelectFallback(new string[0]));
            Assert.Null(ScheduleVariantSelector.SelectFallback(null));
        }

        [Fact]
        public void SelectFallback_PrefersSimpleDayKeyInAnotherCase()
        {
            Assert.Equal("tue", ScheduleVariantSelector.SelectFallback(new[] { "holiday", "tue" }));
            Assert.Equal("Spring", ScheduleVariantSelector.SelectFallback(new[] { "holiday", "Spring" }));
        }

        [Fact]
        public void FindCandidateKey_MarriageJobIgnoresDayCase()
        {
            var available = new[] { "marriageJob" }.ToHashSet();

            Assert.Equal("marriageJob", ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 2, "tue", true, false, 0, null, "Harvey"));
        }

        private static string[] Candidates(
            bool married = false, bool raining = false, int hearts = 0,
            string season = "spring", int day = 1, string gender = null,
            string npcName = null, bool greenRain = false, int year = 1,
            IEnumerable<ScheduleVariantSelector.PassiveFestivalState> passiveFestivals = null,
            bool roommate = false)
        {
            return ScheduleVariantSelector.CandidateKeys(
                    season, day, ScheduleVariantSelector.GetDayOfWeek(day),
                    married, raining, hearts, gender, npcName, greenRain, year, passiveFestivals, roommate)
                .ToArray();
        }
    }
}
