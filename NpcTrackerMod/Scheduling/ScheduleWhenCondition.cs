using System;
using Newtonsoft.Json.Linq;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Результат проверки условия When: истина, ложь или «нельзя определить» (токены, незнакомые ключи).</summary>
    public enum WhenVerdict
    {
        Unknown = 0,
        False   = 1,
        True    = 2
    }

    /// <summary>Состояние дня для вычисления условий When. Чистая структура без Game1, поэтому тестируется отдельно.</summary>
    public readonly partial struct ScheduleWhenContext
    {
        public ScheduleWhenContext(
            string season, int day, string dayOfWeek,
            bool isRaining, bool isSnowing, bool isStormy, bool isWindy, bool isGreenRain)
        {
            Season      = (season ?? string.Empty).ToLowerInvariant();
            Day         = day;
            DayOfWeek   = dayOfWeek ?? string.Empty;
            IsRaining   = isRaining;
            IsSnowing   = isSnowing;
            IsStormy    = isStormy;
            IsWindy     = isWindy;
            IsGreenRain = isGreenRain;
        }

        public string Season      { get; }
        public int    Day         { get; }
        public string DayOfWeek   { get; }
        public bool   IsRaining   { get; }
        public bool   IsSnowing   { get; }
        public bool   IsStormy    { get; }
        public bool   IsWindy     { get; }
        public bool   IsGreenRain { get; }

        /// <summary>Погода «Sunny»: нет дождя, снега, грозы и зелёного дождя.</summary>
        public bool IsSunny => !IsRaining && !IsSnowing && !IsStormy && !IsGreenRain;
    }

    /// <summary>Вычисляет условие Content Patcher When для сезона, дня, дня недели и погоды. Неподдерживаемые условия дают Unknown.</summary>
    public static class ScheduleWhenEvaluator
    {
        /// <summary>Проверяет условие: ключи внутри When объединяются по «И», массивы значений — по «ИЛИ».</summary>
        public static WhenVerdict Evaluate(JToken when, ScheduleWhenContext context)
        {
            if (when == null || when.Type == JTokenType.Null) return WhenVerdict.True;
            if (when is not JObject obj) return WhenVerdict.Unknown;
            if (!obj.HasValues) return WhenVerdict.True;

            bool hasUnknown = false;

            foreach (var prop in obj.Properties())
            {
                var verdict = EvaluateProperty(prop.Name, prop.Value, context);
                if (verdict == WhenVerdict.False) return WhenVerdict.False;
                if (verdict == WhenVerdict.Unknown) hasUnknown = true;
            }

            return hasUnknown ? WhenVerdict.Unknown : WhenVerdict.True;
        }

        private static WhenVerdict EvaluateProperty(string key, JToken value, ScheduleWhenContext ctx)
        {
            switch ((key ?? string.Empty).ToLowerInvariant())
            {
                case "season":
                    return MatchTokens(value, token => MatchSeason(token, ctx.Season));
                case "day":
                    return MatchTokens(value, token => MatchDay(token, ctx.Day));
                case "dayofweek":
                    return MatchTokens(value, token => MatchDayOfWeek(token, ctx.DayOfWeek));
                case "weather":
                    return MatchTokens(value, token => MatchWeather(token, ctx));
                case "israining":
                case "raining":
                    return MatchBool(value, ctx.IsRaining);
                case "issnowing":
                    return MatchBool(value, ctx.IsSnowing);
                case "islightning":
                case "isstormy":
                    return MatchBool(value, ctx.IsStormy);
                case "isdebrisweather":
                case "iswindy":
                    return MatchBool(value, ctx.IsWindy);
                case "isgreenrain":
                    return MatchBool(value, ctx.IsGreenRain);
                default:
                    return WhenVerdict.Unknown;
            }
        }

        // ── Разбор значений ───────────────────────────────────────────────────────

        private static WhenVerdict MatchTokens(JToken value, Func<string, bool?> matches)
        {
            if (value is JArray array)
            {
                bool hasUnknown = false;

                foreach (var item in array)
                {
                    string token = ScalarText(item);
                    if (token == null) { hasUnknown = true; continue; }

                    bool? matched = matches(token);
                    if (matched == true) return WhenVerdict.True;
                    if (matched == null) hasUnknown = true;
                }

                return hasUnknown ? WhenVerdict.Unknown : WhenVerdict.False;
            }

            string single = ScalarText(value);
            if (single == null) return WhenVerdict.Unknown;

            bool? result = matches(single);
            if (result == null) return WhenVerdict.Unknown;
            return result.Value ? WhenVerdict.True : WhenVerdict.False;
        }

        /// <summary>Скалярное значение строкой; null для токенов {{...}} и нестроковых структур.</summary>
        private static string ScalarText(JToken token)
        {
            if (token == null) return null;
            if (token.Type != JTokenType.String &&
                token.Type != JTokenType.Integer &&
                token.Type != JTokenType.Float &&
                token.Type != JTokenType.Boolean)
                return null;

            string text = token.ToString();
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (text.Contains("{{")) return null;

            return text.Trim();
        }

        private static bool? MatchSeason(string token, string season)
        {
            string value = (token ?? string.Empty).ToLowerInvariant();

            switch (value)
            {
                case "spring":
                case "summer":
                case "fall":
                case "autumn":
                case "winter":
                    string target = season ?? string.Empty;
                    if (target == "autumn") target = "fall";
                    if (value == "autumn") value = "fall";
                    return value == target;
                default:
                    return null;
            }
        }

        private static bool? MatchDay(string token, int day)
        {
            if (!int.TryParse(token, out int value)) return null;
            return value == day;
        }

        private static bool? MatchDayOfWeek(string token, string dayOfWeek)
        {
            string expected = NormalizeDayName(token);
            string actual   = NormalizeDayName(dayOfWeek);
            if (expected == null || actual == null) return null;

            return expected == actual;
        }

        /// <summary>«Monday», «mon.», «MON» → «mon»; null для незнакомого значения.</summary>
        private static string NormalizeDayName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;

            string trimmed = name.Trim().TrimEnd('.').ToLowerInvariant();
            if (trimmed.Length < 3) return null;

            switch (trimmed.Substring(0, 3))
            {
                case "mon":
                case "tue":
                case "wed":
                case "thu":
                case "fri":
                case "sat":
                case "sun":
                    return trimmed.Substring(0, 3);
                default:
                    return null;
            }
        }

        private static bool? MatchWeather(string token, ScheduleWhenContext ctx)
        {
            switch ((token ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "sunny":     return ctx.IsSunny;
                case "rainy":
                case "rain":      return ctx.IsRaining || ctx.IsStormy;
                case "stormy":
                case "storm":     return ctx.IsStormy;
                case "snowy":
                case "snow":      return ctx.IsSnowing;
                case "windy":     return ctx.IsWindy;
                case "greenrain": return ctx.IsGreenRain;
                default:          return null;
            }
        }

        private static WhenVerdict MatchBool(JToken value, bool actual)
        {
            string text = ScalarText(value);
            if (text == null || !bool.TryParse(text, out bool expected))
                return WhenVerdict.Unknown;

            return expected == actual ? WhenVerdict.True : WhenVerdict.False;
        }
    }
}
