using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Rendering;
using StardewValley;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Главное»: переключатели режимов, навигатор шагов и выбор варианта расписания.</summary>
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

        /// <summary>Кнопки постоянных эффектов и переключатели выбора из двух вариантов.</summary>
        private void BuildMainControls()
        {
            int x = MainLeft;
            int y = BY + 90;

            // Независимые эффекты — кнопки, а не чекбоксы.
            _mainTracker = new ClickableToggle(new Rectangle(x, y, 300, 36),
                T("main.enable"),
                () => _state.EnableDisplay,
                v =>
                {
                    _state.EnableDisplay = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });
            y += 44;

            _mainGrid = new ClickableToggle(new Rectangle(x, y, 300, 36),
                T("main.grid"),
                () => _state.DisplayGrid,
                v =>
                {
                    _state.DisplayGrid = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });
            y += 44 + 28;

            // Взаимоисключающие пары — переключатели, а не чекбоксы.
            _mainLocations = new ClickableSwitch(MainRight, y, 36,
                T("main.locations.current"), T("main.locations.all"),
                () => _state.SwitchTargetLocations,
                v =>
                {
                    _state.SwitchTargetLocations = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                    _registry.CurrentNpcList.Clear();
                    _state.SwitchListFull = false;
                });
            y += 44;

            _mainRoute = new ClickableSwitch(MainRight, y, 36,
                T("main.route.day"), T("main.route.file"),
                () => _state.SwitchGlobalNpcPath,
                v =>
                {
                    _state.SwitchGlobalNpcPath = v;
                    if (v)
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
            y += 44;

            // Пошаговый просмотр недоступен в режиме «Весь файл».
            _mainStep = new ClickableToggle(new Rectangle(x, y, 300, 36),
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

        /// <summary>Y навигатора шагов: сразу под последней строкой элементов управления.</summary>
        private int MainStepNavY() => _mainStep.Bounds.Bottom + 14;

        /// <summary>Подпись строки слева от переключателя.</summary>
        private void DrawControlRowLabel(SpriteBatch b, string label, int x, Rectangle control)
        {
            string shown = UiTextFit.Fit(Game1.dialogueFont, label, control.X - x - 12);
            var    sz    = Game1.dialogueFont.MeasureString(shown);
            Utility.drawTextWithShadow(b, shown, Game1.dialogueFont,
                new Vector2(x, control.Y + (control.Height - sz.Y) / 2f),
                Game1.textColor);
        }

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawMainTab(SpriteBatch b)
        {
            if (_mainTracker == null) return;

            int x = MainLeft;
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            DrawGroupHeader(b, T("main.group.display"), x, _mainTracker.Bounds.Y - 30);
            _mainTracker.Draw(b, _mainTracker.ContainsPoint(mouse.X, mouse.Y));
            _mainGrid.Draw(b, _mainGrid.ContainsPoint(mouse.X, mouse.Y));

            DrawDivider(b, _mainGrid.Bounds.Bottom + 14);

            DrawGroupHeader(b, T("main.group.routes"), x, _mainLocations.Bounds.Y - 30);
            DrawControlRowLabel(b, T("main.locations"), x, _mainLocations.Bounds);
            _mainLocations.Draw(b, mouse);
            DrawControlRowLabel(b, T("main.route"), x, _mainRoute.Bounds);
            _mainRoute.Draw(b, mouse);
            _mainStep.Draw(b, _mainStep.ContainsPoint(mouse.X, mouse.Y));

            // Hover-тултипы — только при наведении.
            if (_mainTracker.ContainsPoint(mouse.X, mouse.Y)) _hoverText = T("main.enable.tip");
            if (_mainGrid.ContainsPoint(mouse.X, mouse.Y))    _hoverText = T("main.grid.tip");
            if (_mainLocations.Bounds.Contains(mouse))        _hoverText = T("main.locations.tip");
            if (_mainRoute.Bounds.Contains(mouse))            _hoverText = T("main.route.tip");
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
                _mainTracker.Activate();
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
            if (_mainGrid.ContainsPoint(x, y))
            {
                _mainGrid.Activate();
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
            if (_mainLocations.FirstRect.Contains(x, y))
            {
                _mainLocations.Select(false);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_mainLocations.SecondRect.Contains(x, y))
            {
                _mainLocations.Select(true);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_mainRoute.FirstRect.Contains(x, y))
            {
                _mainRoute.Select(false);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_mainRoute.SecondRect.Contains(x, y))
            {
                _mainRoute.Select(true);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_mainStep.ContainsPoint(x, y))
            {
                _mainStep.Activate();
                if (playSound) Game1.playSound("drumkit6");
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

        /// <summary>Рисует чипы вариантов расписания. Выбранный чип подсвечивается жёлтым. За пределами нижней границы окна чипы не рисуются.</summary>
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
                    ? new Color(255, 215, 120)
                    : new Color(215, 205, 188);

                drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                    rect.X, rect.Y, rect.Width, rect.Height, bgColor, 0.85f, false);

                // Обрезаем текст по ширине чипа, чтобы не выходил за рамки.
                string shown = TruncateToWidth(
                    Game1.smallFont, label, rect.Width - 16);
                var    sz    = Game1.smallFont.MeasureString(shown);
                Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                    new Vector2(rect.X + 8, rect.Y + (rect.Height - sz.Y) / 2f),
                    isSelected ? new Color(110, 65, 15) : Game1.textColor);
            }
        }
    }
}
