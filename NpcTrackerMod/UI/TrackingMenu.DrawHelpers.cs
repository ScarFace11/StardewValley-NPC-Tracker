using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Общие примитивы отрисовки, используемые всеми вкладками TrackingMenu.</summary>
    public partial class TrackingMenu
    {
        // ── SDV Color Palette ───────────────────────────────────────────────────────
        private static readonly Color BgDark      = new Color(62, 44, 28);    // Dark brown background
        private static readonly Color BgMedium     = new Color(101, 77, 50);   // Medium brown
        private static readonly Color BgLight      = new Color(160, 130, 90);  // Light brown
        private static readonly Color BgCream      = new Color(252, 246, 232); // Cream
        private static readonly Color GoldAccent   = new Color(255, 210, 60);  // SDV gold
        private static readonly Color GoldDark     = new Color(180, 145, 50);  // Dark gold
        private static readonly Color TextPrimary  = new Color(255, 245, 230); // Cream text
        private static readonly Color TextSecondary = new Color(200, 185, 155); // Dimmed cream
        private static readonly Color TextDim      = new Color(150, 140, 125);  // Very dim
        private static readonly Color DividerColor = new Color(140, 115, 75, 150); // Divider
        private static readonly Color CardBg       = new Color(252, 246, 232); // Card background
        private static readonly Color CardSelected = new Color(255, 233, 140); // Selected card
        private static readonly Color HoverBg      = new Color(200, 195, 180, 80); // Hover effect

        /// <summary>Рисует стрелку ◄ или ► из игровых курсоров.</summary>
        private static void DrawArrow(SpriteBatch b, Rectangle rect, bool left)
        {
            var src = left
                ? new Rectangle(352, 495, 12, 11)
                : new Rectangle(365, 495, 12, 11);
            b.Draw(Game1.mouseCursors, rect, src, Color.White);
        }

        /// <summary>Рисует горизонтальный разделитель.</summary>
        private void DrawDivider(SpriteBatch b, int y)
        {
            int x1 = BX + PAD;
            int x2 = BX + BoxW - PAD;
            b.Draw(Game1.staminaRect, new Rectangle(x1, y, x2 - x1, 2),
                new Color(180, 155, 110, 150));
        }

        /// <summary>Рисует текст по центру ширины окна.</summary>
        private void DrawCentered(SpriteBatch b, string text, SpriteFont font, int y, Color color,
            float scale = 1f)
        {
            float fit   = Math.Max(0.1f, scale);
            string shown = UiTextFit.Fit(font, text, (BoxW - PAD * 2) / fit);
            var    sz    = font.MeasureString(shown) * fit;

            DrawTextScaled(b, font, shown, new Vector2(BX + (BoxW - sz.X) / 2f, y), fit, color);
        }

        /// <summary>Рисует заголовок секции крупным шрифтом.</summary>
        private void DrawSectionHeader(SpriteBatch b, string text, int x, int y) =>
            DrawTextScaled(b, Game1.dialogueFont, text, new Vector2(x, y), 1f, UiColors.Leaf);

        /// <summary>Заголовок группы — тот же крупный шрифт, но мельче, чем заголовок секции.</summary>
        private void DrawGroupHeader(SpriteBatch b, string text, int x, int y) =>
            DrawTextScaled(b, Game1.dialogueFont, text, new Vector2(x, y), 0.8f, UiColors.Ink);

        /// <summary>Обрезает строку с многоточием, чтобы она помещалась в maxWidth пикселей шрифта font.</summary>
        private static string TruncateToWidth(SpriteFont font, string text, float maxWidth) =>
            UiTextFit.Fit(font, text, maxWidth);

        /// <summary>Рисует пару «Ключ: Значение» и сдвигает y вниз на 26px.</summary>
        private void DrawKV(SpriteBatch b, string key, string value, int x, ref int y)
        {
            const float scale = 0.66f;
            var font = Game1.dialogueFont;

            DrawTextScaled(b, font, key + ":", new Vector2(x, y), scale, UiColors.InkSoft);

            float offset = font.MeasureString(key + ":  ").X * scale;

            // Значение обрезается, чтобы не выходить за правую границу меню.
            float maxW = (BX + BoxW - PAD) - (x + offset);
            string shown = TruncateToWidth(font, value, maxW / scale);
            DrawTextScaled(b, font, shown, new Vector2(x + offset, y), scale, UiColors.Ink);
            y += 28;
        }

        /// <summary>Обрезает текст с учётом масштаба отрисовки.</summary>
        private static string FitScaled(SpriteFont font, string text, float maxWidth, float scale) =>
            UiTextFit.Fit(font, text, scale > 0f ? maxWidth / scale : maxWidth);

        /// <summary>Рисует текст в заданном масштабе с тенью и утолщёнными штрихами.</summary>
        private static void DrawTextScaled(SpriteBatch b, SpriteFont font, string text,
            Vector2 pos, float scale, Color color)
        {
            var shadow = new Color(70, 52, 32) * 0.3f;
            b.DrawString(font, text, pos + new Vector2(1.5f, 1.5f), shadow, 0f,
                Vector2.Zero, scale, SpriteEffects.None, 0.86f);
            b.DrawString(font, text, pos, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.87f);

            // Второй проход: шрифт игры на мелком кегле выглядит слишком тонким.
            b.DrawString(font, text, pos + new Vector2(MathHelper.Clamp(scale, 0.7f, 1f), 0f), color,
                0f, Vector2.Zero, scale, SpriteEffects.None, 0.87f);
        }

        /// <summary>Первый символ заглавным.</summary>
        private static string Capitalize(string s) =>
            string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        /// <summary>Draw a status indicator dot (colored circle).</summary>
        private static void DrawStatusDot(SpriteBatch b, int x, int y, int size, NpcStatus status)
        {
            Color color = status switch
            {
                NpcStatus.Available   => new Color(80, 180, 60),
                NpcStatus.Leaving     => new Color(220, 150, 30),
                NpcStatus.Unavailable => new Color(200, 70, 50),
                _                     => new Color(140, 130, 115)
            };

            // Outer ring (dark)
            b.Draw(Game1.staminaRect,
                new Rectangle(x, y, size, size),
                new Color(color.R / 3, color.G / 3, color.B / 3));
            // Inner fill
            b.Draw(Game1.staminaRect,
                new Rectangle(x + 2, y + 2, size - 4, size - 4),
                color);
        }

        /// <summary>Draw a magnifying glass icon for search.</summary>
        private static void DrawSearchIcon(SpriteBatch b, int x, int y, int size)
        {
            // Simple magnifying glass using cursor sprites
            var src = new Rectangle(80, 48, 16, 16); // magnifying glass from sprites
            b.Draw(Game1.mouseCursors, new Rectangle(x, y, size, size), src, Color.White);
        }

        /// <summary>Get the status of an NPC based on their current location and the player's location.</summary>
        private NpcStatus GetNpcStatus(string npcName, int currentTime)
        {
            NPC character = FindNpc(npcName);
            if (character == null) return NpcStatus.Offline;

            if (character.currentLocation == null) return NpcStatus.Offline;

            bool isInLocation = Game1.currentLocation != null &&
                                character.currentLocation.Name == Game1.currentLocation.Name;

            if (!isInLocation) return NpcStatus.Offline;

            // Check if time filter affects this NPC
            if (currentTime >= 0 && currentTime > _state.TimeFilter && _state.TimeFilter >= 0)
                return NpcStatus.Unavailable;

            return NpcStatus.Available;
        }

        /// <summary>Format game time (integer like 1200) to readable format "12:00 PM".</summary>
        private string FormatGameTime(int time)
        {
            if (time < 0) return T("time.all");
            int hours = time / 100;
            int minutes = time % 100;
            return $"{hours:D2}:{minutes:D2}";
        }

        /// <summary>Get season name localized.</summary>
        private string GetSeasonName()
        {
            if (!Context.IsWorldReady) return "";
            string season = Game1.currentSeason ?? "";
            return Capitalize(season);
        }

        /// <summary>Get weather display text for the current game state.</summary>
        private string GetWeatherText()
        {
            if (!StardewModdingAPI.Context.IsWorldReady) return "-";

            try
            {
                // Access weather through Game1 (compatible with SMAPI)
                string weather = "Sunny";
                
                if (Game1.isRaining)
                    weather = Game1.isLightning ? "Stormy" : "Rainy";
                else if (Game1.isSnowing)
                    weather = "Snowy";
                
                return weather;
            }
            catch
            {
                return "-";
            }
        }

        /// <summary>Читаемое имя локации: DisplayName, иначе очищенное внутреннее имя.</summary>
        private static string DisplayLocationName(string name) => LocationNames.Clean(name);

        /// <summary>Читаемая подпись клавиши для настроек (MouseMiddle → СКМ).</summary>
        private string FormatKeyBinding(SButton button)
        {
            switch (button.ToString())
            {
                case "MouseLeft":   return T("key.mouseLeft");
                case "MouseRight":  return T("key.mouseRight");
                case "MouseMiddle": return T("key.mouseMiddle");
                case "Space":       return T("key.space");
                case "LeftShift":
                case "RightShift":  return "Shift";
                case "LeftControl":
                case "RightControl": return "Ctrl";
                case "LeftAlt":
                case "RightAlt":    return "Alt";
                default:            return button.ToString();
            }
        }
    }
}
