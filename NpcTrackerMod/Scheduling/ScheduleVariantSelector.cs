using System.Collections.Generic;
using System.Linq;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>
    /// Чистая логика выбора активного ключа расписания.
    /// Не зависит от Game1, NPC и SMAPI, поэтому тестируется без игровых сборок.
    /// Порядок кандидатов повторяет приоритеты NPC.getSchedule():
    /// брак → погода → сезон+день+сердечки → сезон+день → день недели → сезон → дефолт.
    /// </summary>
    public static class ScheduleVariantSelector
    {
        // Простые ключи, которые считаются «понятнее» специализированных при фолбэке.
        private static readonly HashSet<string> SimpleDayKeys = new HashSet<string>
        {
            "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun",
            "spring", "summer", "fall", "winter", "default", "Default", "rain"
        };

        /// <summary>
        /// Возвращает трёхбуквенный день недели из номера дня месяца (1–28).
        /// Stardew-месяц = 4 недели по 7 дней, неделя начинается с Mon.
        /// </summary>
        public static string GetDayOfWeek(int dayOfMonth)
        {
            string[] names = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
            return names[(dayOfMonth - 1) % 7];
        }

        /// <summary>
        /// Генерирует ключи-кандидаты в порядке убывания приоритета.
        /// </summary>
        public static IEnumerable<string> CandidateKeys(
            string season, int day, string dayOfWeek,
            bool isMarried, bool isRaining, int hearts)
        {
            // 1. Брачные расписания (только если NPC — супруг игрока)
            if (isMarried)
            {
                if (isRaining)
                {
                    yield return $"marriage_{season}_rain";
                    yield return "marriage_rain";
                }
                yield return $"marriage_{season}_{day}";
                yield return $"marriage_{season}_{dayOfWeek}";
                yield return $"marriage_{season}";
                yield return "marriage";
            }

            // 2. Погода
            if (isRaining)
            {
                yield return $"{season}_rain";
                yield return $"rain_{day}";
                yield return "rain";
            }

            // 3. Дружба (ищем с наивысшего чётного уровня сердечек вниз)
            int heartStep = (hearts / 2) * 2;
            while (heartStep >= 2)
            {
                yield return $"{season}_{day}_{heartStep}";
                heartStep -= 2;
            }

            // 4. Сезон + конкретный день
            yield return $"{season}_{day}";

            // 5. Сезон + день недели
            yield return $"{season}_{dayOfWeek}";
            yield return dayOfWeek;

            // 6. Только номер дня (без сезона)
            yield return day.ToString();

            // 7. Только сезон
            yield return season;

            // 8. Spring как исторический дефолт (используется во многих модах)
            if (season != "spring") yield return "spring";

            // 9. Явный дефолт
            yield return "default";
            yield return "Default";
        }

        /// <summary>
        /// Возвращает первый кандидат, который присутствует в наборе ключей,
        /// или null, если не подошёл ни один.
        /// </summary>
        public static string FindCandidateKey(
            IEnumerable<string> availableKeys,
            string season, int day, string dayOfWeek,
            bool isMarried, bool isRaining, int hearts)
        {
            if (availableKeys == null) return null;

            var keys = availableKeys as ISet<string> ?? new HashSet<string>(availableKeys);
            foreach (string key in CandidateKeys(season, day, dayOfWeek, isMarried, isRaining, hearts))
            {
                if (keys.Contains(key)) return key;
            }
            return null;
        }

        /// <summary>
        /// Фолбэк, когда ни один кандидат не найден: простой ключ (день недели,
        /// сезон, default), затем ключ без подчёркиваний, затем первый доступный.
        /// </summary>
        public static string SelectFallback(IEnumerable<string> availableKeys)
        {
            if (availableKeys == null) return null;

            var keys = availableKeys as IList<string> ?? availableKeys.ToList();
            if (keys.Count == 0) return null;

            return keys.FirstOrDefault(IsSimpleDayKey)
                   ?? keys.FirstOrDefault(k => !k.Contains("_"))
                   ?? keys[0];
        }

        private static bool IsSimpleDayKey(string key) => SimpleDayKeys.Contains(key);
    }
}
