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

        public void Draw(SpriteBatch b, Action<string> tooltip = null)
        {
            if (b == null) return;

            // Ванильный флажок: коричневый квадрат с зелёным крестом, подпись справа.
            UiTheme.DrawCheckSprite(b, Bounds.X, Bounds.Y + (Bounds.Height - 31) / 2,
                IsChecked, IsEnabled ? 1f : 0.45f);

            int   textX = Bounds.X + 44;
            float maxW  = Bounds.Right - textX;
            if (maxW <= 8) return;

            // Нативный smallFont: подпись остаётся пиксельной, как в меню настроек игры.
            var ink = IsEnabled ? UiColors.Ink : new Color(148, 132, 112);
            UiText.Draw(b, Game1.smallFont, Label,
                new Rectangle(textX, Bounds.Y, (int)maxW, Bounds.Height),
                ink, UiTextAlign.Left, 1f, true, 0.89f, tooltip);
        }
    }

    /// <summary>Обычная кнопка действия в стиле деревянных кнопок меню.</summary>
    internal class ClickableActionButton
    {
        public Rectangle Bounds { get; }

        private readonly Func<string> _label;
        private readonly Action       _action;

        public ClickableActionButton(Rectangle bounds, Func<string> label, Action action)
        {
            Bounds = bounds;
            _label = label;
            _action = action;
        }

        public bool ContainsPoint(int x, int y) => Bounds.Contains(x, y);

        public void Activate() => _action?.Invoke();

        public void Draw(SpriteBatch b, bool hover) =>
            UiTheme.DrawButton(b, Bounds, _label?.Invoke() ?? string.Empty, hover);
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
                UiTheme.DrawRowFill(b, box, new Color(255, 240, 200, 90));

            UiTheme.DrawCheckSprite(b, box.X + (box.Width - 31) / 2,
                box.Y + (box.Height - 31) / 2, on);
        }
    }
}
