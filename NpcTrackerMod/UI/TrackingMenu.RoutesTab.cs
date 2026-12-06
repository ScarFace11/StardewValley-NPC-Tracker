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
        private int RoutesModeBtnH => UiMetrics.ButtonRowH - 4;
        private int RoutesLineGap => Math.Max(6, UiMetrics.Gap / 2);

        private int StepCardPad => Math.Max(8, UiMetrics.Gap);
        private int StepBarH => Math.Max(10, RoutesLineGap + 4);
        private int StepCardH => StepCardPad * 2 + StepNavH + RoutesLineGap + StepBarH;
        private int StepFieldH => UiMetrics.ControlH;

        private int RoutesStepBlockH => UiMetrics.ButtonRowH + RoutesStepGap + StepCardH
            + RoutesStepGap + StepFieldH + RoutesStepGap + StepFieldH;

        // Всё, что занимает панель, кроме двух отступов групп: две пары кнопок, жёлоб и шаги.
        // Первая пара занимает высоту крупного ряда вместе с шагом до второй, вторая — высоту кнопок.
        private int RoutesFixedH => UiMetrics.ButtonRowH + UiMetrics.Gap + RoutesModeBtnH
            + TimeFilterLabelH + RoutesLineGap + RoutesSliderH + RoutesStepBlockH;

        // Прежний ритм, пока остаток высоты его вмещает; иначе два отступа делят остаток.
        private int RoutesGroupOffset => UiMath.GroupOffset(
            Frame.Height - RoutesFixedH,
            RoutesGroupOffsetPref, RoutesGroupOffsetMin);

        // Крайний масштаб: панель растёт, чтобы даже минимальный отступ групп остался внутри.
        private int RoutesRequiredHeight => Frame.OffsetY + RoutesFixedH
            + RoutesGroupOffsetMin * 2 + PAD;

        // ── Позиции навигатора шагов ──────────────────────────────────────────────────
        private int StepNavH => Math.Max(26, UiMetrics.SmallH + 6);
        // Стрелки обжимают подпись с двух сторон: назад — слева, вперёд — справа.
        private int StepCardX => Frame.Left;
        private int StepCardW => Math.Max(1, Frame.Right - Frame.Left);
        private int StepCardY => _mainStep == null
            ? Frame.Top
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

        private int RoutesModePairX => Frame.Left + RoutesModeLabelW + 18;

        private Rectangle RoutesModeBtnRect(int y, bool second)
        {
            int pairW = Math.Max(160, Frame.Right - RoutesModePairX);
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
            int y = Frame.Top;

            // Каждая пара — две кнопки: нажатие выбирает вариант, а не листает одно состояние.
            _routesLocationsCurrent = new ClickableStateButton(
                RoutesModeBtnRect(y, false), () => T("main.locations.current"),
                () => !_state.SwitchTargetLocations, () => SetLocationsMode(false));
            _routesLocationsAll = new ClickableStateButton(
                RoutesModeBtnRect(y, true), () => T("main.locations.all"),
                () => _state.SwitchTargetLocations, () => SetLocationsMode(true));

            y += UiMetrics.ButtonRowH + UiMetrics.Gap;

            _routesRouteDay = new ClickableStateButton(
                RoutesModeBtnRect(y, false), () => T("main.route.day"),
                () => !_state.SwitchGlobalNpcPath, () => SetRouteMode(false));
            _routesRouteAll = new ClickableStateButton(
                RoutesModeBtnRect(y, true), () => T("main.route.file"),
                () => _state.SwitchGlobalNpcPath, () => SetRouteMode(true));

            y = TimeSliderTrackRect().Bottom + RoutesGroupOffset;

            // Включение шагов из режима «Все варианты» возвращает дневной маршрут.
            _mainStep = new ClickableCheckbox(new Rectangle(Frame.Left, y, StepModeW, UiMetrics.ButtonRowH),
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
            w = Math.Min(w, Math.Max(0, Frame.Right - (Frame.Left + StepModeW)));

            return new Rectangle(Math.Max(Frame.Left + StepModeW, Frame.Right - w), rowY,
                w, UiMetrics.ButtonRowH);
        }

        // Флажок стрелок имеет смысл только при включённом пошаговом просмотре.
        private bool StepArrowsVisible() =>
            _state.RouteStepMode
            && _mainStepArrows != null && _mainStepArrows.Bounds.Width >= 80;

        /// <summary>Y навигатора шагов: верхняя строка карточки шага.</summary>
        private int MainStepNavY() => StepCardY + StepCardPad;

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
            new Rectangle(Frame.Left,
                (_routesRouteDay?.Bounds.Bottom ?? Frame.Top) + RoutesGroupOffset
                    + TimeFilterLabelH + RoutesLineGap,
                Math.Max(140, Frame.Right - Frame.Left), RoutesSliderH);

        private Rectangle TimeSliderHitRect()
        {
            var track = TimeSliderTrackRect();
            return new Rectangle(track.X - 4, track.Y - 6, track.Width + 8,
                track.Height + 12);
        }

        private int TimeSliderThumbX()
        {
            var track = TimeSliderTrackRect();
            return UiMath.SliderThumbX(track.X, track.Width, _timeFilterIndex, TimeSteps.Values.Length - 1);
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
                new Rectangle(Frame.Left, lineY, Math.Max(1, track.Width / 2), TimeFilterLabelH),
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
                new Vector2(Frame.Right - valueSz.X,
                    lineY + (TimeFilterLabelH - valueSz.Y) / 2f),
                UiColors.Time, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

            if (hover) _hoverText = T("settings.timeFilter.tip");
        }

        /// <summary>Ставит фильтр по позиции мыши на треке.</summary>
        private void ApplyTimeSliderX(int mouseX)
        {
            var track  = TimeSliderTrackRect();
            int newIdx = UiMath.SliderIndex(mouseX, track.X, track.Width, TimeSteps.Values.Length - 1);
            if (newIdx == _timeFilterIndex) return;

            _timeFilterIndex        = newIdx;
            _state.TimeFilter       = TimeSteps.Values[_timeFilterIndex];
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Геймпад: следующее значение фильтра по кругу.</summary>
        private void CycleTimeFilter()
        {
            int next = _timeFilterIndex + 1;
            _timeFilterIndex        = next >= TimeSteps.Values.Length ? 0 : next;
            _state.TimeFilter       = TimeSteps.Values[_timeFilterIndex];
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


    }
}
