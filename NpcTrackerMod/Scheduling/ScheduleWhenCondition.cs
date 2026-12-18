using System;
using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Core;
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

    /// <summary>Выбранный патч расписания: индекс, вердикт и были ли отброшенные условия.</summary>
    public readonly struct SchedulePatchSelection
    {
        public SchedulePatchSelection(int index, WhenVerdict verdict, bool anyFalse)
        {
            Index    = index;
            Verdict  = verdict;
            AnyFalse = anyFalse;
        }

        public int        Index    { get; }
        public WhenVerdict Verdict { get; }
        public bool       AnyFalse { get; }
    }

    /// <summary>Состояние дня для вычисления условий When. Чистая структура без Game1, поэтому тестируется отдельно.</summary>
    public readonly partial struct ScheduleWhenContext
    {
        public ScheduleWhenContext(
            string season, int day, string dayOfWeek,
            bool isRaining, bool isSnowing, bool isStormy, bool isWindy, bool isGreenRain,
            string npcGender = null,
            IEnumerable<string> seenEvents = null,
            IEnumerable<string> mailFlags = null,
            string spouse = null)
        {
            Season      = (season ?? string.Empty).ToLowerInvariant();
            Day         = day;
            DayOfWeek   = dayOfWeek ?? string.Empty;
            IsRaining   = isRaining;
            IsSnowing   = isSnowing;
            IsStormy    = isStormy;
            IsWindy     = isWindy;
            IsGreenRain = isGreenRain;
            NpcGender   = NormalizeGender(npcGender);
            SeenEvents  = BuildSet(seenEvents);
            MailFlags   = BuildSet(mailFlags);
            Spouse      = spouse;
        }

        public string Season      { get; }
        public int    Day         { get; }
        public string DayOfWeek   { get; }
        public bool   IsRaining   { get; }
        public bool   IsSnowing   { get; }
        public bool   IsStormy    { get; }
        public bool   IsWindy     { get; }
        public bool   IsGreenRain { get; }

        /// <summary>Пол NPC: male, female или undefined; null — пол неизвестен.</summary>
        public string NpcGender { get; }

        /// <summary>Просмотренные события текущего игрока; пустой набор — событий не было.</summary>
        public HashSet<string> SeenEvents { get; }

        /// <summary>Флаги почты и мира текущего игрока (`HasFlag`).</summary>
        public HashSet<string> MailFlags { get; }

        /// <summary>NPC-супруг игрока; null — неизвестно, пустая строка — брака нет.</summary>
        public string Spouse { get; }

        /// <summary>Погода «Sunny»: нет дождя, снега, грозы и зелёного дождя.</summary>
        public bool IsSunny => !IsRaining && !IsSnowing && !IsStormy && !IsGreenRain;

        /// <summary>Копия контекста с полом конкретного NPC.</summary>
        public ScheduleWhenContext WithNpcGender(string npcGender) => new ScheduleWhenContext(
            Season, Day, DayOfWeek,
            IsRaining, IsSnowing, IsStormy, IsWindy, IsGreenRain,
            npcGender, SeenEvents, MailFlags, Spouse);

        /// <summary>Стабильная подпись состояния дня для кэша маршрутов.</summary>
        public string CacheSignature() =>
            string.Join("|",
                KeyText.Format(Season),
                Day,
                DayOfWeek,
                IsRaining,
                IsSnowing,
                IsStormy,
                IsWindy,
                IsGreenRain,
                JoinForSignature(SeenEvents),
                JoinForSignature(MailFlags),
                KeyText.Format(Spouse));

        private static string JoinForSignature(IEnumerable<string> values) =>
            values == null
                ? "-"
                : string.Join(",", values.OrderBy(v => v, StringComparer.Ordinal)
                    .Select(KeyText.Format));

        private static HashSet<string> BuildSet(IEnumerable<string> values)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (values == null) return set;

            foreach (string value in values)
                if (!string.IsNullOrWhiteSpace(value)) set.Add(value.Trim());

            return set;
        }

        private static string NormalizeGender(string value)
        {
            switch ((value ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "male": return "male";
                case "female": return "female";
                case "undefined":
                case "nonbinary":
                case "nb": return "undefined";
                default: return null;
            }
        }
    }

    /// <summary>Вычисляет условие Content Patcher When для сезона, дня, дня недели, погоды, пола NPC, событий и флагов. Неподдерживаемые условия дают Unknown.</summary>
    public static class ScheduleWhenEvaluator
    {
        /// <summary>Выбирает подходящий патч; при равном вердикте побеждает более поздний в файле.</summary>
        public static SchedulePatchSelection SelectBestPatch(
            IEnumerable<JToken> whens, ScheduleWhenContext context)
        {
            int        bestIndex   = -1;
            int        bestRank    = -1;
            bool       anyFalse    = false;
            WhenVerdict bestVerdict = WhenVerdict.Unknown;
            int        index       = 0;

            if (whens != null)
            {
                foreach (var when in whens)
                {
                    var verdict = Evaluate(when, context);
                    if (verdict == WhenVerdict.False)
                    {
                        anyFalse = true;
                    }
                    else
                    {
                        int rank = verdict == WhenVerdict.True ? 2 : 1;
                        if (rank >= bestRank)
                        {
                            bestIndex   = index;
                            bestRank    = rank;
                            bestVerdict = verdict;
                        }
                    }

                    index++;
                }
            }

            return new SchedulePatchSelection(bestIndex, bestVerdict, anyFalse);
        }

        /// <summary>Проверяет условие: ключи внутри When объединяются по «И», массивы значений — по «ИЛИ».</summary>
        public static WhenVerdict Evaluate(JToken when, ScheduleWhenContext context)
        {
            if (when == null || when.Type == JTokenType.Null) return WhenVerdict.True;
            when = ScheduleTokenResolver.ResolveTokenTree(when, context);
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

        private static WhenVerdict EvaluateProperty(string rawKey, JToken value, ScheduleWhenContext ctx)
        {
            if (!TrySplitKey(rawKey, out string key, out string contains))
                return WhenVerdict.Unknown;

            string normalized = (key ?? string.Empty).ToLowerInvariant();
            if (contains != null)
            {
                switch (normalized)
                {
                    case "hasseenevent":
                        return MatchSetContains(value, contains, ctx.SeenEvents);
                    case "hasflag":
                        return MatchSetContains(value, contains, ctx.MailFlags);
                    default:
                        return WhenVerdict.Unknown;
                }
            }

            switch (normalized)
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
                case "gender":
                case "npcgender":
                case "npc_gender":
                    return MatchTokens(value, token => MatchGender(token, ctx.NpcGender));
                case "hasseenevent":
                    return MatchTokens(value, token =>
                        string.IsNullOrWhiteSpace(token) ? (bool?)null : ctx.SeenEvents.Contains(token));
                case "hasflag":
                    return MatchTokens(value, token =>
                        string.IsNullOrWhiteSpace(token) ? (bool?)null : ctx.MailFlags.Contains(token));
                case "spouse":
                    return MatchTokens(value, token => MatchSpouse(token, ctx.Spouse));
                default:
                    return WhenVerdict.Unknown;
            }
        }

        /// <summary>Разбирает `Key |contains=value`; false — неизвестный квалификатор.</summary>
        private static bool TrySplitKey(string rawKey, out string key, out string contains)
        {
            key = (rawKey ?? string.Empty).Trim();
            contains = null;

            int pipe = key.IndexOf('|');
            if (pipe < 0) return true;

            string qualifier = key.Substring(pipe + 1).Trim();
            key = key.Substring(0, pipe).Trim();

            const string prefix = "contains=";
            if (!qualifier.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;

            contains = qualifier.Substring(prefix.Length).Trim();
            return contains.Length > 0;
        }

        /// <summary>Проверяет `Key |contains=value` для набора событий или флагов.</summary>
        private static WhenVerdict MatchSetContains(JToken value, string token,
            HashSet<string> set)
        {
            if (set == null || string.IsNullOrWhiteSpace(token) || token.Contains("{{"))
                return WhenVerdict.Unknown;

            return MatchBool(value, set.Contains(token.Trim()));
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

            switch (name.Trim().TrimEnd('.').ToLowerInvariant())
            {
                case "mon":
                case "monday":
                    return "mon";
                case "tue":
                case "tues":
                case "tuesday":
                    return "tue";
                case "wed":
                case "weds":
                case "wednesday":
                    return "wed";
                case "thu":
                case "thur":
                case "thurs":
                case "thursday":
                    return "thu";
                case "fri":
                case "friday":
                    return "fri";
                case "sat":
                case "saturday":
                    return "sat";
                case "sun":
                case "sunday":
                    return "sun";
                default:
                    return null;
            }
        }

        private static bool? MatchGender(string token, string npcGender)
        {
            if (string.IsNullOrEmpty(npcGender)) return null;

            switch ((token ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "nonbinary":
                case "nb":
                    return npcGender == "undefined";
                case "male":
                case "female":
                case "undefined":
                    return (token ?? string.Empty).Trim().ToLowerInvariant() == npcGender;
                default:
                    return null;
            }
        }

        private static bool? MatchSpouse(string token, string spouse)
        {
            if (spouse == null || string.IsNullOrWhiteSpace(token)) return null;
            return string.Equals(token.Trim(), spouse.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool? MatchWeather(string token, ScheduleWhenContext ctx)
        {
            switch ((token ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "sun":       return ctx.IsSunny && !ctx.IsWindy;
                case "sunny":     return ctx.IsSunny;
                case "rain":      return ctx.IsRaining && !ctx.IsStormy && !ctx.IsGreenRain;
                case "rainy":     return ctx.IsRaining;
                case "storm":
                case "stormy":    return ctx.IsStormy;
                case "snow":
                case "snowy":     return ctx.IsSnowing;
                case "wind":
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
