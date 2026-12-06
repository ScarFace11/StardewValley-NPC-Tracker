using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {

        // ── Иконки вариантов расписания ──────────────────────────────────────────────

        private readonly struct VariantIcon
        {
            public readonly Texture2D Texture;
            public readonly Rectangle Source;
            public readonly bool Cactus;
            public readonly float Scale;

            public VariantIcon(Texture2D texture, Rectangle source,
                float scale = 2f, bool cactus = false)
            {
                Texture = texture;
                Source = source;
                Scale = scale;
                Cactus = cactus;
            }
        }

        /// <summary>Все иконки, которые относятся к ключу: сезон, дата, сердце, погода и событие.</summary>
        private static VariantIcon[] VariantIconsForKey(string key)
        {
            var icons = new List<VariantIcon>(4);
            if (string.IsNullOrEmpty(key)) return icons.ToArray();

            string lower = key.ToLowerInvariant();
            string[] parts = lower.Split(new[] { '_', ' ', '-', '.' },
                StringSplitOptions.RemoveEmptyEntries);

            bool wedding = parts.Any(p => p == "marriage" || p == "married"
                || p == "wedding" || p == "spouse");
            bool festival = parts.Any(p => p == "festival" || p == "fest"
                || p == "event" || p == "fair")
                || lower.Contains("festival") || lower.Contains("nightmarket")
                || lower.Contains("troutderby") || lower.Contains("squidfest");
            bool desert = lower.Contains("desert") || lower.Contains("deserfestival");

            if (wedding)
                icons.Add(new VariantIcon(Game1.mouseCursors2, new Rectangle(112, 32, 16, 14)));

            if (festival)
            {
                icons.Add(desert
                    ? new VariantIcon(null, new Rectangle(0, 0, 12, 12), 2f, true)
                    : new VariantIcon(Game1.mouseCursors, new Rectangle(329, 421, 12, 8)));
            }

            if (!festival)
            {
                bool hasSeason = TryGetSeasonIndex(parts, out int seasonIndex);
                bool hasWeekday = parts.Any(IsDayOfWeekToken);
                var numbers = parts.Where(p => int.TryParse(p, out _))
                    .Select(int.Parse).ToList();

                int day = 0;
                int hearts = 0;
                if (numbers.Count >= 2)
                {
                    day = numbers[0];
                    hearts = numbers[1];
                }
                else if (numbers.Count == 1)
                {
                    // Без сезона и дня недели число — день месяца; с днём недели — сердца.
                    if (hasWeekday || hasSeason) hearts = hasWeekday ? numbers[0] : 0;
                    if (!hasWeekday) day = numbers[0];
                }

                if (hasSeason)
                    icons.Add(SeasonIcon(seasonIndex));
                if (hasWeekday || day > 0)
                    icons.Add(new VariantIcon(Game1.mouseCursors,
                        new Rectangle(410, 501, 9, 9)));
                if (hearts > 0)
                    icons.Add(new VariantIcon(Game1.mouseCursors, new Rectangle(211, 428, 7, 6)));
            }

            if (lower.Contains("rain") || lower.Contains("storm"))
                icons.Add(new VariantIcon(Game1.mouseCursors, new Rectangle(365, 421, 12, 8)));

            if (parts.Any(p => p == "friendship" || p == "heart" || p == "hearts")
                && !icons.Any(i => i.Source == new Rectangle(211, 428, 7, 6)))
                icons.Add(new VariantIcon(Game1.mouseCursors, new Rectangle(211, 428, 7, 6)));

            return icons.ToArray();
        }

        private static VariantIcon SeasonIcon(int seasonIndex) =>
            new VariantIcon(Game1.mouseCursors,
                new Rectangle(406, 441 + Math.Clamp(seasonIndex, 0, 3) * 8, 12, 8));

        private static bool TryGetSeasonIndex(string[] parts, out int index)
        {
            int partIndex = Array.FindIndex(parts, IsSeasonToken);
            if (partIndex < 0)
            {
                index = -1;
                return false;
            }

            index = parts[partIndex] switch
            {
                "spring" => 0,
                "summer" => 1,
                "fall" => 2,
                _ => 3
            };
            return true;
        }

        private static bool IsSeasonToken(string part) =>
            part == "spring" || part == "summer" || part == "fall" || part == "winter";

        /// <summary>Ключ активного дневного расписания: погода, фестиваль, брак или сезон.</summary>
        private string ActiveScheduleKey(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return null;

            if (_registry.Store.ActiveScheduleKeys.TryGetValue(npcName, out string activeKey)
                && !string.IsNullOrEmpty(activeKey))
                return activeKey;

            return string.IsNullOrEmpty(_state.SelectedVariantKey)
                ? _state.RouteStepScheduleKey
                : null;
        }

        /// <summary>Иконки активного маршрута; без известного ключа — текущий сезон.</summary>
        private static VariantIcon[] ActiveVariantIcons(string activeKey)
        {
            var icons = VariantIconsForKey(activeKey);
            if (icons.Length > 0) return icons;

            return new[] { SeasonIcon(Game1.seasonIndex) };
        }

        /// <summary>Длинные формы и «day»/«weekday» сводятся к ключам i18n.</summary>
        private static string WeekdayKey(string token) =>
            token == "day" || token == "weekday" ? "any" : token.Substring(0, 3);

        private static bool IsDayOfWeekToken(string part) =>
            part == "mon" || part == "tue" || part == "wed" || part == "thu"
            || part == "fri" || part == "sat" || part == "sun"
            || part == "monday" || part == "tuesday" || part == "wednesday"
            || part == "thursday" || part == "friday" || part == "saturday"
            || part == "sunday" || part == "day" || part == "weekday";

        private static void DrawVariantIcon(SpriteBatch b, VariantIcon icon, Rectangle dest)
        {
            if (icon.Cactus)
            {
                DrawCactusIcon(b, dest);
                return;
            }

            if (icon.Texture != null)
                b.Draw(icon.Texture, dest, icon.Source, Color.White);
        }

        // Пустынный фестиваль: узнаваемый кактус вместо общего фестивального флажка.
        private static void DrawCactusIcon(SpriteBatch b, Rectangle dest)
        {
            int s = Math.Max(1, dest.Width / 12);
            int x = dest.X;
            int y = dest.Y;
            Color dark  = new Color(43, 79, 44);
            Color body  = new Color(93, 145, 72);
            Color light = new Color(137, 180, 91);

            b.Draw(Game1.staminaRect, new Rectangle(x + 5 * s, y + 2 * s, 2 * s, 9 * s), dark);
            b.Draw(Game1.staminaRect, new Rectangle(x + 2 * s, y + 5 * s, 2 * s, 4 * s), dark);
            b.Draw(Game1.staminaRect, new Rectangle(x + 3 * s, y + 5 * s, 2 * s, 2 * s), dark);
            b.Draw(Game1.staminaRect, new Rectangle(x + 8 * s, y + 4 * s, 2 * s, 4 * s), dark);
            b.Draw(Game1.staminaRect, new Rectangle(x + 7 * s, y + 4 * s, 2 * s, 2 * s), dark);

            b.Draw(Game1.staminaRect, new Rectangle(x + 5 * s, y + 3 * s, s, 7 * s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 2 * s, y + 6 * s, s, 2 * s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 3 * s, y + 6 * s, 2 * s, s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 9 * s, y + 5 * s, s, 2 * s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 7 * s, y + 5 * s, 2 * s, s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 5 * s, y + 3 * s, s, s), light);
        }
    }
}
