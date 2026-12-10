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

        // Индекс карточки с открытым списком; -1 — список закрыт.
        private int _styleOpen = -1;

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

            return new Rectangle(card.Right - 14 - STYLE_W,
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

        /// <summary>Список под кнопкой; у нижнего края окна он раскрывается вверх.</summary>
        private Rectangle StyleMenuRect(int index)
        {
            var button = StyleBtnRect(index);

            int width = Math.Max(46, STYLE_ICON + 30);
            int height = STYLE_ROW_H * StyleModes.Length + 8;
            int x = Math.Min(Math.Max(BX + PAD, button.X - 15), BX + BoxW - PAD - width);
            int y = button.Bottom + 2;

            if (y + height > BY + BoxH - 8) y = button.Y - 2 - height;
            if (y < BY + HEADER_H) y = button.Bottom + 2;

            return new Rectangle(x, y, width, height);
        }

        private Rectangle StyleRowRect(int index, int row)
        {
            var menu = StyleMenuRect(index);
            return new Rectangle(menu.X + 4, menu.Y + 4 + row * STYLE_ROW_H,
                menu.Width - 8, STYLE_ROW_H);
        }

        private void DrawStyleButton(SpriteBatch b, int index)
        {
            var rect = StyleBtnRect(index);
            bool hover = rect.Contains(Game1.getMouseX(), Game1.getMouseY())
                || _styleOpen == index;

            UiTheme.DrawWoodTrack(b, rect, hover ? Color.Wheat : Color.White);

            // Квадрат и стрелка стоят одной колонкой по центру кнопки и равны по ширине.
            int blockH = STYLE_ICON + STYLE_ICON_GAP + STYLE_CHEVRON_H;
            int top = rect.Y + (rect.Height - blockH) / 2;
            var icon = new Rectangle(rect.X + (rect.Width - STYLE_ICON) / 2, top,
                STYLE_ICON, STYLE_ICON);
            DrawStyleIcon(b, icon, _npcData[index].Name);

            // Стрелка без палочки: кнопка раскрывает список.
            DrawDownChevron(b, new Rectangle(icon.X, icon.Bottom + STYLE_ICON_GAP,
                STYLE_ICON, STYLE_CHEVRON_H), UiColors.Ink);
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

        /// <summary>Стрелка вниз из квадратных пикселей: две ступеньки без палочки.</summary>
        private static void DrawDownChevron(SpriteBatch b, Rectangle area, Color color)
        {
            const int cell = 3;
            int x = area.Center.X - cell * 3;
            int y = area.Y + (area.Height - cell * 3) / 2;

            // Ширина 18 px, как у квадрата: две клетки сверху, две ниже, две в острие.
            b.Draw(Game1.staminaRect, new Rectangle(x, y, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 5, y, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell, y + cell, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 4, y + cell, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 2, y + cell * 2, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 3, y + cell * 2, cell, cell), color);
        }

        /// <summary>Список только из образцов: название варианта читается в подсказке.</summary>
        private void DrawStyleList(SpriteBatch b)
        {
            if (_styleOpen < 0 || _styleOpen >= _npcData.Count) return;
            if (!HasStyleButton(_styleOpen)) return;

            string npcName = _npcData[_styleOpen].Name;
            var menu = StyleMenuRect(_styleOpen);
            UiTheme.DrawPanel(b, menu);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            string hoverTip = null;
            var current = StyleOf(npcName);

            for (int row = 0; row < StyleModes.Length; row++)
            {
                var mode = StyleModes[row];
                var rect = StyleRowRect(_styleOpen, row);

                // Выделение — квадрат чуть больше образца: строка выше него остаётся пустой.
                var mark = new Rectangle(rect.Center.X - (STYLE_ICON + 6) / 2,
                    rect.Center.Y - (STYLE_ICON + 6) / 2, STYLE_ICON + 6, STYLE_ICON + 6);
                if (mode == current)
                {
                    UiTheme.DrawRowFill(b, mark, UiColors.RowCurrent);
                    UiTheme.DrawRowBorder(b, mark, UiColors.Ink, 3);
                }
                else if (rect.Contains(mouse))
                {
                    // Тот же квадрат, что у выбранного пункта, только серый: золото на пергаменте не читалось.
                    UiTheme.DrawRowFill(b, mark, StyleHoverColor);
                }

                var icon = new Rectangle(rect.X + 6, rect.Y + (rect.Height - STYLE_ICON) / 2,
                    rect.Width - 12, STYLE_ICON);

                if (mode == RouteStyleMode.Hidden)
                {
                    DrawEyeIcon(b, icon, UiColors.Ink, UiColors.Parchment);
                }
                else
                {
                    int size = Math.Min(icon.Width, icon.Height);
                    b.Draw(Game1.staminaRect,
                        new Rectangle(icon.Center.X - size / 2, icon.Center.Y - size / 2,
                            size, size),
                        StyleSquareColor(npcName, mode));
                }

                if (rect.Contains(mouse))
                    hoverTip = StyleTip(mode);
            }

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
            // Открытый список запоминается до сброса: клик по своей же кнопке должен его закрыть.
            int open = _styleOpen;
            if (open >= 0 && open < _npcData.Count && StyleMenuRect(open).Contains(x, y))
            {
                int row = (y - StyleMenuRect(open).Y - 4) / STYLE_ROW_H;
                if (row >= 0 && row < StyleModes.Length)
                {
                    ApplyStyle(_npcData[open].Name, StyleModes[row]);
                    if (playSound) Game1.playSound("smallSelect");
                }

                _styleOpen = -1;
                return true;
            }

            int hit = StyleButtonAt(new Point(x, y));
            _styleOpen = hit >= 0 && hit != open ? hit : -1;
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
