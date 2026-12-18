using System;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NpcTrackerMod.Core
{
    /// <summary>Чтение config.json по полям: одно поле с неверным типом не отменяет остальные настройки.</summary>
    public static class ConfigRead
    {
        /// <summary>
        /// Разбирает JSON-объект в настройки: отсутствующее или null-поле остаётся значением по умолчанию,
        /// поле с неверным типом пропускается и считается в skipped.
        /// </summary>
        public static bool TryDeserialize<T>(string json, out T config, out int skipped)
            where T : class, new()
        {
            config = null;
            skipped = 0;

            if (string.IsNullOrWhiteSpace(json)) return false;

            // Блокнот и другие редакторы пишут BOM: Newtonsoft не принимает его из строки.
            if (json[0] == '\uFEFF') json = json.Substring(1);
            if (string.IsNullOrWhiteSpace(json)) return false;

            JObject root;
            try
            {
                root = JsonConvert.DeserializeObject<JObject>(json);
            }
            catch (JsonException)
            {
                return false;
            }

            if (root == null) return false;

            config = new T();
            foreach (var property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length > 0) continue;
                if (property.GetSetMethod(false) == null) continue;

                JToken token = root.GetValue(property.Name, StringComparison.OrdinalIgnoreCase);
                if (token == null || token.Type == JTokenType.Null) continue;

                try
                {
                    object value = token.ToObject(property.PropertyType);
                    if (value != null) property.SetValue(config, value);
                }
                catch (Exception)
                {
                    // Неверный тип или неизвестная клавиша: поле остаётся значением по умолчанию.
                    skipped++;
                }
            }

            return true;
        }
    }
}
