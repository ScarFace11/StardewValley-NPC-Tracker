using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NpcTrackerMod.Core
{
    /// <summary>Перечитка config.json: свежие значения переносятся в тот же объект, ссылки у экранов не меняются.</summary>
    public static class ConfigReload
    {
        /// <summary>Копирует публичные настройки из fresh в current и возвращает число изменённых полей.</summary>
        public static int Apply<T>(T current, T fresh) where T : class
        {
            if (current == null || fresh == null || ReferenceEquals(current, fresh)) return 0;

            int changed = 0;
            foreach (var property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length > 0) continue;
                // Только публичный сеттер: производные значения (версии кешей) считает сам конфиг.
                if (property.GetSetMethod(false) == null) continue;

                object before = property.GetValue(current);
                object after = property.GetValue(fresh);
                if (SameValue(before, after)) continue;

                property.SetValue(current, after);
                changed++;
            }

            return changed;
        }

        // Коллекции из config.json приходят новыми экземплярами: сравниваем их содержимое, а не ссылку.
        private static bool SameValue(object before, object after)
        {
            if (Equals(before, after)) return true;
            if (before is string || after is string) return false;

            if (before is IDictionary leftMap && after is IDictionary rightMap)
            {
                if (leftMap.Count != rightMap.Count) return false;
                foreach (DictionaryEntry entry in leftMap)
                {
                    if (!rightMap.Contains(entry.Key) || !Equals(entry.Value, rightMap[entry.Key]))
                        return false;
                }
                return true;
            }

            if (before is IEnumerable leftItems && after is IEnumerable rightItems)
                return leftItems.Cast<object>().SequenceEqual(rightItems.Cast<object>());

            return false;
        }

        /// <summary>Проверяет, что текст — JSON-объект: иначе SMAPI молча отдал бы настройки по умолчанию.</summary>
        public static bool IsJsonObject(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;

            // Блокнот и другие редакторы пишут BOM: Newtonsoft принимает его из потока, но не из строки.
            if (text[0] == '\uFEFF') text = text.Substring(1);
            if (string.IsNullOrWhiteSpace(text)) return false;

            try
            {
                return JsonConvert.DeserializeObject<JObject>(text) is JObject;
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }
}
