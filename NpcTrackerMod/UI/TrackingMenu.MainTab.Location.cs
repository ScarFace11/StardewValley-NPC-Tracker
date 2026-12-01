using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Режим «По локации»: посетители, приходы и уходы выбранной локации.</summary>
    public partial class TrackingMenu
    {
        // null — текущая локация игрока; иначе выбранное внутреннее имя локации.
        private string _mainLocationName;
        private List<MainPresenceRow> _mainLocationRows;
        private string _mainLocationRowsName;
        private int _mainLocationRevision = -1;
        private int _mainLocationTime = -1;
        private int _mainLocationDay = -1;
        private bool _mainLocationRowsToday;
        // false — только посетители сейчас, true — все приходы и уходы дня.
        private bool _mainLocationToday;
        private List<(string Npc, IReadOnlyList<ScheduleSpan> Spans)> _mainSpans;
        private int _mainSpansDay = -1;
        private int _mainSpansRevision = -1;
        private List<string> _mainLocationChoices;
        private int _mainLocationChoicesDay = -1;
        private int _mainLocationChoicesRevision = -1;
        // Горизонт списка «Сегодня»: сколько событий вперёд показывать.
        private enum MainLocationHorizon { TwoHours, SixHours, Day }

        private static readonly MainLocationHorizon[] MainLocationHorizonOrder =
        {
            MainLocationHorizon.TwoHours, MainLocationHorizon.SixHours, MainLocationHorizon.Day
        };

        private MainLocationHorizon _mainLocationHorizon = MainLocationHorizon.Day;
        private MainLocationHorizon _mainLocationRowsHorizon = MainLocationHorizon.Day;
        private int _mainTravelMinutes = -1;
        private string _mainTravelFrom;
        private string _mainTravelTo;
        private int _mainTravelDay = -1;
        private bool _mainLocationDropdownOpen;
        private int _mainLocationDropdownIndex;
        private int _mainLocationDropdownScroll;
        private readonly List<string> _mainLocationDropdownValues = new List<string>();

        private string MainLocationNow =>
            !string.IsNullOrEmpty(_mainLocationName) && MainLocationKnown(_mainLocationName)
                ? _mainLocationName
                : Game1.currentLocation?.Name;

        // Выбранная локация могла исчезнуть из расписаний после смены дня или мода.
        private bool MainLocationKnown(string name)
        {
            foreach (string choice in MainLocationChoices())
                if (string.Equals(choice, name, StringComparison.OrdinalIgnoreCase)) return true;

            return false;
        }

        // Скорость игрока для оценки ходьбы — та же, что у NPC в инспекторе.
        private static double MainPlayerSpeed =>
            Game1.player == null
                ? NpcTravelTime.DefaultSpeed
                : Math.Max(1.0, Game1.player.Speed + Game1.player.addedSpeed);

        // Сколько идти игроку до выбранной локации: путь по варпам и ходьба; null — пути нет.
        private int? MainLocationTravelMinutes()
        {
            string from = Game1.currentLocation?.Name;
            string to = MainLocationNow;
            if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) return null;
            if (SameLocation(from, to)) return 0;

            if (_mainTravelMinutes >= 0 && _mainTravelDay == MainCacheDay
                && string.Equals(_mainTravelFrom, from, StringComparison.Ordinal)
                && string.Equals(_mainTravelTo, to, StringComparison.Ordinal))
                return _mainTravelMinutes;

            var path = LocationTravel.FindPath(from, to);
            int? minutes = path.Count > 1
                ? NpcTravelTime.PlayerMinutes(path.Count - 1, MainPlayerSpeed,
                    _state.RealMillisecondsPerGameMinute)
                : (int?)null;

            _mainTravelFrom = from;
            _mainTravelTo = to;
            _mainTravelDay = MainCacheDay;
            _mainTravelMinutes = minutes ?? -1;
            return minutes;
        }

        // Подпись «идти ~N» для строки и карточки; пусто, если игрок уже здесь.
        private string MainTravelLabel()
        {
            int? minutes = MainLocationTravelMinutes();
            if (!(minutes is int value) || value < 1) return null;

            return T("main.location.travel", new { time = MainMinutesLabel(value) });
        }

        private string MainPlaceTitle(MainFrame frame) =>
            frame.ViewMode == MainViewMode.Location
                ? LocationTitle(MainLocationNow)
                : LocationTitle(Game1.currentLocation?.Name);

        private string LocationTitle(string location) =>
            string.IsNullOrEmpty(location) ? T("main.now.title") : DisplayLocationName(location);

        private string MainLocationLabelFor(string value) =>
            string.IsNullOrEmpty(value) ? T("main.location.current") : DisplayLocationName(value);

        // Отрезки всех жителей на снимок: BuildSchedule дорогой, поэтому кеш по ревизии.
        private List<(string Npc, IReadOnlyList<ScheduleSpan> Spans)> MainScheduleSpans()
        {
            int revision = _registry.Store.Revision;
            if (_mainSpans != null && _mainSpansDay == MainCacheDay
                && _mainSpansRevision == revision) return _mainSpans;

            var spans = new List<(string Npc, IReadOnlyList<ScheduleSpan> Spans)>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (_registry.GameNpcs != null)
            {
                foreach (var npc in _registry.GameNpcs)
                {
                    if (npc?.Name == null || !seen.Add(npc.Name)) continue;

                    spans.Add((npc.Name, TileInspectProvider.BuildSchedule(_registry, _state,
                        npc, npc.Name, preferSelectedVariant: false)));
                }
            }

            _mainSpans = spans;
            _mainSpansDay = MainCacheDay;
            _mainSpansRevision = revision;
            return _mainSpans;
        }

        private List<string> MainLocationChoices()
        {
            int revision = _registry.Store.Revision;
            if (_mainLocationChoices != null && _mainLocationChoicesDay == MainCacheDay
                && _mainLocationChoicesRevision == revision)
                return _mainLocationChoices;

            _mainLocationChoices = LocationEventBuilder.LocationNames(MainScheduleSpans());
            _mainLocationChoicesDay = MainCacheDay;
            _mainLocationChoicesRevision = revision;
            return _mainLocationChoices;
        }

        // Жители, физически стоящие в локации: расписание может о них молчать.
        private List<string> MainLocationPresent(string location)
        {
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (_registry.GameNpcs != null)
            {
                foreach (var npc in _registry.GameNpcs)
                {
                    if (npc?.Name == null || !seen.Add(npc.Name)) continue;
                    if (SameLocation(npc.currentLocation?.Name, location)) names.Add(npc.Name);
                }
            }

            if (!SameLocation(Game1.currentLocation?.Name, location)) return names;

            foreach (string name in CurrentLocationNpcNames())
                if (!string.IsNullOrEmpty(name) && seen.Add(name)) names.Add(name);

            return names;
        }

        private IReadOnlyList<ScheduleSpan> MainSpansFor(string npc)
        {
            foreach (var item in MainScheduleSpans())
                if (string.Equals(item.Npc, npc, StringComparison.Ordinal)) return item.Spans;

            return null;
        }

        // Конец стоянки берётся только из отрезков: утро до первой записи уже покрыто домом.
        private MainPresenceRow MainLocationHereRow(string npc, string location)
        {
            var spans = MainSpansFor(npc);
            if (spans != null && ScheduleSpanPicker.TryGetStay(spans, Game1.timeOfDay,
                    out string current, out int endTime, out string destination)
                && SameLocation(current, location))
            {
                // Открытая последняя запись длится до конца игрового дня (02:00).
                const int dayEnd = 2600;
                int leaveTime = endTime > 0 ? endTime : dayEnd;
                return new MainPresenceRow(npc,
                    ScheduleTime.MinutesUntil(Game1.timeOfDay, leaveTime), leaveTime, destination,
                    MainRowKind.Here, location);
            }

            // Утро до первой записи уже покрыто домом, поэтому время стоянки здесь не угадывается.
            return new MainPresenceRow(npc, null, 0, null, MainRowKind.Here, location);
        }

        // События локации кешируются вместе с ревизией стора и текущим временем.
        private List<MainPresenceRow> MainLocationRows()
        {
            string location = MainLocationNow;
            if (string.IsNullOrEmpty(location)) return new List<MainPresenceRow>();

            int revision = _registry.Store.Revision;
            if (_mainLocationRows != null && _mainLocationRevision == revision
                && _mainLocationTime == Game1.timeOfDay && _mainLocationDay == MainCacheDay
                && _mainLocationRowsToday == _mainLocationToday
                && _mainLocationRowsHorizon == MainLocationHorizonActive
                && string.Equals(_mainLocationRowsName, location, StringComparison.Ordinal))
                return _mainLocationRows;

            var rows = new List<MainPresenceRow>();
            foreach (var item in LocationEventBuilder.Build(location, Game1.timeOfDay,
                MainScheduleSpans(), MainLocationPresent(location)))
            {
                if (!_mainLocationToday && item.Kind != LocationEventKind.Here) continue;

                switch (item.Kind)
                {
                    case LocationEventKind.Here:
                        rows.Add(MainLocationHereRow(item.NpcName, location));
                        break;
                    case LocationEventKind.Arrive:
                        rows.Add(new MainPresenceRow(item.NpcName, item.MinutesLeft, item.Time,
                            location, MainRowKind.Arrive, item.From));
                        break;
                    default:
                        rows.Add(new MainPresenceRow(item.NpcName, item.MinutesLeft, item.Time,
                            item.To, MainRowKind.Leaves, location));
                        break;
                }
            }

            // Готовые строки дешево режутся по горизонту; те, кто уже здесь, остаются всегда.
            int horizonMinutes = MainLocationHorizonMinutes(MainLocationHorizonActive);
            if (horizonMinutes > 0)
            {
                rows.RemoveAll(row => row.Kind != MainRowKind.Here
                    && !(row.MinutesLeft is int left && left <= horizonMinutes));
            }

            _mainLocationRows = rows;
            _mainLocationRowsName = location;
            _mainLocationRowsToday = _mainLocationToday;
            _mainLocationRowsHorizon = MainLocationHorizonActive;
            _mainLocationRevision = revision;
            _mainLocationTime = Game1.timeOfDay;
            _mainLocationDay = MainCacheDay;
            return _mainLocationRows;
        }

        private string MainLocationSummary(MainFrame frame)
        {
            if (frame.Rows.Count == 0)
                return T(_mainLocationToday ? "main.location.empty" : "main.location.emptyNow");

            int here = 0;
            int arrive = 0;
            int leave = 0;
            foreach (var row in frame.Rows)
            {
                switch (row.Kind)
                {
                    case MainRowKind.Here: here++; break;
                    case MainRowKind.Arrive: arrive++; break;
                    case MainRowKind.Leaves: leave++; break;
                }
            }

            if (!_mainLocationToday) return T("main.location.summaryNow", new { here });

            return T("main.location.summary", new { here, arrive, leave });
        }

        // Карточка локации: ближайшее событие, иначе выбранный или первый посетитель.
        private static MainPresenceRow MainLocationCardRow(List<MainPresenceRow> rows, string target)
        {
            var nearest = MainTabLayout.NearestHereRow(rows);
            if (!string.IsNullOrEmpty(nearest.NpcName)) return nearest;

            foreach (var row in rows)
                if (string.Equals(row.NpcName, target, StringComparison.Ordinal)) return row;

            return rows.Count > 0 ? rows[0] : default(MainPresenceRow);
        }

        // Три горизонта «Сегодня»: 2 часа, 6 часов, весь день.
        private bool ClickMainLocationHorizon(MainFrame frame, int x, int y, bool playSound)
        {
            for (int slot = 0; slot < MainLocationHorizonOrder.Length; slot++)
            {
                if (!MainLocationHorizonRect(frame, slot).Contains(x, y)) continue;

                SetMainLocationHorizon(MainLocationHorizonOrder[slot]);
                ClickSound(playSound);
                return true;
            }

            return false;
        }

        private void SetMainLocationHorizon(MainLocationHorizon horizon)
        {
            if (_mainLocationHorizon == horizon) return;

            _mainLocationHorizon = horizon;
            _mainWorldScroll = 0;
            RebuildInteractive();
        }

        private void ToggleMainLocationToday()
        {
            _mainLocationToday = !_mainLocationToday;
            _mainWorldScroll = 0;
            RebuildInteractive();
        }

        private int MainLocationModeW
        {
            get
            {
                float widest = Math.Max(
                    UiMeasure.Width(Game1.smallFont, T("main.location.mode.now")),
                    UiMeasure.Width(Game1.smallFont, T("main.location.mode.today")));
                return (int)Math.Ceiling(widest) + 24;
            }
        }

        private Rectangle MainLocationModeRect(MainFrame frame) =>
            new Rectangle(MainLeft,
                frame.ListHeaderTop + (MainListHeaderH - MainScopeFieldH) / 2,
                MainLocationModeW, MainScopeFieldH);

        private string MainLocationHorizonLabel(MainLocationHorizon horizon) => horizon switch
        {
            MainLocationHorizon.TwoHours => T("main.location.horizon.h2"),
            MainLocationHorizon.SixHours => T("main.location.horizon.h6"),
            _ => T("main.location.horizon.day"),
        };

        // -1 — весь день, иначе минуты горизонта.
        private static int MainLocationHorizonMinutes(MainLocationHorizon horizon) => horizon switch
        {
            MainLocationHorizon.TwoHours => 120,
            MainLocationHorizon.SixHours => 360,
            _ => -1,
        };

        // Кнопки горизонта одной ширины: поле локации не дёргается при смене фильтра.
        private int MainLocationHorizonW
        {
            get
            {
                float widest = 0f;
                foreach (var horizon in MainLocationHorizonOrder)
                    widest = Math.Max(widest,
                        UiMeasure.Width(Game1.smallFont, MainLocationHorizonLabel(horizon)));
                return (int)Math.Ceiling(widest) + 20;
            }
        }

        private int MainLocationHorizonBlockW =>
            MainLocationHorizonOrder.Length * (MainLocationHorizonW + MainGap);

        // В узком окне горизонт уступает место названию локации.
        private bool MainLocationHorizonsFit =>
            MainWidth - (MainLocationModeW + MainGap * 2 + MainLocationHorizonBlockW)
                - (MAIN_TABLE_BUTTON + MainGap) >= 120;

        // Фильтр включается только когда кнопки видны: скрытый фильтр не должен резать список.
        private MainLocationHorizon MainLocationHorizonActive =>
            _mainLocationToday && MainLocationHorizonsFit
                ? _mainLocationHorizon
                : MainLocationHorizon.Day;

        private Rectangle MainLocationHorizonRect(MainFrame frame, int slot)
        {
            var mode = MainLocationModeRect(frame);
            return new Rectangle(mode.Right + MainGap + slot * (MainLocationHorizonW + MainGap),
                mode.Y, MainLocationHorizonW, MainScopeFieldH);
        }

        // Поле занимает всю оставшуюся строку: длинные названия локаций больше не режутся.
        private Rectangle MainLocationFieldRect(MainFrame frame)
        {
            var mode = MainLocationModeRect(frame);
            int left = mode.Right;
            // В «Сегодня» перед полем стоят три горизонта.
            if (_mainLocationToday && MainLocationHorizonsFit)
                left = MainLocationHorizonRect(frame, MainLocationHorizonOrder.Length - 1).Right;
            return new Rectangle(left + MainGap, mode.Y,
                Math.Max(1, MainListFieldRight(frame) - left - MainGap), MainScopeFieldH);
        }

        private void DrawMainLocationHeader(SpriteBatch b, MainFrame frame, Point mouse)
        {
            var mode = MainLocationModeRect(frame);
            bool modeHover = mode.Contains(mouse);
            UiTheme.DrawStateButton(b, mode,
                T(_mainLocationToday ? "main.location.mode.today" : "main.location.mode.now"),
                _mainLocationToday, modeHover);
            if (modeHover) _hoverText = T("main.location.mode.tip");

            if (_mainLocationToday && MainLocationHorizonsFit)
            {
                for (int slot = 0; slot < MainLocationHorizonOrder.Length; slot++)
                {
                    var horizon = MainLocationHorizonOrder[slot];
                    var horizonRect = MainLocationHorizonRect(frame, slot);
                    bool horizonHover = horizonRect.Contains(mouse);
                    UiTheme.DrawStateButton(b, horizonRect, MainLocationHorizonLabel(horizon),
                        _mainLocationHorizon == horizon, horizonHover);
                    if (horizonHover) _hoverText = T("main.location.horizon.tip");
                }
            }

            var field = MainLocationFieldRect(frame);
            DropdownLayout.DrawField(b, field, MainLocationLabelFor(MainLocationNow));
            if (field.Contains(mouse)) _hoverText = T("main.location.tip");
        }

        // Список выровнен по полю локации; первая строка внутри — поле поиска.
        private Rectangle MainLocationDropdownRect(MainFrame frame) =>
            DropdownLayout.ListRect(MainLocationFieldRect(frame),
                Math.Min(_mainLocationDropdownValues.Count, DropdownLayout.MaxRows - 1),
                Frame, DropdownLayout.RowH, alignToField: true);

        private static Rectangle MainLocationSearchRowRect(Rectangle list) =>
            new Rectangle(list.X + 8, list.Y + 4,
                Math.Max(1, list.Width - 8 - ScrollPane.Inset), DropdownLayout.RowH - 2);

        private static Rectangle MainLocationValueRect(Rectangle list, int row) =>
            new Rectangle(list.X + 8, list.Y + 4 + (row + 1) * DropdownLayout.RowH,
                Math.Max(1, list.Width - 8 - ScrollPane.Inset), DropdownLayout.RowH - 2);

        private static int MainLocationDropdownRows(Rectangle list) =>
            Math.Max(1, (list.Height - 8 - DropdownLayout.RowH) / DropdownLayout.RowH);

        private int MainLocationDropdownRows(MainFrame frame) =>
            MainLocationDropdownRows(MainLocationDropdownRect(frame));

        private int MainLocationDropdownMaxScroll(MainFrame frame) =>
            UiMath.ScrollMax(_mainLocationDropdownValues.Count,
                MainLocationDropdownRows(frame));

        private void ToggleMainLocationDropdown()
        {
            if (_mainLocationDropdownOpen)
            {
                CloseMainLocationDropdown();
                return;
            }

            OpenMainLocationDropdown();
        }

        private void OpenMainLocationDropdown()
        {
            CloseMainScopeDropdown(false);
            _mainLocationDropdownOpen = true;
            // Ввод сразу попадает в поиск внутри списка.
            _mainSearchFocused = true;
            _searchFocused = false;
            RebuildMainLocationValues();
            RebuildInteractive();
        }

        // Поиск сужает выпадающий список, не меняя сам набор известных локаций.
        private void RefreshMainLocationDropdown()
        {
            if (!_mainLocationDropdownOpen) return;

            RebuildMainLocationValues();
            RebuildInteractive();
        }

        // Курсор встаёт на выбранную локацию, а если поиск её скрыл — на «Текущую».
        private void RebuildMainLocationValues()
        {
            _mainLocationDropdownValues.Clear();
            _mainLocationDropdownValues.Add(string.Empty);
            _mainLocationDropdownValues.AddRange(MainLocationFilteredChoices());

            int selected = string.IsNullOrEmpty(_mainLocationName)
                ? 0
                : _mainLocationDropdownValues.IndexOf(_mainLocationName);
            _mainLocationDropdownIndex = selected >= 0 ? selected : 0;
            _mainLocationDropdownScroll = 0;
        }

        private List<string> MainLocationFilteredChoices()
        {
            string query = _state.MainLocationSearch?.Trim();
            if (string.IsNullOrEmpty(query)) return MainLocationChoices();

            var matches = new List<string>();
            foreach (string name in MainLocationChoices())
            {
                if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || DisplayLocationName(name).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    matches.Add(name);
            }

            return matches;
        }

        private void CloseMainLocationDropdown(bool rebuild = true)
        {
            if (!_mainLocationDropdownOpen) return;

            _mainLocationDropdownOpen = false;
            _mainLocationDropdownValues.Clear();
            _mainLocationDropdownScroll = 0;
            // Поиск живёт только внутри открытого списка: следующее открытие начинается с полного набора.
            _state.MainLocationSearch = string.Empty;
            _mainSearchFocused = false;
            if (rebuild) RebuildInteractive();
        }

        private void ApplyMainLocation(int index)
        {
            if (index < 0 || index >= _mainLocationDropdownValues.Count) return;

            string value = _mainLocationDropdownValues[index];
            _mainLocationName = string.IsNullOrEmpty(value) ? null : value;
            _mainWorldScroll = 0;
            CloseMainLocationDropdown();
        }

        private void MoveMainLocationDropdown(MainFrame frame, int delta)
        {
            if (!_mainLocationDropdownOpen || _mainLocationDropdownValues.Count == 0) return;

            _mainLocationDropdownIndex = UiMath.WrapIndex(_mainLocationDropdownIndex, delta,
                _mainLocationDropdownValues.Count);
            EnsureMainLocationDropdownVisible(frame);
            Game1.playSound("smallSelect");
        }

        private void EnsureMainLocationDropdownVisible(MainFrame frame)
        {
            int rows = MainLocationDropdownRows(frame);
            if (_mainLocationDropdownIndex < _mainLocationDropdownScroll)
                _mainLocationDropdownScroll = _mainLocationDropdownIndex;
            else if (_mainLocationDropdownIndex >= _mainLocationDropdownScroll + rows)
                _mainLocationDropdownScroll = _mainLocationDropdownIndex - rows + 1;

            _mainLocationDropdownScroll = UiMath.ClampScroll(_mainLocationDropdownScroll,
                _mainLocationDropdownValues.Count, rows);
        }

        private void ScrollMainLocationDropdown(int delta)
        {
            if (!_mainLocationDropdownOpen) return;

            _mainLocationDropdownScroll = UiMath.ClampScroll(
                _mainLocationDropdownScroll + delta,
                _mainLocationDropdownValues.Count,
                MainLocationDropdownRows(BuildMainFrame()));
        }

        private bool ClickMainLocationDropdown(MainFrame frame, int x, int y)
        {
            if (!_mainLocationDropdownOpen) return false;

            var list = MainLocationDropdownRect(frame);
            if (list.Contains(x, y))
            {
                var searchRow = MainLocationSearchRowRect(list);
                if (searchRow.Contains(x, y))
                {
                    if (!string.IsNullOrEmpty(_state.MainLocationSearch)
                        && MainSearchClearRect(searchRow).Contains(x, y))
                    {
                        ClearMainLocationSearch();
                    }
                    else
                    {
                        FocusMainSearch();
                    }
                    return true;
                }

                int row = (y - list.Y - 4 - DropdownLayout.RowH) / DropdownLayout.RowH;
                int index = _mainLocationDropdownScroll + row;
                if (row >= 0 && row < MainLocationDropdownRows(frame)
                    && index < _mainLocationDropdownValues.Count)
                    ApplyMainLocation(index);
                return true;
            }

            // Повторный клик по полю только закрывает список; переключатели обрабатываются дальше.
            bool continuesToControls = MainLocationModeRect(frame).Contains(x, y)
                || MainModeSlotAt(x, y) >= 0;
            CloseMainLocationDropdown();
            return !continuesToControls;
        }

        private bool HandleMainLocationDropdownKey(MainFrame frame, Keys key)
        {
            if (!_mainLocationDropdownOpen) return false;

            switch (key)
            {
                case Keys.Up: MoveMainLocationDropdown(frame, -1); return true;
                case Keys.Down: MoveMainLocationDropdown(frame, +1); return true;
                case Keys.Enter:
                case Keys.Space: ApplyMainLocation(_mainLocationDropdownIndex); return true;
                case Keys.Escape: CloseMainLocationDropdown(); return true;
                case Keys.Tab: CloseMainLocationDropdown(); return false;
                default: return false;
            }
        }

        private void AddMainLocationDropdownInteractive(MainFrame frame)
        {
            if (!_mainLocationDropdownOpen) return;

            var list = MainLocationDropdownRect(frame);
            var searchRow = MainLocationSearchRowRect(list);
            _interactive.Add((searchRow, FocusMainSearch, T("main.location.search.tip")));
            if (!string.IsNullOrEmpty(_state.MainLocationSearch))
                _interactive.Add((MainSearchClearRect(searchRow),
                    ClearMainLocationSearch, T("main.search.clear.tip")));
            for (int row = 0; row < MainLocationDropdownRows(frame); row++)
            {
                int index = _mainLocationDropdownScroll + row;
                if (index >= _mainLocationDropdownValues.Count) break;

                int picked = index;
                _interactive.Add((MainLocationValueRect(list, row),
                    () => ApplyMainLocation(picked),
                    MainLocationLabelFor(_mainLocationDropdownValues[index])));
            }
        }

        private void DrawMainLocationDropdown(SpriteBatch b, MainFrame frame)
        {
            if (!_mainLocationDropdownOpen || _mainLocationDropdownValues.Count == 0) return;

            var list = MainLocationDropdownRect(frame);
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = MainLocationDropdownRows(frame);
            _mainLocationDropdownScroll = UiMath.ClampScroll(_mainLocationDropdownScroll,
                _mainLocationDropdownValues.Count, rows);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            DrawMainSearch(b, MainLocationSearchRowRect(list), mouse,
                _state.MainLocationSearch, T("main.location.search.placeholder"),
                T("main.location.search.tip"), _mainSearchFocused);

            for (int row = 0; row < rows; row++)
            {
                int index = _mainLocationDropdownScroll + row;
                if (index >= _mainLocationDropdownValues.Count) break;

                var rect = MainLocationValueRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;

                if (index == _mainLocationDropdownIndex) UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (rect.Contains(mouse)) UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                UiText.Draw(b, Game1.smallFont,
                    MainLocationLabelFor(_mainLocationDropdownValues[index]), rect,
                    UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);
            }

            if (MainLocationDropdownMaxScroll(frame) <= 0) return;

            // Жёлоб начинается под строкой поиска, а не поверх неё.
            var track = DropdownLayout.ScrollTrack(list);
            track = new Rectangle(track.X, track.Y + DropdownLayout.RowH, track.Width,
                Math.Max(1, track.Height - DropdownLayout.RowH));
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height,
                _mainLocationDropdownValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _mainLocationDropdownScroll, MainLocationDropdownMaxScroll(frame));
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
        }

        // Строка локации: имя, событие второй строкой и время до него справа.
        private void DrawMainLocationRow(SpriteBatch b, Rectangle row, MainPresenceRow presence)
        {
            int timeW = MainTimeWidth();
            var (avatar, textX, textW, lineY) = MainRowLayout(row, timeW + 8);
            DrawMainAvatar(b, avatar, presence.NpcName);

            UiText.Draw(b, Game1.smallFont, presence.NpcName,
                new Rectangle(textX, lineY, textW, MainLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);

            string status = presence.Kind switch
            {
                MainRowKind.Arrive => string.IsNullOrEmpty(presence.Location)
                    ? T("main.location.arrives")
                    : T("main.location.arrivesFrom",
                        new { location = DisplayLocationName(presence.Location) }),
                MainRowKind.Leaves => string.IsNullOrEmpty(presence.Destination)
                    ? T("main.location.leaves")
                    : T("main.location.leavesTo",
                        new { location = DisplayLocationName(presence.Destination) }),
                MainRowKind.Here when presence.LeaveTime > 0 =>
                    T("main.location.hereUntil",
                        new { time = DisplayText.Time(presence.LeaveTime) }),
                _ => T("main.location.here"),
            };
            // Справа на второй строке — сколько идти игроку до этой локации.
            string travel = MainTravelLabel();
            int travelW = travel == null
                ? 0
                : Math.Min(MainLabelW(travel) + 2, Math.Max(1, textW / 2));
            UiText.Draw(b, Game1.smallFont, status,
                new Rectangle(textX, lineY + MainLineH,
                    Math.Max(1, textW - (travelW > 0 ? travelW + 6 : 0)), MainLineH),
                UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);

            if (travel != null)
            {
                var travelRect = new Rectangle(textX + textW - travelW, lineY + MainLineH,
                    travelW, MainLineH);
                UiText.Draw(b, Game1.smallFont, travel, travelRect,
                    UiColors.Muted, UiTextAlign.Right, 1f, false, 0.87f, null);
                if (travelRect.Contains(Game1.getMouseX(), Game1.getMouseY()))
                    _hoverText = T("main.location.travel.tip");
            }

            string time;
            if (presence.MinutesLeft is int left)
                time = T(presence.Kind == MainRowKind.Here
                        ? "main.time.remaining"
                        : "main.now.until",
                    new { time = MainMinutesLabel(left) });
            else if (presence.Kind == MainRowKind.Here)
                time = T("main.location.timeUnknown");
            else
                time = "—";
            UiText.Draw(b, Game1.smallFont, time,
                new Rectangle(MainRowAuxRight(row) - timeW, lineY, timeW, MainLineH),
                UiColors.Time, UiTextAlign.Right, 1f, false, 0.87f, null);
        }
    }
}
