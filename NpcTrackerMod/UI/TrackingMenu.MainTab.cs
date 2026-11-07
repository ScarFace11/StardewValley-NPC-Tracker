using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
            const int ROW_H = 44;

            int x = MainLeft;
            int y = BY + 92;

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
            y = _mainGrid.Bounds.Bottom + 130;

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
                    _registry.CurrentNpcList.Clear();
                    _state.SwitchListFull = false;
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

            // Пошаговый просмотр недоступен в режиме «Весь файл».
            _mainStep = new ClickableCheckbox(new Rectangle(x, y, MainRowW, ROW_H),
                T("main.stepMode"),
                () => _state.RouteStepMode,
                v =>
                {
                    _state.RouteStepMode        = v;
                    _state.RouteStepIndex       = 0;
                    _state.RouteStepScheduleKey = null;
                    _state.SelectedVariantKey   = null;
                    _state.SwitchBuildVariant   = false;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                },
                () => !_state.SwitchGlobalNpcPath);
        }

        /// <summary>Ширина кнопки переключателя: по самой длинной из двух подписей, без прыжков при смене состояния.</summary>
        private static int StateButtonWidth(string first, string second) =>
            MathHelper.Clamp(
                Math.Max((int)Game1.smallFont.MeasureString(first).X,
                         (int)Game1.smallFont.MeasureString(second).X) + 46,
                120, 210);

        /// <summary>Y навигатора шагов: сразу под последней строкой элементов управления.</summary>
        private int MainStepNavY() => _mainStep.Bounds.Bottom + 14;

        /// <summary>Подпись строки справа от переключателя — текст описывает сам переключатель.</summary>
        private void DrawRowLabel(SpriteBatch b, string label, Rectangle control)
        {
            int   left = control.Right + 14;
            float maxW = MainRight - left;
            if (maxW < 40) return;

            string shown = UiTextFit.Fit(Game1.dialogueFont, label, maxW);
            var    sz    = Game1.dialogueFont.MeasureString(shown);
            float  scale = Math.Min(1f, Math.Min(maxW / Math.Max(1f, sz.X),
                                                32f / Math.Max(1f, sz.Y)));
            float  top   = control.Y + (control.Height - sz.Y * scale) / 2f;

            b.DrawString(Game1.dialogueFont, shown, new Vector2(left + 2, top + 2),
                new Color(70, 44, 20) * 0.35f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.88f);
            b.DrawString(Game1.dialogueFont, shown, new Vector2(left, top),
                new Color(72, 50, 28), 0f, Vector2.Zero, scale, SpriteEffects.None, 0.89f);
        }

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawMainTab(SpriteBatch b)
        {
            if (_mainTracker == null) return;

            int x = MainLeft;
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            DrawGroupHeader(b, T("main.group.display"), x, _mainTracker.Bounds.Y - 30);
            _mainTracker.Draw(b);
            _mainGrid.Draw(b);
            DrawTimeFilter(b);

            DrawDivider(b, _mainGrid.Bounds.Bottom + 88);

            DrawGroupHeader(b, T("main.group.routes"), x, _mainLocations.Bounds.Y - 30);
            _mainLocations.Draw(b, _mainLocations.ContainsPoint(mouse.X, mouse.Y));
            DrawRowLabel(b, T("main.locations"), _mainLocations.Bounds);
            _mainRoute.Draw(b, _mainRoute.ContainsPoint(mouse.X, mouse.Y));
            DrawRowLabel(b, T("main.route"), _mainRoute.Bounds);
            _mainStep.Draw(b);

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

            DrawDivider(b, variantBlockY);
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
            new Rectangle(MainLeft, _mainGrid.Bounds.Bottom + 38, MainRight - MainLeft, 14);

        private Rectangle TimeSliderHitRect()
        {
            var track = TimeSliderTrackRect();
            return new Rectangle(track.X - 4, track.Y - 12, track.Width + 8, 38);
        }

        private int TimeSliderThumbX()
        {
            var   track = TimeSliderTrackRect();
            int   steps = TimeSteps.Length - 1;
            float t     = (float)_timeFilterIndex / Math.Max(1, steps);
            return track.X + (int)(t * track.Width);
        }

        /// <summary>Рисует строку фильтра времени: подпись, значение, ванильный слайдер и границы шкалы.</summary>
        private void DrawTimeFilter(SpriteBatch b)
        {
            int y = _mainGrid.Bounds.Bottom + 10;

            Utility.drawTextWithShadow(b, T("settings.timeFilter"), Game1.smallFont,
                new Vector2(MainLeft, y), new Color(88, 64, 40));

            string value = _state.TimeFilter < 0
                ? T("settings.timeFilter.all")
                : RouteRenderer.FormatTime(_state.TimeFilter);
            var valueSz = Game1.smallFont.MeasureString(value);
            Utility.drawTextWithShadow(b, value, Game1.smallFont,
                new Vector2(MainRight - valueSz.X, y), new Color(150, 99, 18));

            var  track = TimeSliderTrackRect();
            bool hover = _draggingSlider || TimeSliderHitRect()
                .Contains(Game1.getMouseX(), Game1.getMouseY());

            UiTheme.DrawSlider(b, track, TimeSliderThumbX(), hover);

            float labelY = track.Bottom + 9;
            Utility.drawTextWithShadow(b, "00:00", Game1.smallFont,
                new Vector2(track.X, labelY), new Color(126, 108, 86));
            var endSz = Game1.smallFont.MeasureString("02:00");
            Utility.drawTextWithShadow(b, "02:00", Game1.smallFont,
                new Vector2(track.Right - endSz.X, labelY), new Color(126, 108, 86));

            if (hover) _hoverText = T("settings.timeFilter.tip");
        }

        /// <summary>Ставит фильтр по позиции мыши на треке.</summary>
        private void ApplyTimeSliderX(int mouseX)
        {
            var   track  = TimeSliderTrackRect();
            float t      = MathHelper.Clamp((float)(mouseX - track.X) / track.Width, 0f, 1f);
            int   steps  = TimeSteps.Length - 1;
            int   newIdx = (int)(t * steps + 0.5f);
            newIdx = MathHelper.Clamp(newIdx, 0, TimeSteps.Length - 1);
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
            return StepNavVisible() ? navY + STEP_NAV_H + 8 : navY + 8;
        }

        /// <summary>X бегунка таймлайна для шага .</summary>
        private int TimelineStepX(int stepIndex, Rectangle track)
        {
            if (_state.RouteStepTotal <= 1) return track.X + track.Width / 2;
            float t = (float)stepIndex / (_state.RouteStepTotal - 1);
            return track.X + (int)(t * track.Width);
        }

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
            float t = MathHelper.Clamp(
                (float)(mouseX - track.X) / track.Width, 0f, 1f);
            int idx = _state.RouteStepTotal <= 1
                ? 0
                : (int)Math.Round(t * (_state.RouteStepTotal - 1));
            ChangeStepTo(idx);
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
            string npcName = _registry.CurrentNpcName;
            if (string.IsNullOrEmpty(npcName)) return false;
            return _registry.NpcVariantKeys.TryGetValue(npcName, out var keys)
                   && keys != null && keys.Count > 0;
        }

        /// <summary>Вычисляет прямоугольники для чипов вариантов расписания.</summary>
        private List<(string key, Rectangle rect)> ComputeVariantChipRects(
            int startX, int startY, int maxWidth)
        {
            var result = new List<(string key, Rectangle rect)>();

            int cx     = startX;
            int cy     = startY;
            int chipH  = 28;
            int chipGap = 5;
            int bottom  = BY + BoxH - PAD - 6;

            // Первый чип — активное дневное расписание
            string todayLabel = T("main.variant.active");
            int todayW = Math.Min(
                (int)Game1.smallFont.MeasureString(todayLabel).X + 16, maxWidth);
            result.Add((null, new Rectangle(cx, cy, todayW, chipH)));
            cx += todayW + chipGap;

            // Остальные ключи
            if (_registry.NpcVariantKeys.TryGetValue(_registry.CurrentNpcName ?? "", out var keys))
            {
                foreach (string key in keys)
                {
                    int w = Math.Min(
                        (int)Game1.smallFont.MeasureString(key).X + 16, maxWidth);
                    if (cx + w > startX + maxWidth)
                    {
                        cx  = startX;
                        cy += chipH + chipGap;
                    }

                    // Не плодим кликабельные чипы за нижней границей окна.
                    if (cy + chipH > bottom) return result;

                    result.Add((key, new Rectangle(cx, cy, w, chipH)));
                    cx += w + chipGap;
                }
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

                var bgColor = isSelected
                    ? new Color(226, 192, 140)
                    : new Color(230, 216, 192);

                drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                    rect.X, rect.Y, rect.Width, rect.Height, bgColor, 0.85f, false);

                // Обрезаем текст по ширине чипа, чтобы не выходил за рамки.
                string shown = TruncateToWidth(
                    Game1.smallFont, label, rect.Width - 16);
                var    sz    = Game1.smallFont.MeasureString(shown);
                Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                    new Vector2(rect.X + 8, rect.Y + (rect.Height - sz.Y) / 2f),
                    isSelected ? new Color(88, 54, 16) : Game1.textColor);
            }
        }
    }
}
