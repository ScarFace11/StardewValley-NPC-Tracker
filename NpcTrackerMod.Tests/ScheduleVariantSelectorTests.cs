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
        }

        [Fact]
        public void CandidateKeys_MarriedAndRaining_StartsWithMarriageRainVariants()
        {
            var keys = Candidates(married: true, raining: true);

            Assert.Equal("marriage_spring_rain", keys[0]);
            Assert.Equal("marriage_rain", keys[1]);
            Assert.Contains("marriage_spring_1", keys);
            Assert.Contains("marriage_spring_Mon", keys);
            Assert.Contains("marriage_spring", keys);
            Assert.Contains("marriage", keys);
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
        public void FindCandidateKey_MarriedNpcPrefersMarriageKeyOverRain()
        {
            var available = new[] { "spring_rain", "marriage_rain", "default" }.ToHashSet();

            string key = ScheduleVariantSelector.FindCandidateKey(
                available, "spring", 1, "Mon", true, true, 6);

            Assert.Equal("marriage_rain", key);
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

        private static string[] Candidates(
            bool married = false, bool raining = false, int hearts = 0,
            string season = "spring", int day = 1)
        {
            return ScheduleVariantSelector.CandidateKeys(
                    season, day, ScheduleVariantSelector.GetDayOfWeek(day),
                    married, raining, hearts)
                .ToArray();
        }
    }
}
