using System.Collections.Generic;
using StardewModdingAPI;

namespace NpcTrackerMod.Core
{
    /// <summary>Централизованный хелпер локализации. Возвращает перевод по ключу или сам ключ при отсутствии i18n / перевода.</summary>
    public static class LocalizationHelper
    {
        private static IMonitor _monitor;

        // Ключ предупреждается один раз: иначе меню спамило бы лог каждый кадр.
        private static readonly HashSet<string> ReportedMissing = new HashSet<string>();

        /// <summary>Даёт хелперу лог SMAPI, чтобы в DEBUG-сборке были видны забытые ключи.</summary>
        public static void Init(IMonitor monitor) => _monitor = monitor;

        /// <summary>Пробует получить перевод, не подставляя ключ вместо текста.</summary>
        public static bool TryGet(ITranslationHelper i18n, string key, out string text)
        {
            text = null;
            if (i18n == null || string.IsNullOrEmpty(key)) return false;

            var translation = i18n.Get(key);
            if (!translation.HasValue()) return false;

            text = translation.ToString();
            return !string.IsNullOrEmpty(text);
        }

        /// <summary>Возвращает перевод по ключу с необязательными токенами. Если i18n == null или ключ не найден — возвращает ключ как есть (не бросает исключений).</summary>
        public static string Get(ITranslationHelper i18n, string key, object tokens = null)
        {
            if (i18n == null) return key;
            var t = tokens != null ? i18n.Get(key, tokens) : i18n.Get(key);
            if (t.HasValue()) return t.ToString();

#if DEBUG
            if (_monitor != null && ReportedMissing.Add(key))
                _monitor.Log($"Отсутствует ключ локализации: {key}", LogLevel.Warn);
#endif

            return key;
        }
    }
}
