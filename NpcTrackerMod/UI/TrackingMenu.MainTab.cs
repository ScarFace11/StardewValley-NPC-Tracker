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
    /// <summary>Вкладка «Главное»: сводка дня по выбранным NPC.</summary>
    public partial class TrackingMenu
    {
        // ── Общая раскладка контента ─────────────────────────────────────────────────
        // Main и Routes берут те же края и верх, что Settings и Info: отступы вкладок не расходятся.
        private int MainLeft  => Frame.Left;
        private int MainRight => Frame.Right;
        private int MainWidth => Math.Max(1, MainRight - MainLeft);
        private int MainRowH  => UiMetrics.MainRowH;
        private int MainContentTop => Frame.Top;
        private int MainContentOffset => MainContentTop - BY;

        private int MainLineH => Math.Max(24, UiMetrics.SmallLineH);
        // Между заголовком группы и его содержимым: заголовок печатается dialogueFont.
        private int MainGroupGap => Math.Max(44, UiMetrics.DialogueLineH + 14);

        // ── Строка состояния чипами ───────────────────────────────────────────────────

        private int MainChipH => 2 * MainLineH + 12;
        private int MainChipGap => Math.Max(8, UiMetrics.Gap);

        private Rectangle MainChipRect(int index)
        {
            int w = Math.Max(1, (MainWidth - MainChipGap * 2) / 3);
            return new Rectangle(MainLeft + index * (w + MainChipGap), MainContentTop, w, MainChipH);
        }

        private string MainChipCaption(int index)
        {
            switch (index)
            {
                case 0:  return T("main.chip.display");
                case 1:  return T("main.route");
                default: return T("main.chip.steps");
            }
        }

        private string MainChipValue(int index)
        {
            if (index == 0)
                return T(_state.EnableDisplay ? "main.chip.on" : "main.chip.off");
            if (index == 1)
                return T(_state.SwitchGlobalNpcPath
                    ? "main.route.file" : "main.route.day");

            return T(_state.RouteStepMode ? "main.chip.on" : "main.chip.off");
        }

        // Включённое состояние зелёное, выключенное — приглушённое: видно без чтения подписи.
        private Color MainChipValueColor(int index)
        {
            if (index == 1) return UiColors.Ink;

            bool on = index == 0 ? _state.EnableDisplay : _state.RouteStepMode;
            return on ? UiColors.Leaf : UiColors.Muted;
        }

        private string MainChipHint(int index)
        {
            switch (index)
            {
                // Подсказка описывает действие, которое сделает нажатие.
                case 0: return T("main.enable.tip");
                case 1: return T(_state.SwitchGlobalNpcPath
                    ? "main.route.day.tip" : "main.route.all.tip");
                default: return T("main.stepMode.tip");
            }
        }

        // ── Блоки: лента, событие, сводка, кнопки ─────────────────────────────────────

        private int MainAvatar => Math.Max(28, UiMetrics.SmallH + 4);
        private int MainNowRowH => MainLineH * 2 + 14;
        private int MainWorldRows => Math.Max(1, _state.SelectedNpcNames.Count);

        private int MainWorldTop => MainContentTop + MainChipH + MainGroupGap;
        private int MainWorldH => MainWorldRows * MainNowRowH;
        private int MainNextTop => MainWorldTop + MainWorldH + MainGroupGap;
        private int MainNextH => Math.Max(44, UiMetrics.InspectButtonH + 14);
        private int MainSummaryTop => MainNextTop + MainNextH + MainGroupGap;
        private int MainSummaryH => MainLineH * 2;
        private int MainActionsTop => MainSummaryTop + MainSummaryH + MainGroupGap;
        private int MainActionH => Math.Max(34, UiMetrics.InspectButtonH);

        // Запас по высоте нужен только при увеличенном UI: на стандартном масштабе остаётся 660.
        private int MainRequiredHeight => MainActionsTop + MainActionH - BY + PAD;

        private Rectangle MainActionRect(int index)
        {
            int gap = Math.Max(8, UiMetrics.Gap);
            int w = Math.Max(1, (MainWidth - gap * 2) / 3);
            return new Rectangle(MainLeft + index * (w + gap), MainActionsTop, w, MainActionH);
        }

        private void BuildMainControls()
        {
            // У вкладки нет контролов-объектов: чипы и кнопки считаются от состояния каждый кадр.
        }

        // ── Данные ────────────────────────────────────────────────────────────────────

        /// <summary>Выбранные NPC по алфавиту: лента и сводка не зависят от порядка кликов.</summary>
        private List<string> MainWorldNames() =>
            _state.SelectedNpcNames.OrderBy(n => n, StringComparer.Ordinal).ToList();

        /// <summary>NPC, к которому относятся кнопки: текущий, иначе первый выбранный.</summary>
        private string MainSelectedNpc()
        {
            string current = _state.CurrentNpcName;
            if (!string.IsNullOrEmpty(current) && _state.SelectedNpcNames.Contains(current))
                return current;

            return _state.SelectedNpcNames.Count > 0
                ? _state.SelectedNpcNames.OrderBy(n => n, StringComparer.Ordinal).First()
                : null;
        }

        private string MainLocationLabel(NPC npc, string npcName)
        {
            string raw = npc?.currentLocation?.Name;
            if (string.IsNullOrEmpty(raw) && !string.IsNullOrEmpty(npcName)
                && _state.LastNpcLocations.TryGetValue(npcName, out string known))
            {
                raw = known;
            }

            return string.IsNullOrEmpty(raw)
                ? T("main.selectedNpc.unknownLocation")
                : DisplayLocationName(raw);
        }

        /// <summary>«до HH:mm» до ухода из текущей локации; null — расписание уже закончилось.</summary>
        private string MainStayLabel(NPC npc)
        {
            string location = npc?.currentLocation?.Name;
            if (string.IsNullOrEmpty(location)) return null;

            return ScheduleDisplayHelper.TryGetStayUntil(npc, location, out int until)
                ? T("main.now.until", new { time = DisplayText.Time(until) })
                : null;
        }

        /// <summary>Ближайшая смена локации среди выбранных: время, кто и куда.</summary>
        private string MainNextEventText()
        {
            int best = int.MaxValue;
            string bestLocation = null;
            var names = new List<string>();

            foreach (string name in MainWorldNames())
            {
                if (!ScheduleDisplayHelper.TryGetNextChange(_registry.FindNpc(name),
                    out int time, out string location)) continue;

                if (time < best)
                {
                    best = time;
                    bestLocation = location;
                    names.Clear();
                    names.Add(name);
                }
                else if (time == best)
                {
                    names.Add(name);
                }
            }

            if (names.Count == 0) return null;

            return T("main.next.event", new
            {
                time = DisplayText.Time(best),
                npc = string.Join(", ", names),
                location = DisplayLocationName(bestLocation)
            });
        }

        /// <summary>Готовые маршруты, ошибки и переходы только по выбранным NPC.</summary>
        private void MainRouteCounts(out int ready, out int broken, out int breaks)
        {
            ready = 0;
            broken = 0;
            breaks = 0;

            var selected = MainWorldNames();
            foreach (string name in selected)
            {
                var issue = NpcScheduleIssue.None;
                _registry.BuildStatus.Issues.TryGetValue(name, out issue);

                bool failed = (issue & (NpcScheduleIssue.BuildError
                    | NpcScheduleIssue.NoSchedule | NpcScheduleIssue.NpcNotFound)) != 0;
                if (failed)
                {
                    broken++;
                }
                else if (_registry.Store.DayPaths.ContainsKey(name)
                    || _registry.Store.GlobalPaths.ContainsKey(name))
                {
                    ready++;
                }

                if (_registry.Store.Breaks.TryGetValue(name, out var list))
                    breaks += list.Count;
            }
        }

        private bool MainSyncStateProblem
        {
            get
            {
                var state = _syncState?.Invoke() ?? RouteSyncState.Singleplayer;
                return state == RouteSyncState.Fallback || state == RouteSyncState.SendFailed;
            }
        }

        private string MainSyncStateLabel()
        {
            var state = _syncState?.Invoke() ?? RouteSyncState.Singleplayer;
            if (state == RouteSyncState.Singleplayer) return T("main.sync.local");

            switch (state)
            {
                case RouteSyncState.WaitingForHost: return T("main.sync.waiting");
                case RouteSyncState.Fallback:       return T("main.sync.fallback");
                case RouteSyncState.SendFailed:     return T("main.sync.sendFailed");
                case RouteSyncState.Synced:         return T(Context.IsMainPlayer
                    ? "main.sync.hostSynced" : "main.sync.synced");
                default:                            return T("main.sync.waiting");
            }
        }

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawMainTab(SpriteBatch b)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            DrawMainChips(b, mouse);

            DrawGroupHeader(b, T("main.now.title"), MainLeft, MainWorldTop - MainGroupGap);
            DrawMainWorld(b);

            DrawGroupHeader(b, T("main.next.title"), MainLeft, MainNextTop - MainGroupGap);
            DrawMainNext(b);

            DrawGroupHeader(b, T("main.summary.title"), MainLeft, MainSummaryTop - MainGroupGap);
            DrawMainSummary(b);

            DrawMainActions(b, mouse);
        }

        private void DrawMainChips(SpriteBatch b, Point mouse)
        {
            for (int i = 0; i < 3; i++)
            {
                var rect = MainChipRect(i);
                bool hover = rect.Contains(mouse);
                UiTheme.DrawRowBox(b, rect, hover ? new Color(255, 236, 190) : Color.White);

                int x = rect.X + 12;
                int w = Math.Max(1, rect.Width - 24);
                UiText.Draw(b, Game1.smallFont, MainChipCaption(i),
                    new Rectangle(x, rect.Y + 6, w, MainLineH),
                    UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
                UiText.Draw(b, Game1.smallFont, MainChipValue(i),
                    new Rectangle(x, rect.Y + 6 + MainLineH, w, MainLineH),
                    MainChipValueColor(i), UiTextAlign.Left, 1f, true, 0.87f,
                    full => _hoverText = full);

                if (hover) _hoverText = MainChipHint(i);
            }
        }

        private void DrawMainWorld(SpriteBatch b)
        {
            var names = MainWorldNames();
            if (names.Count == 0)
            {
                var lines = UiText.Wrap(Game1.smallFont, T("main.now.empty"), MainWidth);
                for (int i = 0; i < lines.Count && i < 2; i++)
                {
                    UiText.Draw(b, Game1.smallFont, lines[i],
                        new Rectangle(MainLeft, MainWorldTop + i * MainLineH,
                            MainWidth, MainLineH),
                        UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                        full => _hoverText = full);
                }

                return;
            }

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            for (int i = 0; i < names.Count; i++)
            {
                var row = new Rectangle(MainLeft, MainWorldTop + i * MainNowRowH,
                    MainWidth, MainNowRowH - 4);
                bool hover = row.Contains(mouse);
                UiTheme.DrawRowFill(b, row,
                    hover ? UiColors.RowHover * 0.55f : UiColors.Parchment * 0.42f);
                DrawMainWorldRow(b, row, names[i]);
            }
        }

        private void DrawMainWorldRow(SpriteBatch b, Rectangle row, string npcName)
        {
            var npc = _registry.FindNpc(npcName);

            var avatar = new Rectangle(row.X + 6, row.Y + (row.Height - MainAvatar) / 2,
                MainAvatar, MainAvatar);
            NpcAvatarDraw.TryDraw(b, npc, npc?.Portrait, avatar,
                preferPortrait: !_config.ShowGameFaces);

            int textX = avatar.Right + 12;
            int untilW = (int)Math.Ceiling(Game1.smallFont.MeasureString(
                T("main.now.until", new { time = "88:88" })).X);
            int untilX = row.Right - untilW;
            int lineY = row.Y + 4;

            // Имя стоит первым и не отдаёт больше половины строки локации.
            int nameW = Math.Min((int)Game1.smallFont.MeasureString(npcName).X + 2,
                Math.Max(40, (untilX - textX) / 2));
            UiText.Draw(b, Game1.smallFont, npcName,
                new Rectangle(textX, lineY, nameW, MainLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);

            int locationX = textX + nameW + 8;
            int locationW = Math.Max(1, untilX - 10 - locationX);
            if (locationW > 20)
            {
                UiText.Draw(b, Game1.smallFont, "· " + MainLocationLabel(npc, npcName),
                    new Rectangle(locationX, lineY, locationW, MainLineH),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
            }

            string until = MainStayLabel(npc);
            if (!string.IsNullOrEmpty(until))
            {
                UiText.Draw(b, Game1.smallFont, until,
                    new Rectangle(untilX, lineY, untilW, MainLineH),
                    UiColors.Time, UiTextAlign.Right, 1f, false, 0.87f, null);
            }

            string next = ScheduleDisplayHelper.GetNextChangeLabel(npc, _i18n);
            UiText.Draw(b, Game1.smallFont,
                next ?? T("inspect.scheduleFinished"),
                new Rectangle(textX, lineY + MainLineH, row.Right - textX, MainLineH),
                next == null ? UiColors.Muted : UiColors.InkSoft,
                UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        private void DrawMainNext(SpriteBatch b)
        {
            var rect = new Rectangle(MainLeft, MainNextTop, MainWidth, MainNextH);
            UiTheme.DrawRowBox(b, rect, Color.White);

            string text = MainNextEventText();
            UiText.Draw(b, Game1.smallFont,
                text ?? T("main.next.none"),
                new Rectangle(rect.X + 16, rect.Y, rect.Width - 32, rect.Height),
                text == null ? UiColors.Muted : UiColors.Ink,
                UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        private void DrawMainSummary(SpriteBatch b)
        {
            MainRouteCounts(out int ready, out int broken, out int breaks);

            string line = T("main.summary.routes", new { ready, total = MainWorldNames().Count });
            if (broken > 0) line += T("main.summary.routesErrors", new { count = broken });
            if (breaks > 0) line += T("main.summary.routesBreaks", new { count = breaks });

            var plate = new Rectangle(MainLeft, MainSummaryTop - 8, MainWidth,
                MainSummaryH + 16);
            UiTheme.DrawRowFill(b, plate, UiColors.Parchment * 0.42f);

            UiText.Draw(b, Game1.smallFont, line,
                new Rectangle(MainLeft + 12, MainSummaryTop, MainWidth - 24, MainLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);

            UiText.Draw(b, Game1.smallFont,
                T("main.summary.sync", new { state = MainSyncStateLabel() }),
                new Rectangle(MainLeft + 12, MainSummaryTop + MainLineH,
                    MainWidth - 24, MainLineH),
                MainSyncStateProblem ? new Color(146, 44, 30) : UiColors.InkSoft,
                UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        private void DrawMainActions(SpriteBatch b, Point mouse)
        {
            string npc = MainSelectedNpc();
            if (npc == null) return;

            string[] labels = MainActionLabels(npc);
            for (int i = 0; i < labels.Length; i++)
            {
                var rect = MainActionRect(i);
                bool hover = rect.Contains(mouse);
                UiTheme.DrawButton(b, rect, labels[i], hover,
                    hover ? UiColors.Gold : UiColors.Ink);

                if (hover) _hoverText = MainActionHint(i);
            }
        }

        private string[] MainActionLabels(string npc) => new[]
        {
            T("main.btn.steps"),
            T(IsDepartureAlertMuted(npc) ? "main.btn.unmute" : "main.btn.mute"),
            T("main.btn.deselect")
        };

        private string MainActionHint(int index)
        {
            switch (index)
            {
                case 0:  return T("main.btn.steps.tip");
                case 1:  return T("main.btn.mute.tip");
                default: return T("main.btn.deselect.tip");
            }
        }

        // ── Действия чипов ────────────────────────────────────────────────────────────

        private void ToggleMainDisplay()
        {
            _state.EnableDisplay = !_state.EnableDisplay;
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        private void ToggleMainRouteMode() => SetRouteMode(!_state.SwitchGlobalNpcPath);

        private void ToggleMainStepMode()
        {
            // Без выбранного NPC шагов нет: включение только запутало бы состояние.
            if (!_state.RouteStepMode && MainSelectedNpc() == null) return;

            SetRouteStepMode(!_state.RouteStepMode);
        }

        /// <summary>Тот же переход в пошаговый режим, что у флажка на «Маршрутах».</summary>
        private void SetRouteStepMode(bool on)
        {
            if (_state.RouteStepMode == on) return;

            if (on && _state.SwitchGlobalNpcPath)
                _state.SwitchGlobalNpcPath = false;
            if (!on) CloseStepNpcDropdown();

            _state.RouteStepMode        = on;
            _state.RouteStepIndex       = 0;
            _state.RouteStepSnapToTime  = on;
            _state.RouteStepScheduleKey = null;
            _state.SelectedVariantKey   = null;
            _state.SwitchBuildVariant   = false;
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        // ── Действия для выбранного NPC ───────────────────────────────────────────────

        /// <summary>«Шаги»: меню на «Маршрутах» с пошаговым просмотром этого NPC.</summary>
        private void MainOpenSteps(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            _state.StepNpcName          = npc;
            _state.RouteStepMode        = true;
            _state.SwitchTargetNPC      = true;
            _state.SwitchGlobalNpcPath  = false;
            _state.RouteStepSnapToTime  = true;
            _state.RouteStepScheduleKey = null;

            // Шаги для этого NPC могли ещё не строиться.
            _requestNpcRoutes?.Invoke();

            _tiles.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;

            SwitchTab(TabRoutes);
        }

        private bool IsDepartureAlertMuted(string npc) =>
            !string.IsNullOrEmpty(npc)
            && (_config.DepartureAlertMutedNpcs?.Contains(npc) ?? false);

        private void ToggleDepartureAlertMuted(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            _config.DepartureAlertMutedNpcs ??= new List<string>();
            if (!_config.DepartureAlertMutedNpcs.Remove(npc))
                _config.DepartureAlertMutedNpcs.Add(npc);

            _configDirty = true;
        }

        /// <summary>Убирает одного NPC из выбранных; остальные остаются.</summary>
        private void MainDeselect(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            _state.SelectedNpcNames.Remove(npc);
            _state.NotifySelectedNpcNamesChanged();
            if (_state.SelectedNpcNames.Count == 0)
            {
                _state.SwitchTargetNPC = false;
                // Шагам больше не за кем идти: режим оставался включённым при пустом выборе.
                if (_state.RouteStepMode) SetRouteStepMode(false);
            }

            _state.CurrentNpcName = NpcSelection.ResolveCurrentAfterRemoval(
                _state.SelectedNpcNames, _state.CurrentNpcName);
            if (string.Equals(_state.StepNpcName, npc, StringComparison.Ordinal))
                _state.StepNpcName = null;

            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tiles.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;

            // Лента стала короче: высота панели и интерактивные регионы пересчитываются.
            InitPosition();
            RebuildTab();
        }

        // ── Геймпад и клавиатура ──────────────────────────────────────────────────────

        private void AddMainInteractive()
        {
            _interactive.Add((MainChipRect(0), ToggleMainDisplay, MainChipHint(0)));
            _interactive.Add((MainChipRect(1), ToggleMainRouteMode, MainChipHint(1)));
            _interactive.Add((MainChipRect(2), ToggleMainStepMode, MainChipHint(2)));

            string npc = MainSelectedNpc();
            if (npc == null) return;

            _interactive.Add((MainActionRect(0), () => MainOpenSteps(MainSelectedNpc()),
                MainActionHint(0)));
            _interactive.Add((MainActionRect(1), () =>
            {
                ToggleDepartureAlertMuted(MainSelectedNpc());
                RebuildInteractive();
            }, MainActionHint(1)));
            _interactive.Add((MainActionRect(2), () => MainDeselect(MainSelectedNpc()),
                MainActionHint(2)));
        }

        // ── Обработка кликов ──────────────────────────────────────────────────────────

        private void ClickMain(int x, int y, bool playSound)
        {
            for (int i = 0; i < 3; i++)
            {
                if (!MainChipRect(i).Contains(x, y)) continue;

                if (i == 0) ToggleMainDisplay();
                else if (i == 1) ToggleMainRouteMode();
                else ToggleMainStepMode();

                if (playSound) Game1.playSound("smallSelect");
                RebuildInteractive();
                return;
            }

            string npc = MainSelectedNpc();
            if (npc == null) return;

            for (int i = 0; i < 3; i++)
            {
                if (!MainActionRect(i).Contains(x, y)) continue;

                if (i == 0)
                {
                    MainOpenSteps(npc);
                }
                else if (i == 1)
                {
                    ToggleDepartureAlertMuted(npc);
                    RebuildInteractive();
                    if (playSound) Game1.playSound("smallSelect");
                }
                else
                {
                    MainDeselect(npc);
                    if (playSound) Game1.playSound("smallSelect");
                }

                return;
            }
        }
    }
}
