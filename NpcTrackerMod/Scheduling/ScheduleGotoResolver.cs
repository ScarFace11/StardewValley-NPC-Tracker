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
                TryLookup(rawData, target, out string next) ? next : null);
        }

        /// <summary>Разрешает GOTO по кастомным расписаниям, беря последний патч.</summary>
        public static string Resolve(Dictionary<string, List<string>> custom, string value)
        {
            if (custom == null) return value;

            return ResolveCore(value, target =>
            {
                if (!TryLookup(custom, target, out var values) || values == null || values.Count == 0)
                    return null;

                return values[values.Count - 1];
            });
        }

        /// <summary>Строка — команда GOTO, даже если вокруг неё пробелы или переводы строк.</summary>
        public static bool IsGoto(string value) => TryGetTarget(value, out _);

        /// <summary>Цель команды GOTO без пробелов по краям; false — это не команда.</summary>
        public static bool TryGetTarget(string value, out string target)
        {
            target = null;
            string trimmed = value?.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.Length <= 4
                || !trimmed.StartsWith("GOTO", StringComparison.Ordinal)
                || !char.IsWhiteSpace(trimmed[4]))
                return false;

            target = trimmed.Substring(4).Trim();
            return target.Length > 0;
        }

        // Ключи расписаний игра сравнивает без учёта регистра, поэтому и GOTO ищет цель так же.
        private static bool TryLookup<T>(Dictionary<string, T> map, string key, out T value)
        {
            if (map.TryGetValue(key, out value)) return true;

            foreach (var pair in map)
            {
                if (!string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)) continue;
                value = pair.Value;
                return true;
            }

            value = default;
            return false;
        }

        private static string ResolveCore(string value, Func<string, string> lookup)
        {
            int redirects = 0;

            while (!string.IsNullOrEmpty(value)
                   && TryGetTarget(value, out string target)
                   && redirects < MaxRedirects)
            {
                value = lookup(target);
                redirects++;
            }

            return string.IsNullOrEmpty(value) || IsGoto(value)
                ? null
                : value;
        }
    }
}
