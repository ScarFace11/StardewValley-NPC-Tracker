using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Инспектор тайла: значок уведомлений и плашка порога на карточке NPC.</summary>
    public partial class TileInspectMenu
    {
        // Колокол 22×18 в натуральном масштабе: ручка, купол, обод со ртом и язычок.
        private static readonly string[] BellPixels =
        {
            "..........##..........",
            "..........##..........",
            "........######........",
            ".......########.......",
            ".......########.......",
            "......##########......",
            "......##########......",
            ".....############.....",
            ".....############.....",
            ".....############.....",
            "....##############....",
            "....##############....",
            "....##############....",
            "...###..........###...",
            "...################...",
            "......................",
            ".........####.........",
            ".........####.........",
        };

        private const int ALERT_ROW_H = 34;
        private const int ALERT_PLATE_W = 180;
        private const int ALERT_PAD = 8;
        private const int ALERT_GAP = 6;
        private const int ALERT_ARROW_W = 32;
        // Значение порога и строка включения/выключения.
        private const int ALERT_ROWS = 2;


        private bool AlertControlsVisible => _config != null;
        private bool HasOpenAlert => InspectFavoritesRules.IsCardIndex(_alertOpen, _npcData.Count);

        /// <summary>Открывает плашку карточки, а при -1 закрывает её; список оформления закрывается.</summary>
        private void SetAlertPlate(int index)
        {
            if (_alertOpen == index) return;

            _alertOpen = index;
            if (index >= 0) _styleOpen = -1;
            RebuildInteractive();
        }

        private Rectangle AlertBtnRect(int index)
        {
            var steps = StepsBtnRect(index);
            var card = CardRect(index);
            int width = Math.Max(1, CardRowButtons(index).Bell);
            return new Rectangle(
                Math.Max(card.X + CARD_INSET, steps.X - CardButtonGap - width),
                steps.Y, width, BTN_H);
        }

        /// <summary>Плашка держится внутри окна, поэтому её строки всегда кликабельны; у нижней карточки она идёт вверх.</summary>
        private Rectangle AlertPlateRect(int index)
        {
            var button = AlertBtnRect(index);
            int height = ALERT_PAD * 2 + ALERT_ROWS * ALERT_ROW_H + ALERT_GAP;

            int x = Math.Clamp(button.X, BX + PAD,
                Math.Max(BX + PAD, BX + BoxW - PAD - ALERT_PLATE_W));

            // Плашка стоит рядом с колоколом, а не поверх него: кнопка остаётся видна и кликабельна.
            int y = button.Bottom + 4;
            if (y + height > ContentBottom) y = button.Y - height - 4;
            y = Math.Max(ContentTop, y);

            var plate = new Rectangle(x, y, ALERT_PLATE_W, height);
            // В тесном окне ни сверху, ни снизу места нет: уводим плашку в сторону от колокола.
            if (plate.Intersects(button))
            {
                int sideX = button.Right + 4;
                if (sideX + ALERT_PLATE_W > BX + BoxW - PAD)
                    sideX = button.X - 4 - ALERT_PLATE_W;

                x = Math.Clamp(sideX, BX + PAD,
                    Math.Max(BX + PAD, BX + BoxW - PAD - ALERT_PLATE_W));
                plate = new Rectangle(x, y, ALERT_PLATE_W, height);
            }

            return plate;
        }

        private Rectangle AlertRowRect(int index, int row)
        {
            var plate = AlertPlateRect(index);
            return new Rectangle(plate.X + ALERT_PAD,
                plate.Y + ALERT_PAD + row * (ALERT_ROW_H + ALERT_GAP),
                plate.Width - ALERT_PAD * 2, ALERT_ROW_H);
        }

        private Rectangle AlertValueRect(int index) => AlertRowRect(index, 0);

        // Одна кнопка состояния на всю строку: подпись и подсветка показывают положение.
        private Rectangle AlertStateRect(int index) => AlertRowRect(index, 1);

        private Rectangle AlertPrevRect(int index)
        {
            var row = AlertValueRect(index);
            return new Rectangle(row.X, row.Y, ALERT_ARROW_W, row.Height);
        }

        private Rectangle AlertNextRect(int index)
        {
            var row = AlertValueRect(index);
            return new Rectangle(row.Right - ALERT_ARROW_W, row.Y, ALERT_ARROW_W, row.Height);
        }

        /// <summary>Видимая кнопка уведомлений под точкой; -1 — её нет. Колокол есть только у избранных.</summary>
        private int AlertButtonAt(Point point)
        {
            for (int i = 0; i < _npcData.Count; i++)
            {
                // Проверка без массивов: хит-тест зовётся каждый кадр ради подсказки.
                if (!BellVisibleFor(i)) continue;

                int cardTop = CardTopFor(i);
                if (cardTop >= ContentBottom) break;
                if (cardTop + CardSlotHeight(i) <= ContentTop) continue;

                var rect = AlertBtnRect(i);
                if (rect.Y < ContentTop || rect.Bottom > ContentBottom) continue;
                if (rect.Contains(point)) return i;
            }

            return -1;
        }

        /// <summary>Кнопка колокола: только у избранных, видна и при открытой плашке.</summary>
        private void DrawAlertControls(SpriteBatch b, int index)
        {
            if (!BellVisibleFor(index)) return;

            var bell = AlertBtnRect(index);
            bool hover = bell.Contains(Game1.getMouseX(), Game1.getMouseY());
            UiTheme.DrawButton(b, bell, string.Empty, hover, UiColors.Ink);
            DrawAlertIcon(b, bell, _config.IsAlertMuted(_npcData[index].Name));
        }

        /// <summary>Открытая плашка: порог со стрелками и строка «Вкл»/«Выкл», разделённые отступом.</summary>
        private void DrawAlertPlate(SpriteBatch b)
        {
            if (!AlertControlsVisible || !HasOpenAlert) return;

            string npcName = _npcData[_alertOpen].Name;
            var plate = AlertPlateRect(_alertOpen);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            bool muted = _config.IsAlertMuted(npcName);
            int current = _config.AlertMinutesFor(npcName);

            UiTheme.DrawWoodTrack(b, plate, Color.Wheat);

            DrawAlertArrow(b, AlertPrevRect(_alertOpen), right: false, mouse, UiColors.Ink);
            DrawAlertArrow(b, AlertNextRect(_alertOpen), right: true, mouse, UiColors.Ink);

            var value = AlertValueRect(_alertOpen);
            UiText.Draw(b, Game1.smallFont,
                T("settings.notifications.minutes", new { minutes = current }),
                new Rectangle(value.X + ALERT_ARROW_W + 4, value.Y,
                    Math.Max(1, value.Width - (ALERT_ARROW_W + 4) * 2), value.Height),
                UiColors.Ink, UiTextAlign.Center, 1f, false, 0f, full => _lineTip = full);

            // Одна кнопка-переключатель: подпись меняется, включённое положение золотое.
            var state = AlertStateRect(_alertOpen);
            bool stateHover = state.Contains(mouse);
            UiTheme.DrawStateButton(b, state,
                muted ? T("inspect.alert.off") : T("inspect.alert.on"), !muted, stateHover);

            if (stateHover) _lineTip = T("inspect.alert.tip");
        }

        /// <summary>Стрелка на деревянной кнопке: игровой шрифт рисует «<» сердечком, поэтому она своя.</summary>
        private static void DrawAlertArrow(SpriteBatch b, Rectangle rect, bool right, Point mouse,
            Color color)
        {
            UiTheme.DrawButton(b, rect, string.Empty, rect.Contains(mouse));

            for (int i = 0; i < 4; i++)
            {
                // Слева направо столбики растут для «<» и падают для «>»: острие смотрит наружу.
                int height = (right ? 4 - i : i + 1) * 3;
                int x = rect.Center.X - 6 + i * 3;
                b.Draw(Game1.staminaRect,
                    new Rectangle(x, rect.Center.Y - height / 2, 3, height), color);
            }
        }

        /// <summary>Подсказка значка, пока плашка закрыта.</summary>
        private void DrawAlertTips(SpriteBatch b)
        {
            if (!AlertControlsVisible || _alertOpen >= 0 || _styleOpen >= 0) return;
            if (AlertButtonAt(new Point(Game1.getMouseX(), Game1.getMouseY())) < 0) return;

            IClickableMenu.drawHoverText(b, T("inspect.alert.tip"), Game1.smallFont);
        }

        /// <summary>Клик по плашке или значку; true — клик забрал мод.</summary>
        private bool TryClickAlert(int x, int y, bool playSound)
        {
            if (!AlertControlsVisible) return false;

            int open = _alertOpen;
            var clicked = new Point(x, y);
            int bellHit = AlertButtonAt(clicked);
            // Колокол другой карточки под открытой плашкой переключает плашку, а не теряет клик.
            if (HasOpenAlert && bellHit >= 0 && bellHit != open)
            {
                SetAlertPlate(bellHit);
                if (playSound) Game1.playSound("smallSelect");
                return true;
            }

            if (HasOpenAlert && AlertPlateRect(open).Contains(x, y))
            {
                // Стрелки меняют порог, строка ниже включает и выключает.
                if (AlertPrevRect(open).Contains(x, y))
                {
                    StepAlertMinutes(open, -1, playSound);
                    return true;
                }

                if (AlertNextRect(open).Contains(x, y))
                {
                    StepAlertMinutes(open, +1, playSound);
                    return true;
                }

                if (AlertStateRect(open).Contains(x, y))
                {
                    SetAlertsEnabled(open, _config.IsAlertMuted(_npcData[open].Name));
                    if (playSound) Game1.playSound("smallSelect");
                    return true;
                }

                return true;
            }

            int hit = AlertButtonAt(new Point(x, y));
            SetAlertPlate(hit >= 0 && hit != open ? hit : -1);
            if (hit < 0) return false;

            if (playSound) Game1.playSound("smallSelect");
            return true;
        }

        /// <summary>Геймпад и клавиатура: та же плашка открывается одной кнопкой.</summary>
        private void ToggleAlertPlate(int index)
        {
            SetAlertPlate(_alertOpen == index ? -1 : index);
            Game1.playSound("smallSelect");
        }

        /// <summary>Сдвигает личный порог по кругу 30/60/90/120, не закрывая плашку.</summary>
        private void StepAlertMinutes(int index, int delta, bool playSound)
        {
            // Список карточек мог сузиться до перерисовки: чужой индекс не должен ронять ввод.
            if (!InspectFavoritesRules.IsCardIndex(index, _npcData.Count)) return;

            string npcName = _npcData[index].Name;
            int current = _config.AlertMinutesFor(npcName);
            int position = Math.Max(0, Array.IndexOf(ModConfig.AlertMinuteSteps,
                ModConfig.NearestAlertMinutes(current)));
            int next = ModConfig.AlertMinuteSteps[
                UiMath.WrapIndex(position, delta, ModConfig.AlertMinuteSteps.Length)];

            SetAlertMinutes(npcName, next);
            if (playSound) Game1.playSound("smallSelect");
        }

        /// <summary>Кнопки строки задают состояние прямо: выключенные уведомления живут в списке мута.</summary>
        private void SetAlertsEnabled(int index, bool enabled)
        {
            if (!InspectFavoritesRules.IsCardIndex(index, _npcData.Count)) return;

            string npcName = _npcData[index].Name;
            var muted = _config.DepartureAlertMutedNpcs ??= new List<string>();

            if (enabled)
            {
                if (!muted.Remove(npcName)) return;
            }
            else
            {
                if (muted.Contains(npcName)) return;
                muted.Add(npcName);
            }

            _saveConfig?.Invoke();
        }

        /// <summary>Личный порог; совпадение с общим снимает запись, чтобы конфиг не рос.</summary>
        private void SetAlertMinutes(string npcName, int minutes)
        {
            if (minutes == _config.DepartureAlertMinutes)
            {
                _config.NpcAlertMinutes?.Remove(npcName);
            }
            else
            {
                _config.NpcAlertMinutes ??= new Dictionary<string, int>();
                _config.NpcAlertMinutes[npcName] = minutes;
            }

            _saveConfig?.Invoke();
        }

        /// <summary>Колокол уведомлений: тёмный силуэт; выключенный — приглушён и перечёркнут.</summary>
        private static void DrawAlertIcon(SpriteBatch b, Rectangle area, bool muted)
        {
            Color body = muted ? UiColors.Ink * 0.6f : UiColors.Ink;
            int width = BellPixels[0].Length;
            int height = BellPixels.Length;
            int left = area.Center.X - width / 2;
            int top = area.Center.Y - height / 2;

            for (int y = 0; y < height; y++)
            {
                // Соседние одинаковые пиксели строки идут одним прямоугольником.
                for (int x = 0; x < width;)
                {
                    char pixel = BellPixels[y][x];
                    int start = x;
                    while (x < width && BellPixels[y][x] == pixel) x++;
                    if (pixel == '.') continue;

                    b.Draw(Game1.staminaRect,
                        new Rectangle(left + start, top + y, x - start, 1), body);
                }
            }

            if (!muted) return;

            // Один пиксель по диагонали: выключенные уведомления видны сразу.
            for (int i = 0; i < height - 2; i++)
            {
                int x = left + 3 + (width - 7) * i / Math.Max(1, height - 3);
                b.Draw(Game1.staminaRect, new Rectangle(x, top + 1 + i, 1, 1), UiColors.Ink);
            }
        }
    }
}
