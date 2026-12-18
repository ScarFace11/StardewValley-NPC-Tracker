using System;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace NpcTrackerMod.Core
{
    /// <summary>Единые подписи интерфейса: время, дата, сезон, погода, клавиши, локации и источники.</summary>
    public static class DisplayText
    {
        /// <summary>Показывать внутренние имена локаций и ID модов вместо читаемых подписей.</summary>
        public static bool ShowTechnicalNames { get; set; }

        /// <summary>Время всегда в 24-часовом формате и не зависит от языка.</summary>
        public static string Time(int gameTime) => ScheduleTime.Format(gameTime);

        /// <summary>Время фильтра без сворачивания после полуночи: 24:00–26:00.</summary>
        public static string TimeOfDay(int gameTime) => ScheduleTime.FormatOfDay(gameTime);

        /// <summary>Дата из локализованных строк игры, с годом.</summary>
        public static string Date() =>
            SDate.From(Game1.Date).ToLocaleString(withYear: true);

        /// <summary>Сезон из строк игры; при их отсутствии — из i18n.</summary>
        public static string Season(string season, ITranslationHelper i18n)
        {
            if (string.IsNullOrEmpty(season)) return string.Empty;

            int index = Game1.content != null ? Utility.getSeasonNumber(season) : -1;
            if (index >= 0)
            {
                string game = Utility.getSeasonNameFromNumber(index);
                if (!string.IsNullOrEmpty(game) && !game.StartsWith("Strings\\", StringComparison.Ordinal))
                    return game;
            }

            return LocalizationHelper.Get(i18n, "main.season." + season.ToLowerInvariant());
        }

        /// <summary>Погода из строк игры; при их отсутствии — из i18n.</summary>
        public static string Weather(string weather, ITranslationHelper i18n)
        {
            if (string.IsNullOrEmpty(weather)) return string.Empty;

            string key = weather.ToLowerInvariant();
            if (TryGameString(key, out string game)
                || TryGameString("TV_Fishing_Channel_" + key, out game))
                return game;

            return LocalizationHelper.Get(i18n, "weather." + key);
        }

        /// <summary>Читает строку игры и отличает её от пути, который игра возвращает для неизвестного ключа.</summary>
        private static bool TryGameString(string key, out string text)
        {
            text = null;
            if (Game1.content == null) return false;

            string path = "Strings\\StringsFromCSFiles:" + key;
            try
            {
                string value = Game1.content.LoadString(path);
                if (string.IsNullOrEmpty(value) || value == path) return false;

                text = value;
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Подпись клавиши: игровые сокращения из i18n, остальные — имя кнопки.</summary>
        public static string Key(SButton button, ITranslationHelper i18n)
        {
            switch (button.ToString())
            {
                case "MouseLeft":   return LocalizationHelper.Get(i18n, "key.mouseLeft");
                case "MouseRight":  return LocalizationHelper.Get(i18n, "key.mouseRight");
                case "MouseMiddle": return LocalizationHelper.Get(i18n, "key.mouseMiddle");
                case "Space":       return LocalizationHelper.Get(i18n, "key.space");
                case "LeftShift":
                case "RightShift":  return LocalizationHelper.Get(i18n, "key.shift");
                case "LeftControl":
                case "RightControl": return LocalizationHelper.Get(i18n, "key.ctrl");
                case "LeftAlt":
                case "RightAlt":    return LocalizationHelper.Get(i18n, "key.alt");
                default:            return button.ToString();
            }
        }

        /// <summary>Имя локации: алиас i18n, иначе DisplayName, иначе очищенное внутреннее имя.</summary>
        public static string Location(string internalName, ITranslationHelper i18n)
        {
            if (string.IsNullOrEmpty(internalName)) return string.Empty;
            if (ShowTechnicalNames) return internalName;

            if (LocalizationHelper.TryGet(i18n, "location." + internalName, out string alias))
                return alias;

            return LocationNames.Clean(internalName);
        }

        /// <summary>Источник NPC: алиас по ID мода, иначе DisplayName, иначе ID.</summary>
        public static string Source(string modId, string displayName, ITranslationHelper i18n)
        {
            if (ShowTechnicalNames && !string.IsNullOrEmpty(modId)) return modId;

            if (!string.IsNullOrEmpty(modId)
                && LocalizationHelper.TryGet(i18n, "source." + modId, out string alias))
                return alias;

            return GameText.SourceName(modId, displayName);
        }
    }
}
