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

            // Ванильный флажок: коричневый квадрат с зелёным крестом, подпись справа.
            UiTheme.DrawCheckSprite(b, Bounds.X, Bounds.Y + (Bounds.Height - 31) / 2,
                IsChecked, IsEnabled ? 1f : 0.45f);

            int   textX = Bounds.X + 44;
            float maxW  = Bounds.Right - textX;
            if (maxW <= 8) return;

            var    font  = Game1.dialogueFont;
            float  scale = Math.Min(0.9f, (Bounds.Height - 2f) / Math.Max(1f, font.MeasureString("A").Y));
            string text  = UiTextFit.Fit(font, Label, maxW / scale);
            var    sz    = font.MeasureString(text);

            var pos = new Vector2(textX, Bounds.Y + (Bounds.Height - sz.Y * scale) / 2f);
            var ink = IsEnabled ? UiColors.Ink : new Color(148, 132, 112);

            b.DrawString(font, text, pos + new Vector2(2f, 2f), new Color(70, 44, 20) * 0.35f,
                0f, Vector2.Zero, scale, SpriteEffects.None, 0.88f);
            b.DrawString(font, text, pos, ink,
                0f, Vector2.Zero, scale, SpriteEffects.None, 0.89f);

            // Второй проход утолщает штрихи подписи.
            b.DrawString(font, text, pos + new Vector2(1f, 0f), ink,
                0f, Vector2.Zero, scale, SpriteEffects.None, 0.89f);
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

            // Подпись показывает текущее положение, плашка различает два состояния.
            UiTheme.DrawStateButton(b, Bounds, _label?.Invoke() ?? string.Empty, on, hover);
        }
    }

    /// <summary>Флажок без подписи: квадрат и зелёная галочка при выборе.</summary>
    internal static class CheckBoxDraw
    {
        public static void Draw(SpriteBatch b, Rectangle box, bool on, bool hover)
        {
            if (hover)
                b.Draw(Game1.staminaRect, box, new Color(255, 240, 200, 90));

            UiTheme.DrawCheckSprite(b, box.X + (box.Width - 31) / 2,
                box.Y + (box.Height - 31) / 2, on);
        }
    }
}
