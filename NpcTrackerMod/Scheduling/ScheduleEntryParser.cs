using System.Text.RegularExpressions;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Парсер одной строки расписания NPC. Чистый статический класс — без зависимостей на игровые объекты. Вынесен отдельно для юнит-тестирования.</summary>
    public static class ScheduleEntryParser
    {
        private static readonly Regex _digitRx = new Regex(@"^-?\d+", RegexOptions.Compiled);

        /// <summary>Разбирает строку-часть расписания (один слот, без /).</summary>
        public static void Parse(
            string[] parts,
            string lastLocationName,
            out string time,
            out string locationName,
            out int x,
            out int y,
            out int facingDirection,
            out string endBehavior,
            out string endMessage)
        {
            time = "0";
            locationName = string.Empty;
            x = y = facingDirection = 0;
            endBehavior = null;
            endMessage = null;

            // null-массив разбирать нечего: дефолты уже заданы, направление — как у пустого слота.
            if (parts == null)
            {
                facingDirection = 2;
                return;
            }

            int i = 0;

            // Слот 1: число → время, иначе → локация
            if (i < parts.Length)
            {
                var m = _digitRx.Match(parts[i]);
                if (m.Success) // строго начало строки — это время
                {
                    time = m.Value;
                    i++;
                }
                else
                {
                    locationName = int.TryParse(parts[i], out _)
                        ? lastLocationName
                        : parts[i];
                    i++;
                }
            }

            // Слот 2: локация (если ещё не задана)
            if (i < parts.Length && string.IsNullOrEmpty(locationName))
            {
                if (int.TryParse(parts[i], out _))
                    locationName = lastLocationName;
                else
                {
                    locationName = parts[i];
                    i++;
                }
            }

            // Слот 3,4: X Y
            if (parts.Length > i + 1 &&
                int.TryParse(parts[i], out var px) &&
                int.TryParse(parts[i + 1], out var py))
            {
                x = px;
                y = py;
                i += 2;
            }

            // Слот 5: направление взгляда
            if (i < parts.Length && int.TryParse(parts[i], out var dir))
            {
                facingDirection = dir;
                i++;
            }
            else
            {
                facingDirection = 2; // south — дефолт
            }

            // Слот 6: анимация или сообщение
            if (i < parts.Length)
            {
                var val = parts[i];
                if (val.StartsWith("\"Strings\\"))
                    endMessage = val;
                else
                    endBehavior = val;
                i++;
            }

            // Слот 7: сообщение после анимации
            if (i < parts.Length && parts[i].StartsWith("\"Strings\\"))
                endMessage = parts[i];
        }

        /// <summary>Возвращает true, если запись расписания достаточно полна для обработки.</summary>
        public static bool IsValid(string key, string rawData)
            => !string.IsNullOrWhiteSpace(key) && rawData != null
               && (rawData.Contains(' ') || rawData.Contains('\t'));

        /// <summary>Делит слот на части без пустых кусков: лишние пробелы из JSON мода не ломают разбор.</summary>
        public static string[] SplitSlot(string slot) =>
            (slot ?? string.Empty).Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);

        /// <summary>Слот возврата домой «2200 bed»: число пробелов и регистр не важны.</summary>
        public static bool IsBedSlot(string[] parts) =>
            parts != null && parts.Length == 2
            && string.Equals(parts[1], "bed", System.StringComparison.OrdinalIgnoreCase);

        /// <summary>Возвращает true, если строка-слот расписания должна быть пропущена.</summary>
        public static bool ShouldSkip(string entry)
            => entry != null
               && (entry.Contains("MAIL") || entry.Contains("friendship")
                   || entry.Contains("GOTO") || entry.Contains("NO_SCHEDULE"));
    }
}
