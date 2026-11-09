using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using StardewValley;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Главное»: флажки режимов, переключатели состояния, навигатор шагов и выбор варианта расписания.</summary>
    public partial class TrackingMenu
    {
        // ── Позиции навигатора шагов ──────────────────────────────────────────────────
        private Rectangle StepPrevBtn(int navY) => new Rectangle(BX + BoxW / 2 - 115, navY, 30, 30);
        private Rectangle StepNextBtn(int navY) => new Rectangle(BX + BoxW / 2 + 85,  navY, 30, 30);

        // Таймлайн шагов: кликабельная шкала с отметками шагов и бегунком.
        private Rectangle TimelineRect(int navY) =>
            new Rectangle(BX + PAD + 6, navY + 56, BoxW - PAD * 2 - 12, 16);

        // Высота навигатора шагов: подпись (30) + ключ расписания (22) + таймлайн (20).
        private const int STEP_NAV_H = 88;

        // ── Построение элементов ─────────────────────────────────────────────────────

        private int MainLeft  => BX + PAD + 6;
        private int MainRight => BX + BoxW - PAD - 6;
        private int MainRowW  => Math.Min(360, MainRight - MainLeft);

        /// <summary>Флажки постоянных эффектов и одиночные переключатели выбора из двух вариантов.</summary>
        private void BuildMainControls()
        {
            const int ROW_H = 54;

            int x = MainLeft;
            int y = BY + 100;

            // Независимые эффекты — флажки с подписью справа.
            _mainTracker = new ClickableCheckbox(new Rectangle(x, y, MainRowW, ROW_H),
                T("main.enable"),
                () => _state.EnableDisplay,
                v =>
                {
                    _state.EnableDisplay = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });
            y += ROW_H + 6;

            _mainGrid = new ClickableCheckbox(new Rectangle(x, y, MainRowW, ROW_H),
                T("main.grid"),
                () => _state.DisplayGrid,
                v =>
                {
                    _state.DisplayGrid = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });

            // Фильтр времени живёт среди режимов отображения, а не в настройках.
            y = _mainGrid.Bounds.Bottom + 146;

            // Взаимоисключающие пары — одна кнопка в положении «выключено» или «включено».
            _mainLocations = new ClickableStateButton(
                new Rectangle(x, y, StateButtonWidth(T("main.locations.current"), T("main.locations.all")), ROW_H - 4),
                () => T(_state.SwitchTargetLocations ? "main.locations.all" : "main.locations.current"),
                () => _state.SwitchTargetLocations,
                () =>
                {
                    _state.SwitchTargetLocations = !_state.SwitchTargetLocations;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                    _state.CurrentNpcList.Clear();
                });
            y += ROW_H + 6;

            _mainRoute = new ClickableStateButton(
                new Rectangle(x, y, StateButtonWidth(T("main.route.day"), T("main.route.file")), ROW_H - 4),
                () => T(_state.SwitchGlobalNpcPath ? "main.route.file" : "main.route.day"),
                () => _state.SwitchGlobalNpcPath,
                () =>
                {
                    _state.SwitchGlobalNpcPath = !_state.SwitchGlobalNpcPath;
                    if (_state.SwitchGlobalNpcPath)
                    {
                        // Пошаговый просмотр работает только с дневным маршрутом.
                        _state.RouteStepMode        = false;
                        _state.RouteStepIndex       = 0;
                        _state.RouteStepScheduleKey = null;
                        _state.SwitchBuildVariant   = false;
                    }
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });
            y += ROW_H + 6;

            // Включение шагов из режима «Весь файл» возвращает дневной маршрут.
            _mainStep = new ClickableCheckbox(new Rectangle(x, y, MainRowW, ROW_H),
                T("main.stepMode"),
                () => _state.RouteStepMode,
                v =>
                {
                    if (v && _state.SwitchGlobalNpcPath)
                        _state.SwitchGlobalNpcPath = false;

                    _state.RouteStepMode        = v;
                    _state.RouteStepIndex       = 0;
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
        }

        /// <summary>Кнопка стрелок стоит справа от навигатора шагов.</summary>
        private Rectangle StepArrowsRect(int navY)
        {
            int x = StepNextBtn(navY).Right + 12;
            int w = Math.Max(0, Math.Min(170, MainRight - x));
            return new Rectangle(x, navY, w, 30);
        }

        private bool StepArrowsVisible() =>
            _mainStepArrows != null && _mainStepArrows.Bounds.Width >= 80;

        /// <summary>Ширина кнопки переключателя: по самой длинной из двух подписей, без прыжков при смене состояния.</summary>
        private static int StateButtonWidth(string first, string second) =>
            MathHelper.Clamp(
                Math.Max((int)Game1.smallFont.MeasureString(first).X,
                         (int)Game1.smallFont.MeasureString(second).X) + 46,
                120, 210);

        /// <summary>Y навигатора шагов: сразу под последней строкой элементов управления.</summary>
        private int MainStepNavY() => _mainStep.Bounds.Bottom + 14;

        /// <summary>Подпись переключателя и его описание справа от кнопки.</summary>
        private void DrawRowLabel(SpriteBatch b, string label, Rectangle control, string description)
        {
            int   left = control.Right + 18;
            float maxW = MainRight - left;
            if (maxW < 60) return;

            var font = Game1.smallFont;
            string shown = UiTextFit.Fit(font, label, maxW * 0.45f);
            var    sz    = font.MeasureString(shown);
            int    top   = (int)Math.Round(control.Y + (control.Height - sz.Y) / 2f);

            b.DrawString(font, shown, new Vector2(left, top), UiColors.Ink,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

            if (string.IsNullOrEmpty(description)) return;

            int   descX = left + (int)sz.X + 12;
            float room  = MainRight - descX;
            if (room < 60) return;

            // Описание тише имени, но тем же нативным шрифтом.
            string desc = UiTextFit.Fit(font, description, room);
            b.DrawString(font, desc, new Vector2(descX, top), UiColors.InkSoft,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
        }

        /// <summary>Откуда взялись маршруты: в мультиплеере видно, ждём ли мы хост.</summary>
        private void DrawSyncState(SpriteBatch b)
        {
            var state = _syncState?.Invoke() ?? RouteSyncState.Singleplayer;
            if (state == RouteSyncState.Singleplayer) return;

            string text;
            switch (state)
            {
                case RouteSyncState.WaitingForHost: text = T("main.sync.waiting");  break;
                case RouteSyncState.Fallback:       text = T("main.sync.fallback"); break;
                case RouteSyncState.SendFailed:     text = T("main.sync.sendFailed"); break;
                case RouteSyncState.Synced:         text = T("main.sync.synced");   break;
                default: return;
            }

            // Строка живёт справа от заголовка группы и не сдвигает элементы управления.
            int room = MainRight - MainLeft - 140;
            if (room < 80) return;

            string shown = UiTextFit.Fit(Game1.smallFont, text, room);
            int w = (int)Game1.smallFont.MeasureString(shown).X;
            int y = _mainTracker.Bounds.Y - 34;

            b.DrawString(Game1.smallFont, shown, new Vector2(MainRight - w, y),
                state == RouteSyncState.Fallback || state == RouteSyncState.SendFailed
                    ? new Color(146, 44, 30)
                    : UiColors.InkSoft,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.86f);
        }

        /// <summary>Описание режима справа от подписи флажка.</summary>
        private void DrawControlHint(SpriteBatch b, string hint, ClickableCheckbox box)
        {
            if (box == null) return;

            float labelW = Game1.smallFont.MeasureString(box.Label).X;
            int   x      = box.Bounds.X + 48 + (int)labelW + 12;
            float room   = MainRight - x;
            if (room < 60) return;

            string shown = UiTextFit.Fit(Game1.smallFont, hint, room);
            int    y     = box.Bounds.Y + (box.Bounds.Height - (int)Game1.smallFont.MeasureString("A").Y) / 2;

            b.DrawString(Game1.smallFont, shown, new Vector2(x, y), UiColors.InkSoft,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
        }

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawMainTab(SpriteBatch b)
        {
            if (_mainTracker == null) return;

            int x = MainLeft;
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            DrawGroupHeader(b, T("main.group.display"), x, _mainTracker.Bounds.Y - 52);
            DrawSyncState(b);
            _mainTracker.Draw(b);
            DrawControlHint(b, T("main.enable.desc"), _mainTracker);
            _mainGrid.Draw(b);
            DrawControlHint(b, T("main.grid.desc"), _mainGrid);
            DrawTimeFilter(b);


            DrawGroupHeader(b, T("main.group.routes"), x, _mainLocations.Bounds.Y - 52);
            _mainLocations.Draw(b, _mainLocations.ContainsPoint(mouse.X, mouse.Y));
            DrawRowLabel(b, T("main.locations"), _mainLocations.Bounds, T("main.locations.desc"));
            _mainRoute.Draw(b, _mainRoute.ContainsPoint(mouse.X, mouse.Y));
            DrawRowLabel(b, T("main.route"), _mainRoute.Bounds, T("main.route.desc"));
            _mainStep.Draw(b);
            DrawControlHint(b, T("main.stepMode.desc"), _mainStep);

            // Hover-тултипы — только при наведении.
            if (_mainTracker.ContainsPoint(mouse.X, mouse.Y)) _hoverText = T("main.enable.tip");
            if (_mainGrid.ContainsPoint(mouse.X, mouse.Y))    _hoverText = T("main.grid.tip");
            if (_mainLocations.ContainsPoint(mouse.X, mouse.Y)) _hoverText = T("main.locations.tip");
            if (_mainRoute.ContainsPoint(mouse.X, mouse.Y))     _hoverText = T("main.route.tip");
            if (_mainStep.ContainsPoint(mouse.X, mouse.Y))
                _hoverText = T(_mainStep.IsEnabled ? "main.stepMode.tip" : "main.stepDisabled");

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
                        time  = RouteRenderer.FormatTime(_state.RouteStepTime)
                    });
                    // Подпись шага обязана влезть между стрелками, иначе она рисовалась поверх них.
                    DrawCentered(b,
                        TruncateToWidth(Game1.dialogueFont, stepLabel,
                            StepNextBtn(navY).X - StepPrevBtn(navY).Right - 12),
                        Game1.dialogueFont, navY + 2, new Color(200, 160, 30));

                    if (!string.IsNullOrEmpty(_state.RouteStepScheduleKey))
                        DrawCentered(b,
                            TruncateToWidth(Game1.smallFont, _state.RouteStepScheduleKey, BoxW - PAD * 2),
                            Game1.smallFont, navY + 34, new Color(130, 100, 60));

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

            // Селектор вариантов — пошаговый режим, выбранный NPC и несколько вариантов расписания.
            if (!VariantsVisible()) return;

            int variantBlockY = VariantsBlockY();

            DrawGroupHeader(b, T("main.variant.label"), x, variantBlockY + 10);

            int chipStartX = x;
            int chipStartY = variantBlockY + 34;
            int chipMaxW   = BoxW - PAD * 2 - 12;

            var chips = ComputeVariantChipRects(chipStartX, chipStartY, chipMaxW);
            DrawVariantChips(b, chips);
        }

        /// <summary>Таймлайн пошагового режима: трек, отметки шагов, бегунок.</summary>
        private void DrawTimeline(SpriteBatch b, int navY)
        {
            var track = TimelineRect(navY);
            int total = _state.RouteStepTotal;
            if (total <= 0) return;

            int trackY = track.Y + 4;

            // Трек
            b.Draw(Game1.staminaRect, new Rectangle(track.X, trackY, track.Width, 8),
                new Color(180, 155, 100, 130));

            // Отметки шагов
            for (int i = 0; i < total; i++)
            {
                int x = TimelineStepX(i, track);
                b.Draw(Game1.staminaRect, new Rectangle(x - 1, trackY, 2, 8),
                    new Color(130, 100, 60, 180));
            }

            // Заполненная часть до текущего шага
            int curX = TimelineStepX(_state.RouteStepIndex, track);
            if (curX > track.X)
                b.Draw(Game1.staminaRect, new Rectangle(track.X, trackY, curX - track.X, 8),
                    new Color(200, 160, 30, 170));

            // Бегунок
            bool hov = track.Contains(Game1.getMouseX(), Game1.getMouseY());
            b.Draw(Game1.staminaRect, new Rectangle(curX - 5, track.Y, 10, 14),
                hov ? new Color(240, 195, 40) : new Color(210, 165, 28));
        }

        // ── Обработка кликов ──────────────────────────────────────────────────────────

        private void ClickMain(int x, int y, bool playSound)
        {
            if (_mainTracker == null) return;

            if (_mainTracker.ContainsPoint(x, y))
            {
                _mainTracker.Toggle();
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
            if (_mainGrid.ContainsPoint(x, y))
            {
                _mainGrid.Toggle();
                if (playSound) Game1.playSound("drumkit6");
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

            // Навигатор шагов — обрабатываем только когда данные загружены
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
                    ChangeStepFromX(x, navY);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
            }

            // Чипы выбора варианта расписания
            if (VariantsVisible())
            {
                int chipStartX = MainLeft;
                int chipStartY = VariantsBlockY() + 34;
                int chipMaxW   = BoxW - PAD * 2 - 12;

                var chips = ComputeVariantChipRects(chipStartX, chipStartY, chipMaxW);
                foreach (var (key, rect) in chips)
                {
                    if (!rect.Contains(x, y)) continue;

                    SelectVariant(key);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
            }
        }

        // ── Фильтр времени ────────────────────────────────────────────────────────────

        private Rectangle TimeSliderTrackRect() =>
            new Rectangle(MainLeft, _mainGrid.Bounds.Bottom + 48,
                Math.Max(140, MainRight - MainLeft - 120), 24);

        private Rectangle TimeSliderHitRect()
        {
            var track = TimeSliderTrackRect();
            return new Rectangle(track.X - 4, track.Y - 6, track.Width + 8, 36);
        }

        private int TimeSliderThumbX()
        {
            var track = TimeSliderTrackRect();
            return UiMath.SliderThumbX(track.X, track.Width, _timeFilterIndex, TimeSteps.Length - 1);
        }

        /// <summary>Рисует фильтр времени: подпись сверху, жёлоб слайдера и значение справа.</summary>
        private void DrawTimeFilter(SpriteBatch b)
        {
            b.DrawString(Game1.smallFont, T("settings.timeFilter"),
                new Vector2(MainLeft, _mainGrid.Bounds.Bottom + 14), UiColors.Ink,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

            var  track = TimeSliderTrackRect();
            bool hover = _draggingSlider || TimeSliderHitRect()
                .Contains(Game1.getMouseX(), Game1.getMouseY());

            UiTheme.DrawSlider(b, track, TimeSliderThumbX(), hover);

            string value = _state.TimeFilter < 0
                ? T("settings.timeFilter.all")
                : RouteRenderer.FormatTime(_state.TimeFilter);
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

        /// <summary>Видимость блока вариантов расписания.</summary>
        private bool VariantsVisible() =>
            _state.RouteStepMode
            && _state.SwitchTargetNPC
            && !_state.SwitchGlobalNpcPath
            && HasVariantKeys();

        /// <summary>Y верхней границы блока вариантов (зависит от видимости навигатора).</summary>
        private int VariantsBlockY()
        {
            if (_mainStep == null) return 0;
            int navY = MainStepNavY();
            // Без навигатора на его месте висит подсказка «нет шагов» — чипы идут под ней, а не поверх.
            return StepNavVisible() ? navY + STEP_NAV_H + 8 : navY + 34;
        }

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
            _state.SelectedVariantKey = key;
            _state.RouteStepIndex     = 0;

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

        /// <summary>Возвращает true, если у текущего NPC есть хотя бы один ключ варианта расписания.</summary>
        private bool HasVariantKeys()
        {
            string npcName = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npcName)) return false;
            return _registry.NpcVariantKeys.TryGetValue(npcName, out var keys)
                   && keys != null && keys.Count > 0;
        }

        /// <summary>Вычисляет прямоугольники для чипов вариантов расписания.</summary>
        private List<(string key, Rectangle rect)> ComputeVariantChipRects(
            int startX, int startY, int maxWidth)
        {
            var keys = new List<string> { null };
            var widths = new List<int>
            {
                Math.Min((int)(Game1.dialogueFont.MeasureString(T("main.variant.active")).X * 0.5f) + 26,
                    maxWidth)
            };

            if (_registry.NpcVariantKeys.TryGetValue(_state.CurrentNpcName ?? "", out var variants))
            {
                foreach (string key in variants)
                {
                    keys.Add(key);
                    widths.Add(Math.Min(
                        (int)(Game1.dialogueFont.MeasureString(key).X * 0.5f) + 26, maxWidth));
                }
            }

            // Чипы не должны вылезать за нижнюю границу окна.
            var placed = UiMath.LayoutChips(startX, startY, maxWidth, BY + BoxH - PAD - 6,
                34, 5, widths);

            var result = new List<(string key, Rectangle rect)>(placed.Count);
            for (int i = 0; i < placed.Count; i++)
            {
                result.Add((keys[i],
                    new Rectangle(placed[i].X, placed[i].Y, placed[i].Width, placed[i].Height)));
            }

            return result;
        }

        /// <summary>Рисует чипы вариантов расписания. Выбранный чип подсвечивается тёплым тоном. За пределами нижней границы окна чипы не рисуются.</summary>
        private void DrawVariantChips(SpriteBatch b, List<(string key, Rectangle rect)> chips)
        {
            foreach (var (key, rect) in chips)
            {
                if (rect.Bottom > BY + BoxH - PAD) break;

                bool isSelected = key == null
                    ? _state.SelectedVariantKey == null
                    : key == _state.SelectedVariantKey;

                string label = key ?? T("main.variant.active");

                // Выбранный чип — светлая плашка, остальные затемнены, как неактивные вкладки.
                string shown = TruncateToWidth(
                    Game1.smallFont, label, rect.Width - 18);
                UiTheme.DrawButton(b, rect, shown, isSelected,
                    isSelected ? UiColors.Ink : UiColors.InkSoft);
            }
        }
    }
}
