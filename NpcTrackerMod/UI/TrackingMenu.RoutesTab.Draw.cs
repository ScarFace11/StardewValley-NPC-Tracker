using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Маршруты»: отрисовка режимов, карточки шага и таймлайна.</summary>
    public partial class TrackingMenu
    {
        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawRoutesTab(SpriteBatch b)
        {
            if (_mainStep == null) return;

            // Список NPC мог измениться после смены локации или выбора на вкладке NPC.
            if (_state.RouteStepMode) SyncStepNpcDropdown();

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            // Заголовка первой группы нет: строки сами подписаны «Локации» и «Маршрут».
            DrawModeRow(b, T("main.locations"), _routesLocationsCurrent.Bounds.Y,
                _routesLocationsCurrent, T("main.locations.current.tip"),
                _routesLocationsAll, T("main.locations.all.tip"));
            DrawModeRow(b, T("main.route"), _routesRouteDay.Bounds.Y,
                _routesRouteDay, T("main.route.day.tip"),
                _routesRouteAll, T("main.route.all.tip"));

            // Фильтр времени — одна строка: подпись слева, жёлоб и значение справа.
            DrawTimeFilter(b);

            // Заголовка группы нет: флажок сам называет раздел, дубль текста только загромождал верх.
            _mainStep.Draw(b);

            if (StepArrowsVisible())
            {
                _mainStepArrows.Draw(b);
                if (_mainStepArrows.ContainsPoint(mouse.X, mouse.Y))
                    _hoverText = T("main.stepArrows.tip");
            }

            if (_mainStep.ContainsPoint(mouse.X, mouse.Y))
                _hoverText = T("main.stepMode.tip");

            // Подписи стоят одной колонкой слева, поля занимают остаток строки целиком.
            if (StepNpcPickVisible())
                DrawStepFieldLabel(b, "NPC", Frame.Left, StepLabelW, StepNpcRowY);
            if (StepNpcDropdownVisible())
                DrawStepFieldLabel(b, T("main.stepVariant"), Frame.Left, StepLabelW, StepVarRowY);

            int navY = MainStepNavY();

            // Пошаговый режим: карточка шага или подсказка, что мешает.
            if (_state.RouteStepMode)
            {
                DrawStepCard(b);

                if (StepNavVisible())
                {
                    DrawArrow(b, StepPrevBtn(navY), left: true);
                    DrawArrow(b, StepNextBtn(navY), left: false);

                    // Место шага стоит в одной строке со счётчиком: карточка не растёт, но шаг опознан без наведения.
                    string place = StepCurrentPlace();
                    string stepLabel = place == null
                        ? T("main.stepOf", new
                        {
                            index = _state.RouteStepIndex + 1,
                            total = _state.RouteStepTotal,
                            time  = DisplayText.Time(_state.RouteStepTime)
                        })
                        : T("main.stepOfPlace", new
                        {
                            index = _state.RouteStepIndex + 1,
                            total = _state.RouteStepTotal,
                            time  = DisplayText.Time(_state.RouteStepTime),
                            place
                        });
                    // Подпись стоит по центру между стрелками.
                    UiText.Draw(b, Game1.smallFont, stepLabel, StepLabelRect(navY),
                        UiColors.Ink, UiTextAlign.Center, 1f, true, 0.87f,
                        full => _hoverText = full);

                    DrawTimeline(b, navY);
                    DrawStepTimes(b, navY);

                    // Подсказка называет действие именно того элемента, на котором курсор.
                    if (StepPrevBtn(navY).Contains(mouse.X, mouse.Y))
                        _hoverText = T("main.stepPrev.tip");
                    else if (StepNextBtn(navY).Contains(mouse.X, mouse.Y))
                        _hoverText = T("main.stepNext.tip");
                    else if (TimelineHitRect(navY).Contains(mouse.X, mouse.Y))
                        _hoverText = StepSegmentTip(navY, mouse.X) ?? T("main.stepHint");
                }
                else
                {
                    string hint = !_state.SwitchTargetNPC
                        ? T("main.stepNoNpc")
                        : StepsHiddenByFilter() ? T("main.stepFiltered") : T("main.stepNoData");
                    DrawCentered(b, hint, Game1.smallFont, navY, new Color(120, 110, 90));
                }
            }

            // Открытый список рисуется последним: иначе поле соседней строки закрашивает его.
            if (_stepNpcDropdownOpen)
            {
                DrawStepNpcPick(b);
                DrawStepNpcDropdown(b);
            }
            else
            {
                DrawStepNpcDropdown(b);
                DrawStepNpcPick(b);
            }
        }

        /// <summary>Подпись строки и две кнопки режима: выбранная светлее, подсказка объясняет эффект.</summary>
        private void DrawModeRow(SpriteBatch b, string label, int y,
            ClickableStateButton first, string firstTip,
            ClickableStateButton second, string secondTip)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            // Подписи подсказка не нужна: она не обрезается, а эффект объясняют кнопки.
            UiText.Draw(b, Game1.smallFont, label,
                new Rectangle(Frame.Left, y, RoutesModeLabelW, RoutesModeBtnH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f, null);

            first.Draw(b, first.ContainsPoint(mouse.X, mouse.Y));
            second.Draw(b, second.ContainsPoint(mouse.X, mouse.Y));

            if (first.ContainsPoint(mouse.X, mouse.Y))  _hoverText = firstTip;
            if (second.ContainsPoint(mouse.X, mouse.Y)) _hoverText = secondTip;
        }

        /// <summary>Подпись перед полем шагов: «NPC» или «Вариант».</summary>
        private void DrawStepFieldLabel(SpriteBatch b, string text, int x, int width, int y)
        {
            UiText.Draw(b, Game1.smallFont, text,
                new Rectangle(x, y, Math.Max(1, width - 8), StepFieldH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f, null);
        }

        /// <summary>Карточка шага: ванильная деревянная плашка под стрелки, счётчик и полосу.</summary>
        private void DrawStepCard(SpriteBatch b)
        {
            UiTheme.DrawRowBox(b, StepCardRect(), Color.White);
        }

        /// <summary>Полоса шагов: сегмент на шаг, текущий золотой, пройденные деревянные.</summary>
        private void DrawTimeline(SpriteBatch b, int navY)
        {
            var bar = TimelineRect(navY);
            int total = _state.RouteStepTotal;
            if (total <= 0) return;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            bool hov = TimelineHitRect(navY).Contains(mouse);
            int segW = StepSegmentWidth(bar, total);

            // Много шагов: сегменты стали бы тоньше 6 px, поэтому полоса остаётся одной шкалой.
            if (segW < 6)
            {
                UiTheme.DrawRowFill(b, bar,
                    hov ? new Color(210, 196, 164) : new Color(196, 178, 140));
                int thumbW = Math.Max(segW, Math.Min(14, bar.Width));
                int thumbX = MathHelper.Clamp(
                    TimelineStepX(_state.RouteStepIndex, bar) - thumbW / 2,
                    bar.X, Math.Max(bar.X, bar.Right - thumbW));
                UiTheme.DrawRowFill(b, new Rectangle(thumbX, bar.Y, thumbW, bar.Height),
                    UiColors.Gold);
                return;
            }

            // Пройденное — приглушённое, будущее — светлое, текущий шаг золотой и на 4 px выше.
            int hoverIndex = hov ? StepSegmentAt(mouse.X, bar, total) : -1;
            Color future = new Color(206, 190, 158);
            Color hovered = new Color(236, 222, 192);
            for (int i = 0; i < total; i++)
            {
                var seg = StepSegmentRect(bar, total, i);
                if (i == _state.RouteStepIndex)
                {
                    var current = new Rectangle(seg.X, seg.Y - 2, seg.Width, seg.Height + 4);
                    UiTheme.DrawRowFill(b, current, UiColors.Gold);
                    continue;
                }

                Color fill = i < _state.RouteStepIndex ? UiColors.Muted : future;
                if (i == hoverIndex) fill = hovered;
                UiTheme.DrawRowFill(b, seg, fill);
            }
        }

        /// <summary>Время первого и последнего шага под шкалой: виден отрезок дня, который она покрывает.</summary>
        private void DrawStepTimes(SpriteBatch b, int navY)
        {
            string npcName = _state.StepNpc;
            if (string.IsNullOrEmpty(npcName)) return;

            bool useVariant = RouteStepInfo.UseVariant(_registry.Store, _state, npcName);
            var keys = RouteStepInfo.GetKeys(_registry.Store, _state, npcName, useVariant);
            if (keys.Count < 2) return;

            int first = keys[0], last = keys[keys.Count - 1];

            var rect = StepTimesRect(navY);
            UiText.Draw(b, Game1.smallFont, DisplayText.Time(first), rect,
                UiColors.Muted, UiTextAlign.Left, 1f, true, 0.87f, null);
            UiText.Draw(b, Game1.smallFont, DisplayText.Time(last), rect,
                UiColors.Muted, UiTextAlign.Right, 1f, true, 0.87f, null);
        }
    }
}
