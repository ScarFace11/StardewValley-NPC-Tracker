using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Разрешает цепочки GOTO в расписаниях без игровых зависимостей.</summary>
    public static class ScheduleGotoResolver
    {
        private const int MaxRedirects = 10;

        /// <summary>Разрешает GOTO по ванильному словарю расписаний.</summary>
        public static string Resolve(Dictionary<string, string> rawData, string value)
        {
            if (rawData == null) return value;

            return ResolveCore(value, target =>
                rawData.TryGetValue(target, out string next) ? next : null);
        }

        /// <summary>Разрешает GOTO по кастомным расписаниям, беря последний патч.</summary>
        public static string Resolve(Dictionary<string, List<string>> custom, string value)
        {
            if (custom == null) return value;

            return ResolveCore(value, target =>
            {
                if (!custom.TryGetValue(target, out var values) || values == null || values.Count == 0)
                    return null;

                return values[values.Count - 1];
            });
        }

        private static string ResolveCore(string value, Func<string, string> lookup)
        {
            int redirects = 0;

            while (!string.IsNullOrEmpty(value)
                   && value.StartsWith("GOTO ", StringComparison.Ordinal)
                   && redirects < MaxRedirects)
            {
                string target = value.Substring(5).Trim();
                value = lookup(target);
                redirects++;
            }

            return string.IsNullOrEmpty(value)
                   || value.StartsWith("GOTO ", StringComparison.Ordinal)
                ? null
                : value;
        }
    }
}
