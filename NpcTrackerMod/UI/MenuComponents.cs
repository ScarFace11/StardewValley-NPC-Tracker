using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Переключатель с галочкой и текстовой подписью.</summary>
    internal class ClickableCheckbox
    {
        public Rectangle  Bounds    { get; }
        public string     Label     { get; }
        public bool       IsChecked { get; private set; }

        private readonly Action<bool> _onToggle;

        public ClickableCheckbox(Rectangle bounds, string label, bool initial, Action<bool> onToggle)
        {
            Bounds    = bounds;
            Label     = label;
            IsChecked = initial;
            _onToggle = onToggle;
        }

        public bool ContainsPoint(int x, int y) => Bounds.Contains(x, y);

        public void Toggle()
        {
            IsChecked = !IsChecked;
            _onToggle?.Invoke(IsChecked);
        }

        public void Draw(SpriteBatch b)
        {
            try
            {
                var srcRect = IsChecked
                    ? new Rectangle(291, 253, 9, 9)
                    : new Rectangle(273, 253, 9, 9);

                b.Draw(Game1.mouseCursors_1_6,
                    new Vector2(Bounds.X, Bounds.Y),
                    srcRect, Color.White, 0f, Vector2.Zero, 5f, SpriteEffects.None, 0.4f);

                var textPos = new Vector2(
                    Bounds.X + 70,
                    Bounds.Y + Bounds.Height / 2f - Game1.dialogueFont.MeasureString(Label).Y / 2f);

                Utility.drawTextWithShadow(b, Label, Game1.dialogueFont, textPos, Game1.textColor);
            }
            catch { /* игнорируем ошибки отрисовки отдельного компонента */ }
        }
    }

    /// <summary>Кнопка постоянного эффекта: включена — утоплена и подсвечена, выключена — обычная.</summary>
    internal class ClickableToggle
    {
        public Rectangle Bounds { get; }
        public string    Label  { get; }

        private readonly Func<bool>   _get;
        private readonly Action<bool> _set;
        private readonly Func<bool>   _enabled;

        public ClickableToggle(Rectangle bounds, string label,
            Func<bool> get, Action<bool> set, Func<bool> enabled = null)
        {
            Bounds   = bounds;
            Label    = label ?? string.Empty;
            _get     = get;
            _set     = set;
            _enabled = enabled;
        }

        public bool IsOn      => _get != null && _get();
        public bool IsEnabled => _enabled == null || _enabled();

        public bool ContainsPoint(int x, int y) => Bounds.Contains(x, y);

        /// <summary>Переключает состояние; выключенная кнопка не реагирует.</summary>
        public void Activate()
        {
            if (!IsEnabled) return;
            _set?.Invoke(!IsOn);
        }

        public void Draw(SpriteBatch b, bool hover)
        {
            bool on      = IsOn;
            bool enabled = IsEnabled;

            var fill = !enabled ? new Color(206, 199, 187)
                     : on ? new Color(255, 233, 176)
                     : hover ? new Color(255, 248, 228) : Color.White;

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height, fill, 0.8f, false);

            // Нажатое состояние: тёмная линия у верхнего края.
            if (on && enabled)
                b.Draw(Game1.staminaRect,
                    new Rectangle(Bounds.X + 10, Bounds.Y + 8, Bounds.Width - 20, 2),
                    new Color(150, 110, 40, 130));

            string shown = UiTextFit.Fit(Game1.smallFont, Label, Bounds.Width - 16);
            var    sz    = Game1.smallFont.MeasureString(shown);
            var    color = !enabled ? new Color(140, 132, 118)
                         : on ? new Color(96, 60, 18) : Game1.textColor;

            Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                new Vector2(Bounds.X + (Bounds.Width - sz.X) / 2f,
                            Bounds.Y + (Bounds.Height - sz.Y) / 2f), color);
        }
    }

    /// <summary>Переключатель одного из двух вариантов: активный сегмент подсвечен.</summary>
    internal class ClickableSwitch
    {
        public string FirstLabel  { get; }
        public string SecondLabel { get; }

        private readonly Rectangle    _first;
        private readonly Rectangle    _second;
        private readonly Func<bool>   _get;
        private readonly Action<bool> _set;

        public ClickableSwitch(int right, int y, int height,
            string firstLabel, string secondLabel,
            Func<bool> get, Action<bool> set)
        {
            FirstLabel  = firstLabel ?? string.Empty;
            SecondLabel = secondLabel ?? string.Empty;
            _get = get;
            _set = set;

            int w1 = Math.Max(84, (int)Game1.smallFont.MeasureString(FirstLabel).X + 24);
            int w2 = Math.Max(84, (int)Game1.smallFont.MeasureString(SecondLabel).X + 24);

            _first  = new Rectangle(right - w1 - w2, y, w1, height);
            _second = new Rectangle(right - w2, y, w2, height);
        }

        public Rectangle Bounds =>
            new Rectangle(_first.X, _first.Y, _first.Width + _second.Width, _first.Height);

        public Rectangle FirstRect  => _first;
        public Rectangle SecondRect => _second;

        public bool IsSecond => _get != null && _get();

        /// <summary>Выбирает первый или второй вариант; повторный клик по активному ничего не меняет.</summary>
        public void Select(bool second)
        {
            if (second == IsSecond) return;
            _set?.Invoke(second);
        }

        public void Draw(SpriteBatch b, Point mouse)
        {
            bool second = IsSecond;
            DrawSegment(b, _first,  FirstLabel,  !second, _first.Contains(mouse));
            DrawSegment(b, _second, SecondLabel, second,  _second.Contains(mouse));
        }

        private static void DrawSegment(SpriteBatch b, Rectangle r, string label,
            bool active, bool hover)
        {
            var fill = active ? new Color(255, 233, 176)
                     : hover ? new Color(255, 248, 228) : Color.White;

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                r.X, r.Y, r.Width, r.Height, fill, 0.8f, false);

            if (active)
                b.Draw(Game1.staminaRect,
                    new Rectangle(r.X + 8, r.Y + 8, r.Width - 16, 2),
                    new Color(150, 110, 40, 130));

            string shown = UiTextFit.Fit(Game1.smallFont, label, r.Width - 12);
            var    sz    = Game1.smallFont.MeasureString(shown);
            Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                new Vector2(r.X + (r.Width - sz.X) / 2f, r.Y + (r.Height - sz.Y) / 2f),
                active ? new Color(96, 60, 18) : Game1.textColor);
        }
    }

    /// <summary>Рисует портрет NPC: из текстуры берётся только первый кадр.</summary>
    internal static class PortraitDraw
    {
        private const int MaxFrame = 64;

        /// <summary>Рисует первый кадр портрета в dest. У модов текстура бывает полосой из нескольких кадров анимации.</summary>
        public static void Draw(SpriteBatch b, Texture2D portrait, Rectangle dest)
        {
            if (b == null || portrait == null) return;
            if (dest.Width <= 0 || dest.Height <= 0) return;

            // Кадр портрета — квадрат до 64 px; остальное в текстуре — другие кадры серии.
            int frameW = Math.Min(MaxFrame, portrait.Width);
            int frameH = Math.Min(MaxFrame, portrait.Height);
            if (frameW <= 0 || frameH <= 0) return;

            b.Draw(portrait, dest, new Rectangle(0, 0, frameW, frameH), Color.White);
        }
    }

    /// <summary>Обрезка строки по фактической ширине шрифта.</summary>
    internal static class UiTextFit
    {
        /// <summary>Возвращает строку, которая гарантированно влезает в maxWidth, с многоточием на конце.</summary>
        public static string Fit(SpriteFont font, string text, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0) return text;
            if (font.MeasureString(text).X <= maxWidth) return text;

            for (int len = text.Length - 1; len > 1; len--)
            {
                string candidate = text.Substring(0, len).TrimEnd() + "…";
                if (font.MeasureString(candidate).X <= maxWidth)
                    return candidate;
            }
            return "…";
        }
    }

    /// <summary>Классические элементы меню SDV: текстура menuTexture, галочки из курсоров, золотой ползунок.</summary>
    internal static class UiTheme
    {
        public static Rectangle BoxSource => new Rectangle(0, 256, 60, 60);

        /// <summary>Стандартная панель меню с деревянной рамкой.</summary>
        public static void DrawPanel(SpriteBatch b, Rectangle r) =>
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height, Color.White, 1f, true);

        /// <summary>Заголовок по центру верхней части панели.</summary>
        public static void DrawHeader(SpriteBatch b, Rectangle panel, string title, SpriteFont font)
        {
            string shown = UiTextFit.Fit(font, title, panel.Width - 40);
            var sz = font.MeasureString(shown);
            Utility.drawTextWithShadow(b, shown, font,
                new Vector2(panel.X + (panel.Width - sz.X) / 2f, panel.Y + 10),
                Game1.textColor);
        }

        /// <summary>Прямоугольная рамка заданной толщины по краям rect.</summary>
        public static void Border(SpriteBatch b, Rectangle r, Color color, int thickness)
        {
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, r.Width, thickness), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, thickness, r.Height), color);
            b.Draw(Game1.staminaRect, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
        }

        /// <summary>Кнопка в стиле меню: светлая рамка, текст по центру.</summary>
        public static void DrawButton(SpriteBatch b, Rectangle r, string label, bool hover,
            Color? textColor = null)
        {
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height,
                hover ? new Color(255, 240, 200) : Color.White, 0.8f, false);

            string shown = UiTextFit.Fit(Game1.smallFont, label, r.Width - 12);
            var sz = Game1.smallFont.MeasureString(shown);
            Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                new Vector2(r.X + (r.Width - sz.X) / 2f,
                            r.Y + (r.Height - sz.Y) / 2f),
                textColor ?? Game1.textColor);
        }

        /// <summary>Ползунок с золотой заливкой, как в прежней версии.</summary>
        public static void DrawSlider(SpriteBatch b, Rectangle track, int knobX, bool hover)
        {
            b.Draw(Game1.staminaRect, track, new Color(180, 155, 100, 150));

            int fillW = knobX - track.X;
            if (fillW > 0)
            {
                b.Draw(Game1.staminaRect,
                    new Rectangle(track.X, track.Y, fillW, track.Height),
                    new Color(200, 160, 30, 180));
            }

            b.Draw(Game1.staminaRect,
                new Rectangle(knobX - 5, track.Y - 5, 10, track.Height + 10),
                hover ? new Color(240, 195, 40) : new Color(210, 165, 28));
        }

        /// <summary>Вкладка с вертикальной подписью на текстуре меню.</summary>
        public static void DrawTab(SpriteBatch b, Rectangle r, string label, SpriteFont font, bool active)
        {
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                r.X, r.Y, r.Width, r.Height,
                active ? Color.White : new Color(190, 180, 165), 1f, false);

            var sz = font.MeasureString(label);
            float scale = Math.Min(1f,
                Math.Min((r.Width - 12f) / Math.Max(1f, sz.Y),
                         (r.Height - 14f) / Math.Max(1f, sz.X)));
            scale = Math.Max(0.7f, scale);

            var origin = new Vector2(sz.X / 2f, sz.Y / 2f);
            var pos = new Vector2(r.X + r.Width / 2f, r.Y + r.Height / 2f);

            b.DrawString(font, label, pos,
                active ? Game1.textColor : new Color(100, 90, 75),
                MathHelper.PiOver2, origin, scale, SpriteEffects.None, 0.86f);
        }

        /// <summary>Полоска прокрутки прежних цветов.</summary>
        public static void DrawScrollbar(SpriteBatch b, Rectangle track, int thumbY, int thumbH)
        {
            b.Draw(Game1.staminaRect, track, new Color(180, 165, 140, 100));
            b.Draw(Game1.staminaRect,
                new Rectangle(track.X, thumbY, track.Width, thumbH),
                new Color(130, 100, 60, 200));
        }

        /// <summary>Ванильная полоса прокрутки: стрелки сверху и снизу, деревянный трек и оранжевый бегунок.</summary>
        public static void DrawVanillaScrollbar(SpriteBatch b, Rectangle up, Rectangle down,
            Rectangle track, int thumbY, int thumbH, bool hoverUp, bool hoverDown)
        {
            if (hoverUp)
                IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                    up.X, up.Y, up.Width, up.Height, new Color(255, 240, 200), 0.6f, false);
            if (hoverDown)
                IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                    down.X, down.Y, down.Width, down.Height, new Color(255, 240, 200), 0.6f, false);

            b.Draw(Game1.mouseCursors,
                new Rectangle(up.X + 1, up.Y + 4, 20, 16),
                new Rectangle(421, 459, 11, 12), Color.White);
            b.Draw(Game1.mouseCursors,
                new Rectangle(down.X + 1, down.Y + 4, 20, 16),
                new Rectangle(421, 472, 11, 12), Color.White);

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, BoxSource,
                track.X - 2, track.Y, track.Width + 4, track.Height,
                new Color(238, 228, 208), 0.5f, false);

            b.Draw(Game1.staminaRect,
                new Rectangle(track.X, thumbY, track.Width, thumbH),
                new Color(214, 143, 43));
            b.Draw(Game1.staminaRect,
                new Rectangle(track.X + 2, thumbY + 2, track.Width - 4, 2),
                new Color(245, 190, 100));
        }
    }

    /// <summary>Цвета текста на светлых карточках инспектора.</summary>
    internal static class UiColors
    {
        public static readonly Color Ink      = new Color(72, 50, 28);
        public static readonly Color InkSoft  = new Color(126, 94, 56);
        public static readonly Color Time     = new Color(150, 99, 18);
        public static readonly Color Dim      = new Color(158, 142, 118);
        public static readonly Color Neutral  = new Color(116, 78, 40);
        public static readonly Color Positive = new Color(64, 132, 46);
        public static readonly Color Negative = new Color(178, 56, 38);
    }

    /// <summary>Кнопка, ширина которой считается по подписи.</summary>
    internal static class UiButton
    {
        public static int Width(string label, int minWidth = 76, int padding = 28) =>
            Math.Max(minWidth, (int)Game1.smallFont.MeasureString(label).X + padding);
    }

    /// <summary>Читаемые имена локаций: DisplayName, иначе очищенное внутреннее имя.</summary>
    internal static class LocationNames
    {
        /// <summary>Убирает префикс Custom_ и подчёркивания, если у локации нет осмысленного DisplayName.</summary>
        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;

            var location = Game1.getLocationFromName(name);
            string display = location?.DisplayName;

            // DisplayName у модов часто равен внутреннему имени — такой текст показывать бесполезно.
            bool meaningful = !string.IsNullOrEmpty(display)
                && !string.Equals(display, name, StringComparison.OrdinalIgnoreCase)
                && !display.StartsWith("Custom_", StringComparison.OrdinalIgnoreCase);
            if (meaningful) return display;

            string cleaned = name.Replace("Custom_", string.Empty).Replace('_', ' ').Trim();
            var sb = new System.Text.StringBuilder(cleaned.Length + 8);

            for (int i = 0; i < cleaned.Length; i++)
            {
                char c = cleaned[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(cleaned[i - 1]) && cleaned[i - 1] != ' ')
                    sb.Append(' ');
                sb.Append(c);
            }

            return sb.ToString();
        }
    }

    /// <summary>NPC availability status for color-coded indicators.</summary>
    internal enum NpcStatus
    {
        Available,
        Leaving,
        Unavailable,
        Offline
    }
}
