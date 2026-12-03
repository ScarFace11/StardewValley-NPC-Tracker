using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Tracking;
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
        // false — только посетители сейчас, true — все приходы и уходы дня; выбор переживает закрытие меню.
        private bool MainLocationToday
        {
            get => _state.MainLocationToday;
            set => _state.MainLocationToday = value;
        }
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
        // Фильтр выпадающего списка: только локации, где сейчас стоят жители.
        private bool _mainLocationOnlyPopulated;
        // Данные подсказки строки: полное название и все портреты, если текст или иконки не влезли.
        private string _mainLocationTipValue;
        private List<(string Name, bool Here)> _mainLocationTipNpcs;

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

        // Подпись «идти N» для карточки; пусто, если игрок уже здесь.
        private string MainTravelLabel()
        {
            int? minutes = MainLocationTravelMinutes();
            if (!(minutes is int value) || value < 1) return null;

            return T("main.location.travel", new { time = MainMinutesLabel(value) });
        }

        // Заголовок называет набор: место — только для «в этой локации», иначе «Все жители»/«Избранные».
        private string MainPlaceTitle(MainFrame frame)
        {
            if (frame.ViewMode == MainViewMode.Location) return LocationTitle(MainLocationNow);
            if (frame.Scope == MainScope.All) return T("main.title.all");
            if (frame.Scope == MainScope.Selected) return T("main.title.selected");

            return LocationTitle(Game1.currentLocation?.Name);
        }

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
                    if (!NpcRegistry.IsVillager(npc) || !seen.Add(npc.Name)) continue;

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
                    if (!NpcRegistry.IsVillager(npc) || !seen.Add(npc.Name)) continue;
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
                && _mainLocationRowsToday == MainLocationToday
                && _mainLocationRowsHorizon == MainLocationHorizonActive
                && string.Equals(_mainLocationRowsName, location, StringComparison.Ordinal))
                return _mainLocationRows;

            var rows = new List<MainPresenceRow>();
            foreach (var item in LocationEventBuilder.Build(location, Game1.timeOfDay,
                MainScheduleSpans(), MainLocationPresent(location)))
            {
                if (!MainLocationToday && item.Kind != LocationEventKind.Here) continue;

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
            _mainLocationRowsToday = MainLocationToday;
            _mainLocationRowsHorizon = MainLocationHorizonActive;
            _mainLocationRevision = revision;
            _mainLocationTime = Game1.timeOfDay;
            _mainLocationDay = MainCacheDay;
            return _mainLocationRows;
        }

        private string MainLocationSummary(MainFrame frame)
        {
            if (frame.AllRows.Count == 0)
                return T(MainLocationToday ? "main.location.empty" : "main.location.emptyNow");

            int here = 0;
            int arrive = 0;
            int leave = 0;
            foreach (var row in frame.AllRows)
            {
                switch (row.Kind)
                {
                    case MainRowKind.Here: here++; break;
                    case MainRowKind.Arrive: arrive++; break;
                    case MainRowKind.Leaves: leave++; break;
                }
            }

            if (!MainLocationToday) return T("main.location.summaryNow", new { here });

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
            MainLocationToday = !MainLocationToday;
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
            MainLocationToday && MainLocationHorizonsFit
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
            if (MainLocationToday && MainLocationHorizonsFit)
                left = MainLocationHorizonRect(frame, MainLocationHorizonOrder.Length - 1).Right;
            return new Rectangle(left + MainGap, mode.Y,
                Math.Max(1, MainListFieldRight(frame) - left - MainGap), MainScopeFieldH);
        }

        private void DrawMainLocationHeader(SpriteBatch b, MainFrame frame, Point mouse)
        {
            var mode = MainLocationModeRect(frame);
            bool modeHover = mode.Contains(mouse);
            UiTheme.DrawStateButton(b, mode,
                T(MainLocationToday ? "main.location.mode.today" : "main.location.mode.now"),
                MainLocationToday, modeHover);
            if (modeHover) _hoverText = T("main.location.mode.tip");

            if (MainLocationToday && MainLocationHorizonsFit)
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
                Frame, MainLocationHeaderRows * DropdownLayout.RowH, alignToField: true);

        // Две служебные строки сверху: поиск и фильтр «только с жителями».
        private static int MainLocationHeaderRows => 2;

        private static Rectangle MainLocationSearchRowRect(Rectangle list) =>
            new Rectangle(list.X + 8, list.Y + 4,
                Math.Max(1, list.Width - 8 - ScrollPane.Inset), DropdownLayout.RowH - 2);

        private static Rectangle MainLocationFilterRowRect(Rectangle list) =>
            new Rectangle(list.X + 8, list.Y + 4 + DropdownLayout.RowH,
                Math.Max(1, list.Width - 8 - ScrollPane.Inset), DropdownLayout.RowH - 2);

        private static Rectangle MainLocationValueRect(Rectangle list, int row) =>
            new Rectangle(list.X + 8,
                list.Y + 4 + (row + MainLocationHeaderRows) * DropdownLayout.RowH,
                Math.Max(1, list.Width - 8 - ScrollPane.Inset), DropdownLayout.RowH - 2);

        private static int MainLocationDropdownRows(Rectangle list) =>
            Math.Max(1, (list.Height - 8 - MainLocationHeaderRows * DropdownLayout.RowH)
                / DropdownLayout.RowH);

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

        // Поиск локации принимает и имя жителя: тогда видны все места из его расписания.
        private List<string> MainLocationFilteredChoices()
        {
            string query = _state.MainLocationSearch?.Trim();
            var all = MainLocationChoices();
            if (string.IsNullOrEmpty(query))
            {
                var plain = new List<string>(all);
                if (_mainLocationOnlyPopulated)
                    plain.RemoveAll(name => MainLocationPresent(name).Count == 0);

                return plain;
            }

            var npcNames = new List<string>(MainLocationNpcMatches(query));
            var matches = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in all)
            {
                if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || DisplayLocationName(name).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    seen.Add(name);
            }

            var npcLocations = new HashSet<string>(StringComparer.Ordinal);
            foreach (string npc in npcNames)
            {
                foreach (string location in MainNpcLocations(npc))
                {
                    if (npcLocations.Contains(location) || !all.Contains(location)) continue;

                    npcLocations.Add(location);
                }
            }

            // Порядок остаётся порядком списка локаций, а не порядком найденных жителей.
            foreach (string name in all)
                if (seen.Contains(name) || npcLocations.Contains(name)) matches.Add(name);

            // Фильтр «только с жителями» не сужает поиск по имени: там важны и будущие локации.
            if (_mainLocationOnlyPopulated && npcNames.Count == 0)
                matches.RemoveAll(name => MainLocationPresent(name).Count == 0);

            return matches;
        }

        // Жители, чьё имя или подпись содержит запрос: поиск локаций ищет и по NPC.
        private IEnumerable<string> MainLocationNpcMatches(string query)
        {
            if (_registry.TotalNpcList == null) yield break;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in _registry.TotalNpcList)
            {
                if (string.IsNullOrEmpty(name) || !seen.Add(name)) continue;

                var npc = _registry.FindNpc(name);
                if (npc != null && !NpcRegistry.IsVillager(npc)) continue;

                string display = npc?.displayName ?? name;
                if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || display.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    yield return name;
            }
        }

        // Все места жителя: текущая локация и локации из отрезков его расписания.
        private IEnumerable<string> MainNpcLocations(string npc)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string here = _registry.FindNpc(npc)?.currentLocation?.Name;
            if (!string.IsNullOrEmpty(here) && seen.Add(here)) yield return here;

            var spans = MainSpansFor(npc);
            if (spans == null) yield break;

            foreach (var span in spans)
                if (!string.IsNullOrEmpty(span.Location) && seen.Add(span.Location))
                    yield return span.Location;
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

                if (MainLocationFilterRowRect(list).Contains(x, y))
                {
                    ToggleMainLocationOnlyPopulated();
                    return true;
                }

                int row = (y - list.Y - 4
                    - MainLocationHeaderRows * DropdownLayout.RowH) / DropdownLayout.RowH;
                int index = _mainLocationDropdownScroll + row;
                if (row >= 0 && row < MainLocationDropdownRows(frame)
                    && index < _mainLocationDropdownValues.Count)
                    ApplyMainLocation(index);
                return true;
            }

            // Повторный клик по полю только закрывает список; переключатели обрабатываются дальше.
            bool continuesToControls = MainLocationModeRect(frame).Contains(x, y)
                || MainModeSlotAt(frame, x, y) >= 0;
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

        // Фильтр списка локаций: только те, где сейчас стоят жители.
        private void ToggleMainLocationOnlyPopulated()
        {
            _mainLocationOnlyPopulated = !_mainLocationOnlyPopulated;
            _mainLocationDropdownScroll = 0;
            RefreshMainLocationDropdown();
        }

        // Жители строки: в поиске по имени — сам житель, иначе — кто стоит в локации сейчас.
        private List<(string Name, bool Here)> MainLocationRowNpcs(string location)
        {
            var result = new List<(string, bool)>();
            string query = _state.MainLocationSearch?.Trim();
            var matched = string.IsNullOrEmpty(query)
                ? new List<string>()
                : new List<string>(MainLocationNpcMatches(query));

            if (matched.Count == 0)
            {
                foreach (string name in MainLocationPresent(location)) result.Add((name, true));
                return result;
            }

            foreach (string npc in matched)
            {
                bool here = SameLocation(_registry.FindNpc(npc)?.currentLocation?.Name, location);
                if (here || MainNpcVisitsLocation(npc, location)) result.Add((npc, here));
            }

            return result;
        }

        private bool MainNpcVisitsLocation(string npc, string location)
        {
            var spans = MainSpansFor(npc);
            if (spans == null) return false;

            foreach (var span in spans)
                if (SameLocation(span.Location, location)) return true;

            return false;
        }

        private const int MAIN_LOCATION_ICON = 26;
        private const int MAIN_LOCATION_ICON_GAP = 4;
        private const int MAIN_LOCATION_ARROW_W = 12;
        private const int MAIN_LOCATION_ARROW_GAP = 2;

        private void AddMainLocationDropdownInteractive(MainFrame frame)
        {
            if (!_mainLocationDropdownOpen) return;

            var list = MainLocationDropdownRect(frame);
            var searchRow = MainLocationSearchRowRect(list);
            _interactive.Add((searchRow, FocusMainSearch, T("main.location.search.tip")));
            if (!string.IsNullOrEmpty(_state.MainLocationSearch))
                _interactive.Add((MainSearchClearRect(searchRow),
                    ClearMainLocationSearch, T("main.search.clear.tip")));
            _interactive.Add((MainLocationFilterRowRect(list), ToggleMainLocationOnlyPopulated,
                T("main.location.filter.tip")));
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

            _mainLocationTipValue = null;
            _mainLocationTipNpcs = null;

            // Поиск и фильтр сидят на своей плашке: список под ними начинается за её рамкой.
            var header = new Rectangle(list.X + 8, list.Y + 4,
                Math.Max(1, list.Width - 8 - ScrollPane.Inset),
                MainLocationHeaderRows * DropdownLayout.RowH - 2);
            UiTheme.DrawRowFill(b, header, UiColors.RowCurrent);
            UiTheme.DrawRowFrame(b, header, UiColors.RowFrame);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            DrawMainSearch(b, MainLocationSearchRowRect(list), mouse,
                _state.MainLocationSearch, T("main.location.search.placeholder"),
                T("main.location.search.tip"), _mainSearchFocused, tipWhenFocused: true);

            var filterRow = MainLocationFilterRowRect(list);
            // Наведение не закрашивает нижнюю кромку рамки плашки поиска и фильтра.
            if (filterRow.Contains(mouse))
                UiTheme.DrawRowFill(b, new Rectangle(filterRow.X + 8, filterRow.Y,
                    Math.Max(1, filterRow.Width - 16), filterRow.Height - 8), UiColors.RowHover);
            UiTheme.DrawCheckSprite(b, filterRow.X + 8,
                filterRow.Y + (filterRow.Height - 31) / 2, _mainLocationOnlyPopulated);
            UiText.Draw(b, Game1.smallFont, T("main.location.filter"),
                new Rectangle(filterRow.X + 46, filterRow.Y, filterRow.Width - 46, filterRow.Height),
                UiColors.Ink, UiTextAlign.Left, 1f, false, 0.88f, null);

            for (int row = 0; row < rows; row++)
            {
                int index = _mainLocationDropdownScroll + row;
                if (index >= _mainLocationDropdownValues.Count) break;

                var rect = MainLocationValueRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;

                if (index == _mainLocationDropdownIndex) UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (rect.Contains(mouse)) UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                DrawMainLocationRow(b, rect, _mainLocationDropdownValues[index], mouse);
            }

            if (MainLocationDropdownMaxScroll(frame) <= 0)
            {
                DrawMainLocationNpcTip(b);
                return;
            }

            // Жёлоб начинается под служебными строками поиска и фильтра.
            var track = DropdownLayout.ScrollTrack(list);
            track = new Rectangle(track.X, track.Y + MainLocationHeaderRows * DropdownLayout.RowH,
                track.Width,
                Math.Max(1, track.Height - MainLocationHeaderRows * DropdownLayout.RowH));
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height,
                _mainLocationDropdownValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _mainLocationDropdownScroll, MainLocationDropdownMaxScroll(frame));
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
            DrawMainLocationNpcTip(b);
        }

        // Строка локации: название, а справа — портреты тех, кто там сейчас или пойдёт туда.
        private void DrawMainLocationRow(SpriteBatch b, Rectangle rect, string location, Point mouse)
        {
            string label = MainLocationLabelFor(location);
            var npcs = MainLocationRowNpcs(location);

            // Считаем иконки от правого края: тексту остаётся не меньше 80 px.
            int iconsW = 0;
            int fit = 0;
            foreach (var entry in npcs)
            {
                int w = MAIN_LOCATION_ICON + MAIN_LOCATION_ICON_GAP;
                if (rect.Width - 18 - iconsW - w < 80) break;

                iconsW += w;
                fit++;
            }

            int textW = Math.Max(1, rect.Width - 18 - iconsW);
            string fitLabel = UiText.Fit(Game1.smallFont, label, textW);

            UiText.Draw(b, Game1.smallFont, label,
                new Rectangle(rect.X + 8, rect.Y, textW, rect.Height),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);

            int x = rect.Right - 8 - iconsW;
            for (int i = 0; i < fit; i++)
            {
                var entry = npcs[i];
                var avatar = new Rectangle(x, rect.Y + (rect.Height - MAIN_LOCATION_ICON) / 2,
                    MAIN_LOCATION_ICON, MAIN_LOCATION_ICON);
                var npc = _registry.FindNpc(entry.Name);
                NpcAvatarDraw.TryDraw(b, npc, npc?.Portrait, avatar,
                    preferPortrait: !_config.ShowGameFaces);

                // Стрелка лежит на самом портрете: у длинного ряда видно, чья она.
                if (!entry.Here) DrawMainLocationGoArrow(b, avatar);

                x += MAIN_LOCATION_ICON + MAIN_LOCATION_ICON_GAP;
            }

            if (rect.Contains(mouse) && (fitLabel != label || fit < npcs.Count))
            {
                _mainLocationTipValue = location;
                _mainLocationTipNpcs = npcs;
            }
        }

        // Стрелка «пойдёт сюда» в правом нижнем углу портрета, а не отдельной колонкой.
        private static void DrawMainLocationGoArrow(SpriteBatch b, Rectangle avatar) =>
            DrawArrow(b, new Rectangle(avatar.Right - MAIN_LOCATION_ARROW_W,
                avatar.Bottom - 11, MAIN_LOCATION_ARROW_W, 11), left: false);

        // Подсказка строки: полное название и все портреты, если в строке они не поместились.
        private void DrawMainLocationNpcTip(SpriteBatch b)
        {
            if (_mainLocationTipNpcs == null || _mainLocationTipNpcs.Count == 0) return;

            const int pad = 10;
            const int icon = 34;
            const int gap = 6;
            const int titleH = 24;
            var font = Game1.smallFont;
            string title = MainLocationLabelFor(_mainLocationTipValue);
            int cols = Math.Min(8, _mainLocationTipNpcs.Count);
            int rows = (_mainLocationTipNpcs.Count + cols - 1) / cols;
            int gridW = cols * icon + (cols - 1) * gap;
            int panelW = Math.Max((int)UiMeasure.Width(font, title) + pad * 2, gridW + pad * 2);
            int panelH = pad * 2 + titleH + rows * icon + (rows - 1) * gap + 6;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            int x = Math.Max(8, Math.Min(mouse.X + 32, Game1.uiViewport.Width - 8 - panelW));
            int y = Math.Max(8, Math.Min(mouse.Y + 26, Game1.uiViewport.Height - 8 - panelH));
            var panel = new Rectangle(x, y, panelW, panelH);
            UiTheme.DrawPanel(b, panel);

            UiText.Draw(b, font, title,
                new Rectangle(panel.X + pad, panel.Y + pad, panel.Width - pad * 2, titleH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.9f, null);

            for (int i = 0; i < _mainLocationTipNpcs.Count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                var rect = new Rectangle(panel.X + pad + col * (icon + gap),
                    panel.Y + pad + titleH + row * (icon + gap), icon, icon);
                var entry = _mainLocationTipNpcs[i];
                var npc = _registry.FindNpc(entry.Name);
                NpcAvatarDraw.TryDraw(b, npc, npc?.Portrait, rect,
                    preferPortrait: !_config.ShowGameFaces);
                if (!entry.Here) DrawMainLocationGoArrow(b, rect);
            }
        }

        // Строка локации: имя, событие второй строкой и время до него справа.

    }
}
