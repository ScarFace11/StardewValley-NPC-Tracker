using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Rendering;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Инспектор тайла: кнопка оформления маршрута и её выпадающий список.</summary>
    public partial class TileInspectMenu
    {
        private const int STYLE_W = 36;
        private const int STYLE_ICON = 18;
        private const int STYLE_ROW_H = 30;
        private const int STYLE_ICON_GAP = 4;
        private const int STYLE_CHEVRON_H = 9;
        // Нижняя полоса открытой плашки со стрелкой вверх.
        private const int STYLE_CHEVRON_PAD = 12;
        // Два варианта, кроме текущего: он уже показан сверху.
        private const int STYLE_OPTIONS = 2;
        // Наведение на пункт списка: серый, чтобы отличался от пергаментной плашки.
        private static readonly Color StyleHoverColor = new Color(158, 152, 142);

        // Глаз для скрытого маршрута: пиксельная картинка, клетка 2×2.
        private static readonly string[] EyeRows =
        {
            "...#####...",
            ".##.....##.",
            "#...###...#",
            "#...###...#",
            ".##.....##.",
            "...#####..."
        };


        private static readonly RouteStyleMode[] StyleModes =
        {
            RouteStyleMode.Default,
            RouteStyleMode.Unique,
            RouteStyleMode.Hidden
        };

        /// <summary>Кнопка есть только у выбранного NPC: у остальных маршрут не рисуется.</summary>
        private bool HasStyleButton(int index)
        {
            if (_config == null || index < 0 || index >= _npcData.Count) return false;

            return _state.SwitchTargetNPC && _state.SelectedNpcNames.Contains(_npcData[index].Name);
        }

        /// <summary>Правая граница текста карточки: не залезает под кнопку оформления.</summary>
        private int CardTextRight(int index)
        {
            var card = CardRect(index);
            int right = CardInnerRight(card);
            if (!HasStyleButton(index)) return right;

            return Math.Max(card.X + CARD_INSET, StyleBtnRect(index).X - Math.Max(8, UiMetrics.Gap));
        }

        /// <summary>Кнопка в правом верхнем углу карточки, по уровню портрета: образец цвета и стрелка вниз.</summary>
        private Rectangle StyleBtnRect(int index)
        {
            var card = CardRect(index);
            var portrait = PortraitRect(index);
            int height = Math.Max(40, Math.Min(portrait.Height, 48));

            return new Rectangle(card.Right - 30 - STYLE_W,
                portrait.Y + (portrait.Height - height) / 2, STYLE_W, height);
        }

        private string StyleTip(RouteStyleMode mode) => mode switch
        {
            RouteStyleMode.Unique => T("inspect.style.unique.tip"),
            RouteStyleMode.Hidden => T("inspect.style.hidden.tip"),
            _ => T("inspect.style.default.tip")
        };

        private RouteStyleMode StyleOf(string npcName) =>
            _config == null ? RouteStyleMode.Default : RouteStyle.Get(_config, npcName);

        /// <summary>Цвет образца: свой цвет NPC для «своего», иначе цвет из настроек.</summary>
        private Color StyleSquareColor(string npcName, RouteStyleMode mode) =>
            mode == RouteStyleMode.Unique
                ? RouteStyle.UniqueColor(npcName)
                : ModConfig.ParseColor(_config?.RouteColor, Color.Green);

        private Color StyleSquareColor(string npcName) => StyleSquareColor(npcName, StyleOf(npcName));

        /// <summary>Видимая кнопка оформления под точкой; -1 — её нет.</summary>
        private int StyleButtonAt(Point point)
        {
            for (int i = 0; i < _npcData.Count; i++)
            {
                int cardTop = CardTopFor(i);
                if (cardTop >= ContentBottom) break;
                if (cardTop + CardSlotHeight(i) <= ContentTop) continue;
                if (!HasStyleButton(i)) continue;

                var rect = StyleBtnRect(i);
                if (rect.Y < ContentTop || rect.Bottom > ContentBottom) continue;
                if (rect.Contains(point)) return i;
            }

            return -1;
        }

        /// <summary>Открытая плашка: та же кнопка, растянутая вниз под свои варианты.</summary>
        private Rectangle StylePlateRect(int index)
        {
            var button = StyleBtnRect(index);
            int height = InspectStyleRules.PlateHeight(button.Height, STYLE_OPTIONS, STYLE_ROW_H,
                STYLE_CHEVRON_H, STYLE_CHEVRON_PAD);

            // У нижней кромки плашка сдвигается вверх, чтобы её строки оставались кликабельными.
            int y = InspectStyleRules.PlateTop(button.Y, height, BY + BoxH, BY + HEADER_H);
            return new Rectangle(button.X, y, button.Width, height);
        }

        /// <summary>Квадрат и стрелка одной колонкой: позиция не меняется при раскрытии плашки.</summary>
        private static Rectangle StyleIconRect(Rectangle button)
        {
            int blockH = STYLE_ICON + STYLE_ICON_GAP + STYLE_CHEVRON_H;
            int top = button.Y + (button.Height - blockH) / 2;
            return new Rectangle(button.X + (button.Width - STYLE_ICON) / 2, top,
                STYLE_ICON, STYLE_ICON);
        }

        /// <summary>Верхняя часть плашки на месте кнопки: при сдвиге вверх содержимое едет с ней.</summary>
        private Rectangle StylePlateButtonRect(int index)
        {
            var plate = StylePlateRect(index);
            return new Rectangle(plate.X, plate.Y, plate.Width, StyleBtnRect(index).Height);
        }

        private Rectangle StyleRowRect(int index, int option)
        {
            var plate = StylePlateRect(index);
            var button = StylePlateButtonRect(index);
            int y = InspectStyleRules.RowTop(plate.Y, button.Height, option, STYLE_ROW_H);
            return new Rectangle(plate.X + 4, y, plate.Width - 8, STYLE_ROW_H);
        }

        private Rectangle StyleChevronRect(int index)
        {
            var plate = StylePlateRect(index);
            return new Rectangle(plate.X, plate.Bottom - STYLE_CHEVRON_H - 8,
                plate.Width, STYLE_CHEVRON_H);
        }

        /// <summary>Вариант строки: все оформления, кроме текущего, в порядке `StyleModes`.</summary>
        private RouteStyleMode StyleOption(string npcName, int option)
        {
            var current = StyleOf(npcName);
            int seen = 0;
            foreach (var mode in StyleModes)
            {
                if (mode == current) continue;
                if (seen++ == option) return mode;
            }

            return current;
        }

        private void DrawStyleButton(SpriteBatch b, int index)
        {
            // Открытая плашка рисуется поверх карточек уже без кнопки.
            if (_styleOpen == index) return;

            var rect = StyleBtnRect(index);
            bool hover = rect.Contains(Game1.getMouseX(), Game1.getMouseY());

            UiTheme.DrawWoodTrack(b, rect, hover ? Color.Wheat : Color.White);

            // Квадрат и стрелка стоят одной колонкой по центру кнопки и равны по ширине.
            var icon = StyleIconRect(rect);
            DrawStyleIcon(b, icon, _npcData[index].Name);

            // Стрелка без палочки: кнопка раскрывает плашку.
            DrawChevron(b, new Rectangle(icon.X, icon.Bottom + STYLE_ICON_GAP,
                STYLE_ICON, STYLE_CHEVRON_H), UiColors.Ink, up: false);
        }

        /// <summary>Образец цвета; у скрытого маршрута — перечёркнутый глаз.</summary>
        private void DrawStyleIcon(SpriteBatch b, Rectangle area, string npcName)
        {
            if (StyleOf(npcName) == RouteStyleMode.Hidden)
            {
                DrawEyeIcon(b, area, UiColors.Ink, UiColors.Parchment);
                return;
            }

            int size = Math.Min(area.Width, area.Height);
            b.Draw(Game1.staminaRect,
                new Rectangle(area.Center.X - size / 2, area.Center.Y - size / 2, size, size),
                StyleSquareColor(npcName));
        }

        /// <summary>Пиксельный глаз с перечёркиванием: читается без подписи.</summary>
        private static void DrawEyeIcon(SpriteBatch b, Rectangle area, Color ink, Color slash)
        {
            const int cell = 2;
            int width = 11 * cell;
            int height = EyeRows.Length * cell;
            int x = area.X + (area.Width - width) / 2;
            int y = area.Y + (area.Height - height) / 2;

            for (int row = 0; row < EyeRows.Length; row++)
            {
                for (int col = 0; col < EyeRows[row].Length; col++)
                {
                    if (EyeRows[row][col] != '#') continue;

                    b.Draw(Game1.staminaRect,
                        new Rectangle(x + col * cell, y + row * cell, cell, cell), ink);
                }
            }

            b.Draw(Game1.staminaRect, new Vector2(area.Center.X, area.Center.Y),
                null, slash, MathHelper.PiOver4, new Vector2(0.5f, 0.5f),
                new Vector2(area.Width - 2, 3f), SpriteEffects.None, 0.96f);
        }

        /// <summary>Стрелка из квадратных пикселей: вниз у закрытой кнопки, вверх у открытой.</summary>
        private static void DrawChevron(SpriteBatch b, Rectangle area, Color color, bool up)
        {
            const int cell = 3;
            int x = area.Center.X - cell * 3;
            int y = area.Y + (area.Height - cell * 3) / 2;

            // Ширина 18 px, как у квадрата: две клетки в широком ряду, две ниже, две в острие.
            int wideRow = up ? y + cell * 2 : y;
            int pointRow = up ? y : y + cell * 2;
            b.Draw(Game1.staminaRect, new Rectangle(x, wideRow, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 5, wideRow, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell, y + cell, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 4, y + cell, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 2, pointRow, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 3, pointRow, cell, cell), color);
        }

        /// <summary>Открытая плашка: текущее оформление сверху, два других варианта и стрелка вверх.</summary>
        private void DrawStyleList(SpriteBatch b)
        {
            if (_styleOpen < 0 || _styleOpen >= _npcData.Count) return;
            if (!HasStyleButton(_styleOpen)) return;

            string npcName = _npcData[_styleOpen].Name;
            var plate = StylePlateRect(_styleOpen);
            var button = StylePlateButtonRect(_styleOpen);
            UiTheme.DrawWoodTrack(b, plate, Color.Wheat);

            // Верх плашки — сама кнопка: текущий образец остаётся на своей позиции.
            var currentIcon = StyleIconRect(button);
            var currentFrame = currentIcon;
            currentFrame.Inflate(6, 6);
            UiTheme.DrawRowFrame(b, currentFrame, UiColors.Gold);
            DrawStyleIcon(b, currentIcon, npcName);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            string hoverTip = null;

            for (int option = 0; option < STYLE_OPTIONS; option++)
            {
                var mode = StyleOption(npcName, option);
                var rect = StyleRowRect(_styleOpen, option);

                // Наведение — квадрат чуть больше образца: тот же серый, что был у строк списка.
                if (rect.Contains(mouse))
                {
                    var mark = new Rectangle(rect.Center.X - (STYLE_ICON + 6) / 2,
                        rect.Center.Y - (STYLE_ICON + 6) / 2, STYLE_ICON + 6, STYLE_ICON + 6);
                    UiTheme.DrawRowFill(b, mark, StyleHoverColor);
                    hoverTip = StyleTip(mode);
                }

                var icon = new Rectangle(rect.X + 6, rect.Y + (rect.Height - STYLE_ICON) / 2,
                    rect.Width - 12, STYLE_ICON);
                var square = new Rectangle(icon.Center.X - STYLE_ICON / 2,
                    icon.Center.Y - STYLE_ICON / 2, STYLE_ICON, STYLE_ICON);

                if (mode == RouteStyleMode.Hidden)
                    DrawEyeIcon(b, square, UiColors.Ink, UiColors.Parchment);
                else
                    b.Draw(Game1.staminaRect, square, StyleSquareColor(npcName, mode));
            }

            // Стрелка ниже вариантов смотрит вверх: плашка закрывается ею же.
            DrawChevron(b, StyleChevronRect(_styleOpen), UiColors.Ink, up: true);

            if (hoverTip != null)
                IClickableMenu.drawHoverText(b, hoverTip, Game1.smallFont);
        }

        /// <summary>Подсказка самой кнопки, пока список закрыт.</summary>
        private void DrawStyleButtonTip(SpriteBatch b)
        {
            if (_styleOpen >= 0) return;
            if (StyleButtonAt(new Point(Game1.getMouseX(), Game1.getMouseY())) < 0) return;

            IClickableMenu.drawHoverText(b, T("inspect.style.tip"), Game1.smallFont);
        }

        /// <summary>Клик по списку или кнопке; true — клик забрал мод.</summary>
        private bool TryClickStyle(int x, int y, bool playSound)
        {
            // Открытая плашка запоминается до сброса: клик по ней закрывает её.
            int open = _styleOpen;
            if (open >= 0 && open < _npcData.Count && StylePlateRect(open).Contains(x, y))
            {
                string npcName = _npcData[open].Name;
                for (int option = 0; option < STYLE_OPTIONS; option++)
                {
                    if (!StyleRowRect(open, option).Contains(x, y)) continue;

                    ApplyStyle(npcName, StyleOption(npcName, option));
                    if (playSound) Game1.playSound("smallSelect");
                    _styleOpen = -1;
                    return true;
                }

                // Верх кнопки и стрелка внизу только закрывают плашку.
                _styleOpen = -1;
                if (playSound) Game1.playSound("smallSelect");
                return true;
            }

            int hit = StyleButtonAt(new Point(x, y));
            _styleOpen = hit >= 0 && hit != open ? hit : -1;
            if (hit >= 0) _alertOpen = -1;
            if (hit < 0) return false;

            if (playSound) Game1.playSound("smallSelect");
            return true;
        }

        /// <summary>Записывает оформление в конфиг, сохраняет его и просит мир перерисовать маршруты.</summary>
        private void ApplyStyle(string npcName, RouteStyleMode mode)
        {
            RouteStyle.Set(_config, npcName, mode);
            _saveConfig?.Invoke();
            _onRouteStyleChanged?.Invoke();
            _state.SwitchGetNpcPath = true;
        }
    }
}
