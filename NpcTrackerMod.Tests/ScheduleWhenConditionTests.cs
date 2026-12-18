using Newtonsoft.Json.Linq;
using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleWhenConditionTests
    {
        private static ScheduleWhenContext SpringMonday(string npcGender = null,
            string[] seenEvents = null, string[] mailFlags = null,
            string spouse = null) => new ScheduleWhenContext(
            season: "spring",
            day: 1,
            dayOfWeek: "Mon",
            isRaining: false,
            isSnowing: false,
            isStormy: false,
            isWindy: false,
            isGreenRain: false,
            npcGender: npcGender,
            seenEvents: seenEvents,
            mailFlags: mailFlags,
            spouse: spouse);

        private static WhenVerdict Eval(string json, ScheduleWhenContext? context = null) =>
            ScheduleWhenEvaluator.Evaluate(
                json == null ? null : JToken.Parse(json),
                context ?? SpringMonday());

        [Fact]
        public void MissingWhen_IsTrue() => Assert.Equal(WhenVerdict.True, Eval(null));

        [Fact]
        public void EmptyWhen_IsTrue() => Assert.Equal(WhenVerdict.True, Eval("{}"));

        [Fact]
        public void SeasonMatch_IsTrue() =>
            Assert.Equal(WhenVerdict.True, Eval("{\"Season\":\"spring\"}"));

        [Fact]
        public void SeasonMismatch_IsFalse() =>
            Assert.Equal(WhenVerdict.False, Eval("{\"Season\":\"winter\"}"));

        [Fact]
        public void SeasonArray_MatchesAny() =>
            Assert.Equal(WhenVerdict.True, Eval("{\"Season\":[\"winter\",\"spring\"]}"));

        [Fact]
        public void SeasonAutumn_MatchesFall()
        {
            var fall = new ScheduleWhenContext("fall", 1, "Mon", false, false, false, false, false);
            Assert.Equal(WhenVerdict.True, Eval("{\"Season\":\"autumn\"}", fall));
        }

        [Fact]
        public void Day_NumberMatch_IsTrue() =>
            Assert.Equal(WhenVerdict.True, Eval("{\"Day\":1}"));

        [Fact]
        public void Day_NumericString_Matches() =>
            Assert.Equal(WhenVerdict.True, Eval("{\"Day\":\"1\"}"));

        [Fact]
        public void DayArray_MatchesAny() =>
            Assert.Equal(WhenVerdict.True, Eval("{\"Day\":[2,1,3]}"));

        [Fact]
        public void DayMismatch_IsFalse() =>
            Assert.Equal(WhenVerdict.False, Eval("{\"Day\":2}"));

        [Fact]
        public void DayOfWeek_FullName_Matches() =>
            Assert.Equal(WhenVerdict.True, Eval("{\"DayOfWeek\":\"Monday\"}"));

        [Fact]
        public void DayOfWeek_ShortName_Matches() =>
            Assert.Equal(WhenVerdict.True, Eval("{\"DayOfWeek\":\"mon\"}"));

        [Fact]
        public void DayOfWeek_Mismatch_IsFalse() =>
            Assert.Equal(WhenVerdict.False, Eval("{\"DayOfWeek\":\"Tuesday\"}"));

        [Fact]
        public void DayOfWeek_UnknownWordWithWeekdayPrefix_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown, Eval("{\"DayOfWeek\":\"monsoon\"}"));

        [Fact]
        public void WeatherSunny_OnClearDay_IsTrue() =>
            Assert.Equal(WhenVerdict.True, Eval("{\"Weather\":\"Sunny\"}"));

        [Fact]
        public void WeatherRainy_OnClearDay_IsFalse() =>
            Assert.Equal(WhenVerdict.False, Eval("{\"Weather\":\"Rainy\"}"));

        [Fact]
        public void WeatherRainy_OnRainyDay_IsTrue()
        {
            var rainy = new ScheduleWhenContext("spring", 1, "Mon", true, false, false, false, false);
            Assert.Equal(WhenVerdict.True, Eval("{\"Weather\":\"Rainy\"}", rainy));
        }

        [Fact]
        public void WeatherStormy_OnStormyDay_IsTrue()
        {
            var stormy = new ScheduleWhenContext("spring", 1, "Mon", true, false, true, false, false);
            Assert.Equal(WhenVerdict.True, Eval("{\"Weather\":\"Stormy\"}", stormy));
        }

        [Fact]
        public void IsRaining_MatchesFlag()
        {
            var rainy = new ScheduleWhenContext("spring", 1, "Mon", true, false, false, false, false);
            Assert.Equal(WhenVerdict.True, Eval("{\"IsRaining\":\"true\"}", rainy));
            Assert.Equal(WhenVerdict.False, Eval("{\"IsRaining\":true}", SpringMonday()));
        }

        [Fact]
        public void GenderMatch_IsTrue()
        {
            Assert.Equal(WhenVerdict.True,
                Eval("{\"Gender\":\"female\"}", SpringMonday("female")));
            Assert.Equal(WhenVerdict.True,
                Eval("{\"NPCGender\":\"Male\"}", SpringMonday("male")));
        }

        [Fact]
        public void GenderMismatch_IsFalse()
        {
            Assert.Equal(WhenVerdict.False,
                Eval("{\"Gender\":\"male\"}", SpringMonday("female")));
        }

        [Fact]
        public void GenderArray_MatchesAny()
        {
            Assert.Equal(WhenVerdict.True,
                Eval("{\"Gender\":[\"male\",\"female\"]}", SpringMonday("female")));
        }

        [Fact]
        public void NonbinaryGender_MatchesUndefined()
        {
            Assert.Equal(WhenVerdict.True,
                Eval("{\"Gender\":\"nonbinary\"}", SpringMonday("undefined")));
        }

        [Fact]
        public void GenderWithoutNpcContext_IsUnknown()
        {
            Assert.Equal(WhenVerdict.Unknown,
                Eval("{\"Gender\":\"female\"}", SpringMonday()));
        }

        [Fact]
        public void SpouseMatch_IsTrue() =>
            Assert.Equal(WhenVerdict.True,
                Eval("{\"Spouse\":\"Lance\"}", SpringMonday(spouse: "Lance")));

        [Fact]
        public void SpouseMismatch_IsFalse() =>
            Assert.Equal(WhenVerdict.False,
                Eval("{\"Spouse\":\"Lance\"}", SpringMonday(spouse: "Abigail")));

        [Fact]
        public void SpouseContextMissing_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown,
                Eval("{\"Spouse\":\"Lance\"}", SpringMonday()));

        [Fact]
        public void HasSeenEvent_MatchesSeenEvent() =>
            Assert.Equal(WhenVerdict.True,
                Eval("{\"HasSeenEvent\":\"191393\"}",
                    SpringMonday(seenEvents: new[] { "191393" })));

        [Fact]
        public void HasSeenEvent_MissingEvent_IsFalse() =>
            Assert.Equal(WhenVerdict.False, Eval("{\"HasSeenEvent\":\"191393\"}"));

        [Fact]
        public void HasSeenEvent_ContainsFalse_MatchesUnseenEvent() =>
            Assert.Equal(WhenVerdict.True,
                Eval("{\"HasSeenEvent |contains=191393\":false}"));

        [Fact]
        public void HasSeenEvent_ContainsFalse_RejectsSeenEvent() =>
            Assert.Equal(WhenVerdict.False,
                Eval("{\"HasSeenEvent |contains=191393\":false}",
                    SpringMonday(seenEvents: new[] { "191393" })));

        [Fact]
        public void HasFlag_MatchesMailFlag() =>
            Assert.Equal(WhenVerdict.True,
                Eval("{\"HasFlag\":\"ccMovieTheater\"}",
                    SpringMonday(mailFlags: new[] { "ccMovieTheater" })));

        [Fact]
        public void HasFlag_MissingFlag_IsFalse() =>
            Assert.Equal(WhenVerdict.False, Eval("{\"HasFlag\":\"ccMovieTheater\"}"));

        [Fact]
        public void HasFlag_ContainsFalse_MatchesMissingFlag() =>
            Assert.Equal(WhenVerdict.True,
                Eval("{\"HasFlag |contains=ccMovieTheater\":false}"));

        [Fact]
        public void HasFlag_ContainsTrue_MatchesPresentFlag() =>
            Assert.Equal(WhenVerdict.True,
                Eval("{\"HasFlag |contains=ccMovieTheater\":true}",
                    SpringMonday(mailFlags: new[] { "ccMovieTheater" })));

        [Fact]
        public void CacheSignature_ChangesWithSeenEvent() =>
            Assert.NotEqual(
                SpringMonday().CacheSignature(),
                SpringMonday(seenEvents: new[] { "191393" }).CacheSignature());

        [Fact]
        public void CacheSignature_ChangesWithMailFlag() =>
            Assert.NotEqual(
                SpringMonday().CacheSignature(),
                SpringMonday(mailFlags: new[] { "ccMovieTheater" }).CacheSignature());

        [Fact]
        public void CacheSignature_ChangesWithSpouse() =>
            Assert.NotEqual(
                SpringMonday().CacheSignature(),
                SpringMonday(spouse: "Lance").CacheSignature());

        [Fact]
        public void CacheSignature_KeepsCommaInsideAFlagApartFromTwoFlags() =>
            Assert.NotEqual(
                SpringMonday(mailFlags: new[] { "a,b" }).CacheSignature(),
                SpringMonday(mailFlags: new[] { "a", "b" }).CacheSignature());

        [Fact]
        public void CacheSignature_IgnoresSetOrder() =>
            Assert.Equal(
                SpringMonday(seenEvents: new[] { "b", "a" },
                    mailFlags: new[] { "y", "x" }).CacheSignature(),
                SpringMonday(seenEvents: new[] { "a", "b" },
                    mailFlags: new[] { "x", "y" }).CacheSignature());

        [Fact]
        public void UnknownQualifier_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown,
                Eval("{\"HasFlag |equals=ccMovieTheater\":true}"));

        [Fact]
        public void UnknownKey_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown, Eval("{\"HasMod\":\"Some.Mod\"}"));

        [Fact]
        public void TokenValue_Resolves() =>
            Assert.Equal(WhenVerdict.True, Eval("{\"Season\":\"{{season}}\"}"));

        [Fact]
        public void UnknownTokenValue_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown, Eval("{\"Season\":\"{{i18n:season}}\"}"));

        [Fact]
        public void NonObjectWhen_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown, Eval("\"spring\""));

        [Fact]
        public void InvalidSeasonValue_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown, Eval("{\"Season\":\"monsoon\"}"));

        [Fact]
        public void InvalidBoolValue_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown, Eval("{\"IsRaining\":\"maybe\"}"));

        [Fact]
        public void CombinedConditions_AllTrue()
        {
            Assert.Equal(WhenVerdict.True,
                Eval("{\"Season\":\"spring\",\"Day\":\"1\",\"DayOfWeek\":\"Monday\"}"));
        }

        [Fact]
        public void CombinedConditions_OneFalse_IsFalse()
        {
            Assert.Equal(WhenVerdict.False,
                Eval("{\"Season\":\"spring\",\"Day\":\"2\"}"));
        }

        [Fact]
        public void UnknownPlusTrue_IsUnknown()
        {
            Assert.Equal(WhenVerdict.Unknown,
                Eval("{\"Season\":\"spring\",\"Hearts\":\"5\"}"));
        }

        [Fact]
        public void UnknownPlusFalse_IsFalse()
        {
            Assert.Equal(WhenVerdict.False,
                Eval("{\"Season\":\"winter\",\"Hearts\":\"5\"}"));
        }

        [Fact]
        public void SelectBestPatch_LaterEqualVerdictWins()
        {
            var choice = ScheduleWhenEvaluator.SelectBestPatch(new[]
            {
                JToken.Parse("{\"Season\":\"spring\"}"),
                JToken.Parse("{\"Season\":\"spring\"}")
            }, SpringMonday());

            Assert.Equal(1, choice.Index);
            Assert.Equal(WhenVerdict.True, choice.Verdict);
        }

        [Fact]
        public void SelectBestPatch_TrueBeatsUnknown()
        {
            var choice = ScheduleWhenEvaluator.SelectBestPatch(new[]
            {
                JToken.Parse("{\"Season\":\"spring\",\"Hearts\":\"5\"}"),
                JToken.Parse("{\"Season\":\"spring\"}")
            }, SpringMonday());

            Assert.Equal(1, choice.Index);
            Assert.Equal(WhenVerdict.True, choice.Verdict);
        }

        [Fact]
        public void SelectBestPatch_AllFalse_HasNoSelection()
        {
            var choice = ScheduleWhenEvaluator.SelectBestPatch(new[]
            {
                JToken.Parse("{\"Season\":\"winter\"}"),
                JToken.Parse("{\"Day\":2}")
            }, SpringMonday());

            Assert.Equal(-1, choice.Index);
            Assert.True(choice.AnyFalse);
        }
    }
}
