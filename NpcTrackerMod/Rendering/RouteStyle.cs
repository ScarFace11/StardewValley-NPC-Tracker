using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Оформление маршрута отдельного NPC.</summary>
    public enum RouteStyleMode
    {
        /// <summary>Цвет из настроек, как у остальных.</summary>
        Default,
        /// <summary>Свой цвет NPC — тот же, что в легенде карты.</summary>
        Unique,
        /// <summary>Маршрут не рисуется ни в мире, ни на карте.</summary>
        Hidden
    }

    /// <summary>Переключатель «по умолчанию / свой цвет / скрыть» для маршрута NPC.</summary>
    public static class RouteStyle
    {
        private const string UniqueValue = "unique";
        private const string HiddenValue = "hidden";

        public static RouteStyleMode Parse(string value)
        {
            string text = value?.Trim();
            if (string.Equals(text, UniqueValue, StringComparison.OrdinalIgnoreCase))
                return RouteStyleMode.Unique;
            if (string.Equals(text, HiddenValue, StringComparison.OrdinalIgnoreCase))
                return RouteStyleMode.Hidden;
            return RouteStyleMode.Default;
        }

        /// <summary>Значение для config.json; null — записи нет, оформление по умолчанию.</summary>
        private static string StoreValue(RouteStyleMode mode) => mode switch
        {
            RouteStyleMode.Unique => UniqueValue,
            RouteStyleMode.Hidden => HiddenValue,
            _ => null
        };

        public static RouteStyleMode Get(ModConfig config, string npcName)
        {
            if (config?.NpcRouteStyles == null || string.IsNullOrEmpty(npcName)) return RouteStyleMode.Default;

            return config.NpcRouteStyles.TryGetValue(npcName, out string value)
                ? Parse(value)
                : RouteStyleMode.Default;
        }

        /// <summary>Записывает оформление; значение по умолчанию удаляет запись, чтобы конфиг не рос.</summary>
        public static void Set(ModConfig config, string npcName, RouteStyleMode mode)
        {
            if (config == null || string.IsNullOrEmpty(npcName)) return;

            config.NpcRouteStyles ??= new Dictionary<string, string>(StringComparer.Ordinal);
            string value = StoreValue(mode);
            if (value == null)
            {
                if (!config.NpcRouteStyles.Remove(npcName)) return;
            }
            else
            {
                if (config.NpcRouteStyles.TryGetValue(npcName, out string current)
                    && string.Equals(current, value, StringComparison.Ordinal)) return;

                config.NpcRouteStyles[npcName] = value;
            }

            config.NotifyRouteStylesChanged();
        }

        /// <summary>Оформление действует только в избранном: снятый NPC рисуется как все.</summary>
        public static RouteStyleMode Visible(ModConfig config, string npcName, bool selected) =>
            selected ? Get(config, npcName) : RouteStyleMode.Default;

        public static bool IsHidden(ModConfig config, string npcName, bool selected) =>
            Visible(config, npcName, selected) == RouteStyleMode.Hidden;

        // Цвет зависит только от имени, поэтому считается один раз на процесс.
        private static readonly Dictionary<string, Color> UniqueColors =
            new Dictionary<string, Color>(StringComparer.Ordinal);

        /// <summary>Свой цвет NPC: стабильный для имени, поэтому не меняется от выбора других NPC.</summary>
        public static Color UniqueColor(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return Color.White;
            if (UniqueColors.TryGetValue(npcName, out Color cached)) return cached;

            MapRouteColor color = MapRoutePalette.ColorAt(
                MapRoutePalette.Assign(new[] { npcName })[npcName]);
            var result = new Color(color.R, color.G, color.B);

            UniqueColors[npcName] = result;
            return result;
        }

        /// <summary>Цвет маршрута NPC в мире: свой цвет или общий из настроек.</summary>
        public static Color ColorFor(ModConfig config, string npcName, bool selected, Color fallback) =>
            Visible(config, npcName, selected) == RouteStyleMode.Unique ? UniqueColor(npcName) : fallback;
    }
}
