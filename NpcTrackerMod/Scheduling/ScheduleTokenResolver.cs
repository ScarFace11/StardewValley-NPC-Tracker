using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Разворачивает базовые Content Patcher-токены в строках расписаний и условиях When.</summary>
    public static class ScheduleTokenResolver
    {
        private static readonly Regex TokenPattern = new Regex(
            @"\{\{\s*([^{}]+?)\s*\}\}", RegexOptions.Compiled);

        /// <summary>Разворачивает известные токены; false — в строке остался неизвестный токен.</summary>
        public static bool TryResolve(string text, ScheduleWhenContext context, out string resolved)
            => TryResolve(text, context, out resolved, null);

        /// <summary>Разворачивает известные токены и собирает исходные неизвестные токены для диагностики.</summary>
        public static bool TryResolve(string text, ScheduleWhenContext context, out string resolved,
            ICollection<string> unresolvedTokens)
        {
            resolved = text ?? string.Empty;
            if (string.IsNullOrEmpty(text)) return true;

            resolved = TokenPattern.Replace(text, match =>
            {
                string token = match.Groups[1].Value.Trim();
                if (TryResolveToken(token, context, out string value))
                    return value;

                unresolvedTokens?.Add(match.Value);
                return match.Value;
            });

            return !resolved.Contains("{{");
        }

        /// <summary>Собирает неизвестные токены из строк, ключей и массивов JSON без изменения дерева.</summary>
        public static void CollectUnresolvedTokens(JToken token, ScheduleWhenContext context,
            ICollection<string> unresolvedTokens)
        {
            if (token == null || unresolvedTokens == null) return;

            switch (token.Type)
            {
                case JTokenType.Object:
                    foreach (var property in ((JObject)token).Properties())
                    {
                        CollectUnresolvedTokens(property.Name, context, unresolvedTokens);
                        CollectUnresolvedTokens(property.Value, context, unresolvedTokens);
                    }
                    break;
                case JTokenType.Array:
                    foreach (var item in (JArray)token)
                        CollectUnresolvedTokens(item, context, unresolvedTokens);
                    break;
                case JTokenType.String:
                    CollectUnresolvedTokens(token.Value<string>(), context, unresolvedTokens);
                    break;
            }
        }

        private static void CollectUnresolvedTokens(string text, ScheduleWhenContext context,
            ICollection<string> unresolvedTokens)
        {
            if (string.IsNullOrEmpty(text)) return;

            foreach (Match match in TokenPattern.Matches(text))
            {
                string token = match.Groups[1].Value.Trim();
                if (!TryResolveToken(token, context, out _))
                    unresolvedTokens.Add(match.Value);
            }
        }

        /// <summary>Возвращает копию JSON с развёрнутыми известными токенами; неизвестные не трогает.</summary>
        public static JToken ResolveTokenTree(JToken token, ScheduleWhenContext context)
        {
            if (token == null) return null;

            switch (token.Type)
            {
                case JTokenType.Object:
                    var obj = new JObject();
                    foreach (var property in ((JObject)token).Properties())
                    {
                        string name = TryResolve(property.Name, context, out string resolvedName)
                            ? resolvedName
                            : property.Name;
                        obj[name] = ResolveTokenTree(property.Value, context);
                    }
                    return obj;

                case JTokenType.Array:
                    var array = new JArray();
                    foreach (var item in (JArray)token)
                        array.Add(ResolveTokenTree(item, context));
                    return array;

                case JTokenType.String:
                    string text = token.Value<string>();
                    return TryResolve(text, context, out string resolved)
                        ? new JValue(resolved)
                        : new JValue(text);

                default:
                    return token.DeepClone();
            }
        }

        private static bool TryResolveToken(string rawToken, ScheduleWhenContext context, out string value)
        {
            value = null;
            string token = (rawToken ?? string.Empty).Trim().ToLowerInvariant();

            switch (token)
            {
                case "season":
                    value = context.Season == "autumn" ? "fall" : context.Season;
                    return !string.IsNullOrEmpty(value);
                case "day":
                    value = context.Day.ToString(CultureInfo.InvariantCulture);
                    return true;
                case "dayofweek":
                    value = FullDayName(context.DayOfWeek);
                    return value != null;
                case "weather":
                    value = WeatherToken(context);
                    return true;
                case "gender":
                case "npcgender":
                case "npc_gender":
                    value = context.NpcGender;
                    return !string.IsNullOrEmpty(value);
                default:
                    return false;
            }
        }

        private static string WeatherToken(ScheduleWhenContext context)
        {
            if (context.IsGreenRain) return "GreenRain";
            if (context.IsStormy) return "Storm";
            if (context.IsRaining) return "Rain";
            if (context.IsSnowing) return "Snow";
            if (context.IsWindy) return "Wind";
            return "Sun";
        }

        private static string FullDayName(string day)
        {
            switch ((day ?? string.Empty).Trim().TrimEnd('.').ToLowerInvariant())
            {
                case "mon":
                case "monday": return "Monday";
                case "tue":
                case "tues":
                case "tuesday": return "Tuesday";
                case "wed":
                case "weds":
                case "wednesday": return "Wednesday";
                case "thu":
                case "thur":
                case "thurs":
                case "thursday": return "Thursday";
                case "fri":
                case "friday": return "Friday";
                case "sat":
                case "saturday": return "Saturday";
                case "sun":
                case "sunday": return "Sunday";
                default: return null;
            }
        }
    }
}