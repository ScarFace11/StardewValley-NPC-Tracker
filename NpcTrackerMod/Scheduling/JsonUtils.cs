using System.Text;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Утилиты для обработки JSON-расписаний. Чистый статический класс — без зависимостей на XNA/SMAPI.</summary>
    public static class JsonUtils
    {
        /// <summary>Удаляет комментарии // и /* */, не трогая их внутри строковых литералов и экранированных кавычек.</summary>
        public static string RemoveComments(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;

            var sb      = new StringBuilder(json.Length);
            bool inStr  = false;
            bool escape = false;

            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];

                if (inStr)
                {
                    sb.Append(c);
                    if (escape) escape = false;
                    else if (c == '\\') escape = true;
                    else if (c == '"') inStr = false;
                    continue;
                }

                if (c == '"')
                {
                    inStr = true;
                    sb.Append(c);
                    continue;
                }

                // Однострочный комментарий: срезаем до перевода строки, сам перевод оставляем.
                if (c == '/' && i + 1 < json.Length && json[i + 1] == '/')
                {
                    while (i + 1 < json.Length && json[i + 1] != '\n' && json[i + 1] != '\r')
                        i++;
                    continue;
                }

                // Блочный комментарий: переносы внутри сохраняем, чтобы номера строк не съезжали.
                if (c == '/' && i + 1 < json.Length && json[i + 1] == '*')
                {
                    i += 2;
                    while (i < json.Length &&
                           !(json[i] == '*' && i + 1 < json.Length && json[i + 1] == '/'))
                    {
                        if (json[i] == '\n' || json[i] == '\r') sb.Append(json[i]);
                        i++;
                    }
                    i++; // шаг через закрывающий '/'
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }
    }
}
