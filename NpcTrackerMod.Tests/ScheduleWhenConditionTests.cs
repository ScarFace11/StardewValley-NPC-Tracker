using Newtonsoft.Json.Linq;
using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleWhenConditionTests
    {
        private static ScheduleWhenContext SpringMonday() => new ScheduleWhenContext(
            season: "spring",
            day: 1,
            dayOfWeek: "Mon",
            isRaining: false,
            isSnowing: false,
            isStormy: false,
            isWindy: false,
            isGreenRain: false);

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
        public void UnknownKey_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown, Eval("{\"HasMod\":\"Some.Mod\"}"));

        [Fact]
        public void TokenValue_IsUnknown() =>
            Assert.Equal(WhenVerdict.Unknown, Eval("{\"Season\":\"{{season}}\"}"));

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
    }
}
