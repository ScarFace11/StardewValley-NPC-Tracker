using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Жители»: текущая локация, ближайший уход и кто здесь сейчас.</summary>
    public partial class TrackingMenu
    {
        // ── Раскладка ─────────────────────────────────────────────────────────────────
        // Большая таблица — то же окно, но выше: ширину не меняет, снизу места больше.
        private int MainLeft  => MainTableOpen ? MainTablePanelRect().X + 18 : Frame.Left;
        private int MainRight => MainTableOpen ? MainTablePanelRect().Right - 18 : Frame.Right;
        private int MainWidth => Math.Max(1, MainRight - MainLeft);
        // Иконка набора стоит слева от названия: ванильные карта, социум и сердечко дружбы.
        private const int MAIN_TITLE_ICON = 32;
        private int MainTitleLeft => MainLeft + (MainTableOpen ? 0 : MAIN_TITLE_ICON + 8);
        // Справа в шапке стоят «сейчас» и кнопка возврата: ширину названия задаёт ближний из них.
        private int MainHeaderWidth
        {
            get
            {
                if (!MainTableOpen) return Math.Max(1, MainWidth - (MainTitleLeft - MainLeft));
                if (MainNowLabelRect() is Rectangle now) return Math.Max(1, now.X - MainGap - MainLeft);

                return Math.Max(1, MainTableCollapseRect().X - MainGap * 2 - MainLeft);
            }
        }
        // Ширина складывается из частей: отступ, стрелка 2x, зазор, подпись, отступ и запас на округление шрифта.
        private const int MAIN_COLLAPSE_PAD = 10;
        private const int MAIN_COLLAPSE_ICON = 24;
        private const int MAIN_COLLAPSE_GAP = 6;
        private int MainCollapseW => MainLabelW(T("main.table.collapse"))
            + MAIN_COLLAPSE_PAD * 2 + MAIN_COLLAPSE_ICON + MAIN_COLLAPSE_GAP + 2;
        // Первые подписи сидят чуть выше общей рамки контента, чтобы не упираться в заголовок окна.
        // В развёрнутой панели шапка отступает от кромки: снизу всё равно остаётся запас.
        private int MainContentTop => MainTableOpen
            ? MainTablePanelRect().Y + 24
            : Math.Max(Frame.Panel.Y + 26, Frame.Top - 14);
        // Время уходит к самой кромке окна: над ним остаётся место списку.
        private int MainBottom => MainTableOpen
            ? MainTablePanelRect().Bottom - 12
            : Frame.Panel.Bottom - 12;

        private int MainLineH  => Math.Max(24, UiMetrics.SmallLineH);
        private int MainTitleH => Math.Max(28, UiMetrics.DialogueLineH);
        private int MainGap    => Math.Max(6, UiMetrics.Gap - 2);
        private int MainAvatar => Math.Max(28, UiMetrics.SmallH + 4);
        // Запас по высоте нужен рамке выделения, но в тесном окне лишние 8 px съедают целую строку.
        private int MainRowH => MainLineH * 2 + 10;
        // Отступы держат рамку выделения внутри таблицы, не наезжая на её деревянный край.
        private const int MAIN_ROW_PAD_LEFT = 14;
        private const int MAIN_ROW_PAD_RIGHT = 14;
        private const int MAIN_ROW_FRAME = 3;
        private const int MAIN_ROW_FRAME_INSET_X = 10;
        private const int MAIN_ROW_FRAME_INSET_Y = 4;
        // Две строки вместо трёх: карточка и две строки списка должны помещаться вместе.
        private int MainCardH => Math.Max(MainLineH * 2 + MainGap, UiMetrics.SmallH + 18);
        private int MainScopeFieldH => Math.Max(36, UiMetrics.SmallH + 14);
        private static readonly string[] MainScopeKeys =
            { "main.scope.here", "main.scope.all", "main.scope.selected" };
        private const int MAIN_SCROLLBAR_W = 20;
        // Просвет между соседними строками: он же отступ жёлоба от краёв списка.
        private const int MAIN_ROW_GAP = 4;
        // Малый отступ сверху: первая строка не липнет к деревянной плашке.
        private const int MAIN_TABLE_TOP_PAD = 6;
        // Жёлоб плюс просвет: строка не заходит под полосу прокрутки.
        private const int MAIN_LIST_RESERVE = MAIN_SCROLLBAR_W + 10;
        private const int MAIN_ROW_SCROLL_GAP = MAIN_SCROLLBAR_W + 8;
        private const int MAIN_LIST_MAX_ROWS = 14;
        private const int MAIN_TABLE_BUTTON = 32;
        private const int MAIN_TABLE_MAX_ROWS = 30;

        // В большой таблице шапки нет: строка названия стоит первой.
        private int MainKickerH => MainTableOpen ? 0 : MainLineH;

        // Верх: подпись и сводка в одной строке, ниже название места, дальше кнопки режимов.
        private int MainPlaceKickerTop => MainContentTop;
        private int MainPlaceTitleTop => MainPlaceKickerTop + MainKickerH;
        private int MainModeTop => MainPlaceTitleTop + MainTitleH + MainGap;
        private int MainModeH => Math.Max(MainScopeFieldH, UiTheme.SliderTrackH);
        private int MainNextTop => MainModeTop + MainModeH + MainGap;
        private int MainListHeaderH => Math.Max(MainLineH, MainScopeFieldH);

        // Поле режима не меняет ширину при смене подписи: меряется по всем вариантам.
        private int MainScopeFieldW
        {
            get
            {
                float widest = 0f;
                foreach (string key in MainScopeKeys)
                    widest = Math.Max(widest, UiMeasure.Width(Game1.smallFont, T(key)));

                int max = Math.Max(1, MainWidth - 120);
                return Math.Min((int)Math.Ceiling(widest) + 76, max);
            }
        }
        private int MainTimeBarH => Math.Max(MainModeH, UiMetrics.ButtonRowH);
        private int MainTimeBarTop => MainBottom - MainTimeBarH;

        private int _mainWorldScroll;
        private bool _mainWorldDragging;
        private bool MainTableOpen
        {
            get => _state.MainTableExpanded;
            set => _state.MainTableExpanded = value;
        }
        private List<MainPresenceRow> _mainAllRows;
        private int _mainAllTime = -1;
        private int _mainAllDay = -1;
        private int _mainAllRevision = -1;
        private bool _mainScopeDropdownOpen;
        private int _mainScopeDropdownIndex;
        private int _mainScopeDropdownScroll;
        private readonly List<MainScope> _mainScopeDropdownValues = new List<MainScope>();
        // Режим вкладки живёт в ModState: меню открывается в том виде, в котором его оставили.
        private MainViewMode MainMode
        {
            get => _state.MainViewMode;
            set => _state.MainViewMode = value;
        }
        private bool _mainTimeDragging;
        private List<MainPresenceRow> _mainTimeRows;
        private int _mainTimeRowsTime = -1;
        private int _mainTimeRowsDay = -1;
        private int _mainTimeRowsRevision = -1;

        // Расписания зависят от дня недели: одного времени суток для кеша мало.
        private static int MainCacheDay => Game1.Date.TotalDays;
        private const int MAIN_TIME_START_MINUTES = 360;
        private const int MAIN_TIME_END_MINUTES = 1560;
        private const int MAIN_TIME_STEP_MINUTES = 10;
        private const int MAIN_TIME_STEPS =
            (MAIN_TIME_END_MINUTES - MAIN_TIME_START_MINUTES) / MAIN_TIME_STEP_MINUTES;

        private static readonly MainViewMode[] MainModeOrder =
            { MainViewMode.Schedule, MainViewMode.AtTime, MainViewMode.Location };

        private int MainWorldCount => BuildMainFrame().Rows.Count;

        private int MainListWidthFor(MainFrame frame) =>
            frame.MaxScroll > 0 ? Math.Max(1, frame.ListWidth - MAIN_LIST_RESERVE) : frame.ListWidth;

        // Узкая таблица центрируется в контенте: слева и справа остаётся одинаковый отступ.
        private int MainListOffsetFor(MainFrame frame) =>
            Math.Max(0, (MainWidth - MainListWidthFor(frame)) / 2);

        private int MainListBottomFor(MainViewMode mode) =>
            (mode == MainViewMode.AtTime ? MainTimeBarTop - MainGap : MainBottom - MainGap);

        private int MainListHFor(MainFrame frame) => Math.Max(0, frame.ListBottom - frame.ListTop);

        private int MainRowWidthFor(MainFrame frame) =>
            Math.Max(1, MainListWidthFor(frame) - (frame.MaxScroll > 0 ? MAIN_ROW_SCROLL_GAP : 0));

        private Rectangle MainWorldRowRect(MainFrame frame, int shown) =>
            new Rectangle(frame.ListLeft + MainListOffsetFor(frame),
                frame.ListTop + shown * MainRowH,
                MainRowWidthFor(frame), MainRowH - MAIN_ROW_GAP);

        // Рамка выделения вписана в строку с отступом от её краёв.
        private static Rectangle MainRowFrameRect(Rectangle row) =>
            new Rectangle(row.X + MAIN_ROW_FRAME_INSET_X, row.Y + MAIN_ROW_FRAME_INSET_Y,
                Math.Max(1, row.Width - MAIN_ROW_FRAME_INSET_X * 2),
                Math.Max(1, row.Height - MAIN_ROW_FRAME_INSET_Y * 2));

        private Rectangle MainWorldTrackRect(MainFrame frame)
        {
            int height = Math.Min(MainListHFor(frame),
                frame.Shown * MainRowH - MAIN_ROW_GAP);
            int x = frame.ListLeft + MainListOffsetFor(frame)
                + MainListWidthFor(frame) - MAIN_SCROLLBAR_W - MAIN_ROW_GAP;
            return new Rectangle(x, frame.ListTop + MAIN_ROW_GAP, MAIN_SCROLLBAR_W,
                Math.Max(1, height - MAIN_ROW_GAP * 2));
        }

        private int MainWorldThumbH(MainFrame frame) =>
            UiMath.ThumbHeight(MainWorldTrackRect(frame).Height,
                Math.Max(1, frame.Rows.Count), frame.Shown, 28);

        private void ScrollMainWorld(MainFrame frame, int delta) =>
            _mainWorldScroll = UiMath.ClampScroll(_mainWorldScroll + delta,
                frame.Rows.Count, frame.Shown);

        // Действие геймпада живёт дольше снимка: для него кадр берётся заново.
        private void ScrollMainWorld(int delta) => ScrollMainWorld(BuildMainFrame(), delta);

        private void ApplyMainWorldScrollFromY(int y)
        {
            var frame = BuildMainFrame();
            var track = MainWorldTrackRect(frame);
            if (track.Height <= 0) return;

            _mainWorldScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                MainWorldThumbH(frame), frame.MaxScroll);
        }

        // ── Режим списка ──────────────────────────────────────────────────────────────

        private MainScope MainScopeNow => _state.MainListScope;

        private int MainViewTime => _state.MainViewTime > 0
            ? _state.MainViewTime
            : MainTimeFromIndex(MainTimeIndexFor(Game1.timeOfDay));

        private static int MainTimeIndexFor(int time) =>
            Math.Clamp((ScheduleTime.ToMinutes(time) - MAIN_TIME_START_MINUTES)
                / MAIN_TIME_STEP_MINUTES, 0, MAIN_TIME_STEPS);

        private static int MainTimeFromIndex(int index) =>
            ScheduleTime.FromMinutesOfDay(MAIN_TIME_START_MINUTES
                + Math.Clamp(index, 0, MAIN_TIME_STEPS) * MAIN_TIME_STEP_MINUTES);

        private void SetMainViewMode(MainViewMode mode)
        {
            if (MainMode == mode) return;

            MainMode = mode;
            _mainWorldScroll = 0;
            CloseMainScopeDropdown(false);
            CloseMainLocationDropdown(false);
            RebuildInteractive();
        }

        private void SetMainViewTime(int index)
        {
            _state.MainViewTime = MainTimeFromIndex(index);
            bool modeChanged = MainMode != MainViewMode.AtTime;
            MainMode = MainViewMode.AtTime;
            _mainWorldScroll = 0;
            if (modeChanged)
            {
                CloseMainScopeDropdown(false);
                CloseMainLocationDropdown(false);
                RebuildInteractive();
            }
        }

        private string MainScopeLabelFor(MainScope scope) => scope switch
        {
            MainScope.All => T("main.scope.all"),
            MainScope.Selected => T("main.scope.selected"),
            _ => T("main.scope.here"),
        };

        private string MainModeLabel(MainViewMode mode) => mode switch
        {
            MainViewMode.AtTime => T("main.mode.time"),
            MainViewMode.Location => T("main.mode.location"),
            _ => T("main.mode.schedule"),
        };

        private string MainModeTipKey(MainViewMode mode) => mode switch
        {
            MainViewMode.AtTime => "main.mode.time.tip",
            MainViewMode.Location => "main.mode.location.tip",
            _ => "main.mode.schedule.tip",
        };

        // Все три режима доступны всегда: «избранные» показывают пустое состояние, пока никто не выбран.
        private static List<MainScope> MainScopeChoices() =>
            new List<MainScope> { MainScope.Here, MainScope.All, MainScope.Selected };

        // Поле над списком: одно и то же место для фильтра и для выбора локации.
        private int MainListHeaderRight => MainRight;

        private Rectangle MainListFieldRect(int width, MainFrame frame) =>
            new Rectangle(MainListFieldRight(frame) - width,
                frame.ListHeaderTop + (MainListHeaderH - MainScopeFieldH) / 2,
                width, MainScopeFieldH);

        private Rectangle MainScopeFieldRect(MainFrame frame) =>
            MainListFieldRect(MainScopeFieldW, frame);

        private int MainTimeLabelW => Math.Max(44, MainLabelW("00:00") + 8);

        // Каждая кнопка режима получает ширину своей подписи: равные трети резали «Расписание».
        private int MainModeWidthFor(MainViewMode mode) =>
            Math.Max(64, MainLabelW(MainModeLabel(mode)) + 26);

        private int[] MainModeWidths()
        {
            var widths = new int[MainModeOrder.Length];
            int total = (widths.Length - 1) * MainGap;
            for (int i = 0; i < widths.Length; i++)
            {
                widths[i] = MainModeWidthFor(MainModeOrder[i]);
                total += widths[i];
            }

            if (total <= MainWidth) return widths;

            // Узкое окно: ширины сжимаются по подписи, но кнопка остаётся нажимаемой.
            int available = Math.Max(widths.Length, MainWidth - (widths.Length - 1) * MainGap);
            int sum = 0;
            foreach (int width in widths) sum += width;
            for (int i = 0; i < widths.Length; i++)
                widths[i] = Math.Max(1, widths[i] * available / Math.Max(1, sum));

            return widths;
        }

        // Кнопки разной ширины стоят группой по центру, а не у левого края.
        private Rectangle MainModeRect(int slot)
        {
            var widths = MainModeWidths();
            int total = (widths.Length - 1) * MainGap;
            foreach (int width in widths) total += width;

            int left = MainLeft + Math.Max(0, (MainWidth - total) / 2);
            for (int i = 0; i < slot; i++) left += widths[i] + MainGap;

            return new Rectangle(left, MainModeTop, widths[slot], MainModeH);
        }

        // Кроссбар — нижняя строка кадра: вкладки или развёрнутой панели.
        private Rectangle MainTimeBarRect() =>
            new Rectangle(MainLeft, MainTimeBarTop, MainWidth, MainTimeBarH);

        // Текущее время есть и кнопкой в полосе, и кликабельным ярлыком в шапке.
        private int MainNowButtonW => MainLabelW(T("main.time.now.button")) + 20;

        private bool MainNowButtonVisible =>
            MainWidth - MainTimeLabelW - MainGap - MainNowButtonW - MainGap >= 120;

        private Rectangle MainNowButtonRect()
        {
            var bar = MainTimeBarRect();
            return new Rectangle(bar.X, bar.Y + (bar.Height - MainScopeFieldH) / 2,
                MainNowButtonW, MainScopeFieldH);
        }

        private int MainNowLabelW => MainLabelW(T("main.time.now",
            new { time = DisplayText.Time(Game1.timeOfDay) })) + 2;

        // В развёрнутой таблице ярлык сидит в строке названия, перед кнопкой возврата.
        private Rectangle? MainNowLabelRect()
        {
            if (!MainTableOpen || MainMode != MainViewMode.AtTime) return null;

            var button = MainTableCollapseRect();
            int x = button.X - MainGap * 2 - MainNowLabelW;
            // Узкая панель оставляет место названию: ярлык не рисуется, время двигают ползунком.
            if (x - MainGap - MainLeft < 90) return null;

            return new Rectangle(x, MainPlaceTitleTop + (MainTitleH - MainLineH) / 2,
                MainNowLabelW, MainLineH);
        }

        // На вкладке то же время стоит в верхней строке справа, где кончается сводка.
        private Rectangle? MainNowSummaryRect()
        {
            if (MainTableOpen || MainMode != MainViewMode.AtTime) return null;

            return new Rectangle(MainRight - MainNowLabelW, MainPlaceKickerTop,
                MainNowLabelW, MainLineH);
        }

        private Rectangle MainTimeSliderTrackRect()
        {
            var bar = MainTimeBarRect();
            int left = MainNowButtonVisible ? MainNowButtonW + MainGap : 0;
            int width = Math.Max(1, bar.Width - left - MainTimeLabelW - MainGap);
            return new Rectangle(bar.X + left, bar.Y + (bar.Height - UiTheme.SliderTrackH) / 2,
                width, UiTheme.SliderTrackH);
        }

        private Rectangle MainTimeSliderHitRect()
        {
            var track = MainTimeSliderTrackRect();
            return new Rectangle(track.X - 4, track.Y - 6, track.Width + 8,
                track.Height + 12);
        }

        // Бегунок ходит центром по жёлобу: крайние шаги не прячутся под его половиной.
        private int MainTimeThumbX()
        {
            var track = MainTimeSliderTrackRect();
            return UiMath.SliderThumbCenterX(track.X, track.Width, UiTheme.SliderKnobW,
                MainTimeIndexFor(MainViewTime), MAIN_TIME_STEPS);
        }

        private void ApplyMainTimeX(int mouseX)
        {
            var track = MainTimeSliderTrackRect();
            SetMainViewTime(UiMath.SliderIndexAt(mouseX, track.X, track.Width,
                UiTheme.SliderKnobW, MAIN_TIME_STEPS));
        }

        private void ShiftMainTime(int delta)
        {
            SetMainViewTime(Math.Clamp(MainTimeIndexFor(MainViewTime) + delta, 0, MAIN_TIME_STEPS));
        }

        // Возврат к текущему часу с ярлыка «сейчас» в шапке.
        private void SetMainViewTimeNow() =>
            SetMainViewTime(MainTimeIndexFor(Game1.timeOfDay));

        private Rectangle MainScopeDropdownRect(MainFrame frame) =>
            DropdownLayout.ListRect(MainScopeFieldRect(frame), _mainScopeDropdownValues.Count, Frame);

        private int MainScopeDropdownRows(MainFrame frame) =>
            DropdownLayout.VisibleRows(MainScopeDropdownRect(frame));

        private int MainScopeDropdownMaxScroll(MainFrame frame) =>
            UiMath.ScrollMax(_mainScopeDropdownValues.Count, MainScopeDropdownRows(frame));

        private void ToggleMainScopeDropdown()
        {
            if (_mainScopeDropdownOpen)
            {
                CloseMainScopeDropdown();
                return;
            }

            CloseMainLocationDropdown(false);
            _mainScopeDropdownValues.Clear();
            _mainScopeDropdownValues.AddRange(MainScopeChoices());
            _mainScopeDropdownIndex = Math.Max(0,
                _mainScopeDropdownValues.IndexOf(MainScopeNow));
            _mainScopeDropdownScroll = 0;
            _mainScopeDropdownOpen = true;
            RebuildInteractive();
        }

        private void CloseMainScopeDropdown(bool rebuild = true)
        {
            if (!_mainScopeDropdownOpen) return;

            _mainScopeDropdownOpen = false;
            _mainScopeDropdownValues.Clear();
            _mainScopeDropdownScroll = 0;
            if (rebuild) RebuildInteractive();
        }

        private void MoveMainScopeDropdown(MainFrame frame, int delta)
        {
            if (!_mainScopeDropdownOpen || _mainScopeDropdownValues.Count == 0) return;

            _mainScopeDropdownIndex = UiMath.WrapIndex(_mainScopeDropdownIndex, delta,
                _mainScopeDropdownValues.Count);
            EnsureMainScopeDropdownVisible(frame);
            Game1.playSound("smallSelect");
        }

        private void EnsureMainScopeDropdownVisible(MainFrame frame)
        {
            int rows = MainScopeDropdownRows(frame);
            if (_mainScopeDropdownIndex < _mainScopeDropdownScroll)
                _mainScopeDropdownScroll = _mainScopeDropdownIndex;
            else if (_mainScopeDropdownIndex >= _mainScopeDropdownScroll + rows)
                _mainScopeDropdownScroll = _mainScopeDropdownIndex - rows + 1;

            _mainScopeDropdownScroll = UiMath.ClampScroll(_mainScopeDropdownScroll,
                _mainScopeDropdownValues.Count, rows);
        }

        private void ApplyMainScope(int index)
        {
            if (!_mainScopeDropdownOpen || index < 0
                || index >= _mainScopeDropdownValues.Count) return;

            _state.MainListScope = _mainScopeDropdownValues[index];
            _mainWorldScroll = 0;
            CloseMainScopeDropdown();
        }

        private bool ClickMainScopeDropdown(MainFrame frame, int x, int y)
        {
            if (!_mainScopeDropdownOpen) return false;

            var list = MainScopeDropdownRect(frame);
            if (list.Contains(x, y))
            {
                int row = (y - list.Y - 4) / DropdownLayout.RowH;
                int index = _mainScopeDropdownScroll + row;
                if (row >= 0 && row < MainScopeDropdownRows(frame)
                    && index < _mainScopeDropdownValues.Count)
                    ApplyMainScope(index);
                return true;
            }

            CloseMainScopeDropdown();
            return true;
        }

        private bool HandleMainScopeDropdownKey(MainFrame frame, Keys key)
        {
            if (!_mainScopeDropdownOpen) return false;

            switch (key)
            {
                case Keys.Up:   MoveMainScopeDropdown(frame, -1); return true;
                case Keys.Down: MoveMainScopeDropdown(frame, +1); return true;
                case Keys.Enter:
                case Keys.Space: ApplyMainScope(_mainScopeDropdownIndex); return true;
                case Keys.Escape: CloseMainScopeDropdown(); return true;
                case Keys.Tab: CloseMainScopeDropdown(); return false;
                default: return false;
            }
        }

        // ── Данные ────────────────────────────────────────────────────────────────────

        private List<MainPresenceRow> MainRows(MainScope scope, List<MainPresenceRow> here)
        {
            if (scope == MainScope.All) return OrderMainRows(MainAllRows());
            if (scope == MainScope.Selected) return OrderMainRows(MainSelectedRows());
            return OrderMainRows(here);
        }

        // Кеш проекции на выбранное время: BuildSchedule не пересчитывается при каждом кадре.
        private List<MainPresenceRow> MainTimeRows(int time)
        {
            int revision = _registry.Store.Revision;
            if (_mainTimeRows != null && _mainTimeRowsTime == time
                && _mainTimeRowsDay == MainCacheDay && _mainTimeRowsRevision == revision)
                return _mainTimeRows;

            var rows = new List<MainPresenceRow>();
            if (_registry.GameNpcs == null) return rows;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name == null || !seen.Add(npc.Name)) continue;

                var spans = TileInspectProvider.BuildSchedule(_registry, _state, npc, npc.Name,
                    preferSelectedVariant: false);
                if (!ScheduleSpanPicker.TryGetStay(spans, time, out string location,
                        out int endTime, out string destination))
                {
                    // Без спана на выбранный час житель не исчезает: место просто неизвестно.
                    rows.Add(new MainPresenceRow(npc.Name, null, 0, null,
                        MainRowKind.UnknownLocation));
                    continue;
                }

                rows.Add(new MainPresenceRow(npc.Name, null, endTime, destination,
                    MainRowKind.Here, location));
            }

            _mainTimeRows = rows;
            _mainTimeRowsTime = time;
            _mainTimeRowsDay = MainCacheDay;
            _mainTimeRowsRevision = revision;
            return _mainTimeRows;
        }

        private List<MainPresenceRow> MainTimeRowsForScope(MainScope scope, int time)
        {
            var all = MainTimeRows(time);
            if (scope == MainScope.All) return OrderMainTimeRows(all, time);
            if (scope == MainScope.Selected)
                return OrderMainTimeRows(all.Where(row => MainIsSelected(row.NpcName)), time);

            string current = Game1.currentLocation?.Name;
            if (string.IsNullOrEmpty(current)) return new List<MainPresenceRow>();

            return OrderMainTimeRows(
                all.Where(row => SameLocation(row.Location, current)), time);
        }

        // Порядок только по ближайшей смене точки: выбор жителя не переставляет строки.
        private List<MainPresenceRow> OrderMainTimeRows(IEnumerable<MainPresenceRow> rows, int time) =>
            MainTabLayout.OrderTimeRows(rows, time, null);

        // Карточка режима времени показывает выбранного жителя, а не безликий счётчик.
        private static MainPresenceRow MainTimeCardRow(List<MainPresenceRow> rows, string target)
        {
            foreach (var row in rows)
                if (string.Equals(row.NpcName, target, StringComparison.Ordinal)) return row;

            return rows.Count > 0 ? rows[0] : default(MainPresenceRow);
        }

        // Порядок строгий, по ближайшей смене точки: клик по строке больше не переставляет её вверх.
        private List<MainPresenceRow> OrderMainRows(List<MainPresenceRow> rows)
        {
            var byName = new Dictionary<string, MainPresenceRow>(StringComparer.Ordinal);
            var entries = new List<KeyValuePair<string, int>>(rows.Count);
            foreach (var row in rows)
            {
                if (byName.ContainsKey(row.NpcName)) continue;

                byName.Add(row.NpcName, row);
                entries.Add(new KeyValuePair<string, int>(row.NpcName,
                    MainTabLayout.StaySortKey(row.MinutesLeft)));
            }

            var ordered = new List<MainPresenceRow>(entries.Count);
            foreach (string name in MainTabLayout.OrderRows(entries, null))
                ordered.Add(byName[name]);
            return ordered;
        }

        private List<MainPresenceRow> MainHereRows()
        {
            var rows = new List<MainPresenceRow>();
            string location = Game1.currentLocation?.Name;
            foreach (string name in CurrentLocationNpcNames())
            {
                string npcLocation = _registry.FindNpc(name)?.currentLocation?.Name;
                if (string.IsNullOrEmpty(npcLocation)) npcLocation = location;
                rows.Add(BuildMainPresenceRow(name, npcLocation));
            }

            return rows;
        }

        // Все известные жители: список листается, поэтому в него попадает и тот, кто ещё не уходит.
        private List<MainPresenceRow> MainAllRows()
        {
            int revision = _registry.Store.Revision;
            if (_mainAllRows != null && _mainAllTime == Game1.timeOfDay
                && _mainAllDay == MainCacheDay && _mainAllRevision == revision)
                return _mainAllRows;

            var rows = new List<MainPresenceRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (_registry.GameNpcs != null)
            {
                foreach (var npc in _registry.GameNpcs)
                {
                    if (npc?.Name == null || !seen.Add(npc.Name)) continue;

                    string location = npc.currentLocation?.Name;
                    if (string.IsNullOrEmpty(location)) continue;

                    rows.Add(BuildMainPresenceRow(npc.Name, location));
                }
            }

            _mainAllRows = rows;
            _mainAllTime = Game1.timeOfDay;
            _mainAllDay = MainCacheDay;
            _mainAllRevision = revision;
            return _mainAllRows;
        }

        private List<MainPresenceRow> MainSelectedRows()
        {
            var rows = new List<MainPresenceRow>();
            foreach (string name in _state.SelectedNpcNames)
            {
                // Без локации житель остаётся в списке: иначе выбор выглядит пустым.
                string location = _registry.FindNpc(name)?.currentLocation?.Name;
                rows.Add(BuildMainPresenceRow(name, location));
            }

            return rows;
        }

        // Ближайшее событие: запись расписания или реальная смена тайла, если она раньше.
        private MainPresenceRow BuildMainPresenceRow(string name, string npcLocation)
        {
            if (string.IsNullOrEmpty(npcLocation))
                return new MainPresenceRow(name, null, 0, null, MainRowKind.UnknownLocation);

            var npc = _registry.FindNpc(name);
            bool hasStop = ScheduleDisplayHelper.TryGetNextStop(npc, out int stopTime,
                out string stopLocation);
            List<ScheduleSpan> spans = null;
            if (!hasStop)
            {
                // Модовые расписания живут в Store, а не в npc.Schedule: берём тот же источник, что инспектор.
                spans = TileInspectProvider.BuildSchedule(_registry, _state, npc, name,
                    preferSelectedVariant: false);
                hasStop = ScheduleSpanPicker.TryGetNextSpanStop(spans,
                    Game1.timeOfDay, out stopTime, out stopLocation);
            }

            bool hasMove = ScheduleDisplayHelper.TryGetNextMove(npc, npcLocation, out int moveTime, out _);

            if (hasStop && (!hasMove || stopTime <= moveTime))
            {
                int minutes = ScheduleTime.MinutesUntil(Game1.timeOfDay, stopTime);
                if (!SameLocation(stopLocation, npcLocation))
                    return new MainPresenceRow(name, minutes, stopTime, stopLocation,
                        MainRowKind.Leaves, npcLocation);

                bool movesNow = hasMove && moveTime == stopTime;
                return new MainPresenceRow(name, minutes, stopTime, stopLocation,
                    movesNow ? MainRowKind.Moves : MainRowKind.Scheduled, npcLocation);
            }

            if (hasMove)
                return new MainPresenceRow(name, ScheduleTime.MinutesUntil(Game1.timeOfDay, moveTime),
                    moveTime, null, MainRowKind.Moves, npcLocation);

            bool meetingNow = DepartureAlert.TryGetMeeting(_registry.Store, name, npcLocation,
                Game1.timeOfDay, out MeetingNotice meeting) && meeting.HereNow
                && meeting.MinutesLeft >= 0;

            if (meetingNow && !string.IsNullOrEmpty(meeting.Direction))
                return new MainPresenceRow(name, meeting.MinutesLeft, meeting.Time,
                    meeting.Direction, MainRowKind.Leaves, npcLocation);

            bool finished = ScheduleDisplayHelper.IsScheduleFinished(npc, Game1.timeOfDay);
            if (!finished && spans != null && spans.Count > 0
                && spans[spans.Count - 1].Start <= Game1.timeOfDay)
                finished = true;

            return new MainPresenceRow(name, null, 0, null,
                finished ? MainRowKind.Finished : MainRowKind.Here, npcLocation);
        }

        // Следующая локация жителя, если это не техническая warp-комната.
        private static string MainNextPlace(MainPresenceRow row) =>
            string.IsNullOrEmpty(row.Destination)
                || LocationEventBuilder.IsWarpLocation(row.Destination)
                ? null
                : row.Destination;

        private static bool SameLocation(string left, string right) =>
            string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);

        private List<string> CurrentLocationNpcNames()
        {
            var names = new List<string>();
            if (_state.CurrentNpcList.Count > 0)
            {
                names.AddRange(_state.CurrentNpcList);
                return names;
            }

            var characters = Game1.currentLocation?.characters;
            if (characters == null) return names;

            var present = new HashSet<string>(StringComparer.Ordinal);
            foreach (var npc in characters)
            {
                if (npc?.Name != null) present.Add(npc.Name);
            }

            foreach (string name in _registry.TotalNpcList)
            {
                if (present.Contains(name)) names.Add(name);
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        // Неизменяемый снимок кадра: данные, режим и вся зависящая от них геометрия считаются один раз.
        private sealed class MainFrame
        {
            public List<MainPresenceRow> Rows;
            // Полный набор до переноса строки в карточку: по нему считаются сводки.
            public List<MainPresenceRow> AllRows;
            public string Target;
            public MainPresenceRow Nearest;
            public (int Count, int Leaving) Summary;
            public MainScope Scope;
            public MainViewMode ViewMode;
            public int Time;
            public bool EmptySelected;
            public int CardH;
            public bool ShowExpand;
            public int ListHeaderTop;
            public int ListLeft;
            public int TableTop;
            public int ListTop;
            public int ListWidth;
            public int ListBottom;
            public int RowCapacity;
            public int Shown;
            public int MaxScroll;
        }

        private MainFrame BuildMainFrame()
        {
            var scope = MainScopeNow;
            var viewMode = MainMode;
            int viewTime = viewMode == MainViewMode.AtTime ? MainViewTime : Game1.timeOfDay;
            var here = viewMode == MainViewMode.Schedule
                ? MainHereRows()
                : new List<MainPresenceRow>();
            var rows = viewMode switch
            {
                MainViewMode.AtTime => MainTimeRowsForScope(scope, viewTime),
                MainViewMode.Location => MainLocationRows(),
                _ => MainRows(scope, here),
            };
            // Поиск не прячет строки в «этой локации» и «По локации»: там свой фильтр по месту.
            bool searchable = viewMode == MainViewMode.AtTime
                || (viewMode == MainViewMode.Schedule && scope != MainScope.Here);
            if (searchable) rows = MainSearchRows(rows);

            var target = MainTabLayout.ResolveTarget(rows.Select(row => row.NpcName),
                _state.CurrentNpcName);

            var nearest = viewMode switch
            {
                MainViewMode.AtTime => MainTimeCardRow(rows, target),
                MainViewMode.Location => MainLocationCardRow(rows, target),
                _ => MainTabLayout.NearestHereRow(rows),
            };
            var allRows = rows;
            // Карточка — выделение ближайшего: её строка уходит из списка, чтобы житель не повторялся.
            int cardRow = MainTabLayout.CardRowIndex(rows, nearest);
            if (cardRow >= 0)
            {
                var withoutCard = new List<MainPresenceRow>(rows);
                withoutCard.RemoveAt(cardRow);
                rows = withoutCard;
            }

            bool emptySelected = viewMode != MainViewMode.Location
                && scope == MainScope.Selected && _state.SelectedNpcNames.Count == 0;
            bool showExpand = !MainTableOpen && allRows.Count >= 3;
            int rowH = MainRowH;
            int listBottom = MainListBottomFor(viewMode);
            // Карточка есть во всех режимах, включая «На время»: житель показан отдельно от списка.
            int cardH = MainCardH;
            int listHeaderTop = MainNextTop + cardH + MainGap;
            int tableTop = listHeaderTop + MainListHeaderH;
            int listTop = tableTop + MAIN_TABLE_TOP_PAD;
            int capacity = MainTabLayout.ListRows(listTop, listBottom, rowH,
                MainTableOpen ? MAIN_TABLE_MAX_ROWS : MAIN_LIST_MAX_ROWS);
            int shown = Math.Min(Math.Max(1, capacity), Math.Max(1, rows.Count));

            return new MainFrame
            {
                Rows = rows,
                AllRows = allRows,
                Target = target,
                Nearest = nearest,
                Summary = viewMode == MainViewMode.Schedule
                    ? MainTabLayout.PlaceSummary(here)
                    : (0, 0),
                Scope = scope,
                ViewMode = viewMode,
                Time = viewTime,
                EmptySelected = emptySelected,
                CardH = cardH,
                ShowExpand = showExpand,
                ListHeaderTop = listHeaderTop,
                ListLeft = MainLeft,
                TableTop = tableTop,
                ListTop = listTop,
                ListWidth = MainWidth,
                ListBottom = listBottom,
                RowCapacity = capacity,
                Shown = shown,
                MaxScroll = Math.Max(0, rows.Count - shown),
            };
        }

        // Таблица чуть выше окна и той же ширины: полноэкранный вид оказался неудобным.
        private Rectangle MainTablePanelRect()
        {
            var window = Frame.Panel;
            int height = Math.Min(Game1.uiViewport.Height - 16, window.Height + MainRowH * 3);
            int y = Math.Max(8, Math.Min(window.Y + (window.Height - height) / 2,
                Game1.uiViewport.Height - 8 - height));
            return new Rectangle(window.X, y, window.Width, height);
        }

        // Выход из таблицы — кнопка в шапке панели: она целиком внутри рамки, на строке названия.
        private Rectangle MainTableCollapseRect()
        {
            var panel = MainTablePanelRect();
            int height = MainScopeFieldH;
            int y = MainPlaceTitleTop + (MainTitleH - height) / 2;
            return new Rectangle(panel.Right - 18 - MainCollapseW, y, MainCollapseW, height);
        }

        // Лупа живёт в строке заголовка таблицы, рядом с полем фильтра: строки списка она не съедает.
        private Rectangle MainTableButtonRect(MainFrame frame) =>
            new Rectangle(MainListHeaderRight - MAIN_TABLE_BUTTON,
                frame.ListHeaderTop + (MainListHeaderH - MAIN_TABLE_BUTTON) / 2,
                MAIN_TABLE_BUTTON, MAIN_TABLE_BUTTON);

        // Поле фильтра заканчивается до лупы.
        private int MainListFieldRight(MainFrame frame) =>
            MainListHeaderRight - (frame.ShowExpand ? MAIN_TABLE_BUTTON + MainGap : 0);

        private void ToggleMainTableExpanded()
        {
            MainTableOpen = !MainTableOpen;
            _mainWorldScroll = 0;
            _mainSearchFocused = false;
            CloseMainScopeDropdown(false);
            CloseMainLocationDropdown(false);
            RebuildInteractive();
        }

        // От часа и выше минуты читаются как «1ч30», а не «90 мин».
        private string MainMinutesLabel(int minutes) => MainTabLayout.MinutesLabel(minutes, T);

        private int MainTimeWidth()
        {
            string minutes = T("main.now.until", new
                { time = T("settings.notifications.minutes", new { minutes = 999 }) });
            string hours = T("main.now.until", new
                { time = T("main.now.hoursMinutes", new { hours = 99, minutes = 59 }) });
            return (int)Math.Ceiling(UiMeasure.MaxWidth(Game1.smallFont, minutes, hours)) + 8;
        }

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawMainTab(SpriteBatch b)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            var frame = BuildMainFrame();
            if (MainTableOpen) UiTheme.DrawPanel(b, MainTablePanelRect());

            DrawMainKickerRow(b, frame);
            DrawMainHeader(b, frame);
            DrawMainModeRow(b, mouse);
            DrawMainNext(b, frame);
            DrawMainListHeader(b, frame, mouse);
            DrawMainWorld(b, frame);
            DrawMainTimeBar(b, mouse, frame);
            DrawMainScopeDropdown(b, frame);
            DrawMainLocationDropdown(b, frame);
            if (MainTableOpen) DrawMainTableCollapse(b, mouse);
        }

        private void DrawMainModeButton(SpriteBatch b, Rectangle rect, MainViewMode mode, Point mouse)
        {
            bool active = MainMode == mode;
            bool hover = rect.Contains(mouse);
            UiTheme.DrawButton(b, rect, MainModeLabel(mode), hover || active,
                style: active ? UiTheme.ButtonStyle.Primary : UiTheme.ButtonStyle.Default);
            if (hover) _hoverText = T(MainModeTipKey(mode));
        }

        // Шапка может начинаться выше контента, поэтому проверяется только нижняя кромка.
        private bool MainRowVisible(Rectangle rect) =>
            rect.Width > 0 && rect.Height > 0 && rect.Bottom <= MainBottom;

        private Rectangle MainPlaceIcon() =>
            MainMode == MainViewMode.Location || MainScopeNow == MainScope.Here
                ? new Rectangle(48, 368, 16, 16)
                : MainScopeNow == MainScope.All
                    ? new Rectangle(32, 368, 16, 16)
                    : new Rectangle(211, 428, 7, 6);

        // Иконка набора в той же строке, что и название: карта — место, социум — все, сердце — избранные.
        private void DrawMainPlaceIcon(SpriteBatch b)
        {
            if (MainTableOpen) return;

            var icon = MainPlaceIcon();
            int top = MainPlaceTitleTop + (MainTitleH - MAIN_TITLE_ICON) / 2;
            if (icon.Width == 16)
            {
                b.Draw(Game1.mouseCursors,
                    new Rectangle(MainLeft, top, MAIN_TITLE_ICON, MAIN_TITLE_ICON), icon, Color.White);
                return;
            }

            // Сердечко 7×6 — целый масштаб 4x, чтобы штрихи остались пиксельными.
            const int scale = 4;
            b.Draw(Game1.mouseCursors,
                new Rectangle(MainLeft + (MAIN_TITLE_ICON - icon.Width * scale) / 2,
                    top + (MAIN_TITLE_ICON - icon.Height * scale) / 2,
                    icon.Width * scale, icon.Height * scale),
                icon, Color.White);
        }

        private void DrawMainHeader(SpriteBatch b, MainFrame frame)
        {
            DrawMainPlaceIcon(b);
            string title = MainPlaceTitle(frame);
            var titleRect = new Rectangle(MainTitleLeft, MainPlaceTitleTop, MainHeaderWidth, MainTitleH);
            if (MainRowVisible(titleRect))
                UiTheme.DrawSectionHeader(b, title, titleRect, full => _hoverText = full);

            // Время в шапке кликается: возвращает ползунок на «сейчас» без отдельной кнопки.
            if (MainNowLabelRect() is Rectangle now)
            {
                UiText.Draw(b, Game1.smallFont, T("main.time.now",
                        new { time = DisplayText.Time(Game1.timeOfDay) }), now,
                    UiColors.Time, UiTextAlign.Right, 1f, true, 0.87f, null);
                if (now.Contains(Game1.getMouseX(), Game1.getMouseY()))
                    _hoverText = T("main.time.now.tip");
            }
        }

        // Подпись и сводка делят одну строку: название места поднимается выше, списку больше места.
        private void DrawMainKickerRow(SpriteBatch b, MainFrame frame)
        {
            if (MainTableOpen) return;

            var placeKicker = new Rectangle(MainLeft, MainPlaceKickerTop,
                Math.Max(1, MainWidth / 2), MainLineH);
            if (!MainRowVisible(placeKicker)) return;

            // Подпись над заголовком повторяет его смысл: место или набор жителей.
            string kicker = frame.ViewMode == MainViewMode.Location || frame.Scope == MainScope.Here
                ? "main.place.kicker"
                : "main.place.kickerSet";
            UiText.Draw(b, Game1.smallFont, T(kicker), placeKicker,
                UiColors.Gold, UiTextAlign.Left, 1f, false, 0.87f, null);
            var summary = new Rectangle(MainLeft + MainWidth / 2, MainPlaceKickerTop,
                Math.Max(1, MainWidth - MainWidth / 2), MainLineH);
            UiText.Draw(b, Game1.smallFont, MainSummaryText(frame), summary,
                UiColors.InkSoft, UiTextAlign.Right, 1f, false, 0.87f, null);
            if (MainNowSummaryRect() is Rectangle now
                && now.Contains(Game1.getMouseX(), Game1.getMouseY()))
                _hoverText = T("main.time.now.tip");
        }

        private void DrawMainTableButton(SpriteBatch b, MainFrame frame)
        {
            var rect = MainTableButtonRect(frame);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            bool hover = rect.Contains(mouse);
            UiTheme.DrawButton(b, rect, string.Empty, hover);
            DrawSearchIcon(b, rect.X + (rect.Width - 20) / 2,
                rect.Y + (rect.Height - 20) / 2, 20);
            if (hover) _hoverText = T("main.table.expand.tip");
        }

        // Стрелка «назад» и место на рамке: кнопку не спутать с переключателями режимов.
        private void DrawMainTableCollapse(SpriteBatch b, Point mouse)
        {
            var rect = MainTableCollapseRect();
            bool hover = rect.Contains(mouse);
            UiTheme.DrawButtonWithIcon(b, rect, T("main.table.collapse"), hover,
                new Rectangle(352, 495, 12, 11));
            if (hover) _hoverText = T("main.table.collapse.tip");
        }

        private void DrawMainModeRow(SpriteBatch b, Point mouse)
        {
            if (!MainRowVisible(new Rectangle(MainLeft, MainModeTop, MainWidth, MainModeH)))
                return;

            DrawMainModeButtons(b, mouse);
        }

        private void DrawMainModeButtons(SpriteBatch b, Point mouse)
        {
            for (int slot = 0; slot < MainModeOrder.Length; slot++)
                DrawMainModeButton(b, MainModeRect(slot), MainModeOrder[slot], mouse);
        }

        // Кроссбар времени — отдельная нижняя строка и только в режиме «На время».
        private void DrawMainTimeBar(SpriteBatch b, Point mouse, MainFrame frame)
        {
            if (frame.ViewMode != MainViewMode.AtTime) return;

            var bar = MainTimeBarRect();
            if (!MainRowVisible(bar)) return;

            DrawMainTimeSlider(b, mouse, bar, frame.Time);
        }

        // Кроссбар один и тот же в нижней строке вкладки и в шапке панели.
        private void DrawMainTimeSlider(SpriteBatch b, Point mouse, Rectangle bar, int time)
        {
            if (MainNowButtonVisible)
            {
                var now = MainNowButtonRect();
                bool nowHover = now.Contains(mouse);
                UiTheme.DrawButton(b, now, T("main.time.now.button"), nowHover);
                if (nowHover) _hoverText = T("main.time.now.tip");
            }

            var track = MainTimeSliderTrackRect();
            if (track.Width > 20)
            {
                bool hover = _mainTimeDragging || MainTimeSliderHitRect().Contains(mouse);
                UiTheme.DrawSlider(b, track, MainTimeThumbX(), hover);
                if (hover) _hoverText = T("main.time.tip");
            }

            // Время выровнено по центру жёлоба, а не по верхнему краю полосы.
            UiText.Draw(b, Game1.smallFont, DisplayText.Time(time),
                new Rectangle(bar.Right - MainTimeLabelW, bar.Y, MainTimeLabelW, bar.Height),
                UiColors.Time, UiTextAlign.Right, 1f, true, 0.87f, null);
        }

        // Карточка — заголовок таблицы: без аватара и колонки, которые повторяли строку списка.
        private (int TextX, int TextW, int LineY) MainCardLayout(Rectangle card)
        {
            int textX = card.X + 16;
            return (textX, Math.Max(1, card.Right - 16 - textX),
                card.Y + (card.Height - MainLineH * 2) / 2);
        }

        private void DrawMainNext(SpriteBatch b, MainFrame frame)
        {
            if (!(MainCardRect(frame) is Rectangle card)) return;

            UiTheme.DrawRowBox(b, card, Color.White);
            DrawMainCard(b, frame, card);
        }

        // Прямоугольник карточки; null — когда карточки нет или она не влезла.
        private Rectangle? MainCardRect(MainFrame frame)
        {
            if (frame.CardH <= 0) return null;

            var card = new Rectangle(MainLeft, MainNextTop, MainWidth, frame.CardH);
            // На очень крупном UI карточка не заезжает на нижнюю строку времени.
            return !MainRowVisible(card) || card.Bottom > frame.ListBottom ? (Rectangle?)null : card;
        }

        // Карточка над таблицей: режим задаёт только тексты, раскладка и подсказки общие.
        private void DrawMainCard(SpriteBatch b, MainFrame frame, Rectangle card)
        {
            bool locationMode = frame.ViewMode == MainViewMode.Location;
            if (frame.EmptySelected)
            {
                DrawMainNextEmpty(b, card, "main.next.emptyTitle", "main.next.emptyDetail");
                return;
            }

            var row = frame.Nearest;
            if (string.IsNullOrEmpty(row.NpcName))
            {
                DrawMainNextEmpty(b, card,
                    locationMode ? "main.location.emptyNow" : "main.next.noNpcTitle",
                    locationMode ? null : "main.next.noNpcDetail");
                return;
            }

            var (textX, textW, lineY) = MainCardLayout(card);

            // В «На время» заголовок — имя, а абсолютное время стоит в подробности: «до 18:20 · …».
            bool atTime = frame.ViewMode == MainViewMode.AtTime;
            int? cardMinutes = atTime ? null : row.MinutesLeft;

            // Заголовок общий для режимов: время пишется, только когда его есть от чего считать.
            string title = cardMinutes is int minutes
                && !(locationMode ? row.Kind == MainRowKind.Here : row.ScheduleFinished)
                ? T("main.next.title", new
                {
                    npc = row.NpcName,
                    time = T("main.now.until", new { time = MainMinutesLabel(minutes) }),
                })
                : row.NpcName;

            string detail = null;
            string travel = null;

            if (locationMode)
            {
                bool here = row.Kind == MainRowKind.Here;
                bool arrive = row.Kind == MainRowKind.Arrive;
                if (here)
                {
                    string location = DisplayLocationName(MainLocationNow);
                    string next = MainNextPlace(row);
                    detail = row.LeaveTime > 0
                        ? next != null
                            ? T("main.location.cardHereUntilNext", new
                            {
                                location,
                                time = DisplayText.Time(row.LeaveTime),
                                next = DisplayLocationName(next),
                            })
                            : T("main.location.cardHereUntil", new
                            {
                                location,
                                time = DisplayText.Time(row.LeaveTime),
                            })
                        : T("main.location.cardHereNoTime", new { location });
                }
                else if (arrive && string.IsNullOrEmpty(row.Location))
                {
                    detail = T("main.location.cardAt",
                        new { time = DisplayText.Time(row.LeaveTime) });
                }
                else if (arrive)
                {
                    detail = T("main.location.cardFrom", new
                    {
                        location = DisplayLocationName(row.Location),
                        time = DisplayText.Time(row.LeaveTime),
                    });
                }
                else
                {
                    detail = T("main.location.cardTo", new
                    {
                        location = DisplayLocationName(row.Destination),
                        time = DisplayText.Time(row.LeaveTime),
                    });
                }

                if (!here)
                {
                    string kicker = T(arrive ? "main.location.arrives" : "main.location.leaves");
                    detail = kicker + " · " + detail;
                }

                // Справа — сколько идти до этой локации: видно, успеваешь ли к событию.
                travel = MainTravelLabel();
            }
            else if (atTime)
            {
                // Карточка описывает жителя так же, как его строка: конец стоянки и следующая локация.
                detail = row.LocationUnknown
                    ? T("main.now.unknownLocation")
                    : row.LeaveTime > 0
                        ? string.IsNullOrEmpty(row.Destination)
                            ? T("main.location.hereUntil",
                                new { time = DisplayText.Time(row.LeaveTime) })
                            : T("main.time.stayUntil", new
                            {
                                time = DisplayText.Time(row.LeaveTime),
                                location = DisplayLocationName(row.Destination),
                            })
                        : T("main.time.staysHere");
            }
            else
            {
                string body = null;
                if (row.MinutesLeft is int)
                {
                    if (row.LeavesLocation && !string.IsNullOrEmpty(row.Destination))
                    {
                        body = frame.Scope == MainScope.Here
                            ? T("main.next.detail", new
                            {
                                location = DisplayLocationName(row.Destination),
                                time = DisplayText.Time(row.LeaveTime),
                            })
                            : T("main.next.detailFrom", new
                            {
                                from = DisplayLocationName(row.Location),
                                destination = DisplayLocationName(row.Destination),
                                time = DisplayText.Time(row.LeaveTime),
                            });
                    }
                    else
                    {
                        body = row.Kind == MainRowKind.Scheduled
                            ? T("main.next.scheduleDetail",
                                new { location = DisplayLocationName(row.Location) })
                            : T("main.next.moveDetail",
                                new { location = DisplayLocationName(row.Location) });
                    }
                }
                else if (row.ScheduleFinished)
                {
                    body = T("inspect.scheduleFinished");
                }

                // Вместо ярлыка «УХОД» — фраза: что и когда случится.
                detail = body;
            }

            UiText.Draw(b, Game1.smallFont, title,
                new Rectangle(textX, lineY, textW, MainLineH),
                UiColors.Wood, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);

            int travelW = travel == null
                ? 0
                : Math.Min(MainLabelW(travel) + 2, Math.Max(1, textW / 2));
            if (detail != null)
                UiText.Draw(b, Game1.smallFont, detail,
                    new Rectangle(textX, lineY + MainLineH,
                        Math.Max(1, textW - (travelW > 0 ? travelW + 6 : 0)), MainLineH),
                    UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);

            if (travel == null) return;

            var travelRect = new Rectangle(card.Right - 10 - travelW, lineY + MainLineH,
                travelW, MainLineH);
            UiText.Draw(b, Game1.smallFont, travel, travelRect,
                UiColors.Time, UiTextAlign.Right, 1f, false, 0.87f, null);
            if (travelRect.Contains(Game1.getMouseX(), Game1.getMouseY()))
                _hoverText = T("main.location.travel.tip");
        }

        // Пустая карточка держит высоту и место, чтобы шапка и список не подпрыгивали.
        private void DrawMainNextEmpty(SpriteBatch b, Rectangle card, string titleKey, string detailKey)
        {
            int textX = card.X + 16;
            int textW = Math.Max(1, card.Right - 16 - textX);
            // Одна строка — когда у пустого состояния нет пояснения под заголовком.
            if (detailKey == null)
            {
                UiText.Draw(b, Game1.smallFont, T(titleKey),
                    new Rectangle(textX, card.Y + (card.Height - MainLineH) / 2,
                        textW, MainLineH),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
                return;
            }

            int lineY = card.Y + (card.Height - MainLineH * 2) / 2;

            UiText.Draw(b, Game1.smallFont, T(titleKey),
                new Rectangle(textX, lineY, textW, MainLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);
            UiText.Draw(b, Game1.smallFont, T(detailKey),
                new Rectangle(textX, lineY + MainLineH, textW, MainLineH),
                UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        private Rectangle MainEmptySelectRect(MainFrame frame)
        {
            int height = Math.Min(UiMetrics.ButtonRowH, MainListHFor(frame));
            return new Rectangle(frame.ListLeft, frame.ListTop, frame.ListWidth,
                Math.Max(1, height));
        }

        // Поле поиска занимает свободную часть строки заголовка, не добавляя высоты.
        private Rectangle? MainSearchRect(MainFrame frame)
        {
            if (frame.ViewMode == MainViewMode.Location
                || (frame.ViewMode == MainViewMode.Schedule && frame.Scope == MainScope.Here))
                return null;

            var field = MainScopeFieldRect(frame);
            int width = field.X - MainGap - MainLeft;
            if (width < 140) return null;

            return new Rectangle(MainLeft, field.Y, width, field.Height);
        }

        // Поиск ищет имя, текущее место и следующую локацию: правило живёт в MainTabLayout и покрыто тестами.
        private List<MainPresenceRow> MainSearchRows(List<MainPresenceRow> rows) =>
            MainTabLayout.FilterSearch(rows, _state.MainSearch, DisplayLocationName);

        // Другого поиска в «По локации» нет: клик по полю открывает список локаций.
        private void FocusMainSearch()
        {
            _mainSearchFocused = true;
            _searchFocused = false;
            if (MainMode == MainViewMode.Location && !_mainLocationDropdownOpen)
                OpenMainLocationDropdown();
        }

        private void ClearMainSearch()
        {
            _state.MainSearch = string.Empty;
            _mainWorldScroll = 0;
            _mainSearchFocused = true;
            _searchFocused = false;
            RebuildInteractive();
        }

        private void ClearMainLocationSearch()
        {
            _state.MainLocationSearch = string.Empty;
            _mainSearchFocused = true;
            _searchFocused = false;
            RefreshMainLocationDropdown();
        }

        private void DeleteMainSearchLastChar()
        {
            if (MainMode == MainViewMode.Location)
            {
                if (string.IsNullOrEmpty(_state.MainLocationSearch)) return;

                _state.MainLocationSearch = _state.MainLocationSearch.Substring(0,
                    _state.MainLocationSearch.Length - 1);
                RefreshMainLocationDropdown();
                return;
            }

            if (string.IsNullOrEmpty(_state.MainSearch)) return;

            _state.MainSearch = _state.MainSearch.Substring(0, _state.MainSearch.Length - 1);
            _mainWorldScroll = 0;
        }

        private static Rectangle MainSearchClearRect(Rectangle field)
        {
            const int size = 24;
            return new Rectangle(field.Right - 32, field.Y + (field.Height - size) / 2,
                size, size);
        }

        private void DrawMainSearch(SpriteBatch b, Rectangle rect, Point mouse, string text,
            string placeholder, string tipKey, bool focused)
        {
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                rect.X, rect.Y, rect.Width, rect.Height,
                _mainSearchFocused ? Color.White : new Color(244, 236, 220), 0.72f, false);

            text ??= string.Empty;
            bool empty = text.Length == 0;
            bool cursorOn = (int)(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 500) % 2 == 0;
            var font = Game1.smallFont;
            int textX = rect.X + 12;
            // Справа место под крестик, как в поле поиска на вкладке NPC.
            int textW = Math.Max(1, rect.Right - 44 - textX);
            int textY = rect.Y + (int)((rect.Height - font.MeasureString("A").Y) / 2f);

            if (empty && !focused)
            {
                // Подсказка занимает всю внутренность поля: крестику место нужно только вместе с вводом.
                int hintW = Math.Max(1, rect.Right - 12 - textX);
                UiText.DrawFaded(b, font, placeholder, new Vector2(textX, textY), hintW,
                    new Color(122, 104, 82));
            }
            else
            {
                // В фокусе поле показывает хвост строки и мигающий курсор, а не placeholder.
                string shown = SearchTextTail(font,
                    text + (focused && cursorOn ? "|" : ""), textW);
                b.DrawString(font, shown, new Vector2(textX, textY),
                    new Color(64, 46, 26), 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);
            }

            if (!empty)
                b.Draw(Game1.mouseCursors, MainSearchClearRect(rect),
                    new Rectangle(337, 494, 12, 12), Color.White);

            if (!empty && MainSearchClearRect(rect).Contains(mouse))
                _hoverText = T("main.search.clear.tip");
            else if (_hoverText == null && !focused && rect.Contains(mouse))
                _hoverText = tipKey;
        }

        private void DrawMainListHeader(SpriteBatch b, MainFrame frame, Point mouse)
        {
            if (frame.ViewMode == MainViewMode.Location)
            {
                DrawMainLocationHeader(b, frame, mouse);
                return;
            }

            var field = MainScopeFieldRect(frame);

            if (MainSearchRect(frame) is Rectangle search)
                DrawMainSearch(b, search, mouse, _state.MainSearch,
                    T("main.search.placeholder"), T("main.search.tip"), _mainSearchFocused);

            DropdownLayout.DrawField(b, field, MainScopeLabelFor(frame.Scope));
            if (field.Contains(mouse)) _hoverText = T("main.scope.tip");
        }

        // Список режимов рисуется поверх таблицы, как фильтр на вкладке NPC.
        private void DrawMainScopeDropdown(SpriteBatch b, MainFrame frame)
        {
            if (!_mainScopeDropdownOpen || _mainScopeDropdownValues.Count == 0) return;

            var list = MainScopeDropdownRect(frame);
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = MainScopeDropdownRows(frame);
            _mainScopeDropdownScroll = UiMath.ClampScroll(_mainScopeDropdownScroll,
                _mainScopeDropdownValues.Count, rows);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            for (int row = 0; row < rows; row++)
            {
                int index = _mainScopeDropdownScroll + row;
                if (index >= _mainScopeDropdownValues.Count) break;

                var rect = DropdownLayout.RowRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;

                if (index == _mainScopeDropdownIndex) UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (rect.Contains(mouse)) UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                UiText.Draw(b, Game1.smallFont,
                    MainScopeLabelFor(_mainScopeDropdownValues[index]), rect,
                    UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);
            }

            if (MainScopeDropdownMaxScroll(frame) <= 0) return;

            var track = DropdownLayout.ScrollTrack(list);
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height, _mainScopeDropdownValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _mainScopeDropdownScroll, MainScopeDropdownMaxScroll(frame));
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
        }

        private void DrawMainWorld(SpriteBatch b, MainFrame frame)
        {
            if (frame.EmptySelected)
            {
                DrawMainEmptySelection(b, frame);
                return;
            }

            if (frame.RowCapacity <= 0) return;

            var rows = frame.Rows;
            if (rows.Count == 0)
            {
                DrawMainEmpty(b, frame);
                return;
            }

            int count = rows.Count;
            int shown = frame.Shown;
            _mainWorldScroll = UiMath.ClampScroll(_mainWorldScroll, count, shown);

            // Общая плашка таблицы: строки лежат на ней, как карточки в макете.
            int rowH = MainRowH;
            var listBox = new Rectangle(frame.ListLeft + MainListOffsetFor(frame), frame.TableTop,
                MainListWidthFor(frame),
                Math.Min(frame.ListBottom - frame.TableTop, MAIN_TABLE_TOP_PAD + shown * rowH));
            UiTheme.DrawRowBox(b, listBox, Color.White);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (frame.ShowExpand) DrawMainTableButton(b, frame);
            // Метка алертов живёт только в списке расписания и только там, где есть что переключать.
            int alertsOffW = frame.ViewMode == MainViewMode.Schedule
                && rows.Any(MainAlertsMarkVisible)
                    ? MainAlertsOffW
                    : 0;

            // Открытый список поверх строк не должен подсвечивать фон под собой.
            bool rowHover = !_mainScopeDropdownOpen && !_mainLocationDropdownOpen;

            int from = _mainWorldScroll;
            for (int i = from; i < count && i - from < shown; i++)
                DrawMainRowSlot(b, frame, MainWorldRowRect(frame, i - from), rows[i],
                    mouse, alertsOffW, rowHover);

            if (frame.MaxScroll == 0) return;

            var track = MainWorldTrackRect(frame);
            int thumbH = MainWorldThumbH(frame);
            UiTheme.DrawScrollbar(b, track,
                UiMath.ThumbY(track.Y, track.Height, thumbH, _mainWorldScroll, frame.MaxScroll), thumbH);
        }

        private void DrawMainEmptySelection(SpriteBatch b, MainFrame frame)
        {
            if (MainListHFor(frame) <= 0) return;

            var rect = MainEmptySelectRect(frame);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            bool hover = rect.Contains(mouse);
            UiTheme.DrawButton(b, rect, T("main.emptySelect.button"), hover,
                hover ? UiColors.Gold : UiColors.Ink, style: UiTheme.ButtonStyle.Primary);
            if (hover) _hoverText = T("main.emptySelect.tip");
        }

        private void DrawMainEmpty(SpriteBatch b, MainFrame frame)
        {
            string empty = frame.ViewMode switch
            {
                MainViewMode.AtTime => T("main.time.empty"),
                // Пустую локацию уже назвала сводка: список остаётся чистым.
                MainViewMode.Location => null,
                _ => frame.Scope switch
                {
                    MainScope.All => T(_registry.BuildStatus.IsRunning
                        ? "main.now.building" : "main.now.emptyDepartures"),
                    MainScope.Selected => T("main.now.emptySelected"),
                    // Пустую локацию уже назвала сводка: в списке остаётся только подсказка.
                    _ => T("main.now.emptyHint"),
                },
            };
            if (string.IsNullOrEmpty(empty)) return;

            var lines = UiText.Wrap(Game1.smallFont, empty, frame.ListWidth);
            int maxLines = Math.Max(0, MainListHFor(frame) / MainLineH);
            int drawn = 0;

            foreach (string line in lines)
            {
                if (drawn >= maxLines) break;

                UiText.Draw(b, Game1.smallFont, line,
                    new Rectangle(frame.ListLeft, frame.ListTop + drawn * MainLineH,
                        frame.ListWidth, MainLineH),
                    drawn == 0 ? UiColors.Ink : UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full, 0f);
                drawn++;
            }
        }

        private void DrawMainRowSlot(SpriteBatch b, MainFrame frame, Rectangle rect,
            MainPresenceRow row, Point mouse, int alertsOffW, bool hoverEnabled)
        {
            bool hover = hoverEnabled && rect.Contains(mouse);
            bool selected = MainIsSelected(row.NpcName);
            bool target = string.Equals(row.NpcName, frame.Target, StringComparison.Ordinal);
            // Сильная плашка — только у избранного и только у цели в самих «избранных».
            bool strongFill = frame.Scope == MainScope.Selected ? target : selected;
            // Плашка и рамка остаются внутри таблицы и не касаются её краёв.
            var fill = new Rectangle(rect.X + MAIN_ROW_FRAME_INSET_X + MAIN_ROW_FRAME,
                rect.Y + MAIN_ROW_FRAME_INSET_Y + MAIN_ROW_FRAME,
                Math.Max(1, rect.Width - (MAIN_ROW_FRAME_INSET_X + MAIN_ROW_FRAME) * 2),
                Math.Max(1, rect.Height - (MAIN_ROW_FRAME_INSET_Y + MAIN_ROW_FRAME) * 2));
            if (strongFill)
            {
                UiTheme.DrawRowFill(b, fill, UiColors.RowSelected);
                UiTheme.DrawRowFrame(b, MainRowFrameRect(rect), UiColors.RowFrame);
            }
            else if (hover)
            {
                UiTheme.DrawRowFill(b, fill, UiColors.RowHover);
                UiTheme.DrawRowFrame(b, MainRowFrameRect(rect), UiColors.RowFrame);
            }
            if (hover)
                _hoverText = T("main.now.target.tip");
            DrawMainRow(b, frame, rect, row, mouse, alertsOffW);

            DrawMainFavButton(b, rect, mouse, row.NpcName, hoverEnabled);
            DrawMainStepButton(b, rect, mouse, hoverEnabled);
        }

        private void DrawMainFavButton(SpriteBatch b, Rectangle row, Point mouse, string npc,
            bool hoverEnabled)
        {
            var rect = MainFavRect(row);
            bool selected = MainIsSelected(npc);
            bool hover = hoverEnabled && rect.Contains(mouse);
            UiTheme.DrawCheckSprite(b, rect.X, rect.Y, selected, 1f, MAIN_FAV_SCALE);
            if (hover) _hoverText = T(selected ? "main.btn.deselect.tip" : "main.btn.select.tip");
        }

        // Маленькая кнопка «Шаги»: открывает пошаговый просмотр этого NPC, как в инспекторе.
        private void DrawMainStepButton(SpriteBatch b, Rectangle row, Point mouse,
            bool hoverEnabled = true)
        {
            var rect = MainStepButtonRect(row);
            bool hover = hoverEnabled && rect.Contains(mouse);
            UiTheme.DrawButton(b, rect, string.Empty, hover);
            DrawArrow(b, new Rectangle(rect.X + (rect.Width - 12) / 2,
                rect.Y + (rect.Height - 11) / 2, 12, 11), left: false);
            if (hover) _hoverText = T("main.row.steps.tip");
        }

        // Верх текста в строке: блок из lines строк стоит по центру, но не выше двух пикселей от края.
        private int MainRowLineY(Rectangle row, int lines = 2) =>
            row.Y + Math.Max(2, (row.Height - MainLineH * lines) / 2);

        // Общая раскладка строки: аватар, отступ текста и запас под правую колонку.
        private (Rectangle Avatar, int TextX, int TextW, int LineY) MainRowLayout(
            Rectangle row, int reservedW, int lines = 2)
        {
            var avatar = new Rectangle(row.X + MAIN_ROW_PAD_LEFT,
                row.Y + (row.Height - MainAvatar) / 2, MainAvatar, MainAvatar);
            int textX = avatar.Right + 10;
            return (avatar, textX,
                Math.Max(1, MainRowAuxRight(row) - reservedW - textX),
                MainRowLineY(row, lines));
        }

        // Маленькая кнопка «Шаги» в правом краю строки.
        private int MainStepButtonSize => Math.Max(18, MainLineH - 4);
        private const int MAIN_STEP_BUTTON_GAP = 4;
        private Rectangle MainStepButtonRect(Rectangle row) =>
            new Rectangle(row.Right - MAIN_ROW_PAD_RIGHT - MainStepButtonSize,
                row.Y + (row.Height - MainStepButtonSize) / 2,
                MainStepButtonSize, MainStepButtonSize);
        // Явный контрол «в избранное»: флажок у правого края строки, а не клик по всей строке.
        private const int MAIN_FAV_SIZE = 24;
        private const float MAIN_FAV_SCALE = 2.5f;
        private Rectangle MainFavRect(Rectangle row) =>
            new Rectangle(MainStepButtonRect(row).X - MAIN_FAV_SIZE - MAIN_STEP_BUTTON_GAP,
                row.Y + (row.Height - MAIN_FAV_SIZE) / 2, MAIN_FAV_SIZE, MAIN_FAV_SIZE);
        // Правый край текста и колонок строки не заходит под флажок и кнопку шагов.
        private int MainRowAuxRight(Rectangle row) =>
            MainFavRect(row).X - MAIN_STEP_BUTTON_GAP;

        private void DrawMainAvatar(SpriteBatch b, Rectangle avatar, string npcName)
        {
            var npc = _registry.FindNpc(npcName);
            NpcAvatarDraw.TryDraw(b, npc, npc?.Portrait, avatar,
                preferPortrait: !_config.ShowGameFaces);
        }

        // Единая отрисовка строки списка: режим задаёт только тексты, раскладка и бюджет высоты — здесь.
        private void DrawMainRow(SpriteBatch b, MainFrame frame, Rectangle row,
            MainPresenceRow presence, Point mouse, int alertsOffW)
        {
            var mode = frame.ViewMode;
            bool atTime = mode == MainViewMode.AtTime;
            // Правая колонка живёт на первой строке, поэтому вторая её не делит.
            // В «На время» второй колонки нет: остаток заменило абсолютное время в подробности.
            int columnW = atTime ? 0 : MainTimeWidth();
            var (avatar, textX, textW, lineY) = MainRowLayout(row, columnW + 8);
            DrawMainAvatar(b, avatar, presence.NpcName);
            int auxRight = MainRowAuxRight(row);

            int nameW;
            int detailW;
            string origin = null;
            string right;
            int rightW;
            string detail;
            string label = null;
            int labelW = 0;
            string labelTip = null;

            switch (mode)
            {
                case MainViewMode.AtTime:
                {
                    bool unknown = string.IsNullOrEmpty(presence.Location);
                    // Warp-комнаты — технические телепорты: в колонке места они только дублируют имя.
                    string location = unknown || LocationEventBuilder.IsWarpLocation(presence.Location)
                        ? null
                        : DisplayLocationName(presence.Location);
                    int locationW = location == null ? 0
                        : Math.Min(MainLabelW(location) + 2, Math.Max(1, textW / 2));
                    rightW = locationW;
                    right = location;
                    nameW = Math.Min(MainLabelW(presence.NpcName) + 2,
                        Math.Max(1, textW - locationW - 6));
                    detailW = textW;
                    detail = unknown
                        ? T("main.now.unknownLocation")
                        : presence.LeaveTime > 0
                            ? T("main.time.stayUntil", new
                            {
                                time = DisplayText.Time(presence.LeaveTime),
                                location = DisplayLocationName(presence.Destination),
                            })
                            : T("main.time.staysHere");
                    break;
                }
                case MainViewMode.Location:
                {
                    nameW = textW;
                    rightW = columnW;
                    right = presence.MinutesLeft is int left
                        ? T(presence.Kind == MainRowKind.Here
                                ? "main.time.remaining"
                                : "main.now.until",
                            new { time = MainMinutesLabel(left) })
                        : presence.Kind == MainRowKind.Here
                            ? T("main.location.timeUnknown")
                            : "—";
                    detail = presence.Kind switch
                    {
                        MainRowKind.Arrive => string.IsNullOrEmpty(presence.Location)
                            ? T("main.location.arrives")
                            : T("main.location.arrivesFrom",
                                new { location = DisplayLocationName(presence.Location) }),
                        MainRowKind.Leaves => string.IsNullOrEmpty(presence.Destination)
                            ? T("main.location.leaves")
                            : T("main.location.leavesTo",
                                new { location = DisplayLocationName(presence.Destination) }),
                        MainRowKind.Here when presence.LeaveTime > 0
                            && MainNextPlace(presence) != null =>
                            T("main.location.hereUntilNext", new
                            {
                                time = DisplayText.Time(presence.LeaveTime),
                                location = DisplayLocationName(MainNextPlace(presence)),
                            }),
                        MainRowKind.Here when presence.LeaveTime > 0 =>
                            T("main.location.hereUntil",
                                new { time = DisplayText.Time(presence.LeaveTime) }),
                        _ => T("main.location.here"),
                    };
                    // Вторая строка занимает всю ширину: колонка времени живёт только на первой.
                    detailW = Math.Max(1, auxRight - textX);
                    break;
                }
                default:
                {
                    nameW = Math.Min(MainLabelW(presence.NpcName) + 2, textW);
                    // В смешанном списке видно, откуда житель: иначе «текущая локация» в шапке путает.
                    if (frame.Scope != MainScope.Here && !string.IsNullOrEmpty(presence.Location))
                    {
                        string text = "· " + DisplayLocationName(presence.Location);
                        if (textW - nameW - 6 > 24) origin = text;
                    }

                    bool markShown = alertsOffW > 0 && MainAlertsMarkVisible(presence);
                    int markW = markShown ? alertsOffW : 0;
                    string status = presence.Kind switch
                    {
                        MainRowKind.UnknownLocation => T("main.now.unknownLocation"),
                        MainRowKind.Finished => T("inspect.scheduleFinished"),
                        MainRowKind.Leaves when string.IsNullOrEmpty(presence.Destination) =>
                            T("main.now.leavesAtTime",
                                new { time = DisplayText.Time(presence.LeaveTime) }),
                        MainRowKind.Leaves => T("main.now.leavesAt", new
                        {
                            time = DisplayText.Time(presence.LeaveTime),
                            location = DisplayLocationName(presence.Destination),
                        }),
                        MainRowKind.Moves => T("main.now.movesAt",
                            new { time = DisplayText.Time(presence.LeaveTime) }),
                        MainRowKind.Scheduled => T("main.now.scheduledAt",
                            new { time = DisplayText.Time(presence.LeaveTime) }),
                        // Пустое время во время сборки — ожидание, а не отсутствие расписания.
                        _ => T(_registry.BuildStatus.IsRunning ? "main.now.building" : "main.now.stays"),
                    };
                    // Длинное «· Локация» не обрезается до многоточия: остаётся время ухода.
                    if (presence.Kind == MainRowKind.Leaves
                        && UiMeasure.Width(Game1.smallFont, status)
                            > Math.Max(1, auxRight - textX - markW))
                    {
                        status = T("main.now.leavesAtTime",
                            new { time = DisplayText.Time(presence.LeaveTime) });
                    }

                    rightW = columnW;
                    right = presence.MinutesLeft is int minutes
                        ? T("main.now.until", new { time = MainMinutesLabel(minutes) })
                        : "—";
                    detail = status;
                    detailW = Math.Max(1, auxRight - textX - markW);
                    label = markShown
                        ? T(IsDepartureAlertMuted(presence.NpcName)
                            ? "main.now.alertsOff"
                            : "main.now.alertsOn")
                        : null;
                    labelW = markW;
                    labelTip = markShown ? T("main.row.alerts.tip") : null;
                    break;
                }
            }

            UiText.Draw(b, Game1.smallFont, presence.NpcName,
                new Rectangle(textX, lineY, nameW, MainLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);

            if (origin != null)
                UiText.Draw(b, Game1.smallFont, origin,
                    new Rectangle(textX + nameW + 6, lineY, textW - nameW - 6, MainLineH),
                    UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);

            if (rightW > 0)
                UiText.Draw(b, Game1.smallFont, right,
                    new Rectangle(auxRight - rightW, lineY, rightW, MainLineH),
                    UiColors.Time, UiTextAlign.Right, 1f, false, 0.87f,
                    full => _hoverText = full);

            var detailRect = new Rectangle(textX, lineY + MainLineH, detailW, MainLineH);
            UiText.Draw(b, Game1.smallFont, detail, detailRect,
                UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
            if (mode == MainViewMode.Schedule && detailRect.Contains(mouse))
            {
                string eventTip = MainRowEventTip(presence);
                if (eventTip != null) _hoverText = eventTip;
            }

            if (labelW > 0)
            {
                var labelRect = new Rectangle(auxRight - labelW, lineY + MainLineH,
                    labelW, MainLineH);
                UiText.Draw(b, Game1.smallFont, label, labelRect,
                    UiColors.Muted, UiTextAlign.Right, 1f, false, 0.87f,
                    full => _hoverText = full);
                if (labelRect.Contains(mouse)) _hoverText = labelTip;
            }
        }

        // Метка алертов на второй строке; null — у этой строки её нет.
        private Rectangle? MainAlertMarkRect(Rectangle row, MainPresenceRow presence)
        {
            if (!MainAlertsMarkVisible(presence)) return null;

            int lineY = MainRowLineY(row);
            return new Rectangle(MainRowAuxRight(row) - MainAlertsOffW,
                lineY + MainLineH, MainAlertsOffW, MainLineH);
        }

        // ── Подписи ───────────────────────────────────────────────────────────────────

        private int MainLabelW(string text) =>
            (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont, text));

        // Сводка под локацией говорит о том наборе, который сейчас в списке.
        private string MainSummaryText(MainFrame frame)
        {
            if (frame.EmptySelected)
                return T("main.place.summarySelectedEmpty");
            if (frame.ViewMode == MainViewMode.Location)
                return MainLocationSummary(frame);
            // Верхняя строка показывает текущее время, выбранное — на кроссбаре внизу.
            if (frame.ViewMode == MainViewMode.AtTime)
                return T("main.time.now", new { time = DisplayText.Time(Game1.timeOfDay) });

            switch (frame.Scope)
            {
                case MainScope.All:
                    return T("main.place.summaryAll", new { count = frame.AllRows.Count });
                case MainScope.Selected:
                    if (frame.AllRows.Count == 0) return T("main.place.summarySelectedEmpty");
                    if (!(frame.Nearest.MinutesLeft is int first))
                        return T("main.place.summarySelectedIdle", new { count = frame.AllRows.Count });
                    return T("main.place.summarySelected", new
                    {
                        count = frame.AllRows.Count,
                        npc = frame.Nearest.NpcName,
                        time = T("main.now.until", new { time = MainMinutesLabel(Math.Max(0, first)) }),
                    });
                default:
                    if (frame.Summary.Count == 0) return T("main.now.empty");
                    if (frame.Summary.Leaving == 0)
                    {
                        if (MainTabLayout.MovesWithin(frame.AllRows, MainTabLayout.SummaryWindowMinutes) > 0)
                            return T("main.place.summaryMoves", new { count = frame.Summary.Count });
                        return T("main.place.summaryHereNone", new { count = frame.Summary.Count });
                    }
                    return T("main.place.summary", new
                    {
                        count = frame.Summary.Count,
                        leaving = frame.Summary.Leaving,
                    });
            }
        }

        // Клик по метке переключает алерты, поэтому ширина считается по обоим состояниям.
        private int MainAlertsOffW =>
            (int)Math.Ceiling(UiMeasure.MaxWidth(Game1.smallFont,
                T("main.now.alertsOff"), T("main.now.alertsOn"))) + 8;

        // Метка видна у отключённых NPC и у тех, кто уходит в пределах порога.
        private bool MainAlertsMarkVisible(MainPresenceRow presence)
        {
            if (IsDepartureAlertMuted(presence.NpcName)) return true;

            return presence.Kind == MainRowKind.Leaves
                && presence.MinutesLeft is int left
                && left <= Math.Max(1, _config.DepartureAlertMinutes);
        }

        // Подсказка к статусу строки: куда и во сколько житель идёт по текущей записи.
        private string MainRowEventTip(MainPresenceRow row)
        {
            if (!(row.MinutesLeft is int)) return null;
            if (row.LeavesLocation && string.IsNullOrEmpty(row.Destination)) return null;

            string location = row.Destination ?? row.Location;
            if (string.IsNullOrEmpty(location)) return null;

            return T("main.now.next.tip", new
            {
                time = DisplayText.Time(row.LeaveTime),
                location = DisplayLocationName(location),
            });
        }

        private bool MainIsSelected(string npc) =>
            !string.IsNullOrEmpty(npc) && _state.SelectedNpcNames.Contains(npc);

        private bool IsDepartureAlertMuted(string npc) =>
            !string.IsNullOrEmpty(npc)
            && (_config.DepartureAlertMutedNpcs?.Contains(npc) ?? false);

        // ── Действия ──────────────────────────────────────────────────────────────────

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

            // Снятие выбора не должно отматывать список: цель меняется сама, прокрутка остаётся.
            int scroll = _mainWorldScroll;
            InitPosition();
            var frame = BuildMainFrame();
            _mainWorldScroll = UiMath.ClampScroll(scroll, frame.Rows.Count, frame.Shown);
            RebuildTab();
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

        /// <summary>Клик по строке вне «избранных»: добавить жителя в выбор или снять его.</summary>
        private void ToggleMainSelection(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            if (MainIsSelected(npc)) MainDeselect(npc);
            else SelectMainTarget(npc);
        }

        private void SelectMainTarget(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            if (_state.SelectedNpcNames.Add(npc))
                _state.NotifySelectedNpcNamesChanged();
            _state.CurrentNpcName = npc;
            _state.SwitchTargetNPC = true;
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
            RebuildInteractive();
        }

        // «Шаги» из строки: тот же пошаговый режим, что открывает кнопка инспектора.
        private void OpenMainSteps(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            if (!_state.SelectedNpcNames.Contains(npc)) SelectMainTarget(npc);

            bool stepModeOn = _state.RouteStepMode;
            _state.StepNpcName = npc;
            _state.SwitchGlobalNpcPath = false;
            SetRouteStepMode(true);
            if (stepModeOn)
            {
                // Режим уже был включён: сбрасываем шаг на текущий для нового NPC.
                _state.RouteStepIndex = 0;
                _state.RouteStepSnapToTime = true;
                _state.RouteStepScheduleKey = null;
                _tiles.Clear();
                _state.SwitchGetNpcPath = true;
            }

            // Шаги для этого NPC могли не строиться, пока он не был выбран.
            _requestNpcRoutes?.Invoke();

            _tiles.Clear();
            _state.CurrentNpcList.Clear();

            _config.LastActiveTab = TabRoutes;
            _saveConfig();
            SwitchTab(TabRoutes);
        }

        // Клик по метке «оповещения выкл.»: переключает HUD-алерты ухода для этого NPC.
        private void ToggleNpcAlerts(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            _config.DepartureAlertMutedNpcs ??= new List<string>();
            if (!_config.DepartureAlertMutedNpcs.Remove(npc))
                _config.DepartureAlertMutedNpcs.Add(npc);

            _saveConfig();
            RebuildInteractive();
        }

        /// <summary>Клик по строке в «избранных»: только цель HUD, без снятия выбора.</summary>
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

        // ── Геймпад и клавиатура ──────────────────────────────────────────────────────

        private void AddMainInteractive()
        {
            var frame = BuildMainFrame();

            if (MainTableOpen)
                _interactive.Add((MainTableCollapseRect(), ToggleMainTableExpanded,
                    T("main.table.collapse.tip")));

            AddMainModesInteractive();
            AddMainViewControlInteractive(frame);

            if (frame.ViewMode != MainViewMode.Location)
            {
                if (MainSearchRect(frame) is Rectangle search)
                {
                    _interactive.Add((search, FocusMainSearch, T("main.search.tip")));
                    if (!string.IsNullOrEmpty(_state.MainSearch))
                        _interactive.Add((MainSearchClearRect(search),
                            ClearMainSearch, T("main.search.clear.tip")));
                }
                _interactive.Add((MainScopeFieldRect(frame), ToggleMainScopeDropdown,
                    T("main.scope.tip")));
                AddMainScopeDropdownInteractive(frame);
            }

            AddMainRowsInteractive(frame);
        }

        private void AddMainModesInteractive()
        {
            for (int slot = 0; slot < MainModeOrder.Length; slot++)
            {
                var mode = MainModeOrder[slot];
                _interactive.Add((MainModeRect(slot), () => SetMainViewMode(mode),
                    T(MainModeTipKey(mode))));
            }
        }

        // Кроссбар и выбор локации попадают в фокус одинаково на вкладке и в панели.
        private void AddMainViewControlInteractive(MainFrame frame)
        {
            if (frame.ViewMode == MainViewMode.AtTime)
            {
                if (MainNowButtonVisible)
                    _interactive.Add((MainNowButtonRect(), SetMainViewTimeNow,
                        T("main.time.now.tip")));
                if (MainNowLabelRect() is Rectangle nowLabel)
                    _interactive.Add((nowLabel, SetMainViewTimeNow, T("main.time.now.tip")));
                if (MainNowSummaryRect() is Rectangle nowSummary)
                    _interactive.Add((nowSummary, SetMainViewTimeNow, T("main.time.now.tip")));
                _interactive.Add((MainTimeSliderHitRect(),
                    () => ShiftMainTime(1), T("main.time.tip")));
            }

            if (frame.ViewMode != MainViewMode.Location) return;

            _interactive.Add((MainLocationModeRect(frame), ToggleMainLocationToday,
                T("main.location.mode.tip")));
            if (MainLocationToday && MainLocationHorizonsFit)
            {
                for (int slot = 0; slot < MainLocationHorizonOrder.Length; slot++)
                {
                    var horizon = MainLocationHorizonOrder[slot];
                    _interactive.Add((MainLocationHorizonRect(frame, slot),
                        () => SetMainLocationHorizon(horizon), T("main.location.horizon.tip")));
                }
            }
            _interactive.Add((MainLocationFieldRect(frame), ToggleMainLocationDropdown,
                T("main.location.tip")));
            AddMainLocationDropdownInteractive(frame);
        }

        private void AddMainRowsInteractive(MainFrame frame)
        {
            if (frame.ShowExpand)
                _interactive.Add((MainTableButtonRect(frame), ToggleMainTableExpanded,
                    T("main.table.expand.tip")));

            // Карточка кликается как строка списка: житель из неё становится целью.
            if (!frame.EmptySelected && !string.IsNullOrEmpty(frame.Nearest.NpcName)
                && MainCardRect(frame) is Rectangle cardRect)
            {
                string cardNpc = frame.Nearest.NpcName;
                _interactive.Add((cardRect, () => ActivateMainRow(cardNpc),
                    T("main.now.target.tip")));
            }

            if (frame.EmptySelected && MainListHFor(frame) > 0)
            {
                _interactive.Add((MainEmptySelectRect(frame), () => SwitchTab(TabNpc),
                    T("main.emptySelect.tip")));
            }
            else
            {
                if (frame.RowCapacity > 0)
                {
                    int from = _mainWorldScroll;
                    for (int i = from; i < frame.Rows.Count && i - from < frame.Shown; i++)
                        AddMainWorldHit(frame, i, i - from);
                }
            }

            // Дорожка листает список с геймпада и клавиатуры: половины вверх и вниз.
            if (frame.MaxScroll > 0)
            {
                var track = MainWorldTrackRect(frame);
                int half = Math.Max(24, track.Height / 2);
                _interactive.Add((new Rectangle(track.X - 4, track.Y, track.Width + 8, half),
                    () => ScrollMainWorld(-1), T("main.scroll.up")));
                _interactive.Add((new Rectangle(track.X - 4, track.Y + half,
                    track.Width + 8, track.Height - half),
                    () => ScrollMainWorld(1), T("main.scroll.down")));
            }
        }

        private void AddMainScopeDropdownInteractive(MainFrame frame)
        {
            if (!_mainScopeDropdownOpen) return;

            var list = MainScopeDropdownRect(frame);
            for (int row = 0; row < MainScopeDropdownRows(frame); row++)
            {
                int index = _mainScopeDropdownScroll + row;
                if (index >= _mainScopeDropdownValues.Count) break;

                int idx = index;
                _interactive.Add((DropdownLayout.RowRect(list, row),
                    () => ApplyMainScope(idx),
                    MainScopeLabelFor(_mainScopeDropdownValues[index])));
            }
        }

        // Клик по строке только ведёт цель HUD: в избранное добавляет флажок строки.
        private void ActivateMainRow(string npc) => SetMainTarget(npc);

        // Строка под курсором: закреплённая первая или одна из прокручиваемых.
        private bool MainRowHit(MainFrame frame, int x, int y, out MainPresenceRow row,
            out Rectangle rect)
        {
            if (frame.RowCapacity > 0)
            {
                for (int i = _mainWorldScroll; i < frame.Rows.Count
                    && i - _mainWorldScroll < frame.Shown; i++)
                {
                    rect = MainWorldRowRect(frame, i - _mainWorldScroll);
                    if (!rect.Contains(x, y)) continue;
                    row = frame.Rows[i];
                    return true;
                }
            }

            row = default;
            rect = default;
            return false;
        }

        // Shift+клик и правый клик по строке: цель HUD в любом режиме.
        private bool ClickMainTargetRow(MainFrame frame, int x, int y)
        {
            if (!MainRowHit(frame, x, y, out var row, out _)) return false;

            if (MainIsSelected(row.NpcName)) SetMainTarget(row.NpcName);
            else SelectMainTarget(row.NpcName);
            return true;
        }

        private void AddMainWorldHit(MainFrame frame, int index, int shown)
        {
            string npc = frame.Rows[index].NpcName;
            var rowRect = MainWorldRowRect(frame, shown);
            _interactive.Add((rowRect, () => ActivateMainRow(npc), T("main.now.target.tip")));
            _interactive.Add((MainFavRect(rowRect), () => ToggleMainSelection(npc),
                T(MainIsSelected(npc) ? "main.btn.deselect.tip" : "main.btn.select.tip")));
        }

        /// <summary>Стрелки и геймпад водят цель по списку, начиная с закреплённой строки.</summary>
        private void MoveMainTarget(int delta)
        {
            var frame = BuildMainFrame();
            if (delta == 0) return;

            // Строка карточки (закреплённая в «На время») идёт первой в обходе: в frame.Rows её нет.
            var (nav, cardOffset) = MainTabLayout.NavRows(frame.Rows, frame.Nearest);
            if (nav.Count == 0) return;

            int index = nav.FindIndex(row => string.Equals(row.NpcName,
                _state.CurrentNpcName, StringComparison.Ordinal));
            // Цели нет в списке — обход начинается с первой строки, а не с середины.
            if (index < 0) index = 0;
            int next = Math.Max(0, Math.Min(nav.Count - 1, index + delta));
            if (next == index) return;

            SetMainTarget(nav[next].NpcName);
            // Прокрутка живёт на frame.Rows: у строки карточки номер -1, она и так видна.
            int scrollIndex = next - cardOffset;
            if (scrollIndex < 0) _mainWorldScroll = 0;
            else ScrollMainWorldTo(frame, scrollIndex);
            Game1.playSound("smallSelect");
        }

        // Цель всегда видна: список подводится к её строке.
        private void ScrollMainWorldTo(MainFrame frame, int index)
        {
            if (index < _mainWorldScroll) _mainWorldScroll = index;
            else if (index >= _mainWorldScroll + frame.Shown)
                _mainWorldScroll = index - frame.Shown + 1;

            _mainWorldScroll = UiMath.ClampScroll(_mainWorldScroll,
                frame.Rows.Count, frame.Shown);
        }

        // ── Обработка кликов ──────────────────────────────────────────────────────────

        // Поле поиска: крестик очищает, клик по полю забирает ввод.
        private bool ClickMainSearchField(Rectangle search, int x, int y, bool playSound)
        {
            if (!search.Contains(x, y)) return false;

            if (!string.IsNullOrEmpty(_state.MainSearch)
                && MainSearchClearRect(search).Contains(x, y))
            {
                ClearMainSearch();
                ClickSound(playSound);
                return true;
            }

            FocusMainSearch();
            return true;
        }

        private int MainModeSlotAt(int x, int y)
        {
            for (int slot = 0; slot < MainModeOrder.Length; slot++)
                if (MainModeRect(slot).Contains(x, y)) return slot;

            return -1;
        }

        private bool ClickMainModeSlot(int x, int y, bool playSound)
        {
            int slot = MainModeSlotAt(x, y);
            if (slot < 0) return false;

            SetMainViewMode(MainModeOrder[slot]);
            ClickSound(playSound);
            return true;
        }

        // Кроссбар, переключатель «Сейчас/Сегодня» и поле локации: общий код вкладки и панели.
        private bool ClickMainViewControl(int x, int y, MainFrame frame, bool playSound)
        {
            if ((MainNowButtonVisible && MainNowButtonRect().Contains(x, y))
                || (MainNowLabelRect() is Rectangle nowLabel && nowLabel.Contains(x, y))
                || (MainNowSummaryRect() is Rectangle nowSummary && nowSummary.Contains(x, y)))
            {
                SetMainViewTimeNow();
                ClickSound(playSound);
                return true;
            }

            if (frame.ViewMode == MainViewMode.AtTime && MainTimeSliderHitRect().Contains(x, y))
            {
                _mainTimeDragging = true;
                ApplyMainTimeX(x);
                return true;
            }

            if (frame.ViewMode != MainViewMode.Location) return false;

            if (MainLocationModeRect(frame).Contains(x, y))
            {
                ToggleMainLocationToday();
                ClickSound(playSound);
                return true;
            }

            if (MainLocationToday && MainLocationHorizonsFit
                && ClickMainLocationHorizon(frame, x, y, playSound)) return true;

            if (!MainLocationFieldRect(frame).Contains(x, y)) return false;

            ToggleMainLocationDropdown();
            ClickSound(playSound);
            return true;
        }

        private void ClickMain(int x, int y, bool playSound)
        {
            var frame = BuildMainFrame();

            // Клик вне панели закрывает её: окно под ней уже не рисуется.
            if (MainTableOpen && !MainTablePanelRect().Contains(x, y))
            {
                ToggleMainTableExpanded();
                return;
            }

            if (MainTableOpen && MainTableCollapseRect().Contains(x, y))
            {
                ToggleMainTableExpanded();
                ClickSound(playSound);
                return;
            }

            if (MainSearchRect(frame) is Rectangle search
                && ClickMainSearchField(search, x, y, playSound)) return;
            if (_mainSearchFocused) _mainSearchFocused = false;

            if (ClickMainLocationDropdown(frame, x, y)) return;
            if (ClickMainScopeDropdown(frame, x, y)) return;

            if (frame.ShowExpand && MainTableButtonRect(frame).Contains(x, y))
            {
                ToggleMainTableExpanded();
                ClickSound(playSound);
                return;
            }

            if (ClickMainModeSlot(x, y, playSound)) return;
            if (ClickMainViewControl(x, y, frame, playSound)) return;

            if (MainScopeFieldRect(frame).Contains(x, y))
            {
                ToggleMainScopeDropdown();
                ClickSound(playSound);
                return;
            }

            if (frame.EmptySelected && MainListHFor(frame) > 0
                && MainEmptySelectRect(frame).Contains(x, y))
            {
                SwitchTab(TabNpc);
                ClickSound(playSound);
                return;
            }

            // Полоса прокрутки списка: перетаскивание бегунка, как в списке NPC.
            if (frame.MaxScroll > 0 && MainWorldTrackRect(frame).Contains(x, y))
            {
                _mainWorldDragging = true;
                ApplyMainWorldScrollFromY(y);
                return;
            }

            // Shift+клик по строке назначает цель HUD, не меняя выбор.
            if (IsShiftHeld() && ClickMainTargetRow(frame, x, y))
            {
                ClickSound(playSound);
                return;
            }

            // Клик по строке, включая закреплённую: флажок избранного, кнопка шагов, метка алертов,
            // иначе — цель HUD.
            if (MainRowHit(frame, x, y, out var hit, out var hitRect))
            {
                if (MainFavRect(hitRect).Contains(x, y))
                {
                    ToggleMainSelection(hit.NpcName);
                    ClickSound(playSound);
                    return;
                }

                if (MainStepButtonRect(hitRect).Contains(x, y))
                {
                    // Смену вкладки озвучивает сам SwitchTab.
                    OpenMainSteps(hit.NpcName);
                    return;
                }

                if (frame.ViewMode == MainViewMode.Schedule
                    && MainAlertMarkRect(hitRect, hit) is Rectangle mark
                    && mark.Contains(x, y))
                {
                    ToggleNpcAlerts(hit.NpcName);
                    ClickSound(playSound);
                    return;
                }

                ActivateMainRow(hit.NpcName);
                ClickSound(playSound);
            }

        }

        private static void ClickSound(bool playSound)
        {
            if (playSound) Game1.playSound("smallSelect");
        }
    }
}
