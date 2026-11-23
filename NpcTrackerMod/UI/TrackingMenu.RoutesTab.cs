using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Маршруты»: локации, дневной/общий маршрут, фильтр времени и пошаговый просмотр.</summary>
    public partial class TrackingMenu
    {
        // ── Ритм групп и бюджет высоты ────────────────────────────────────────────────

        // Заголовок группы — строка dialogueFont: от неё считаются оба просвета.
        private int RoutesHeaderH => Math.Max(40, UiMetrics.DialogueLineH);
        private int RoutesGroupOffsetPref => Math.Max(24, RoutesHeaderH + UiMetrics.Gap);
        private int RoutesGroupOffsetMin => Math.Max(16, RoutesStepGap * 2);

        // Жёлоб слайдера ровно по высоте ползунка: серой полосы над и под ним нет.
        private int RoutesSliderH => UiTheme.SliderTrackH;
        private int TimeFilterLabelH => Math.Max(20, UiMetrics.SmallLineH);

        // Просветы блока шагов: флажки, ряд полей «NPC» и «Вариант», ряд стрелок и шкала.
        private int RoutesStepGap => Math.Max(8, UiMetrics.Gap + 2);
        private int RoutesModeBtnH => MainRowH - 4;
        private int RoutesLineGap => Math.Max(6, UiMetrics.Gap / 2);

        private int StepCardPad => Math.Max(8, UiMetrics.Gap);
        private int StepBarH => Math.Max(10, RoutesLineGap + 4);
        private int StepCardH => StepCardPad * 2 + StepNavH + RoutesLineGap + StepBarH;
        private int StepFieldH => UiMetrics.ControlH;

        private int RoutesStepBlockH => MainRowH + RoutesStepGap + StepCardH
            + RoutesStepGap + StepFieldH + RoutesStepGap + StepFieldH;

        // Всё, что занимает панель, кроме двух отступов групп: две пары кнопок, жёлоб и шаги.
        // Первая пара занимает MainRowH вместе с шагом до второй, вторая — высоту кнопок.
        private int RoutesFixedH => MainRowH + UiMetrics.Gap + RoutesModeBtnH
            + TimeFilterLabelH + RoutesLineGap + RoutesSliderH + RoutesStepBlockH;

        // Прежний ритм, пока остаток высоты его вмещает; иначе два отступа делят остаток.
        private int RoutesGroupOffset => UiMath.GroupOffset(
            Frame.Height - RoutesFixedH,
            RoutesGroupOffsetPref, RoutesGroupOffsetMin);

        // Крайний масштаб: панель растёт, чтобы даже минимальный отступ групп остался внутри.
        private int RoutesRequiredHeight => MainContentOffset + RoutesFixedH
            + RoutesGroupOffsetMin * 2 + PAD;

        // ── Позиции навигатора шагов ──────────────────────────────────────────────────
        private int StepNavH => Math.Max(26, UiMetrics.SmallH + 6);
        // Стрелки обжимают подпись с двух сторон: назад — слева, вперёд — справа.
        private int StepCardX => MainLeft;
        private int StepCardW => Math.Max(1, MainRight - MainLeft);
        private int StepCardY => _mainStep == null
            ? MainContentTop
            : _mainStep.Bounds.Bottom + RoutesStepGap;

        private Rectangle StepCardRect() =>
            new Rectangle(StepCardX, StepCardY, StepCardW, StepCardH);

        private Rectangle StepPrevBtn(int navY) =>
            new Rectangle(StepCardX + StepCardPad, navY, StepNavH, StepNavH);
        private Rectangle StepNextBtn(int navY) =>
            new Rectangle(StepCardX + StepCardW - StepCardPad - StepNavH, navY,
                StepNavH, StepNavH);
        private Rectangle StepLabelRect(int navY)
        {
            int x = StepPrevBtn(navY).Right + 12;
            int right = StepNextBtn(navY).X - 12;
            return new Rectangle(x, navY, Math.Max(1, right - x), StepNavH);
        }

        // Таймлайн шагов: нативный слайдер, как у фильтра времени.
        private Rectangle TimelineRect(int navY) =>
            new Rectangle(StepCardX + StepCardPad, navY + StepNavH + RoutesLineGap,
                Math.Max(1, StepCardW - StepCardPad * 2), StepBarH);

        private int StepSegmentGap => Math.Max(3, RoutesLineGap / 2);

        /// <summary>Ширина одного сегмента полосы шагов.</summary>
        private int StepSegmentWidth(Rectangle bar, int total) =>
            (bar.Width - StepSegmentGap * (total - 1)) / total;

        /// <summary>Прямоугольник сегмента: та же геометрия, что и при отрисовке.</summary>
        private Rectangle StepSegmentRect(Rectangle bar, int total, int index) =>
            new Rectangle(bar.X + index * (StepSegmentWidth(bar, total) + StepSegmentGap),
                bar.Y, StepSegmentWidth(bar, total), bar.Height);

        // Клик ловится по сегменту, а на промежутке между ними — по ближайшему сегменту.
        private int StepSegmentAt(int x, Rectangle bar, int total)
        {
            int best = 0;
            int bestDist = int.MaxValue;
            for (int i = 0; i < total; i++)
            {
                var seg = StepSegmentRect(bar, total, i);
                int dist = Math.Abs(x - (seg.X + seg.Width / 2));
                if (dist >= bestDist) continue;
                bestDist = dist;
                best = i;
            }

            return best;
        }

        // Полоса низкая, поэтому клики и фокус берут зону на 8 px выше и ниже, но не выше ряда стрелок и не ниже карточки.
        private Rectangle TimelineHitRect(int navY)
        {
            var bar = TimelineRect(navY);
            int pad = Math.Max(8, RoutesLineGap + 2);
            int top = Math.Max(navY + StepNavH, bar.Y - pad);
            int bottom = Math.Min(StepCardRect().Bottom, bar.Bottom + pad);
            return new Rectangle(bar.X, top, bar.Width, Math.Max(bar.Height, bottom - top));
        }

        // ── Построение элементов ─────────────────────────────────────────────────────

        // Переключатели режимов живут парой кнопок: подпись строки и два варианта.

        // Слева подпись строки, справа две кнопки: оба варианта видны сразу.
        private int RoutesModeLabelW => (int)Math.Ceiling(Math.Max(
            UiMeasure.Width(Game1.smallFont, T("main.locations")),
            UiMeasure.Width(Game1.smallFont, T("main.route"))));

        private int RoutesModePairX => MainLeft + RoutesModeLabelW + 18;

        private Rectangle RoutesModeBtnRect(int y, bool second)
        {
            int pairW = Math.Max(160, MainRight - RoutesModePairX);
            int w = Math.Max(70, (pairW - UiMetrics.Gap) / 2);
            return new Rectangle(second ? RoutesModePairX + pairW - w : RoutesModePairX,
                y, w, RoutesModeBtnH);
        }

        // Флажок занимает ширину подписи: рядом с ним помещается второй.
        private int StepModeW => Math.Min(Frame.Width,
            (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont, T("main.stepMode"))) + 56);

        /// <summary>Две пары кнопок режимов и флажки шагов.</summary>
        private void BuildRoutesControls()
        {
            int y = MainContentTop;

            // Каждая пара — две кнопки: нажатие выбирает вариант, а не листает одно состояние.
            _routesLocationsCurrent = new ClickableStateButton(
                RoutesModeBtnRect(y, false), () => T("main.locations.current"),
                () => !_state.SwitchTargetLocations, () => SetLocationsMode(false));
            _routesLocationsAll = new ClickableStateButton(
                RoutesModeBtnRect(y, true), () => T("main.locations.all"),
                () => _state.SwitchTargetLocations, () => SetLocationsMode(true));

            y += MainRowH + UiMetrics.Gap;

            _routesRouteDay = new ClickableStateButton(
                RoutesModeBtnRect(y, false), () => T("main.route.day"),
                () => !_state.SwitchGlobalNpcPath, () => SetRouteMode(false));
            _routesRouteAll = new ClickableStateButton(
                RoutesModeBtnRect(y, true), () => T("main.route.file"),
                () => _state.SwitchGlobalNpcPath, () => SetRouteMode(true));

            y = TimeSliderTrackRect().Bottom + RoutesGroupOffset;

            // Включение шагов из режима «Все варианты» возвращает дневной маршрут.
            _mainStep = new ClickableCheckbox(new Rectangle(MainLeft, y, StepModeW, MainRowH),
                T("main.stepMode"),
                () => _state.RouteStepMode,
                v =>
                {
                    if (v && _state.SwitchGlobalNpcPath)
                        _state.SwitchGlobalNpcPath = false;

                    if (!v) CloseStepNpcDropdown();

                    _state.RouteStepMode        = v;
                    _state.RouteStepIndex       = 0;
                    // Включённые шаги сразу показывают отрезок, который идёт сейчас.
                    _state.RouteStepSnapToTime  = v;
                    _state.RouteStepScheduleKey = null;
                    _state.SelectedVariantKey   = null;
                    _state.SwitchBuildVariant   = false;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                    // Флажок стрелок появляется вместе с режимом: фокус и клики пересобираются.
                    RebuildInteractive();
                });

            _mainStepArrows = new ClickableCheckbox(StepArrowsRect(y),
                T("main.stepArrows"),
                () => _state.ShowStepArrows,
                v =>
                {
                    _state.ShowStepArrows = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });

            SyncStepNpcDropdown();
        }

        /// <summary>«Текущая»/«Все»: вторая кнопка пары снимает первую, повтор не пересобирает тайлы.</summary>
        private void SetLocationsMode(bool all)
        {
            if (_state.SwitchTargetLocations == all) return;

            _state.SwitchTargetLocations = all;
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
            _state.CurrentNpcList.Clear();
        }

        /// <summary>«День»/«Все варианты»: включение вариантов выключает пошаговый просмотр.</summary>
        private void SetRouteMode(bool all)
        {
            if (_state.SwitchGlobalNpcPath == all) return;

            _state.SwitchGlobalNpcPath = all;
            if (all)
            {
                // Пошаговый просмотр работает только с дневным маршрутом.
                CloseStepNpcDropdown();
                _state.RouteStepMode        = false;
                _state.RouteStepIndex       = 0;
                _state.RouteStepScheduleKey = null;
                _state.SwitchBuildVariant   = false;
            }

            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Флажок стрелок стоит справа от шагов: своей ширины хватает на всю подпись.</summary>
        private Rectangle StepArrowsRect(int rowY)
        {
            int w = (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont, T("main.stepArrows"))) + 56;
            w = Math.Min(w, Math.Max(0, MainRight - (MainLeft + StepModeW)));

            return new Rectangle(Math.Max(MainLeft + StepModeW, MainRight - w), rowY,
                w, MainRowH);
        }

        // Флажок стрелок имеет смысл только при включённом пошаговом просмотре.
        private bool StepArrowsVisible() =>
            _state.RouteStepMode
            && _mainStepArrows != null && _mainStepArrows.Bounds.Width >= 80;

        /// <summary>Y навигатора шагов: верхняя строка карточки шага.</summary>
        private int MainStepNavY() => StepCardY + StepCardPad;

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
                DrawStepFieldLabel(b, "NPC", MainLeft, StepLabelW, StepNpcRowY);
            if (StepNpcDropdownVisible())
                DrawStepFieldLabel(b, T("main.stepVariant"), MainLeft, StepLabelW, StepVarRowY);

            int navY = MainStepNavY();

            // Пошаговый режим: карточка шага или подсказка, что мешает.
            if (_state.RouteStepMode)
            {
                DrawStepCard(b);

                if (StepNavVisible())
                {
                    DrawArrow(b, StepPrevBtn(navY), left: true);
                    DrawArrow(b, StepNextBtn(navY), left: false);

                    string stepLabel = T("main.stepOf", new
                    {
                        index = _state.RouteStepIndex + 1,
                        total = _state.RouteStepTotal,
                        time  = DisplayText.Time(_state.RouteStepTime)
                    });
                    // Подпись стоит по центру между стрелками.
                    UiText.Draw(b, Game1.smallFont, stepLabel, StepLabelRect(navY),
                        UiColors.Ink, UiTextAlign.Center, 1f, true, 0.87f,
                        full => _hoverText = full);

                    DrawTimeline(b, navY);

                    // Подсказка называет действие именно того элемента, на котором курсор.
                    if (StepPrevBtn(navY).Contains(mouse.X, mouse.Y))
                        _hoverText = T("main.stepPrev.tip");
                    else if (StepNextBtn(navY).Contains(mouse.X, mouse.Y))
                        _hoverText = T("main.stepNext.tip");
                    else if (TimelineHitRect(navY).Contains(mouse.X, mouse.Y))
                        _hoverText = T("main.stepHint");
                }
                else
                {
                    string hint = !_state.SwitchTargetNPC
                        ? T("main.stepNoNpc")
                        : T("main.stepNoData");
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
                new Rectangle(MainLeft, y, RoutesModeLabelW, RoutesModeBtnH),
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

        // ── Обработка кликов ──────────────────────────────────────────────────────────

        private void ClickRoutes(int x, int y, bool playSound)
        {
            if (_mainStep == null) return;

            // Поле варианта идёт первым: раскрытый список NPC лежит поверх него и иначе съедал бы клик.
            if (_stepNpcPickOpen && StepNpcDropdownVisible()
                && StepNpcDropdownRect().Contains(x, y))
            {
                CloseStepNpcPick();
                RebuildInteractive();
            }

            // Открытые списки шагов перехватывают клики, как фильтр модов на вкладке NPC.
            if (ClickStepNpcPick(x, y))
            {
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (ClickStepNpcDropdown(x, y))
            {
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // Четыре кнопки режимов: каждая выставляет своё значение, а не листает пару.
            if (_routesLocationsCurrent.ContainsPoint(x, y))
            {
                _routesLocationsCurrent.Activate();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_routesLocationsAll.ContainsPoint(x, y))
            {
                _routesLocationsAll.Activate();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_routesRouteDay.ContainsPoint(x, y))
            {
                _routesRouteDay.Activate();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_routesRouteAll.ContainsPoint(x, y))
            {
                _routesRouteAll.Activate();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_mainStep.ContainsPoint(x, y))
            {
                _mainStep.Toggle();
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
            if (StepArrowsVisible() && _mainStepArrows.ContainsPoint(x, y))
            {
                _mainStepArrows.Toggle();
                if (playSound) Game1.playSound("drumkit6");
                return;
            }

            // Слайдер времени: клик по треку сразу ставит значение.
            if (TimeSliderHitRect().Contains(x, y))
            {
                _draggingSlider = true;
                ApplyTimeSliderX(x);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // Навигатор шагов — обрабатываем только когда данные загружены.
            if (StepNavVisible())
            {
                int navY = MainStepNavY();
                if (StepPrevBtn(navY).Contains(x, y))
                {
                    ChangeStep(-1);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
                if (StepNextBtn(navY).Contains(x, y))
                {
                    ChangeStep(+1);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
                if (TimelineHitRect(navY).Contains(x, y))
                {
                    _draggingTimeline = true;
                    ChangeStepFromX(x, navY);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
            }
        }

        /// <summary>Геймпад: элементы вкладки «Маршруты» в порядке обхода.</summary>
        private void AddRoutesInteractive()
        {
            if (_mainStep == null) return;

            _interactive.Add((_routesLocationsCurrent.Bounds, () => _routesLocationsCurrent.Activate(),
                T("main.locations.current.tip")));
            _interactive.Add((_routesLocationsAll.Bounds, () => _routesLocationsAll.Activate(),
                T("main.locations.all.tip")));
            _interactive.Add((_routesRouteDay.Bounds, () => _routesRouteDay.Activate(),
                T("main.route.day.tip")));
            _interactive.Add((_routesRouteAll.Bounds, () => _routesRouteAll.Activate(),
                T("main.route.all.tip")));
            _interactive.Add((_mainStep.Bounds, () => _mainStep.Toggle(),
                T("main.stepMode.tip")));
            if (StepArrowsVisible())
                _interactive.Add((_mainStepArrows.Bounds, () => _mainStepArrows.Toggle(),
                    T("main.stepArrows.tip")));
            _interactive.Add((TimeSliderHitRect(), () => CycleTimeFilter(),
                T("settings.timeFilter.tip")));

            if (StepNavVisible())
            {
                int navY = MainStepNavY();
                _interactive.Add((StepPrevBtn(navY), () => ChangeStep(-1),
                    T("main.stepPrev.tip")));
                _interactive.Add((StepNextBtn(navY), () => ChangeStep(+1),
                    T("main.stepNext.tip")));
                _interactive.Add((TimelineHitRect(navY), () => ChangeStepToNext(),
                    T("main.stepTimeline.tip")));
            }

            AddStepNpcPickInteractive();
            AddStepNpcDropdownInteractive();
        }

        // ── Фильтр времени ────────────────────────────────────────────────────────────

        private int TimeFilterLineY(Rectangle track) =>
            track.Y - RoutesLineGap - TimeFilterLabelH;

        private Rectangle TimeSliderTrackRect() =>
            new Rectangle(MainLeft,
                (_routesRouteDay?.Bounds.Bottom ?? MainContentTop) + RoutesGroupOffset
                    + TimeFilterLabelH + RoutesLineGap,
                Math.Max(140, MainRight - MainLeft), RoutesSliderH);

        private Rectangle TimeSliderHitRect()
        {
            var track = TimeSliderTrackRect();
            return new Rectangle(track.X - 4, track.Y - 6, track.Width + 8,
                track.Height + 12);
        }

        private int TimeSliderThumbX()
        {
            var track = TimeSliderTrackRect();
            return UiMath.SliderThumbX(track.X, track.Width, _timeFilterIndex, TimeSteps.Length - 1);
        }

        /// <summary>Рисует фильтр времени: жёлоб слайдера и значение справа; подпись даёт заголовок группы.</summary>
        private void DrawTimeFilter(SpriteBatch b)
        {
            var track = TimeSliderTrackRect();
            bool hover = _draggingSlider || TimeSliderHitRect()
                .Contains(Game1.getMouseX(), Game1.getMouseY());

            // Подпись и значение идут своей строкой над жёлобом, чтобы жёлоб занял всю ширину.
            int lineY = TimeFilterLineY(track);
            UiText.Draw(b, Game1.smallFont, T("main.group.timeFilter"),
                new Rectangle(MainLeft, lineY, Math.Max(1, track.Width / 2), TimeFilterLabelH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f, null);

            UiTheme.DrawSlider(b, track, TimeSliderThumbX(), hover);

            string value = _state.TimeFilter < 0
                ? T("settings.timeFilter.all")
                : T("settings.timeFilter.until", new
                {
                    time = DisplayText.Time(_state.TimeFilter)
                });
            var valueSz = Game1.smallFont.MeasureString(value);
            b.DrawString(Game1.smallFont, value,
                new Vector2(MainRight - valueSz.X,
                    lineY + (TimeFilterLabelH - valueSz.Y) / 2f),
                UiColors.Time, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

            if (hover) _hoverText = T("settings.timeFilter.tip");
        }

        /// <summary>Ставит фильтр по позиции мыши на треке.</summary>
        private void ApplyTimeSliderX(int mouseX)
        {
            var track  = TimeSliderTrackRect();
            int newIdx = UiMath.SliderIndex(mouseX, track.X, track.Width, TimeSteps.Length - 1);
            if (newIdx == _timeFilterIndex) return;

            _timeFilterIndex        = newIdx;
            _state.TimeFilter       = TimeSteps[_timeFilterIndex];
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Геймпад: следующее значение фильтра по кругу.</summary>
        private void CycleTimeFilter()
        {
            int next = _timeFilterIndex + 1;
            _timeFilterIndex        = next >= TimeSteps.Length ? 0 : next;
            _state.TimeFilter       = TimeSteps[_timeFilterIndex];
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        // ── Утилиты ───────────────────────────────────────────────────────────────────

        /// <summary>Видимость навигатора шагов: режим включён, NPC выбран, есть шаги.</summary>
        private bool StepNavVisible() =>
            _state.RouteStepMode
            && _state.SwitchTargetNPC
            && !_state.SwitchGlobalNpcPath
            && _state.RouteStepTotal > 0;

        /// <summary>X бегунка таймлайна для шага.</summary>
        private int TimelineStepX(int stepIndex, Rectangle track) =>
            UiMath.TimelineX(track.X, track.Width, stepIndex, _state.RouteStepTotal);

        /// <summary>Переключает шаг маршрута и инициирует перерисовку тайлов.</summary>
        private void ChangeStep(int delta)
        {
            if (_state.RouteStepTotal <= 0) return;
            _state.RouteStepIndex = MathHelper.Clamp(
                _state.RouteStepIndex + delta, 0, _state.RouteStepTotal - 1);
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Переход к конкретному шагу (клик по таймлайну, геймпад).</summary>
        private void ChangeStepTo(int index)
        {
            if (_state.RouteStepTotal <= 0) return;
            _state.RouteStepIndex = MathHelper.Clamp(
                index, 0, _state.RouteStepTotal - 1);
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Геймпад на таймлайне: следующий шаг.</summary>
        private void ChangeStepToNext() => ChangeStep(+1);

        /// <summary>Переход к шагу по позиции мыши на таймлайне.</summary>
        private void ChangeStepFromX(int mouseX, int navY)
        {
            if (_state.RouteStepTotal <= 0) return;

            var track = TimelineRect(navY);
            int total = _state.RouteStepTotal;

            // Полоса-шкала (сегменты тоньше 6 px) считается пропорционально: центры не помещаются.
            ChangeStepTo(StepSegmentWidth(track, total) < 6
                ? UiMath.SliderIndex(mouseX, track.X, track.Width, total - 1)
                : StepSegmentAt(mouseX, track, total));
        }

        /// <summary>Применяет выбор варианта расписания. null = вернуться к активному дневному расписанию.</summary>
        private void SelectVariant(string key)
        {
            _state.SelectedVariantKey  = key;
            _state.RouteStepIndex      = 0;
            _state.RouteStepSnapToTime = true;

            if (key == null)
            {
                // Возврат к активному дневному расписанию — данные уже построены.
                _tiles.Clear();
                _state.SwitchGetNpcPath = true;
            }
            else
            {
                // Запрашиваем построение — обработается в ModEntry.OnUpdateTicked.
                _state.SwitchBuildVariant = true;
                _tiles.Clear();
                _state.SwitchGetNpcPath = true;
            }
        }

        // ── Выбор маршрута для пошагового просмотра ──────────────────────────────────

        // Поля шагов идут отдельными строками на всю ширину, подписи стоят в одной колонке.
        private int StepLabelW => (int)Math.Ceiling(Math.Max(
            UiMeasure.Width(Game1.smallFont, "NPC"),
            UiMeasure.Width(Game1.smallFont, T("main.stepVariant")))) + 12;
        private int StepNpcRowY => StepCardY + StepCardH + RoutesStepGap;
        private int StepVarRowY => StepNpcRowY + StepFieldH + RoutesStepGap;
        private int StepFieldX => MainLeft + StepLabelW;
        private int StepFieldW => Math.Max(90, MainRight - StepFieldX);

        /// <summary>Поле выбора NPC для шагов: своя строка на всю ширину.</summary>
        private Rectangle StepNpcPickField() => _mainStep == null
            ? Rectangle.Empty
            : new Rectangle(StepFieldX, StepNpcRowY, StepFieldW, StepFieldH);

        /// <summary>Поле варианта расписания шагов: своя строка на всю ширину.</summary>
        private Rectangle StepNpcDropdownRect() => _mainStep == null
            ? Rectangle.Empty
            : new Rectangle(StepFieldX, StepVarRowY, StepFieldW, StepFieldH);

        // ── Выбор NPC для пошагового просмотра ───────────────────────────────────────

        private bool _stepNpcPickOpen;
        private int  _stepNpcPickScroll;
        private bool _stepNpcPickDragging;
        private readonly List<string> _stepNpcPickValues = new List<string>();
        private int _stepNpcPickVersion = -1;

        /// <summary>Список виден в пошаговом режиме, когда выбран хотя бы один NPC.</summary>
        private bool StepNpcPickVisible() =>
            _state.RouteStepMode
            && _state.SwitchTargetNPC
            && !_state.SwitchGlobalNpcPath
            && _mainStep != null
            && _state.SelectedNpcNames.Count > 0;

        /// <summary>Выбранные NPC по алфавиту: список пересобирается только при смене выбора.</summary>
        private List<string> StepNpcCandidates()
        {
            if (_stepNpcPickVersion != _state.SelectedNpcVersion)
            {
                _stepNpcPickVersion = _state.SelectedNpcVersion;
                _stepNpcPickValues.Clear();
                _stepNpcPickValues.AddRange(_state.SelectedNpcNames);
                _stepNpcPickValues.Sort(StringComparer.Ordinal);
                _stepNpcPickScroll = 0;
            }

            return _stepNpcPickValues;
        }

        private Rectangle StepNpcPickListRect() =>
            DropdownListRect(StepNpcPickField(), StepNpcCandidates().Count);

        private int StepNpcPickVisibleRows() =>
            DropdownVisibleRows(StepNpcPickListRect());

        private int StepNpcPickMaxScroll =>
            UiMath.ScrollMax(_stepNpcPickValues.Count, StepNpcPickVisibleRows());

        private void ScrollStepNpcPick(int delta)
        {
            _stepNpcPickScroll = UiMath.ClampScroll(_stepNpcPickScroll + delta,
                _stepNpcPickValues.Count, StepNpcPickVisibleRows());
        }

        private void ApplyStepNpcPickFromY(int y)
        {
            int max = StepNpcPickMaxScroll;
            if (max <= 0) return;

            var track = StepNpcDropdownScrollTrack(StepNpcPickListRect());
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height, _stepNpcPickValues.Count,
                StepNpcPickVisibleRows(), 20);
            _stepNpcPickScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height, thumbH, max);
        }

        /// <summary>Держит выбранного для шагов NPC в видимой части списка.</summary>
        private void EnsureStepNpcPickVisible()
        {
            StepNpcCandidates();

            int index = _stepNpcPickValues.IndexOf(_state.StepNpc);
            if (index < 0) return;

            int visible = StepNpcPickVisibleRows();
            if (index < _stepNpcPickScroll) _stepNpcPickScroll = index;
            else if (index >= _stepNpcPickScroll + visible)
                _stepNpcPickScroll = index - visible + 1;

            _stepNpcPickScroll = UiMath.ClampScroll(_stepNpcPickScroll,
                _stepNpcPickValues.Count, visible);
        }

        private void CloseStepNpcPick()
        {
            _stepNpcPickOpen = false;
            _stepNpcPickDragging = false;
        }

        /// <summary>Переключает шаги на другого выбранного NPC.</summary>
        private void SelectStepNpc(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            CloseStepNpcPick();
            if (npc == _state.StepNpc)
            {
                RebuildInteractive();
                return;
            }

            _state.StepNpcName = npc;
            _state.RouteStepIndex = 0;
            _state.RouteStepSnapToTime = true;
            _state.RouteStepScheduleKey = null;
            CloseStepNpcDropdown();
            SyncStepNpcDropdown();
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
            // Маршруты этого NPC могут быть ещё не построены: просим догрузить.
            _requestNpcRoutes?.Invoke();
            RebuildInteractive();
        }

        private void ToggleStepNpcPick()
        {
            if (!StepNpcPickVisible()) return;

            if (_stepNpcPickOpen)
            {
                CloseStepNpcPick();
            }
            else
            {
                CloseStepNpcDropdown();
                _stepNpcPickOpen = true;
                EnsureStepNpcPickVisible();
            }

            RebuildInteractive();
        }

        /// <summary>Клик по полю NPC и раскрытому списку. true — клик поглощён.</summary>
        private bool ClickStepNpcPick(int x, int y)
        {
            if (!StepNpcPickVisible()) return false;

            var field = StepNpcPickField();

            if (_stepNpcPickOpen)
            {
                var list = StepNpcPickListRect();

                if (StepNpcPickMaxScroll > 0
                    && StepNpcDropdownScrollHitRect(list).Contains(x, y))
                {
                    _stepNpcPickDragging = true;
                    ApplyStepNpcPickFromY(y);
                    return true;
                }

                if (list.Contains(x, y))
                {
                    int row = (y - list.Y - 4) / STEP_ROUTE_ROW_H;
                    if (row >= 0 && row < StepNpcPickVisibleRows())
                    {
                        int index = _stepNpcPickScroll + row;
                        if (index < _stepNpcPickValues.Count)
                            SelectStepNpc(_stepNpcPickValues[index]);
                    }
                    return true;
                }

                CloseStepNpcPick();
                RebuildInteractive();
                return true;
            }

            if (!field.Contains(x, y)) return false;

            ToggleStepNpcPick();
            return true;
        }

        /// <summary>Добавляет поле NPC и его строки в геймпад-навигацию.</summary>
        private void AddStepNpcPickInteractive()
        {
            if (!StepNpcPickVisible()) return;

            _interactive.Add((StepNpcPickField(), ToggleStepNpcPick,
                T("main.stepNpc.pick.tip")));
            if (!_stepNpcPickOpen) return;

            var list = StepNpcPickListRect();
            int rows = StepNpcPickVisibleRows();
            for (int row = 0; row < rows; row++)
            {
                int index = _stepNpcPickScroll + row;
                if (index >= _stepNpcPickValues.Count) break;

                string npc = _stepNpcPickValues[index];
                _interactive.Add((DropdownRowRect(list, row), () => SelectStepNpc(npc), npc));
            }
        }

        /// <summary>Список виден в пошаговом режиме при выбранном NPC.</summary>
        private bool StepNpcDropdownVisible() =>
            _state.RouteStepMode
            && _state.SwitchTargetNPC
            && !_state.SwitchGlobalNpcPath
            && _mainStep != null
            && _stepNpcDropdownValues.Count > 0;

        private int STEP_ROUTE_ROW_H => Math.Max(38, UiMetrics.SmallLineH + 8);
        private const int STEP_ROUTE_MAX_ROWS = 5;

        // Минимальная ширина раскрытого списка: в него должны влезать длинные названия вариантов.
        private const int DROPDOWN_MIN_WIDTH = 280;

        /// <summary>Раскрытый список любого поля шагов: на всю ширину контента, до пяти строк.</summary>
        private Rectangle DropdownListRect(Rectangle field, int count)
        {
            int above = Math.Max(0, field.Y - 2 - (BY + PAD + 4));
            int below = Math.Max(0, BY + BoxH - PAD - 4 - (field.Bottom + 2));
            int wantedRows = Math.Min(count, STEP_ROUTE_MAX_ROWS);
            int wantedHeight = wantedRows * STEP_ROUTE_ROW_H + 8;

            bool openUp = below < wantedHeight && above >= below;
            int room = openUp ? above : below;
            int rows = Math.Min(count,
                Math.Min(STEP_ROUTE_MAX_ROWS, Math.Max(1, room / STEP_ROUTE_ROW_H)));
            int height = Math.Min(wantedHeight, rows * STEP_ROUTE_ROW_H + 8);
            int y = openUp ? field.Y - 2 - height : field.Bottom + 2;

            // Список шире поля: названия сезонов и дней не должны обрезаться до «Ce...».
            int width = Math.Max(field.Width, Math.Min(MainRight - MainLeft,
                DROPDOWN_MIN_WIDTH));
            int x = Math.Min(field.X, MainRight - width);

            return new Rectangle(x, y, width, height);
        }

        private int DropdownVisibleRows(Rectangle list) =>
            Math.Max(1, (list.Height - 8) / STEP_ROUTE_ROW_H);

        /// <summary>Строка списка останавливается перед полосой прокрутки.</summary>
        private Rectangle DropdownRowRect(Rectangle list, int row) =>
            new Rectangle(list.X + 8, list.Y + 4 + row * STEP_ROUTE_ROW_H,
                Math.Max(1, list.Width - 8 - ScrollPane.Inset), STEP_ROUTE_ROW_H - 2);

        private Rectangle StepNpcDropdownListRect() =>
            DropdownListRect(StepNpcDropdownRect(), _stepNpcDropdownValues.Count);

        private int StepNpcDropdownVisibleRows() =>
            DropdownVisibleRows(StepNpcDropdownListRect());

        // Полоса списка той же ширины и вставки, что у остальных прокруток мода.
        private Rectangle StepNpcDropdownScrollTrack(Rectangle list) =>
            new Rectangle(list.Right - ScrollPane.Inset, list.Y + 4,
                ScrollPane.Width, Math.Max(1, list.Height - 8));

        private Rectangle StepNpcDropdownScrollHitRect(Rectangle list) =>
            new Rectangle(list.Right - ScrollPane.Inset - 2, list.Y + 2,
                ScrollPane.Width + 4, Math.Max(1, list.Height - 4));

        private void ApplyStepNpcScrollFromY(int y)
        {
            int max = StepNpcDropdownMaxScroll;
            if (max <= 0) return;

            var track = StepNpcDropdownScrollTrack(StepNpcDropdownListRect());
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height,
                _stepNpcDropdownValues.Count, StepNpcDropdownVisibleRows(), 20);
            _stepNpcDropdownScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                thumbH, max);
        }

        private int StepNpcDropdownMaxScroll =>
            UiMath.ScrollMax(_stepNpcDropdownValues.Count, StepNpcDropdownVisibleRows());

        private void ScrollStepNpcDropdown(int delta)
        {
            _stepNpcDropdownScroll = UiMath.ClampScroll(
                _stepNpcDropdownScroll + delta,
                _stepNpcDropdownValues.Count,
                StepNpcDropdownVisibleRows());
        }

        /// <summary>Держит выбранный маршрут в видимой части списка.</summary>
        private void EnsureStepNpcSelectionVisible()
        {
            int visible = StepNpcDropdownVisibleRows();
            if (_stepNpcDropdownSelected < _stepNpcDropdownScroll)
                _stepNpcDropdownScroll = _stepNpcDropdownSelected;
            else if (_stepNpcDropdownSelected >= _stepNpcDropdownScroll + visible)
                _stepNpcDropdownScroll = _stepNpcDropdownSelected - visible + 1;

            _stepNpcDropdownScroll = UiMath.ClampScroll(
                _stepNpcDropdownScroll,
                _stepNpcDropdownValues.Count,
                visible);
        }

        /// <summary>Закрывает список маршрутов без изменения выбора.</summary>
        private void CloseStepNpcDropdown()
        {
            _stepNpcDropdownOpen = false;
            _stepNpcDropdownScrollbarDragging = false;
        }

        /// <summary>Собирает список маршрутов только при смене NPC или набора вариантов.</summary>
        private void SyncStepNpcDropdown()
        {
            if (_mainStep == null) return;

            // Варианты относятся к тому NPC, чьи шаги показаны, а не к последнему выбранному.
            string npcName = _state.StepNpc;
            List<string> keys = null;
            if (!string.IsNullOrEmpty(npcName))
                _registry.NpcVariantKeys.TryGetValue(npcName, out keys);

            string activeKey = ActiveScheduleKey(npcName);

            // Ключи не пересобираются каждый кадр: списки и иконки обновляются только при смене источника.
            bool changed = !string.Equals(_stepNpcDropdownNpc, npcName)
                || !ReferenceEquals(_stepNpcDropdownSource, keys)
                || _stepNpcDropdownKeyCount != (keys?.Count ?? 0)
                || !string.Equals(_stepNpcDropdownActiveKey, activeKey)
                || _stepNpcDropdownSeason != Game1.seasonIndex;

            if (changed)
            {
                _stepNpcDropdownNpc = npcName;
                _stepNpcDropdownActiveKey = activeKey;
                _stepNpcDropdownSeason = Game1.seasonIndex;
                _stepNpcDropdownSource = keys;
                _stepNpcDropdownKeyCount = keys?.Count ?? 0;
                _stepNpcDropdownOpen = false;
                _stepNpcDropdownScroll = 0;

                var values = new List<string>();
                var full = new List<string>();
                var shortLabels = new List<string>();
                var icons = new List<VariantIcon[]>();

                // Активный маршрут показывается всегда: без вариантов список не должен исчезать.
                values.Add(null);
                full.Add(T("main.variant.active"));
                shortLabels.Add(T("main.variant.active"));
                icons.Add(ActiveVariantIcons(activeKey));

                if (keys != null)
                {
                    foreach (string key in keys)
                    {
                        if (string.IsNullOrEmpty(key)) continue;
                        values.Add(key);
                        full.Add(VariantDisplayName(key));
                        shortLabels.Add(VariantShortLabel(key));
                        icons.Add(VariantIconsForKey(key));
                    }
                }

                _stepNpcDropdownValues = values;
                _stepNpcDropdownFull = full;
                _stepNpcDropdownShort = shortLabels;
                _stepNpcDropdownIcons = icons;
            }

            if (_stepNpcDropdownValues.Count == 0)
            {
                _stepNpcDropdownSelected = 0;
                return;
            }

            int selected = _stepNpcDropdownValues.IndexOf(_state.SelectedVariantKey);
            if (selected < 0) selected = 0;
            if (selected != _stepNpcDropdownSelected)
            {
                _stepNpcDropdownSelected = selected;
                EnsureStepNpcSelectionVisible();
            }
        }

        /// <summary>Полное название варианта для подсказки.</summary>
        private string VariantDisplayName(string key) =>
            string.IsNullOrEmpty(key) ? T("main.variant.active") : key.Replace('_', ' ');

        /// <summary>Подсказка строки списка: активный маршрут объясняется отдельно.</summary>
        private string VariantTooltip(int index)
        {
            if (index < 0 || index >= _stepNpcDropdownFull.Count)
                return T("main.stepNpc.tip");

            if (index == 0)
            {
                string active = ActiveScheduleKey(_state.StepNpc);
                if (string.IsNullOrEmpty(active))
                    return T("main.variant.active.tipUnknown");

                return T("main.variant.active.tip", new
                {
                    route = active,
                    meaning = VariantMeaning(active)
                });
            }

            string full = _stepNpcDropdownFull[index];
            string meaning = VariantMeaning(full);
            return string.IsNullOrEmpty(meaning)
                ? full
                : T("main.variant.tip", new { route = full, meaning });
        }

        /// <summary>Человеческое объяснение ключа: 11_6 — день 11 и 6 сердец, spring_4 — весна и день 4.</summary>
        private string VariantMeaning(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;

            string lower = key.ToLowerInvariant();
            string[] parts = lower.Split(new[] { '_', ' ', '-', '.' },
                StringSplitOptions.RemoveEmptyEntries);
            var bits = new List<string>();

            bool wedding = parts.Any(p => p == "marriage" || p == "married"
                || p == "wedding" || p == "spouse");
            bool festival = parts.Any(p => p == "festival" || p == "fest"
                || p == "event" || p == "fair")
                || lower.Contains("festival") || lower.Contains("nightmarket")
                || lower.Contains("troutderby") || lower.Contains("squidfest");
            bool desert = lower.Contains("desert") || lower.Contains("deserfestival");

            if (wedding) bits.Add(T("main.variant.meaning.marriage"));
            if (festival) bits.Add(T(desert
                ? "main.variant.meaning.desertFestival"
                : "main.variant.meaning.festival"));

            if (!festival)
            {
                bool hasSeason = TryGetSeasonIndex(parts, out int seasonIndex);
                bool hasWeekday = parts.Any(IsDayOfWeekToken);
                var numbers = parts.Where(p => int.TryParse(p, out _))
                    .Select(int.Parse).ToList();

                int day = 0;
                int hearts = 0;
                if (numbers.Count >= 2)
                {
                    day = numbers[0];
                    hearts = numbers[1];
                }
                else if (numbers.Count == 1)
                {
                    if (hasWeekday) hearts = numbers[0];
                    else day = numbers[0];
                }

                if (hasSeason)
                    bits.Add(DisplayText.Season(
                        parts[Array.FindIndex(parts, IsSeasonToken)], _i18n));
                if (hasWeekday)
                {
                    string dayKey = parts.FirstOrDefault(IsDayOfWeekToken);
                    bits.Add(T("main.weekday." + WeekdayKey(dayKey)));
                }
                if (day > 0)
                    bits.Add(T("main.variant.meaning.day", new { day }));
                if (hearts > 0)
                    bits.Add(T("main.variant.meaning.hearts", new { hearts }));
            }

            if (lower.Contains("rain") || lower.Contains("storm"))
                bits.Add(T("main.variant.meaning.rain"));

            return bits.Count == 0 ? null : string.Join(", ", bits);
        }

        /// <summary>Короткая подпись: убирает длинный ID мода до последней точки.</summary>
        private string VariantShortLabel(string key)
        {
            if (string.IsNullOrEmpty(key)) return T("main.variant.active");

            string[] parts = key.Replace('_', ' ').Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                int dot = parts[i].LastIndexOf('.');
                if (dot >= 0 && dot + 1 < parts[i].Length)
                    parts[i] = parts[i].Substring(dot + 1);
            }

            return string.Join(" ", parts);
        }

        /// <summary>Выбирает маршрут из списка и закрывает его.</summary>
        private void SelectStepNpcIndex(int index)
        {
            if (index < 0 || index >= _stepNpcDropdownValues.Count) return;

            _stepNpcDropdownSelected = index;
            CloseStepNpcDropdown();
            SelectVariant(_stepNpcDropdownValues[index]);
            RebuildInteractive();
        }

        /// <summary>Открывает или закрывает список маршрутов из геймпада и мыши.</summary>
        private void ToggleStepNpcDropdown()
        {
            if (!StepNpcDropdownVisible()) return;

            if (_stepNpcDropdownOpen)
            {
                CloseStepNpcDropdown();
            }
            else
            {
                // Два списка одновременно не раскрываются: нижний перекрывал бы верхний.
                CloseStepNpcPick();
                _stepNpcDropdownOpen = true;
                EnsureStepNpcSelectionVisible();
            }

            RebuildInteractive();

            // После раскрытия фокус остаётся на поле: следующее нажатие идёт в строки.
            if (_stepNpcDropdownOpen)
            {
                var field = StepNpcDropdownRect();
                for (int i = 0; i < _interactive.Count; i++)
                {
                    if (_interactive[i].Rect != field) continue;
                    _snapIndex = i;
                    break;
                }
            }
        }

        /// <summary>Добавляет поле и видимые строки списка в геймпад-навигацию.</summary>
        private void AddStepNpcDropdownInteractive()
        {
            if (!StepNpcDropdownVisible()) return;

            _interactive.Add((StepNpcDropdownRect(), ToggleStepNpcDropdown,
                T("main.stepNpc.tip")));
            if (!_stepNpcDropdownOpen) return;

            var list = StepNpcDropdownListRect();
            int rows = StepNpcDropdownVisibleRows();
            for (int row = 0; row < rows; row++)
            {
                int index = _stepNpcDropdownScroll + row;
                if (index >= _stepNpcDropdownValues.Count) break;

                var rect = DropdownRowRect(list, row);
                int idx = index;
                _interactive.Add((rect, () => SelectStepNpcIndex(idx), VariantTooltip(idx)));
            }
        }

        /// <summary>Обрабатывает клик по полю и раскрытому списку. true — клик поглощён.</summary>
        private bool ClickStepNpcDropdown(int x, int y)
        {
            if (!StepNpcDropdownVisible()) return false;

            var field = StepNpcDropdownRect();

            if (_stepNpcDropdownOpen)
            {
                var list = StepNpcDropdownListRect();
                var track = StepNpcDropdownScrollHitRect(list);
                if (track.Contains(x, y))
                {
                    _stepNpcDropdownScrollbarDragging = true;
                    ApplyStepNpcScrollFromY(y);
                    return true;
                }

                if (list.Contains(x, y))
                {
                    int row = (y - list.Y - 4) / STEP_ROUTE_ROW_H;
                    if (row >= 0 && row < StepNpcDropdownVisibleRows())
                        SelectStepNpcIndex(_stepNpcDropdownScroll + row);
                    return true;
                }

                // Клик по полю или мимо списка просто закрывает его.
                CloseStepNpcDropdown();
                RebuildInteractive();
                return true;
            }

            if (!field.Contains(x, y)) return false;

            _stepNpcDropdownOpen = true;
            EnsureStepNpcSelectionVisible();
            RebuildInteractive();
            return true;
        }

        /// <summary>Рисует набор иконок варианта и сдвигает начало подписи вправо.</summary>
        private static void DrawVariantIcons(SpriteBatch b, VariantIcon[] icons,
            ref int textX, Rectangle area)
        {
            if (icons == null || icons.Length == 0) return;

            foreach (var icon in icons)
            {
                int iconW = (int)(icon.Source.Width * icon.Scale);
                int iconH = (int)(icon.Source.Height * icon.Scale);
                DrawVariantIcon(b, icon,
                    new Rectangle(textX, area.Y + (area.Height - iconH) / 2, iconW, iconH));
                textX += iconW + 4;
            }

            textX += 2;
        }

        /// <summary>Поле выбора маршрута: короткая подпись и игровые иконки варианта.</summary>
        private void DrawStepNpcField(SpriteBatch b, Rectangle bounds)
        {
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                bounds.X, bounds.Y, bounds.Width - 48, bounds.Height, Color.White, 4f, false);

            if (_stepNpcDropdownValues.Count == 0) return;

            int index = MathHelper.Clamp(_stepNpcDropdownSelected, 0,
                _stepNpcDropdownValues.Count - 1);
            string shortLabel = index >= 0 && index < _stepNpcDropdownShort.Count
                ? _stepNpcDropdownShort[index] : string.Empty;

            int textX = bounds.X + 8;
            if (index < _stepNpcDropdownIcons.Count)
                DrawVariantIcons(b, _stepNpcDropdownIcons[index], ref textX,
                    new Rectangle(bounds.X + 8, bounds.Y, bounds.Width - 56, bounds.Height));

            string shown = UiText.Fit(Game1.smallFont, shortLabel,
                Math.Max(20, bounds.Right - 52 - textX));
            b.DrawString(Game1.smallFont, shown,
                new Vector2(textX, bounds.Y + (bounds.Height - Game1.smallFont.MeasureString("A").Y) / 2f),
                Game1.textColor, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);

            b.Draw(Game1.mouseCursors,
                new Vector2(bounds.X + bounds.Width - 48, bounds.Y),
                OptionsDropDown.dropDownButtonSource, Color.White,
                0f, Vector2.Zero, 4f, SpriteEffects.None, 0.88f);
        }

        /// <summary>Поле без иконок: имя выбранного пункта и ванильная стрелка списка.</summary>
        private static void DrawPlainDropField(SpriteBatch b, Rectangle bounds, string text)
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

        /// <summary>Поле NPC для шагов и его раскрытый список выбранных NPC.</summary>
        private void DrawStepNpcPick(SpriteBatch b)
        {
            if (!StepNpcPickVisible()) return;

            StepNpcCandidates();

            var field = StepNpcPickField();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            DrawPlainDropField(b, field, _state.StepNpc ?? string.Empty);

            if (field.Contains(mouse)) _hoverText = T("main.stepNpc.pick.tip");

            if (!_stepNpcPickOpen) return;

            var list = StepNpcPickListRect();
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = StepNpcPickVisibleRows();
            _stepNpcPickScroll = UiMath.ClampScroll(_stepNpcPickScroll,
                _stepNpcPickValues.Count, rows);

            for (int row = 0; row < rows; row++)
            {
                int index = _stepNpcPickScroll + row;
                if (index >= _stepNpcPickValues.Count) break;

                var rect = DropdownRowRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;

                bool hover = rect.Contains(mouse);
                if (_stepNpcPickValues[index] == _state.StepNpc)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (hover)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                UiText.Draw(b, Game1.smallFont, _stepNpcPickValues[index], rect,
                    UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);
            }

            int maxScroll = StepNpcPickMaxScroll;
            if (maxScroll <= 0) return;

            var track = StepNpcDropdownScrollTrack(list);
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height, _stepNpcPickValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _stepNpcPickScroll, maxScroll);
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
        }

        /// <summary>Поле и раскрытый список маршрутов поверх остальных элементов вкладки.</summary>
        private void DrawStepNpcDropdown(SpriteBatch b)
        {
            if (!StepNpcDropdownVisible()) return;

            var field = StepNpcDropdownRect();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            DrawStepNpcField(b, field);

            if (!_stepNpcDropdownOpen)
            {
                if (field.Contains(mouse))
                {
                    int index = _stepNpcDropdownSelected;
                    _hoverText = VariantTooltip(index);
                }
                return;
            }

            var list = StepNpcDropdownListRect();
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = StepNpcDropdownVisibleRows();
            for (int row = 0; row < rows; row++)
            {
                int index = _stepNpcDropdownScroll + row;
                if (index >= _stepNpcDropdownValues.Count) break;

                var rect = DropdownRowRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;
                bool hover = rect.Contains(mouse);

                if (index == _stepNpcDropdownSelected)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (hover)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                int textX = rect.X + 8;
                if (index < _stepNpcDropdownIcons.Count)
                    DrawVariantIcons(b, _stepNpcDropdownIcons[index], ref textX,
                        new Rectangle(rect.X + 8, rect.Y, rect.Width - 12, rect.Height));

                string full = index < _stepNpcDropdownFull.Count
                    ? _stepNpcDropdownFull[index] : string.Empty;
                string shown = UiText.Fit(Game1.smallFont,
                    index < _stepNpcDropdownShort.Count ? _stepNpcDropdownShort[index] : full,
                    Math.Max(20, rect.Right - 8 - textX));

                b.DrawString(Game1.smallFont, shown,
                    new Vector2(textX, rect.Y + (rect.Height - Game1.smallFont.MeasureString("A").Y) / 2f),
                    UiColors.Ink, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);

                if (hover) _hoverText = VariantTooltip(index);
            }

            int maxScroll = StepNpcDropdownMaxScroll;
            if (maxScroll <= 0) return;

            var track = StepNpcDropdownScrollTrack(list);
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height,
                _stepNpcDropdownValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _stepNpcDropdownScroll, maxScroll);
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
        }

        // ── Иконки вариантов расписания ──────────────────────────────────────────────

        private readonly struct VariantIcon
        {
            public readonly Texture2D Texture;
            public readonly Rectangle Source;
            public readonly bool Cactus;
            public readonly float Scale;

            public VariantIcon(Texture2D texture, Rectangle source,
                float scale = 2f, bool cactus = false)
            {
                Texture = texture;
                Source = source;
                Scale = scale;
                Cactus = cactus;
            }
        }

        /// <summary>Все иконки, которые относятся к ключу: сезон, дата, сердце, погода и событие.</summary>
        private static VariantIcon[] VariantIconsForKey(string key)
        {
            var icons = new List<VariantIcon>(4);
            if (string.IsNullOrEmpty(key)) return icons.ToArray();

            string lower = key.ToLowerInvariant();
            string[] parts = lower.Split(new[] { '_', ' ', '-', '.' },
                StringSplitOptions.RemoveEmptyEntries);

            bool wedding = parts.Any(p => p == "marriage" || p == "married"
                || p == "wedding" || p == "spouse");
            bool festival = parts.Any(p => p == "festival" || p == "fest"
                || p == "event" || p == "fair")
                || lower.Contains("festival") || lower.Contains("nightmarket")
                || lower.Contains("troutderby") || lower.Contains("squidfest");
            bool desert = lower.Contains("desert") || lower.Contains("deserfestival");

            if (wedding)
                icons.Add(new VariantIcon(Game1.mouseCursors2, new Rectangle(112, 32, 16, 14)));

            if (festival)
            {
                icons.Add(desert
                    ? new VariantIcon(null, new Rectangle(0, 0, 12, 12), 2f, true)
                    : new VariantIcon(Game1.mouseCursors, new Rectangle(329, 421, 12, 8)));
            }

            if (!festival)
            {
                bool hasSeason = TryGetSeasonIndex(parts, out int seasonIndex);
                bool hasWeekday = parts.Any(IsDayOfWeekToken);
                var numbers = parts.Where(p => int.TryParse(p, out _))
                    .Select(int.Parse).ToList();

                int day = 0;
                int hearts = 0;
                if (numbers.Count >= 2)
                {
                    day = numbers[0];
                    hearts = numbers[1];
                }
                else if (numbers.Count == 1)
                {
                    // Без сезона и дня недели число — день месяца; с днём недели — сердца.
                    if (hasWeekday || hasSeason) hearts = hasWeekday ? numbers[0] : 0;
                    if (!hasWeekday) day = numbers[0];
                }

                if (hasSeason)
                    icons.Add(SeasonIcon(seasonIndex));
                if (hasWeekday || day > 0)
                    icons.Add(new VariantIcon(Game1.mouseCursors,
                        new Rectangle(410, 501, 9, 9)));
                if (hearts > 0)
                    icons.Add(new VariantIcon(Game1.mouseCursors, new Rectangle(211, 428, 7, 6)));
            }

            if (lower.Contains("rain") || lower.Contains("storm"))
                icons.Add(new VariantIcon(Game1.mouseCursors, new Rectangle(365, 421, 12, 8)));

            if (parts.Any(p => p == "friendship" || p == "heart" || p == "hearts")
                && !icons.Any(i => i.Source == new Rectangle(211, 428, 7, 6)))
                icons.Add(new VariantIcon(Game1.mouseCursors, new Rectangle(211, 428, 7, 6)));

            return icons.ToArray();
        }

        private static VariantIcon SeasonIcon(int seasonIndex) =>
            new VariantIcon(Game1.mouseCursors,
                new Rectangle(406, 441 + Math.Clamp(seasonIndex, 0, 3) * 8, 12, 8));

        private static bool TryGetSeasonIndex(string[] parts, out int index)
        {
            int partIndex = Array.FindIndex(parts, IsSeasonToken);
            if (partIndex < 0)
            {
                index = -1;
                return false;
            }

            index = parts[partIndex] switch
            {
                "spring" => 0,
                "summer" => 1,
                "fall" => 2,
                _ => 3
            };
            return true;
        }

        private static bool IsSeasonToken(string part) =>
            part == "spring" || part == "summer" || part == "fall" || part == "winter";

        /// <summary>Ключ активного дневного расписания: погода, фестиваль, брак или сезон.</summary>
        private string ActiveScheduleKey(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return null;

            if (_registry.Store.ActiveScheduleKeys.TryGetValue(npcName, out string activeKey)
                && !string.IsNullOrEmpty(activeKey))
                return activeKey;

            return string.IsNullOrEmpty(_state.SelectedVariantKey)
                ? _state.RouteStepScheduleKey
                : null;
        }

        /// <summary>Иконки активного маршрута; без известного ключа — текущий сезон.</summary>
        private static VariantIcon[] ActiveVariantIcons(string activeKey)
        {
            var icons = VariantIconsForKey(activeKey);
            if (icons.Length > 0) return icons;

            return new[] { SeasonIcon(Game1.seasonIndex) };
        }

        /// <summary>Длинные формы и «day»/«weekday» сводятся к ключам i18n.</summary>
        private static string WeekdayKey(string token) =>
            token == "day" || token == "weekday" ? "any" : token.Substring(0, 3);

        private static bool IsDayOfWeekToken(string part) =>
            part == "mon" || part == "tue" || part == "wed" || part == "thu"
            || part == "fri" || part == "sat" || part == "sun"
            || part == "monday" || part == "tuesday" || part == "wednesday"
            || part == "thursday" || part == "friday" || part == "saturday"
            || part == "sunday" || part == "day" || part == "weekday";

        private static void DrawVariantIcon(SpriteBatch b, VariantIcon icon, Rectangle dest)
        {
            if (icon.Cactus)
            {
                DrawCactusIcon(b, dest);
                return;
            }

            if (icon.Texture != null)
                b.Draw(icon.Texture, dest, icon.Source, Color.White);
        }

        // Пустынный фестиваль: узнаваемый кактус вместо общего фестивального флажка.
        private static void DrawCactusIcon(SpriteBatch b, Rectangle dest)
        {
            int s = Math.Max(1, dest.Width / 12);
            int x = dest.X;
            int y = dest.Y;
            Color dark  = new Color(43, 79, 44);
            Color body  = new Color(93, 145, 72);
            Color light = new Color(137, 180, 91);

            b.Draw(Game1.staminaRect, new Rectangle(x + 5 * s, y + 2 * s, 2 * s, 9 * s), dark);
            b.Draw(Game1.staminaRect, new Rectangle(x + 2 * s, y + 5 * s, 2 * s, 4 * s), dark);
            b.Draw(Game1.staminaRect, new Rectangle(x + 3 * s, y + 5 * s, 2 * s, 2 * s), dark);
            b.Draw(Game1.staminaRect, new Rectangle(x + 8 * s, y + 4 * s, 2 * s, 4 * s), dark);
            b.Draw(Game1.staminaRect, new Rectangle(x + 7 * s, y + 4 * s, 2 * s, 2 * s), dark);

            b.Draw(Game1.staminaRect, new Rectangle(x + 5 * s, y + 3 * s, s, 7 * s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 2 * s, y + 6 * s, s, 2 * s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 3 * s, y + 6 * s, 2 * s, s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 9 * s, y + 5 * s, s, 2 * s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 7 * s, y + 5 * s, 2 * s, s), body);
            b.Draw(Game1.staminaRect, new Rectangle(x + 5 * s, y + 3 * s, s, s), light);
        }
    }
}
