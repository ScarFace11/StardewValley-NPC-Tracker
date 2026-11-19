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
        private int RoutesGroupOffsetPref => RoutesHeaderH + 10 + Math.Max(12, UiMetrics.Gap + 2);
        private int RoutesGroupOffsetMin => RoutesHeaderH + Math.Max(8, UiMetrics.Gap + 2);
        private int RoutesGroupGap => Math.Min(RoutesHeaderH + 10, RoutesGroupOffset);

        private int RoutesSliderH => Math.Max(24, UiMetrics.SmallH + 4);
        private int RoutesTimelineOffset => Math.Max(72, UiMetrics.SmallLineH * 2 + 20);
        private int RoutesNavLead => StepRouteStacked
            ? Math.Max(60, MainRowH + 6)
            : Math.Max(8, UiMetrics.Gap + 1);

        // Всё, что занимает панель, кроме двух отступов групп: строки, слайдер и навигатор шагов.
        private int RoutesFixedH => (MainRowH - 4) * 2 + UiMetrics.Gap + RoutesSliderH
            + MainRowH + RoutesNavLead + RoutesTimelineOffset + RoutesSliderH;

        // Прежний ритм, пока остаток высоты его вмещает; иначе два отступа делят остаток.
        private int RoutesGroupOffset => UiMath.GroupOffset(
            Frame.Height - RoutesFixedH,
            RoutesGroupOffsetPref, RoutesGroupOffsetMin);

        // Крайний масштаб: панель растёт, чтобы даже минимальный отступ групп остался внутри.
        private int RoutesRequiredHeight => MainContentOffset + RoutesFixedH
            + RoutesGroupOffsetMin * 2 + PAD;

        // ── Позиции навигатора шагов ──────────────────────────────────────────────────
        private int StepNavH => Math.Max(30, UiMetrics.SmallH + 10);
        // Стрелки центрируются по контенту: таймлайн и поля идут от краёв рамки.
        private int StepNavCenter => Frame.Left + Frame.Width / 2;
        private Rectangle StepPrevBtn(int navY) => new Rectangle(StepNavCenter - 115, navY, StepNavH, StepNavH);
        private Rectangle StepNextBtn(int navY) => new Rectangle(StepNavCenter + 85, navY, StepNavH, StepNavH);

        // Таймлайн шагов: нативный слайдер, как у фильтра времени.
        private Rectangle TimelineRect(int navY) =>
            new Rectangle(Frame.Left, navY + RoutesTimelineOffset,
                Frame.Width, RoutesSliderH);

        // ── Построение элементов ─────────────────────────────────────────────────────

        // Поле маршрута занимает правую колонку, а на узком окне уходит под чекбокс шагов.
        private const int STEP_FIELD_MIN_W    = 120;
        private const int STEP_FIELD_MAX_W    = 210;
        private const int STEP_CHECKBOX_MIN_W = 220;

        // Ширина чекбокса считается по подписи в текущем масштабе UI, а не по константе.
        private int StepCheckboxMinW => Math.Max(STEP_CHECKBOX_MIN_W,
            (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont, T("main.stepMode"))) + 52);
        private const int STEP_ROW_GAP        = 12;
        private int STEP_STACK_EXTRA => Math.Max(52, UiMetrics.ControlH + UiMetrics.Gap);

        private int StepAvailableW => MainRight - MainLeft;

        private bool StepRouteStacked => StepAvailableW
            < STEP_FIELD_MIN_W + StepCheckboxMinW + STEP_ROW_GAP;

        private int StepFieldWidth => StepRouteStacked
            ? Math.Min(STEP_FIELD_MAX_W, Math.Max(STEP_FIELD_MIN_W, StepAvailableW))
            : MathHelper.Clamp(StepAvailableW - StepCheckboxMinW - STEP_ROW_GAP,
                STEP_FIELD_MIN_W, STEP_FIELD_MAX_W);

        private int StepRowWidth => StepRouteStacked
            ? MainRowW
            : Math.Max(0, StepAvailableW - StepFieldWidth - STEP_ROW_GAP);

        /// <summary>Флажки постоянных эффектов и одиночные переключатели выбора из двух вариантов.</summary>
        private void BuildRoutesControls()
        {
            int x = MainLeft;
            int y = MainContentTop;

            // Взаимоисключающие пары — одна кнопка в положении «выключено» или «включено».
            _mainLocations = new ClickableStateButton(
                new Rectangle(x, y, Math.Min(MainRowW,
                    StateButtonWidth(T("main.locations.current"), T("main.locations.all"))), MainRowH - 4),
                () => T(_state.SwitchTargetLocations ? "main.locations.all" : "main.locations.current"),
                () => _state.SwitchTargetLocations,
                () =>
                {
                    _state.SwitchTargetLocations = !_state.SwitchTargetLocations;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                    _state.CurrentNpcList.Clear();
                });
            y += MainRowH + UiMetrics.Gap;

            _mainRoute = new ClickableStateButton(
                new Rectangle(x, y, Math.Min(MainRowW,
                    StateButtonWidth(T("main.route.day"), T("main.route.file"))), MainRowH - 4),
                () => T(_state.SwitchGlobalNpcPath ? "main.route.file" : "main.route.day"),
                () => _state.SwitchGlobalNpcPath,
                () =>
                {
                    _state.SwitchGlobalNpcPath = !_state.SwitchGlobalNpcPath;
                    if (_state.SwitchGlobalNpcPath)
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
                });

            y = TimeSliderTrackRect().Bottom + RoutesGroupOffset;

            // Включение шагов из режима «Все варианты» возвращает дневной маршрут.
            _mainStep = new ClickableCheckbox(new Rectangle(x, y, StepRowWidth, MainRowH),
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
                });

            _mainStepArrows = new ClickableCheckbox(StepArrowsRect(MainStepNavY()),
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

        private Rectangle StepArrowsRect(int navY)
        {
            int x = StepNextBtn(navY).Right + 12;
            int w = Math.Max(0, Math.Min(170, MainRight - x));
            return new Rectangle(x, navY, w, StepNavH);
        }

        private bool StepArrowsVisible() =>
            _mainStepArrows != null && _mainStepArrows.Bounds.Width >= 80;

        /// <summary>Y навигатора шагов: под чекбоксом, а на узком окне — под полем маршрута.</summary>
        private int MainStepNavY() => _mainStep.Bounds.Bottom + RoutesNavLead;

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawRoutesTab(SpriteBatch b)
        {
            if (_mainStep == null) return;

            // Список NPC мог измениться после смены локации или выбора на вкладке NPC.
            if (_state.RouteStepMode) SyncStepNpcDropdown();

            int x = MainLeft;
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            DrawGroupHeader(b, T("main.group.locations"), x,
                _mainLocations.Bounds.Y - RoutesGroupGap);
            _mainLocations.Draw(b, _mainLocations.ContainsPoint(mouse.X, mouse.Y));
            DrawRowLabel(b, T("main.locations"), _mainLocations.Bounds, T("main.locations.tip"));
            _mainRoute.Draw(b, _mainRoute.ContainsPoint(mouse.X, mouse.Y));
            DrawRowLabel(b, T("main.route"), _mainRoute.Bounds, T("main.route.tip"));

            DrawGroupHeader(b, T("main.group.timeFilter"), x,
                TimeSliderTrackRect().Y - RoutesGroupGap);
            DrawTimeFilter(b);

            DrawGroupHeader(b, T("main.group.steps"), x,
                _mainStep.Bounds.Y - RoutesGroupGap);
            _mainStep.Draw(b);

            if (_mainLocations.ContainsPoint(mouse.X, mouse.Y)) _hoverText = T("main.locations.tip");
            if (_mainRoute.ContainsPoint(mouse.X, mouse.Y))     _hoverText = T("main.route.tip");
            if (_mainStep.ContainsPoint(mouse.X, mouse.Y))
                _hoverText = T("main.stepMode.tip");

            int navY = MainStepNavY();

            // Пошаговый режим: навигатор или подсказка, что мешает.
            if (_state.RouteStepMode)
            {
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
                    // Подпись шага — smallFont, как строка маршрута: между стрелками влезает весь текст.
                    DrawCentered(b,
                        UiText.Fit(Game1.smallFont, stepLabel,
                            StepNextBtn(navY).X - StepPrevBtn(navY).Right - 12,
                            UiTextFit.TruncationTolerance),
                        Game1.smallFont, navY + 5, Color.Black);

                    string routeKey = !string.IsNullOrEmpty(_state.RouteStepScheduleKey)
                        ? _state.RouteStepScheduleKey
                        : _state.SelectedVariantKey;
                    string route = string.IsNullOrEmpty(routeKey)
                        ? T("main.variant.active")
                        : routeKey;
                    // Имя показывается только если счётчики шагов посчитаны именно для текущего NPC.
                    bool nameKnown = !string.IsNullOrEmpty(_state.RouteStepNpcName)
                        && string.Equals(_state.RouteStepNpcName, _state.CurrentNpcName,
                            StringComparison.Ordinal);
                    string routeLine = nameKnown
                        ? T("main.stepRouteNpc", new { npc = _state.RouteStepNpcName, route })
                        : T("main.stepRoute", new { route });
                    DrawCentered(b,
                        UiText.Fit(Game1.smallFont,
                            routeLine, Frame.Width,
                            UiTextFit.TruncationTolerance),
                        Game1.smallFont, navY + Math.Max(40, UiMetrics.SmallLineH + 14), UiColors.Ink);

                    DrawTimeline(b, navY);

                    if (StepArrowsVisible())
                    {
                        _mainStepArrows.Draw(b);
                        if (_mainStepArrows.ContainsPoint(mouse.X, mouse.Y))
                            _hoverText = T("main.stepArrows.tip");
                    }

                    if (StepPrevBtn(navY).Contains(mouse.X, mouse.Y) ||
                        StepNextBtn(navY).Contains(mouse.X, mouse.Y) ||
                        TimelineRect(navY).Contains(mouse.X, mouse.Y))
                    {
                        _hoverText = T("main.stepHint");
                    }
                }
                else
                {
                    string hint = !_state.SwitchTargetNPC
                        ? T("main.stepNoNpc")
                        : T("main.stepNoData");
                    DrawCentered(b, hint, Game1.smallFont, navY, new Color(120, 110, 90));
                }
            }

            // Список рисуется последним: он должен быть поверх навигатора.
            DrawStepNpcDropdown(b);
        }

        /// <summary>Таймлайн пошагового режима: нативный слайдер без мелких отметок.</summary>
        private void DrawTimeline(SpriteBatch b, int navY)
        {
            var track = TimelineRect(navY);
            int total = _state.RouteStepTotal;
            if (total <= 0) return;

            bool hov = track.Contains(Game1.getMouseX(), Game1.getMouseY());
            UiTheme.DrawSlider(b, track,
                TimelineStepX(_state.RouteStepIndex, track), hov);
        }

        // ── Обработка кликов ──────────────────────────────────────────────────────────

        private void ClickRoutes(int x, int y, bool playSound)
        {
            if (_mainStep == null) return;

            // Открытый список перехватывает клики, как фильтр модов на вкладке NPC.
            if (ClickStepNpcDropdown(x, y))
            {
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_mainLocations.ContainsPoint(x, y))
            {
                _mainLocations.Activate();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_mainRoute.ContainsPoint(x, y))
            {
                _mainRoute.Activate();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_mainStep.ContainsPoint(x, y))
            {
                _mainStep.Toggle();
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
            if (StepNavVisible() && StepArrowsVisible()
                && _mainStepArrows.ContainsPoint(x, y))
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
                if (TimelineRect(navY).Contains(x, y))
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

            _interactive.Add((_mainLocations.Bounds, () => _mainLocations.Activate(),
                T("main.locations.tip")));
            _interactive.Add((_mainRoute.Bounds, () => _mainRoute.Activate(),
                T("main.route.tip")));
            _interactive.Add((_mainStep.Bounds, () => _mainStep.Toggle(),
                T("main.stepMode.tip")));
            if (StepNavVisible() && StepArrowsVisible())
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
                _interactive.Add((TimelineRect(navY), () => ChangeStepToNext(),
                    T("main.stepTimeline.tip")));
            }

            AddStepNpcDropdownInteractive();
        }

        // ── Фильтр времени ────────────────────────────────────────────────────────────

        private Rectangle TimeSliderTrackRect() =>
            new Rectangle(MainLeft, (_mainRoute?.Bounds.Bottom ?? MainContentTop) + RoutesGroupOffset,
                Math.Max(140, MainRight - MainLeft - 120), RoutesSliderH);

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

            UiTheme.DrawSlider(b, track, TimeSliderThumbX(), hover);

            string value = _state.TimeFilter < 0
                ? T("settings.timeFilter.all")
                : T("settings.timeFilter.until", new
                {
                    time = DisplayText.Time(_state.TimeFilter)
                });
            var valueSz = Game1.smallFont.MeasureString(value);
            b.DrawString(Game1.smallFont, value,
                new Vector2(MainRight - valueSz.X, track.Y + (track.Height - valueSz.Y) / 2f),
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
            ChangeStepTo(UiMath.SliderIndex(mouseX, track.X, track.Width, _state.RouteStepTotal - 1));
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

        private Rectangle StepNpcDropdownRect()
        {
            if (_mainStep == null) return Rectangle.Empty;

            int w = StepFieldWidth;
            int x = StepRouteStacked ? MainLeft : MainRight - w;
            int y = StepRouteStacked ? _mainStep.Bounds.Bottom + 8 : _mainStep.Bounds.Y + 5;
            return new Rectangle(x, y, w, UiMetrics.ControlH);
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

        /// <summary>Список показывает до пяти строк и открывается вверх или вниз, где больше места.</summary>
        private Rectangle StepNpcDropdownListRect()
        {
            if (_mainStep == null) return Rectangle.Empty;

            var field = StepNpcDropdownRect();
            int width = Math.Min(340, Math.Max(1, MainRight - MainLeft));
            int above = Math.Max(0, field.Y - 2 - (BY + PAD + 4));
            int below = Math.Max(0, BY + BoxH - PAD - 4 - (field.Bottom + 2));
            int wantedRows = Math.Min(_stepNpcDropdownValues.Count, STEP_ROUTE_MAX_ROWS);
            int wantedHeight = wantedRows * STEP_ROUTE_ROW_H + 8;

            bool openUp = below < wantedHeight && above >= below;
            int room = openUp ? above : below;
            int rows = Math.Min(_stepNpcDropdownValues.Count,
                Math.Min(STEP_ROUTE_MAX_ROWS, Math.Max(1, room / STEP_ROUTE_ROW_H)));
            int height = Math.Min(wantedHeight, rows * STEP_ROUTE_ROW_H + 8);
            int y = openUp ? field.Y - 2 - height : field.Bottom + 2;

            return new Rectangle(MainRight - width, y, width, height);
        }

        private int StepNpcDropdownVisibleRows()
        {
            var list = StepNpcDropdownListRect();
            return Math.Max(1, (list.Height - 8) / STEP_ROUTE_ROW_H);
        }

        private Rectangle StepNpcDropdownScrollTrack(Rectangle list) =>
            new Rectangle(list.Right - 12, list.Y + 4, 8, list.Height - 8);

        private Rectangle StepNpcDropdownScrollHitRect(Rectangle list) =>
            new Rectangle(list.Right - 18, list.Y + 2, 16, list.Height - 4);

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

            string npcName = _state.CurrentNpcName;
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
                string active = ActiveScheduleKey(_state.CurrentNpcName);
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
                    bits.Add(T("main.weekday." + dayKey));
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

                var rect = new Rectangle(list.X + 4, list.Y + 4 + row * STEP_ROUTE_ROW_H,
                    list.Width - 8, STEP_ROUTE_ROW_H - 2);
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

                var rect = new Rectangle(list.X + 4, list.Y + 4 + row * STEP_ROUTE_ROW_H,
                    list.Width - 8, STEP_ROUTE_ROW_H - 2);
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
