using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Флажок: пустой квадрат без выбора и зелёная галочка при выборе, подпись справа.</summary>
    internal class ClickableCheckbox
    {
        public Rectangle Bounds { get; }
        public string    Label  { get; }

        private readonly Func<bool>   _get;
        private readonly Action<bool> _set;
        private readonly Func<bool>   _enabled;
        private bool _local;

        public ClickableCheckbox(Rectangle bounds, string label, bool initial, Action<bool> onToggle)
        {
            Bounds = bounds;
            Label  = label ?? string.Empty;
            _local = initial;
            _get   = () => _local;
            _set   = onToggle;
        }

        public ClickableCheckbox(Rectangle bounds, string label,
            Func<bool> get, Action<bool> set, Func<bool> enabled = null)
        {
            Bounds   = bounds;
            Label    = label ?? string.Empty;
            _get     = get;
            _set     = set;
            _enabled = enabled;
        }

        public bool IsChecked => _get != null && _get();
        public bool IsEnabled => _enabled == null || _enabled();

        public bool ContainsPoint(int x, int y) => Bounds.Contains(x, y);

        /// <summary>Переключает флажок; отключённый флажок ничего не делает.</summary>
        public void Toggle()
        {
            if (!IsEnabled) return;

            bool next = !IsChecked;
            _local = next;
            _set?.Invoke(next);
        }

        public void Draw(SpriteBatch b)
        {
            if (b == null) return;

            float box   = Math.Min(34f, Bounds.Height - 4f);
            float scale = Math.Max(1f, box / 9f);
            var   src   = IsChecked ? new Rectangle(291, 253, 9, 9) : new Rectangle(273, 253, 9, 9);
            var   boxAt = new Vector2(Bounds.X, Bounds.Y + (Bounds.Height - box) / 2f);

            b.Draw(Game1.mouseCursors_1_6, boxAt, src,
                IsEnabled ? Color.White : new Color(205, 195, 180),
                0f, Vector2.Zero, scale, SpriteEffects.None, 0.9f);

            float maxW = Bounds.Right - (Bounds.X + box + 14);
            if (maxW <= 8) return;

            var    font = Game1.dialogueFont;
            string text = Label;
            var    sz   = font.MeasureString(text);
            float  textScale = Math.Min(1f, (Bounds.Height - 6f) / Math.Max(1f, sz.Y));

            if (sz.X * textScale > maxW)
            {
                text = UiTextFit.Fit(font, text, maxW / textScale);
                sz   = font.MeasureString(text);
            }

            var pos = new Vector2(Bounds.X + box + 14,
                Bounds.Y + (Bounds.Height - sz.Y * textScale) / 2f);
            var ink = IsEnabled ? new Color(72, 50, 28) : new Color(142, 130, 114);

            b.DrawString(font, text, pos + new Vector2(2f, 2f), new Color(70, 44, 20) * 0.35f,
                0f, Vector2.Zero, textScale, SpriteEffects.None, 0.88f);
            b.DrawString(font, text, pos, ink,
                0f, Vector2.Zero, textScale, SpriteEffects.None, 0.89f);
        }
    }

    /// <summary>Одиночный переключатель: одна кнопка в положении «выключено» или «включено».</summary>
    internal class ClickableStateButton
    {
        public Rectangle Bounds { get; }

        private readonly Func<string> _label;
        private readonly Func<bool>   _state;
        private readonly Action       _toggle;

        public ClickableStateButton(Rectangle bounds, Func<string> label,
            Func<bool> state, Action toggle)
        {
            Bounds  = bounds;
            _label  = label;
            _state  = state;
            _toggle = toggle;
        }

        public bool ContainsPoint(int x, int y) => Bounds.Contains(x, y);

        public void Activate() => _toggle?.Invoke();

        public void Draw(SpriteBatch b, bool hover)
        {
            bool on = _state != null && _state();

            b.Draw(Game1.staminaRect, Bounds,
                hover ? new Color(252, 238, 208) : new Color(244, 228, 196));
            UiTheme.Border(b, Bounds, hover ? new Color(168, 120, 56) : new Color(150, 110, 64), 2);

            // Маркер положения: пустой в первом состоянии, зелёный во втором.
            var marker = new Rectangle(Bounds.X + 12, Bounds.Y + (Bounds.Height - 14) / 2, 14, 14);
            b.Draw(Game1.staminaRect, marker, new Color(236, 220, 190));
            UiTheme.Border(b, marker, on ? new Color(74, 116, 42) : new Color(140, 112, 74), 2);
            if (on)
                b.Draw(Game1.staminaRect,
                    new Rectangle(marker.X + 4, marker.Y + 4, 6, 6), new Color(96, 148, 56));

            string text = UiTextFit.Fit(Game1.smallFont, _label?.Invoke() ?? string.Empty,
                Bounds.Width - 44);
            var sz = Game1.smallFont.MeasureString(text);

            Utility.drawTextWithShadow(b, text, Game1.smallFont,
                new Vector2(Bounds.X + 36, Bounds.Y + (Bounds.Height - sz.Y) / 2f),
                on ? new Color(70, 92, 36) : new Color(78, 58, 36));
        }
    }

    /// <summary>Флажок без подписи: квадрат и зелёная галочка при выборе.</summary>
    internal static class CheckBoxDraw
    {
        public static void Draw(SpriteBatch b, Rectangle box, bool on, bool hover)
        {
            b.Draw(Game1.staminaRect, box, new Color(238, 224, 198));
            UiTheme.Border(b, box, hover ? new Color(172, 122, 50) : new Color(150, 118, 74), 2);

            if (!on) return;

            float scale = Math.Max(1f, (box.Width - 6) / 9f);
            b.Draw(Game1.mouseCursors_1_6,
                new Vector2(box.X + 3, box.Y + 3), new Rectangle(291, 253, 9, 9),
                Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.89f);
        }
    }
}
