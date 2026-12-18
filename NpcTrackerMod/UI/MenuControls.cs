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
        // Отступ подписи от левого края флажка: от него же считают сдвиг подчинённые строки настроек.
        public const int LabelOffset = 44;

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

            int   textX = Bounds.X + LabelOffset;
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

    /// <summary>Геометрия выпадающих списков: общая для шагов «Маршрутов» и фильтров NPC.</summary>
    internal static class DropdownLayout
    {
        public const int MaxRows = 5;

        // Минимальная ширина раскрытого списка: в него должны влезать длинные названия вариантов.
        public const int MinWidth = 280;

        public static int RowH => Math.Max(38, UiMetrics.SmallLineH + 8);

        /// <summary>Раскрытый список поля: до пяти строк, вверх при нехватке места снизу.</summary>
        public static Rectangle ListRect(Rectangle field, int count, MenuFrame frame,
            int extraHeight = 0, int minWidth = 0, bool alignToField = false)
        {
            int above = Math.Max(0, field.Y - 2 - (frame.Panel.Y + frame.Pad + 4));
            int below = Math.Max(0, frame.Panel.Bottom - frame.Pad - 4 - (field.Bottom + 2));
            int wantedRows = Math.Min(count, MaxRows);
            int wantedHeight = wantedRows * RowH + 8 + extraHeight;

            bool openUp = below < wantedHeight && above >= below;
            int room = openUp ? above : below;
            int rows = Math.Min(count, Math.Min(MaxRows,
                Math.Max(1, (room - extraHeight) / RowH)));
            int height = Math.Min(wantedHeight, rows * RowH + 8 + extraHeight);
            // Список не выходит за панель, даже если место есть только под часть строк.
            height = Math.Min(height, Math.Max(0, room));
            int y = openUp ? field.Y - 2 - height : field.Bottom + 2;

            int width = Math.Max(Math.Max(field.Width, minWidth),
                Math.Min(frame.Right - frame.Left, MinWidth));
            int x = Math.Min(field.X, frame.Right - width);
            if (alignToField)
            {
                // Список повторяет левую кромку и ширину поля, не уходя за панель.
                x = field.X;
                width = Math.Max(1, field.Width);
            }

            return new Rectangle(x, y, width, height);
        }

        public static int VisibleRows(Rectangle list) => Math.Max(0, (list.Height - 8) / RowH);

        /// <summary>Строка списка останавливается перед полосой прокрутки.</summary>
        public static Rectangle RowRect(Rectangle list, int row) =>
            new Rectangle(list.X + 8, list.Y + 4 + row * RowH,
                Math.Max(1, list.Width - 8 - ScrollPane.Inset), RowH - 2);

        // Полоса списка той же ширины и вставки, что у остальных прокруток мода.
        public static Rectangle ScrollTrack(Rectangle list) =>
            new Rectangle(list.Right - ScrollPane.Inset, list.Y + 4,
                ScrollPane.Width, Math.Max(1, list.Height - 8));

        public static void DrawField(SpriteBatch b, Rectangle bounds, string text)
        {
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                bounds.X, bounds.Y, bounds.Width - 48, bounds.Height, Color.White, 4f, false);

            if (!string.IsNullOrEmpty(text))
                b.DrawString(Game1.smallFont,
                    UiText.Fit(Game1.smallFont, text, bounds.Width - 68),
                    new Vector2(bounds.X + 12,
                        bounds.Y + (bounds.Height - Game1.smallFont.MeasureString("A").Y) / 2f),
                    Game1.textColor, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);

            b.Draw(Game1.mouseCursors,
                new Vector2(bounds.X + bounds.Width - 48, bounds.Y),
                OptionsDropDown.dropDownButtonSource, Color.White,
                0f, Vector2.Zero, 4f, SpriteEffects.None, 0.88f);
        }
    }
}
