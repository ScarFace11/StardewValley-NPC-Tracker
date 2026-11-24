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
        // Подпись секции — одна строка мелкого текста: в неё влезают выносные элементы букв.
        private int MainCaptionH => MainLineH;
        private int MainCaptionGap => 2;
        private int MainCaptionBlockH => MainCaptionH + MainCaptionGap;
        private int MainBlockGap => Math.Max(4, UiMetrics.Gap - 4);

        // ── Строка состояния чипами ───────────────────────────────────────────────────

        private int MainChipH => 2 * MainLineH + 8;
        private int MainChipGap => Math.Max(8, UiMetrics.Gap);

        private ClickableCheckbox _mainTracker;

        // Включение мода — главный переключатель: отдельная широкая строка над чипами.
        private int MainToggleH => MainRowH;
        private int MainEnableHintH => MainLineH;
        private int MainChipsTop => MainContentTop + MainToggleH + MainEnableHintH + MainChipGap;

        private Rectangle MainChipRect(int index)
        {
            int w = Math.Max(1, (MainWidth - MainChipGap) / 2);
            return new Rectangle(MainLeft + index * (w + MainChipGap), MainChipsTop, w, MainChipH);
        }

        private Rectangle MainToggleRect() =>
            new Rectangle(MainLeft, MainContentTop, MainWidth, MainToggleH);

        private int MainHintW => Math.Max(1, MainWidth - 44);

        private Rectangle MainEnableHintRect() =>
            new Rectangle(MainLeft + 44, MainContentTop + MainToggleH, MainHintW, MainLineH);

        /// <summary>Режим карты: все жители или только выбранные.</summary>
        private string MainModeLabel()
        {
            int count = _state.SelectedNpcNames.Count;
            return _state.SwitchTargetNPC && count > 0
                ? T("main.mode.selected", new { count })
                : T("main.mode.all");
        }

        private string MainChipCaption(int index)
        {
            switch (index)
            {
                case 0:  return T("main.route");
                default: return T("main.chip.steps");
            }
        }

        private string MainChipValue(int index)
        {
            if (index == 0)
                return T(_state.SwitchGlobalNpcPath ? "main.route.file" : "main.route.day");

            return T(_state.RouteStepMode ? "main.chip.on" : "main.chip.off");
        }

        // Пустой выбор делает чип «Шаги» неактивным: плашка тускнеет, как и пропавшая сводка.
        private bool MainChipMuted(int index) => index == 1 && MainWorldCount == 0;

        // Включённое состояние зелёное, выключенное — приглушённое: видно без чтения подписи.
        private Color MainChipValueColor(int index)
        {
            if (index == 0) return UiColors.Ink;
            if (MainChipMuted(index)) return UiColors.Muted;

            return _state.RouteStepMode ? UiColors.Leaf : UiColors.Muted;
        }

        // В половину чипа заголовок не всегда влезает: тогда остаётся только значение.
        private bool MainChipShowsCaption(int index) => MainTabLayout.ChipCaptionFits(MainWidth,
            MainChipGap, MainLabelW(MainChipCaption(index)), 24);

        private string MainChipHint(int index)
        {
            switch (index)
            {
                // Подсказка описывает действие, которое сделает нажатие.
                case 0: return T(_state.SwitchGlobalNpcPath
                    ? "main.route.day.tip" : "main.route.all.tip");
                default: return T(MainWorldCount == 0
                    ? "main.stepMode.noNpc.tip" : "main.stepMode.tip");
            }
        }

        // ── Блоки: лента, событие, сводка, кнопки ─────────────────────────────────────

        private int MainAvatar => Math.Max(28, UiMetrics.SmallH + 4);
        private int MainNowRowH => MainLineH * 2 + 8;
        // Список как в таблице NPC: не больше трёх строк, дальше — прокрутка.
        private const int MAIN_WORLD_ROWS = 3;
        private int _mainWorldScroll;
        private bool _mainWorldDragging;

        private int MainWorldCount => _state.SelectedNpcNames.Count;
        private int MainWorldRows => Math.Min(MAIN_WORLD_ROWS, Math.Max(1, MainWorldCount));

        // Цель закреплена первой строкой и не уезжает: под ней листаются остальные.
        private bool MainWorldPinned => MainWorldCount > 1;
        private int MainWorldOtherCount => MainWorldPinned ? MainWorldCount - 1 : MainWorldCount;
        private int MainWorldOtherRows => MainWorldPinned ? Math.Max(1, MainWorldRows - 1) : MainWorldRows;
        private int MainWorldMaxScroll => Math.Max(0, MainWorldOtherCount - MainWorldOtherRows);
        private bool MainWorldScrollable => MainWorldMaxScroll > 0;
        private int MainWorldListW => MainWorldScrollable ? Math.Max(1, MainWidth - 22) : MainWidth;

        // Тело вкладки прокручивается: при крупном UI лента, событие и сводка не влезают в общие 660.
        private readonly ScrollPane _mainPane = new ScrollPane();
        private int MainBodyTop => MainChipsTop + MainChipH + MainBlockGap;
        private int MainBodyViewportH => Math.Max(1, Frame.Bottom - MainBodyTop);
        private Rectangle MainBodyViewport => new Rectangle(Frame.Left, MainBodyTop,
            Frame.Width, MainBodyViewportH);

        // Высота тела и порядок блоков — в чистых функциях MainTabLayout, здесь только метрики вкладки.
        private MainBodyMetrics BodyMetrics => new MainBodyMetrics(MainCaptionBlockH, MainWorldH,
            MainBlockGap, MainNextH, MainSummaryH, MainActionH, MainActionGap, MainActionRows);

        // Высота тела — сумма тех же блоков, что и рисуются: порядок и высоты задаёт один список.
        private int MainBodyContentH => MainTabLayout.ContentHeight(MainBodyBlocks(), BodyMetrics);

        private int MainBodyBlockH(MainBodyBlock block) =>
            MainTabLayout.BlockHeight(block, BodyMetrics);

        private IEnumerable<MainBodyBlock> MainBodyBlocks() =>
            MainTabLayout.BodyBlocks(MainNextVisible, MainSummaryLines > 0);

        // Верх блока в экранных координатах: один источник истины для отрисовки и кликов.
        private int MainBlockTop(MainBodyBlock target)
        {
            int y = MainBodyTop - _mainPane.Offset;
            foreach (var block in MainBodyBlocks())
            {
                if (block == target) return y;
                y += MainBodyBlockH(block);
            }

            return y;
        }

        // Блок рисуется, только если целиком лежит в области тела: как строки в Settings и Info.
        private bool MainBodyFits(Rectangle rect)
        {
            var view = MainBodyViewport;
            return rect.Top >= view.Top && rect.Bottom <= view.Bottom
                && rect.Left >= view.Left && rect.Right <= view.Right;
        }

        private int MainWorldCaptionTop => MainBodyTop - _mainPane.Offset;
        private int MainWorldTop => MainWorldCaptionTop + MainCaptionBlockH;
        private int MainWorldH => MainWorldRows * MainNowRowH;

        // Позиция ленты уступает подписи всю строку, если оставляет ей меньше её собственной ширины.
        private int MainWorldRangeW
        {
            get
            {
                if (!MainWorldScrollable) return 0;

                int rangeW = (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont,
                    T("main.now.range", new { from = 99, to = 999, total = 999 }))) + 8;
                int titleW = (int)Math.Ceiling(
                    UiMeasure.Width(Game1.smallFont, T("main.now.title")));

                return MainTabLayout.RangeFitsBeside(MainWidth, rangeW, titleW) ? rangeW : 0;
            }
        }


        // Закреплённая строка стоит у верха тела, даже если тело прокручено вниз.
        private Rectangle MainWorldRowRect(int shown)
        {
            int y = MainWorldTop + shown * MainNowRowH;
            if (MainWorldPinned && shown == 0)
                y = MainTabLayout.PinnedRowTop(y, MainBodyViewport.Top);

            return new Rectangle(MainLeft, y, MainWorldListW, MainNowRowH - 4);
        }

        // Закреплённая строка не листается: жёлоб начинается под ней и не уходит за тело.
        private Rectangle MainWorldTrackRect()
        {
            var view = MainBodyViewport;
            int top = MainWorldTop + (MainWorldPinned ? MainNowRowH : 0);
            int height = Math.Max(1, MainWorldH - (MainWorldPinned ? MainNowRowH : 0) - 4);
            if (MainWorldPinned)
            {
                top = MainTabLayout.PinnedTrackTop(top, view.Top, MainNowRowH);
                height = MainTabLayout.PinnedTrackHeight(height, top, view.Bottom);
            }

            return new Rectangle(MainLeft + MainWidth - 12, top, 12, Math.Max(1, height));
        }

        // Колесо над видимой лентой листает её, даже когда тело прокручено и верх блока уехал.
        private Rectangle MainWorldWheelRect()
        {
            int top = MainWorldPinned
                ? MainTabLayout.PinnedRowTop(MainWorldTop, MainBodyViewport.Top)
                : MainWorldTop;
            int bottom = MainTabLayout.PinnedWheelBottom(MainWorldTop + MainWorldH, top,
                MainNowRowH);
            return new Rectangle(MainLeft, top, MainWidth, Math.Max(1, bottom - top));
        }

        private int MainWorldThumbH() =>
            UiMath.ThumbHeight(MainWorldTrackRect().Height, Math.Max(1, MainWorldOtherCount),
                MainWorldOtherRows, 20);

        private void ScrollMainWorld(int delta) =>
            _mainWorldScroll = UiMath.ClampScroll(_mainWorldScroll + delta,
                MainWorldOtherCount, MainWorldOtherRows);

        private void ApplyMainWorldScrollFromY(int y)
        {
            var track = MainWorldTrackRect();
            if (track.Height <= 0) return;

            _mainWorldScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                MainWorldThumbH(), MainWorldMaxScroll);
        }
        // Без выбранного NPC события нет: блок не рисуется, а кнопки поднимаются выше.
        private bool MainNextVisible => MainWorldCount > 0;
        private int MainNextH => Math.Max(34, UiMetrics.InspectButtonH);
        // Строки сводки показываются по надобности: 0/0 и «локально» — технический шум.
        private bool MainSummaryRoutes => _state.SelectedNpcNames.Count > 0;
        private bool MainSummarySync => MainSyncState != RouteSyncState.Singleplayer;
        private int MainSummaryLines => (MainSummaryRoutes ? 1 : 0) + (MainSummarySync ? 1 : 0);

        // Заголовок сводки живёт внутри плашки, а не отдельной строкой над ней.
        private int MainSummaryPad => 4;
        private int MainSummaryH =>
            MainTabLayout.SummaryHeight(MainSummaryPad, MainCaptionBlockH, MainLineH, MainSummaryLines);
        // Действия стоят там, где их положил список блоков тела.
        private int MainActionsTop => MainBlockTop(MainBodyBlock.Actions);
        private int MainActionH => UiMetrics.InspectButtonH;
        private int MainActionGap => Math.Max(6, UiMetrics.Gap - 1);

        // В половину ряда влезает не всякая подпись: тогда две кнопки встают по одной на всю ширину.
        private bool MainActionStacked => MainTabLayout.ActionColumns(MainWidth, MainActionGap,
            MainLabelW(T("main.btn.steps")), MainLabelW(T("main.btn.deselect")), 18) == 1;
        // Пустой выбор рисует одну кнопку, поэтому его высота не зависит от столбика.
        private int MainActionRows => MainWorldCount > 0 && MainActionStacked ? 3 : 2;

        private int MainLabelW(string text) =>
            (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont, text));

        // Ряды действий: две кнопки про NPC (в ряд или столбиком), ниже — оповещения во всю ширину.
        private Rectangle MainActionRect(int index)
        {
            bool half = index < 2 && !MainActionStacked;
            int row = index >= 2 ? MainActionRows - 1 : index;

            if (!half)
                return new Rectangle(MainLeft,
                    MainActionsTop + row * (MainActionH + MainActionGap), MainWidth, MainActionH);

            int w = Math.Max(1, (MainWidth - MainActionGap) / 2);
            return new Rectangle(MainLeft + index * (w + MainActionGap),
                MainActionsTop, w, MainActionH);
        }

        private void BuildMainControls()
        {
            // Включение мода — единственный контрол-объект: ванильный флажок во всю ширину ряда.
            _mainTracker = new ClickableCheckbox(MainToggleRect(),
                T("main.enable"),
                () => _state.EnableDisplay,
                v =>
                {
                    _state.EnableDisplay = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });
        }

        // ── Данные ────────────────────────────────────────────────────────────────────

        /// <summary>Лента: цель закреплена первой, дальше — кому пора уходить; без времени — по алфавиту.</summary>
        private List<string> MainWorldNames()
        {
            return MainTabLayout.OrderRows(MainWorldEntries(), _state.CurrentNpcName);
        }

        private List<KeyValuePair<string, int>> MainWorldEntries()
        {
            var entries = new List<KeyValuePair<string, int>>(_state.SelectedNpcNames.Count);
            foreach (string name in _state.SelectedNpcNames)
                entries.Add(new KeyValuePair<string, int>(name,
                    MainTabLayout.StaySortKey(MainStayMinutes(_registry.FindNpc(name), out _))));

            return entries;
        }

        /// <summary>NPC, к которому относятся кнопки: текущий, иначе верхняя строка ленты.</summary>
        private string MainSelectedNpc() =>
            MainTabLayout.ResolveTarget(MainWorldNames(), _state.CurrentNpcName);

        // Снимок выбора на кадр: порядок, цель, событие и маршруты считаются один раз до отрисовки.
        private sealed class MainFrame
        {
            public List<string> Names;
            public string Target;
            public string NextEvent;
            public int ReadyRoutes;
            public int BrokenRoutes;
        }

        private MainFrame BuildMainFrame()
        {
            var frame = new MainFrame { Names = MainWorldNames() };
            frame.Target = MainTabLayout.ResolveTarget(frame.Names, _state.CurrentNpcName);
            MainRouteCounts(frame.Names, out int ready, out int broken);
            frame.ReadyRoutes = ready;
            frame.BrokenRoutes = broken;
            frame.NextEvent = MainNextEventText(frame.Names);
            return frame;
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

        /// <summary>«до HH:mm (ещё N мин)» до ухода; null — расписание уже закончилось.</summary>
        private string MainStayLabel(NPC npc)
        {
            int? left = MainStayMinutes(npc, out int until);
            if (left == null) return null;

            return T("main.now.until", new
            {
                time = DisplayText.Time(until),
                left = MainMinutesLabel(left.Value)
            });
        }

        // От часа и выше минуты читаются как «1ч30», а не «90 мин».
        private string MainMinutesLabel(int minutes) => MainTabLayout.MinutesLabel(minutes, T);

        // Самая широкая подпись: и «…(ещё 88ч55)», и «…(ещё 45 мин)» — колонка не прыгает между строками.
        private int MainUntilWidth()
        {
            string hours = T("main.now.until", new
            {
                time = "88:88",
                left = T("main.now.hoursMinutes", new { hours = 88, minutes = 55 }),
            });
            string minutes = T("main.now.until", new
            {
                time = "88:88",
                left = T("settings.notifications.minutes", new { minutes = 45 }),
            });

            return (int)Math.Ceiling(UiMeasure.MaxWidth(Game1.smallFont, hours, minutes));
        }

        // Метка «оповещения выкл.»: ширина текста уже в UiMeasure, поэтому отдельного кэша нет, а вызов — только если кто-то приглушён.
        private int MainAlertsOffW =>
            (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont, T("main.now.alertsOff"))) + 8;

        /// <summary>Минуты до ухода из текущей локации и само время; null — времени нет.</summary>
        private int? MainStayMinutes(NPC npc, out int until)
        {
            until = 0;
            string location = npc?.currentLocation?.Name;
            if (string.IsNullOrEmpty(location)) return null;
            if (!ScheduleDisplayHelper.TryGetStayUntil(npc, location, out until)) return null;

            return ScheduleTime.MinutesUntil(Game1.timeOfDay, until);
        }

        /// <summary>Ближайшая смена локации среди выбранных: время, кто и куда.</summary>
        private string MainNextEventText(List<string> selected)
        {
            var events = new List<MainEvent>(selected.Count);
            foreach (string name in selected)
            {
                if (ScheduleDisplayHelper.TryGetNextChange(_registry.FindNpc(name),
                    out int time, out string location))
                    events.Add(new MainEvent(name, time, location));
            }

            if (!MainTabLayout.TryPickNextEvent(events, out int best, out string bestLocation,
                out List<string> names)) return null;

            return T("main.next.event", new
            {
                time = DisplayText.Time(best),
                npc = string.Join(", ", names),
                location = DisplayLocationName(bestLocation)
            });
        }

        /// <summary>Готовые маршруты, ошибки и переходы только по выбранным NPC.</summary>
        private void MainRouteCounts(List<string> selected, out int ready, out int broken)
        {
            ready = 0;
            broken = 0;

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

            }
        }

        private RouteSyncState MainSyncState =>
            _syncState?.Invoke() ?? RouteSyncState.Singleplayer;

        private bool MainSyncStateProblem =>
            MainSyncState == RouteSyncState.Fallback
            || MainSyncState == RouteSyncState.SendFailed;

        private string MainSyncStateLabel()
        {
            var state = MainSyncState;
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
            var frame = BuildMainFrame();

            _mainPane.Measure(MainBodyContentH, MainBodyViewportH);

            DrawMainEnable(b, mouse);
            DrawMainChips(b, mouse);

            DrawMainBody(b, mouse, frame);
        }

        // Тело под закреплёнными флажком и чипами: блок вне области не рисуется, поэтому прокрутка не наезжает на шапку.
        private void DrawMainBody(SpriteBatch b, Point mouse, MainFrame frame)
        {
            int y = MainBlockTop(MainBodyBlock.Caption);
            foreach (var block in MainBodyBlocks())
            {
                DrawMainBodyBlock(b, mouse, block, y, frame);
                y += MainBodyBlockH(block);
            }

            _mainPane.Draw(b, Frame);

            DrawMainPinnedRow(b, mouse, frame);
        }

        private void DrawMainBodyBlock(SpriteBatch b, Point mouse, MainBodyBlock block, int top,
            MainFrame frame)
        {
            switch (block)
            {
                case MainBodyBlock.Caption:
                    int rangeW = MainWorldRangeW;
                    DrawMainCaption(b, T("main.now.title"), MainLeft, top,
                        Math.Max(1, MainWidth - rangeW));
                    DrawMainWorldRange(b, rangeW);
                    break;
                case MainBodyBlock.World:
                    DrawMainWorld(b, frame);
                    break;
                case MainBodyBlock.NextCaption:
                    DrawMainCaption(b, T("main.next.title"), MainLeft, top, MainWidth);
                    break;
                case MainBodyBlock.Next:
                    DrawMainNext(b, top, frame);
                    break;
                case MainBodyBlock.Summary:
                    DrawMainSummary(b, top, frame);
                    break;
                case MainBodyBlock.Actions:
                    DrawMainActions(b, mouse, frame);
                    break;
            }
        }

        // Подпись секции: мелкий шрифт вместо dialogueFont, иначе панель не влезает в общие 660.
        private void DrawMainCaption(SpriteBatch b, string text, int x, int y, int width)
        {
            var rect = new Rectangle(x, y, width, MainCaptionH);
            if (!MainBodyFits(rect)) return;

            UiText.Draw(b, Game1.smallFont, text, rect,
                UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        // Включение мода отдельной плашкой: без него остальные блоки не имеют смысла.
        private void DrawMainEnable(SpriteBatch b, Point mouse)
        {
            var rect = MainToggleRect();
            bool hover = rect.Contains(mouse);
            UiTheme.DrawRowFill(b, rect, _state.EnableDisplay
                ? UiColors.Parchment
                : UiColors.RowCurrent);

            _mainTracker?.Draw(b, full => _hoverText = full);

            // Режим печатается справа от подписи флажка и не занимает отдельную строку.
            if (_state.EnableDisplay)
            {
                UiText.Draw(b, Game1.smallFont, MainModeLabel(),
                    new Rectangle(MainLeft + 44, rect.Y, Math.Max(1, MainWidth - 56), rect.Height),
                    UiColors.InkSoft, UiTextAlign.Right, 1f, true, 0.89f,
                    full => _hoverText = full);
                // Зарезервированная строка называет условия оповещений, пока мод включён.
                UiText.Draw(b, Game1.smallFont, MainAlertSetupLabel(), MainEnableHintRect(),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
                return;
            }

            string offHint = T("main.enable.offHint");
            UiText.Draw(b, Game1.smallFont,
                MainTextFits(offHint) ? offHint : T("main.enable.offHintShort"),
                MainEnableHintRect(), UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        // Позиция ленты: без неё три строки из семи выглядят полным списком.
        private void DrawMainWorldRange(SpriteBatch b, int rangeW)
        {
            int count = MainWorldCount;
            if (rangeW == 0) return;

            var rect = new Rectangle(MainLeft, MainWorldCaptionTop, MainWidth, MainCaptionH);
            if (!MainBodyFits(rect)) return;

            int scroll = UiMath.ClampScroll(_mainWorldScroll, MainWorldOtherCount, MainWorldOtherRows);
            int from = scroll + 1 + (MainWorldPinned ? 1 : 0);
            string label = T("main.now.range", new
            {
                from,
                to = Math.Min(from + MainWorldOtherRows - 1, count),
                total = count,
            });
            UiText.Draw(b, Game1.smallFont, label, rect,
                UiColors.Muted, UiTextAlign.Right, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        // Тихий режим из Settings или тишина до конца дня гасят все HUD-оповещения.
        private bool AlertsQuiet => _config.QuietMode || _state.QuietToday;

        private bool MainTextFits(string text) =>
            MainTabLayout.FitsWidth(MainHintW, MainLabelW(text), 0);

        // Порог, тишина и набор оповещений; на узкой панели хвосты отбрасываются по одному.
        private string MainAlertSetupLabel()
        {
            var names = MainAlertNames();
            if (names.Count == 0) return T("main.enable.pickHint");

            string threshold = T("main.enable.alerts", new { minutes = _config.DepartureAlertMinutes });
            string scope = _state.SelectedNpcNames.Count > 0
                ? T("main.enable.scopeSelected", new { count = names.Count })
                : T("main.enable.scopeTarget");
            string full = threshold + " · " + scope
                + (AlertsQuiet ? " · " + T("main.enable.quietOn") : string.Empty);
            if (MainTextFits(full)) return full;

            string shortLabel = threshold + " · " + scope;
            return MainTextFits(shortLabel) ? shortLabel : threshold;
        }

        private void DrawMainChips(SpriteBatch b, Point mouse)
        {
            for (int i = 0; i < 2; i++)
            {
                var rect = MainChipRect(i);
                bool hover = rect.Contains(mouse);
                UiTheme.DrawRowBox(b, rect, MainChipMuted(i)
                    ? UiColors.RowCurrent
                    : hover ? new Color(255, 236, 190) : Color.White);

                int x = rect.X + 12;
                int w = Math.Max(1, rect.Width - 24);
                bool caption = MainChipShowsCaption(i);
                if (caption)
                    UiText.Draw(b, Game1.smallFont, MainChipCaption(i),
                        new Rectangle(x, rect.Y + 6, w, MainLineH),
                        UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                        full => _hoverText = full);

                // Без заголовка значение стоит по центру плашки, а не в пустой нижней строке.
                UiText.Draw(b, Game1.smallFont, MainChipValue(i),
                    new Rectangle(x, caption ? rect.Y + 6 + MainLineH : rect.Y + (rect.Height - MainLineH) / 2,
                        w, MainLineH),
                    MainChipValueColor(i), UiTextAlign.Left, 1f, true, 0.87f,
                    full => _hoverText = full);

                if (hover) _hoverText = MainChipHint(i);
            }
        }

        private void DrawMainWorld(SpriteBatch b, MainFrame frame)
        {
            var names = frame.Names;
            if (names.Count == 0)
            {
                var lines = UiText.Wrap(Game1.smallFont, T("main.now.empty"), MainWidth);
                for (int i = 0; i < lines.Count && i < 2; i++)
                {
                    var rect = new Rectangle(MainLeft, MainWorldTop + i * MainLineH,
                        MainWidth, MainLineH);
                    if (!MainBodyFits(rect)) continue;

                    UiText.Draw(b, Game1.smallFont, lines[i], rect,
                        UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                        full => _hoverText = full);
                }

                return;
            }

            _mainWorldScroll = UiMath.ClampScroll(_mainWorldScroll, MainWorldOtherCount, MainWorldOtherRows);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            string targetNpc = frame.Target;
            int untilW = MainUntilWidth();
            int alertsOffW = names.Any(IsDepartureAlertMuted) ? MainAlertsOffW : 0;
            int shown = MainWorldPinned ? 1 : 0;

            int from = (MainWorldPinned ? 1 : 0) + _mainWorldScroll;
            for (int i = from; i < names.Count && shown < MainWorldRows; i++, shown++)
                DrawMainWorldSlot(b, i, shown, names, targetNpc, mouse, untilW, alertsOffW);

            if (!MainWorldScrollable) return;

            var track = MainWorldTrackRect();
            if (!MainBodyFits(track)) return;

            UiTheme.DrawScrollbar(b, track, UiMath.ThumbY(track.Y, track.Height,
                MainWorldThumbH(), _mainWorldScroll, MainWorldMaxScroll), MainWorldThumbH());
        }

        // Прокрутка тела не уносит цель: закреплённая строка дорисовывается поверх блоков у верха тела.
        private void DrawMainPinnedRow(SpriteBatch b, Point mouse, MainFrame frame)
        {
            var names = frame.Names;
            if (!MainWorldPinned || names.Count == 0) return;

            int untilW = MainUntilWidth();
            int alertsOffW = names.Any(IsDepartureAlertMuted) ? MainAlertsOffW : 0;
            DrawMainWorldSlot(b, 0, 0, names, frame.Target, mouse, untilW, alertsOffW);
        }

        private void DrawMainWorldSlot(SpriteBatch b, int index, int shown, List<string> names,
            string targetNpc, Point mouse, int untilW, int alertsOffW)
        {
            var row = MainWorldRowRect(shown);
            if (!MainBodyFits(row)) return;

            bool hover = row.Contains(mouse);
            bool target = string.Equals(names[index], targetNpc, StringComparison.Ordinal);
            UiTheme.DrawRowFill(b, row, hover ? UiColors.RowHover : UiColors.RowCurrent);
            if (target) UiTheme.DrawRowFrame(b, row, NpcRowFrameColor);
            if (hover) _hoverText = T(target ? "main.now.target.tip" : "main.now.makeTarget.tip");
            DrawMainWorldRow(b, row, names[index], untilW, alertsOffW);
        }

        private void DrawMainWorldRow(SpriteBatch b, Rectangle row, string npcName, int untilW,
            int alertsOffW)
        {
            var npc = _registry.FindNpc(npcName);

            var avatar = new Rectangle(row.X + 6, row.Y + (row.Height - MainAvatar) / 2,
                MainAvatar, MainAvatar);
            NpcAvatarDraw.TryDraw(b, npc, npc?.Portrait, avatar,
                preferPortrait: !_config.ShowGameFaces);

            int textX = avatar.Right + 12;
            int untilX = row.Right - untilW;
            int lineY = row.Y + 4;

            // Имя стоит первым и не отдаёт больше половины строки локации.
            int nameW = Math.Min(MainLabelW(npcName) + 2,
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

            string next = ScheduleDisplayHelper.GetNextChangeLabel(npc, _i18n)
                ?? T("inspect.scheduleFinished");
            bool muted = IsDepartureAlertMuted(npcName);
            int markW = muted ? alertsOffW : 0;

            UiText.Draw(b, Game1.smallFont, next,
                new Rectangle(textX, lineY + MainLineH,
                    Math.Max(1, row.Right - textX - markW), MainLineH),
                UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);

            if (!muted) return;

            UiText.Draw(b, Game1.smallFont, T("main.now.alertsOff"),
                new Rectangle(row.Right - markW, lineY + MainLineH, markW, MainLineH),
                UiColors.Muted, UiTextAlign.Right, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        private void DrawMainNext(SpriteBatch b, int top, MainFrame frame)
        {
            var rect = new Rectangle(MainLeft, top, MainWidth, MainNextH);
            if (!MainBodyFits(rect)) return;

            UiTheme.DrawRowBox(b, rect, Color.White);

            string text = frame.NextEvent;
            UiText.Draw(b, Game1.smallFont,
                text ?? T("main.next.none"),
                new Rectangle(rect.X + 16, rect.Y, rect.Width - 32, rect.Height),
                text == null ? UiColors.Muted : UiColors.Ink,
                UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        private void DrawMainSummary(SpriteBatch b, int top, MainFrame frame)
        {
            var plate = new Rectangle(MainLeft, top, MainWidth, MainSummaryH);
            if (!MainBodyFits(plate)) return;

            UiTheme.DrawRowFill(b, plate, UiColors.Parchment);

            UiText.Draw(b, Game1.smallFont, T("main.summary.title"),
                new Rectangle(MainLeft + 12, top + MainSummaryPad, MainWidth - 24,
                    MainCaptionH),
                UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);

            int y = top + MainSummaryPad + MainCaptionBlockH;
            if (MainSummaryRoutes)
            {
                string line = T("main.summary.routes", new
                {
                    ready = frame.ReadyRoutes,
                    total = frame.Names.Count,
                });
                if (frame.BrokenRoutes > 0)
                    line += T("main.summary.routesErrors", new { count = frame.BrokenRoutes });

                UiText.Draw(b, Game1.smallFont, line,
                    new Rectangle(MainLeft + 12, y, MainWidth - 24, MainLineH),
                    UiColors.Ink, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
                y += MainLineH;
            }

            if (!MainSummarySync) return;

            UiText.Draw(b, Game1.smallFont,
                T("main.summary.sync", new { state = MainSyncStateLabel() }),
                new Rectangle(MainLeft + 12, y, MainWidth - 24, MainLineH),
                MainSyncStateProblem ? new Color(146, 44, 30) : UiColors.InkSoft,
                UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        private Rectangle MainPickRect() =>
            new Rectangle(MainLeft, MainActionsTop, MainWidth, MainActionH);

        private void DrawMainActions(SpriteBatch b, Point mouse, MainFrame frame)
        {
            string npc = frame.Target;
            if (npc == null)
            {
                // Пустой выбор: одна кнопка ведёт туда, где выбирают жителей.
                var pick = MainPickRect();
                if (!MainBodyFits(pick)) return;

                bool pickHover = pick.Contains(mouse);
                UiTheme.DrawButton(b, pick, T("main.now.pick"), pickHover,
                    pickHover ? UiColors.Gold : UiColors.Ink);
                return;
            }

            string[] labels = MainActionLabels();
            for (int i = 0; i < labels.Length; i++)
            {
                var rect = MainActionRect(i);
                if (!MainBodyFits(rect)) continue;

                bool hover = rect.Contains(mouse);
                UiTheme.DrawButton(b, rect, labels[i], hover,
                    hover ? UiColors.Gold : MainActionColor(i));

                if (hover) _hoverText = MainActionHint(i);
            }
        }

        private static bool MainAlertsMutedAll(List<string> names, Func<string, bool> isMuted) =>
            names.Count > 0 && names.All(isMuted);

        private bool MainAlertsMutedAll(List<string> names) =>
            MainAlertsMutedAll(names, IsDepartureAlertMuted);

        // Кнопка и HUD говорят об одном наборе: выбранные NPC, а без выбора — цель ленты.
        private List<string> MainAlertNames() =>
            AlertScope.Resolve(_state.SelectedNpcNames, _state.CurrentNpcName);

        // Без цели кнопка оповещений тусклая: нажимать нечего, это и написано в подписи.
        private Color MainActionColor(int index) =>
            index == 2 && MainAlertNames().Count == 0 ? UiColors.Muted : UiColors.Ink;

        private string[] MainActionLabels() => new[]
        {
            T("main.btn.steps"),
            T("main.btn.deselect"),
            MainAlertLabel()
        };

        /// <summary>Подпись переключателя: действие и, если влезает, у скольких уже выключено.</summary>
        private string MainAlertLabel()
        {
            var names = MainAlertNames();
            if (names.Count == 0) return T("main.btn.alerts.noTarget");

            int muted = names.Count(IsDepartureAlertMuted);
            string action = T(muted == names.Count ? "main.btn.unmute.all" : "main.btn.mute.all");
            if (muted == 0) return action;

            string full = action + T("main.btn.alerts.mutedCount",
                new { muted, total = names.Count });
            return UiMeasure.Width(Game1.smallFont, full) <= MainActionRect(2).Width - 18
                ? full
                : action;
        }

        private string MainAlertHint()
        {
            var names = MainAlertNames();
            if (names.Count == 0) return T("main.btn.alerts.noTarget.tip");

            return T(MainAlertsMutedAll(names) ? "main.btn.unmute.tip" : "main.btn.mute.tip");
        }

        private string MainActionHint(int index)
        {
            switch (index)
            {
                case 0:  return T("main.btn.steps.tip");
                case 1:  return T("main.btn.deselect.tip");
                default: return MainAlertHint();
            }
        }

        // ── Действия чипов ────────────────────────────────────────────────────────────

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
            if (_mainTracker != null)
            {
                _interactive.Add((_mainTracker.Bounds, () => _mainTracker.Toggle(),
                    T("main.enable.tip")));
            }

            _interactive.Add((MainChipRect(0), ToggleMainRouteMode, MainChipHint(0)));
            _interactive.Add((MainChipRect(1), ToggleMainStepMode, MainChipHint(1)));

            // Строка ленты выбирает цель кнопок: иначе действия бьют по невидимому NPC.
            var names = MainWorldNames();
            string targetNpc = MainSelectedNpc();
            int shown = 0;
            if (MainWorldPinned)
            {
                AddMainWorldHit(names, 0, 0, targetNpc);
                shown = 1;
            }

            int from = (MainWorldPinned ? 1 : 0) + _mainWorldScroll;
            for (int i = from; i < names.Count && shown < MainWorldRows; i++, shown++)
                AddMainWorldHit(names, i, shown, targetNpc);

            // Дорожка листает ленту с геймпада и клавиатуры: половины вверх и вниз.
            if (MainWorldScrollable)
            {
                var track = MainWorldTrackRect();
                int half = Math.Max(24, track.Height / 2);
                AddMainBodyHit(new Rectangle(track.X - 4, track.Y, track.Width + 8, half),
                    () => ScrollMainWorld(-1), T("main.scroll.up"));
                AddMainBodyHit(new Rectangle(track.X - 4, track.Y + half,
                    track.Width + 8, track.Height - half),
                    () => ScrollMainWorld(1), T("main.scroll.down"));
            }

            // Тело прокручивается с геймпада и клавиатуры половинами полосы у края панели.
            if (_mainPane.Scrollable)
            {
                var page = _mainPane.Track(Frame);
                int half = Math.Max(24, page.Height / 2);
                _interactive.Add((new Rectangle(page.X, page.Y, page.Width, half),
                    () => ScrollMainBody(-ScrollPane.Step), T("main.page.up")));
                _interactive.Add((new Rectangle(page.X, page.Y + half, page.Width, page.Height - half),
                    () => ScrollMainBody(ScrollPane.Step), T("main.page.down")));
            }

            string npc = MainSelectedNpc();
            if (npc == null)
            {
                AddMainBodyHit(MainPickRect(), () => SwitchTab(TabNpc), null);
                return;
            }

            AddMainBodyHit(MainActionRect(0), () => MainOpenSteps(MainSelectedNpc()),
                MainActionHint(0));
            AddMainBodyHit(MainActionRect(1), () => MainDeselect(MainSelectedNpc()),
                MainActionHint(1));
            AddMainBodyHit(MainActionRect(2), ToggleMainAlerts, MainActionHint(2));
        }

        // Строка ленты выбирает цель кнопок: иначе действия бьют по невидимому NPC.
        private void AddMainWorldHit(List<string> names, int index, int shown, string targetNpc)
        {
            bool target = string.Equals(names[index], targetNpc, StringComparison.Ordinal);
            AddMainBodyHit(MainWorldRowRect(shown), () => SetMainTarget(names[index]),
                T(target ? "main.now.target.tip" : "main.now.makeTarget.tip"));
        }

        // Клик и фокус ловят только видимую часть тела: прокрученное за край не участвует.
        private void AddMainBodyHit(Rectangle rect, Action action, string hint)
        {
            if (MainBodyFits(rect)) _interactive.Add((rect, action, hint));
        }

        private void ScrollMainBody(int delta)
        {
            if (!_mainPane.ScrollBy(delta)) return;

            RebuildInteractive();
        }

        /// <summary>Стрелки и геймпад водят цель по ленте: выбранная строка всегда видна.</summary>
        private void MoveMainTarget(int delta)
        {
            // Шаг идёт по порядку ухода, а не по закреплённому: иначе первый шаг возвращал бы предыдущую цель.
            var names = MainTabLayout.OrderRows(MainWorldEntries(), null);
            if (names.Count == 0 || delta == 0) return;

            int index = names.IndexOf(MainSelectedNpc());
            if (index < 0) index = 0;
            int next = Math.Max(0, Math.Min(names.Count - 1, index + delta));
            if (next == index) return;

            SetMainTarget(names[next]);
            EnsureMainRowVisible(0);
            Game1.playSound("smallSelect");
        }

        // Лента могла уехать за верх тела: цель подводит её обратно, не трогая прокрутку без нужды.
        private void EnsureMainRowVisible(int shown)
        {
            if (shown < 0) return;

            var row = MainWorldRowRect(shown);
            var view = MainBodyViewport;
            int target = _mainPane.Offset;
            if (row.Top < view.Top) target += row.Top - view.Top;
            else if (row.Bottom > view.Bottom) target += row.Bottom - view.Bottom;

            if (_mainPane.SetOffset(target)) RebuildInteractive();
        }

        /// <summary>Клик по строке делает этого NPC целью кнопок вкладки.</summary>
        private void SetMainTarget(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;
            if (string.Equals(npc, _state.CurrentNpcName, StringComparison.Ordinal)) return;

            _state.CurrentNpcName = npc;
            _state.SwitchTargetNPC = _state.SelectedNpcNames.Count > 0;
            _tiles.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
            RebuildInteractive();
        }

        /// <summary>Одно действие на весь набор оповещений: выключить всем, пока есть включённые, иначе включить.</summary>
        private void ToggleMainAlerts()
        {
            var names = MainAlertNames();
            if (names.Count == 0) return;

            bool mute = !MainAlertsMutedAll(names);
            foreach (string name in names)
            {
                if (IsDepartureAlertMuted(name) == mute) continue;
                ToggleDepartureAlertMuted(name);
            }

            RebuildInteractive();
        }

        // ── Обработка кликов ──────────────────────────────────────────────────────────

        private void ClickMain(int x, int y, bool playSound)
        {
            if (_mainTracker != null && _mainTracker.ContainsPoint(x, y))
            {
                _mainTracker.Toggle();
                if (playSound) Game1.playSound("drumkit6");
                RebuildInteractive();
                return;
            }

            for (int i = 0; i < 2; i++)
            {
                if (!MainChipRect(i).Contains(x, y)) continue;

                if (i == 0) ToggleMainRouteMode();
                else ToggleMainStepMode();

                if (playSound) Game1.playSound("smallSelect");
                RebuildInteractive();
                return;
            }

            // Полоса прокрутки ленты: перетаскивание бегунка, как в списке NPC.
            if (MainWorldScrollable && MainWorldTrackRect().Contains(x, y))
            {
                _mainWorldDragging = true;
                ApplyMainWorldScrollFromY(y);
                return;
            }

            // Клик по строке ленты: этот NPC становится целью кнопок.
            var names = MainWorldNames();
            int shown = 0;
            if (MainWorldPinned && MainWorldRowRect(0).Contains(x, y))
            {
                SetMainTarget(names[0]);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (MainWorldPinned) shown = 1;

            int from = (MainWorldPinned ? 1 : 0) + _mainWorldScroll;
            for (int i = from; i < names.Count && shown < MainWorldRows; i++, shown++)
            {
                if (!MainWorldRowRect(shown).Contains(x, y)) continue;

                SetMainTarget(names[i]);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            string npc = MainSelectedNpc();
            if (npc == null)
            {
                if (MainPickRect().Contains(x, y)) SwitchTab(TabNpc);
                return;
            }

            for (int i = 0; i < 3; i++)
            {
                if (!MainActionRect(i).Contains(x, y)) continue;

                if (i == 0)
                {
                    MainOpenSteps(npc);
                }
                else if (i == 1)
                {
                    MainDeselect(npc);
                    if (playSound) Game1.playSound("smallSelect");
                }
                else
                {
                    ToggleMainAlerts();
                    if (playSound) Game1.playSound("smallSelect");
                }

                return;
            }
        }
    }
}
