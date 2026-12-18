using Newtonsoft.Json.Linq;
using NpcTrackerMod.Scheduling;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class ScheduleTokenResolverTests
    {
        private static ScheduleWhenContext Day(string season, int day, string dayOfWeek,
            bool rain = false, bool snow = false, bool storm = false, bool wind = false,
            bool greenRain = false, string gender = "female") => new ScheduleWhenContext(
                season, day, dayOfWeek, rain, snow, storm, wind, greenRain, gender);

        private static JObject Entries(string entriesJson) =>
            (JObject)JObject.Parse(
                "{\"Changes\":[{\"Action\":\"EditData\",\"Target\":\"Characters/Schedules/TestNpc\"," +
                "\"Entries\":" + entriesJson + "}]}")["Changes"][0]["Entries"];

        [Fact]
        public void ContentPackEntries_ResolveSeasonDayWeatherAndGender()
        {
            var entries = Entries(@"{
                ""spring_Mon"": ""900 Word {{Season}} {{Day}} 2"",
                ""rain"": ""900 Word {{Weather}} 3 4"",
                ""female_Mon"": ""900 Word {{Gender}} 5 6""
            }");
            var context = Day("spring", 14, "Mon", rain: true);

            Assert.True(ScheduleTokenResolver.TryResolve(
                entries["spring_Mon"].Value<string>(), context, out string seasonDay));
            Assert.True(ScheduleTokenResolver.TryResolve(
                entries["rain"].Value<string>(), context, out string weather));
            Assert.True(ScheduleTokenResolver.TryResolve(
                entries["female_Mon"].Value<string>(), context, out string gender));

            Assert.Equal("900 Word spring 14 2", seasonDay);
            Assert.Equal("900 Word Rain 3 4", weather);
            Assert.Equal("900 Word female 5 6", gender);

            Assert.True(ScheduleTokenResolver.TryResolve(
                "{{NPCGender}}", context, out string npcGender));
            Assert.Equal("female", npcGender);
        }

        [Fact]
        public void ContentPackKey_ResolvesSeasonToken()
        {
            var entries = Entries(@"{
                ""{{Season}}_Mon"": ""900 Word 1 2""
            }");
            var context = Day("summer", 3, "Mon");

            Assert.True(ScheduleTokenResolver.TryResolve(
                ((JProperty)entries.First).Name, context, out string key));
            Assert.Equal("summer_Mon", key);
        }

        [Fact]
        public void ContentPackJson_ResolvesTokensInEntriesAndWhen()
        {
            var content = JObject.Parse(@"{
                ""Changes"": [{
                    ""Action"": ""EditData"",
                    ""Target"": ""Characters/Schedules/TestNpc"",
                    ""When"": { ""Season"": ""{{Season}}"", ""Weather"": ""{{Weather}}"" },
                    ""Entries"": { ""{{Season}}_Mon"": ""900 Word {{Day}} 2"" }
                }]
            }");
            var context = Day("spring", 14, "Mon", rain: true);

            var resolved = (JObject)ScheduleTokenResolver.ResolveTokenTree(content, context);
            var change = resolved["Changes"][0];

            Assert.Equal("spring", change["When"]["Season"].Value<string>());
            Assert.Equal("Rain", change["When"]["Weather"].Value<string>());
            Assert.Equal("900 Word 14 2", change["Entries"]["spring_Mon"].Value<string>());
        }

        [Theory]
        [InlineData(false, false, false, false, false, "Sun")]
        [InlineData(true, false, false, false, false, "Rain")]
        [InlineData(true, false, true, false, false, "Storm")]
        [InlineData(false, true, false, false, false, "Snow")]
        [InlineData(false, false, false, true, false, "Wind")]
        [InlineData(false, false, false, false, true, "GreenRain")]
        public void WeatherToken_UsesContentPatcherValues(bool rain, bool snow, bool storm,
            bool wind, bool greenRain, string expected)
        {
            var context = Day("spring", 1, "Mon", rain, snow, storm, wind, greenRain);

            Assert.True(ScheduleTokenResolver.TryResolve("{{Weather}}", context, out string value));
            Assert.Equal(expected, value);
        }

        [Fact]
        public void DayOfWeekToken_UsesFullEnglishName()
        {
            var context = Day("spring", 1, "Mon");

            Assert.True(ScheduleTokenResolver.TryResolve("{{DayOfWeek}}", context, out string value));
            Assert.Equal("Monday", value);
        }

        [Fact]
        public void DayOfWeekToken_UnknownWordWithWeekdayPrefix_RemainsUnresolved()
        {
            var context = Day("spring", 1, "monsoon");

            Assert.False(ScheduleTokenResolver.TryResolve("{{DayOfWeek}}", context, out string value));
            Assert.Equal("{{DayOfWeek}}", value);
        }

        [Fact]
        public void UnknownToken_RemainsUnresolved()
        {
            var context = Day("spring", 1, "Mon");

            Assert.False(ScheduleTokenResolver.TryResolve(
                "900 Word {{i18n:location}}", context, out string value));
            Assert.Equal("900 Word {{i18n:location}}", value);
        }

        [Fact]
        public void CollectUnresolvedTokens_KeepsOnlyUnknownTokens()
        {
            var context = Day("spring", 1, "Mon");
            var tokens = new List<string>();

            ScheduleTokenResolver.CollectUnresolvedTokens(
                JObject.Parse("{\"Season\":\"{{Season}}\",\"Location\":\"{{i18n:location}}\"}"),
                context, tokens);

            Assert.Contains("{{i18n:location}}", tokens);
            Assert.DoesNotContain("{{Season}}", tokens);
        }

        [Fact]
        public void AutumnSeasonToken_UsesContentPatcherFall()
        {
            Assert.True(ScheduleTokenResolver.TryResolve("{{Season}}",
                Day("autumn", 1, "Mon"), out string value));
            Assert.Equal("fall", value);
        }

        [Fact]
        public void CollectUnresolvedTokens_ScansNestedArraysAndObjects()
        {
            var tokens = new List<string>();
            var when = JObject.Parse(
                "{\"Season\":\"{{Season}}\",\"Custom\":[\"{{Foo}}\",{\"Nested\":\"{{Bar}}\"}]}");

            ScheduleTokenResolver.CollectUnresolvedTokens(when, Day("spring", 1, "Mon"), tokens);

            Assert.Contains("{{Foo}}", tokens);
            Assert.Contains("{{Bar}}", tokens);
            Assert.DoesNotContain("{{Season}}", tokens);
        }

        [Fact]
        public void WhenValue_ResolvesTokenBeforeEvaluation()
        {
            var context = Day("spring", 14, "Mon");
            var when = JObject.Parse("{\"Season\":\"{{Season}}\",\"Day\":\"{{Day}}\"}");

            Assert.Equal(WhenVerdict.True, ScheduleWhenEvaluator.Evaluate(when, context));
        }

        [Fact]
        public void WhenWeather_UsesContentPatcherValues()
        {
            var rainy = Day("spring", 1, "Mon", rain: true);
            var stormy = Day("spring", 1, "Mon", rain: true, storm: true);

            Assert.Equal(WhenVerdict.True,
                ScheduleWhenEvaluator.Evaluate(JObject.Parse("{\"Weather\":\"Rain\"}"), rainy));
            Assert.Equal(WhenVerdict.False,
                ScheduleWhenEvaluator.Evaluate(JObject.Parse("{\"Weather\":\"Rain\"}"), stormy));
            Assert.Equal(WhenVerdict.True,
                ScheduleWhenEvaluator.Evaluate(JObject.Parse("{\"Weather\":\"Storm\"}"), stormy));
        }
    }
}