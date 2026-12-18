using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Чистая логика выбора активного ключа расписания. Не зависит от Game1, NPC и SMAPI, поэтому тестируется без игровых сборок.</summary>
    public static class ScheduleVariantSelector
    {
        /// <summary>Активный пассивный фестиваль и его относительный день.</summary>
        public readonly struct PassiveFestivalState
        {
            public PassiveFestivalState(string id, int day)
            {
                Id = id;
                Day = day;
            }

            public string Id { get; }
            public int Day { get; }
        }

        // Простые ключи, которые считаются «понятнее» специализированных при фолбэке.
        private static readonly HashSet<string> SimpleDayKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun",
            "spring", "summer", "fall", "winter", "default", "Default", "rain"
        };

        /// <summary>Возвращает трёхбуквенный день недели из номера дня месяца (1–28). Stardew-месяц = 4 недели по 7 дней, неделя начинается с Mon.</summary>
        public static string GetDayOfWeek(int dayOfMonth)
        {
            string[] names = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
            // Положительный остаток: нулевой и отрицательный день не должны давать отрицательный индекс.
            return names[((dayOfMonth - 1) % 7 + 7) % 7];
        }

        /// <summary>Генерирует ключи-кандидаты в порядке убывания приоритета.</summary>
        public static IEnumerable<string> CandidateKeys(
            string season, int day, string dayOfWeek,
            bool isMarried, bool isRaining, int hearts,
            string npcGender = null, string npcName = null,
            bool isGreenRain = false, int year = 1,
            IEnumerable<PassiveFestivalState> passiveFestivals = null,
            bool isRoommate = false)
        {
            // 1. Специальные и брачные расписания: у соседа сначала roommate_*, затем обычный брак.
            if (isGreenRain && year == 1)
                yield return "GreenRain";

            if (isMarried)
            {
                if (isRoommate)
                {
                    foreach (PassiveFestivalState festival in passiveFestivals ?? Enumerable.Empty<PassiveFestivalState>())
                    {
                        if (string.IsNullOrWhiteSpace(festival.Id))
                            continue;
                        yield return $"roommate_{festival.Id}_{festival.Day}";
                        yield return $"roommate_{festival.Id}";
                    }
                    yield return $"roommate_{season}_{day}";
                    if (IsMarriageJobDay(npcName, dayOfWeek))
                        yield return "roommateJob";
                    if (!isRaining)
                        yield return $"roommate_{dayOfWeek}";
                    yield return "roommate";
                }

                foreach (PassiveFestivalState festival in passiveFestivals ?? Enumerable.Empty<PassiveFestivalState>())
                {
                    if (string.IsNullOrWhiteSpace(festival.Id))
                        continue;
                    yield return $"marriage_{festival.Id}_{festival.Day}";
                    yield return $"marriage_{festival.Id}";
                }
                yield return $"marriage_{season}_{day}";
                if (IsMarriageJobDay(npcName, dayOfWeek))
                    yield return "marriageJob";
                if (!isRaining)
                    yield return $"marriage_{dayOfWeek}";
                yield break;
            }

            // 2. Пассивные фестивали (Ночной рынок и др.) — до сезонных ключей, как в игре.
            foreach (PassiveFestivalState festival in passiveFestivals ?? Enumerable.Empty<PassiveFestivalState>())
            {
                if (string.IsNullOrWhiteSpace(festival.Id))
                    continue;
                yield return $"{festival.Id}_{festival.Day}";
                yield return festival.Id;
            }

            // 3. Пол NPC: кастомные расписания могут задавать male/female/undefined.
            string gender = NormalizeGenderKey(npcGender);
            if (gender != null)
            {
                if (isRaining)
                {
                    yield return $"{gender}_{season}_rain";
                    yield return $"{gender}_rain";
                }
                yield return $"{gender}_{season}_{day}";
                yield return $"{gender}_{season}_{dayOfWeek}";
                yield return $"{gender}_{season}";
                yield return gender;
            }

            // 3. Погода
            if (isRaining)
            {
                yield return $"{season}_rain";
                yield return $"rain_{day}";
                yield return "rain";
            }

            // 4. Дружба (ищем с наивысшего чётного уровня сердечек вниз)
            int heartStep = (hearts / 2) * 2;
            while (heartStep >= 2)
            {
                yield return $"{season}_{day}_{heartStep}";
                heartStep -= 2;
            }

            // 5. Сезон + конкретный день
            yield return $"{season}_{day}";

            // 6. Сезон + день недели
            yield return $"{season}_{dayOfWeek}";
            yield return dayOfWeek;

            // 7. Только номер дня (без сезона)
            yield return day.ToString();

            // 8. Только сезон
            yield return season;

            // 9. Spring как исторический дефолт (используется во многих модах)
            if (season != "spring") yield return "spring";

            // 10. Явный дефолт
            yield return "default";
            yield return "Default";
        }

        /// <summary>Возвращает первый кандидат, который присутствует в наборе ключей, или null, если не подошёл ни один.</summary>
        public static string FindCandidateKey(
            IEnumerable<string> availableKeys,
            string season, int day, string dayOfWeek,
            bool isMarried, bool isRaining, int hearts,
            string npcGender = null, string npcName = null,
            bool isGreenRain = false, int year = 1,
            IEnumerable<PassiveFestivalState> passiveFestivals = null,
            bool isRoommate = false)
        {
            if (availableKeys == null) return null;

            var keys = availableKeys as ISet<string> ?? new HashSet<string>(availableKeys);

            // Игра сравнивает ключи расписания без учёта регистра, поэтому «Spring» из мода — тот же ключ.
            var folded = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in keys)
                if (!string.IsNullOrEmpty(key)) folded[key] = key;

            foreach (string key in CandidateKeys(
                season, day, dayOfWeek, isMarried, isRaining, hearts,
                npcGender, npcName, isGreenRain, year, passiveFestivals, isRoommate))
            {
                if (keys.Contains(key)) return key;
                // Возвращаем ключ в написании мода: по нему расписание ищется в сырых данных.
                if (folded.TryGetValue(key, out string stored)) return stored;
            }
            return null;
        }

        /// <summary>Фолбэк, когда ни один кандидат не найден: простой ключ (день недели, сезон, default), затем ключ без подчёркиваний, затем первый доступный.</summary>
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

        /// <summary>Ключ относится к фестивалю или пассивному фестивалю (ванильному или модовому).</summary>
        public static bool IsFestivalKey(string key, IEnumerable<string> knownFestivalIds = null)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            string text = key.Trim();

            // Сначала проверяем ID из данных игры: id, id_день, marriage_id, roommate_id.
            if (knownFestivalIds != null)
            {
                foreach (string id in knownFestivalIds)
                {
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    if (MatchesFestivalId(text, id.Trim())) return true;
                }
            }

            string lower = text.ToLowerInvariant();
            return lower.Contains("festival") || lower.Contains("fest")
                || lower.Contains("nightmarket") || lower.Contains("troutderby")
                || lower.Contains("squidfest") || lower.Contains("flowerdance")
                || lower.Contains("luau") || lower.Contains("spiritseve")
                || lower.Contains("desertfest");
        }

        private static bool MatchesFestivalId(string key, string id)
        {
            if (string.Equals(key, id, StringComparison.OrdinalIgnoreCase)) return true;
            if (key.StartsWith(id + "_", StringComparison.OrdinalIgnoreCase)) return true;

            string rest = key;
            if (rest.StartsWith("marriage_", StringComparison.OrdinalIgnoreCase))
                rest = rest.Substring("marriage_".Length);
            else if (rest.StartsWith("roommate_", StringComparison.OrdinalIgnoreCase))
                rest = rest.Substring("roommate_".Length);

            return string.Equals(rest, id, StringComparison.OrdinalIgnoreCase)
                || rest.StartsWith(id + "_", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsMarriageJobDay(string npcName, string dayOfWeek)
        {
            switch ((npcName ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "harvey":
                case "maru":
                    return SameDay(dayOfWeek, "Tue") || SameDay(dayOfWeek, "Thu");
                case "penny":
                    return SameDay(dayOfWeek, "Tue") || SameDay(dayOfWeek, "Wed") || SameDay(dayOfWeek, "Fri");
                default:
                    return false;
            }
        }

        private static bool SameDay(string left, string right) =>
            string.Equals(left?.Trim(), right, StringComparison.OrdinalIgnoreCase);

        private static string NormalizeGenderKey(string npcGender)
        {
            switch ((npcGender ?? string.Empty).Trim().ToLowerInvariant())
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
}
