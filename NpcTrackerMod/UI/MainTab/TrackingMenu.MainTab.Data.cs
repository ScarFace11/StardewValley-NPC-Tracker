using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {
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
                && _mainTimeRowsDay == MainCacheDay && _mainTimeRowsRevision == revision
                && _mainTimeRowsVersion == _registry.TotalNpcListVersion)
                return _mainTimeRows;

            // Набор жителей тот же, что в расписании: без GameNpcs строка станет «неизвестно».
            var rows = new List<MainPresenceRow>(_registry.Villagers.Count);
            foreach (var villager in _registry.Villagers)
            {
                var npc = _registry.FindNpc(villager.Name);
                if (npc == null)
                {
                    // Имя есть в списке, но NPC нет в мире: строка остаётся с тем же статусом.
                    rows.Add(new MainPresenceRow(villager.Name, null, 0, null,
                        MainRowKind.UnknownLocation));
                    continue;
                }

                // Та же правда, что в таблице NPC: без расписания и маршрута — отдельный статус.
                if (_registry.HidesVillager(npc.Name, null))
                {
                    rows.Add(new MainPresenceRow(npc.Name, null, 0, null,
                        MainRowKind.NoSchedule));
                    continue;
                }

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

            // Без загруженного мира строки не кешируем: иначе «неизвестно» переживёт загрузку.
            if (_registry.GameNpcs != null)
            {
                _mainTimeRows = rows;
                _mainTimeRowsTime = time;
                _mainTimeRowsDay = MainCacheDay;
                _mainTimeRowsRevision = revision;
                _mainTimeRowsVersion = _registry.TotalNpcListVersion;
            }

            return rows;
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

        // Карточка режима времени — житель, который сменит место раньше всех: порядок задаёт OrderTimeRows.
        // Житель без расписания не событие: карточка ищет первого, у кого оно есть.
        private static MainPresenceRow MainTimeCardRow(List<MainPresenceRow> rows)
        {
            foreach (var row in rows)
                if (row.Kind != MainRowKind.NoSchedule
                    && row.Kind != MainRowKind.UnknownLocation) return row;

            return default(MainPresenceRow);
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
                var row = BuildMainPresenceRow(name, npcLocation);
                // Житель без расписания не событие: в обзоре остаются только те, у кого есть маршрут.
                if (row.Kind == MainRowKind.NoSchedule) continue;

                rows.Add(row);
            }

            return rows;
        }

        // Все известные жители: список листается, поэтому в него попадает и тот, кто ещё не уходит.
        private List<MainPresenceRow> MainAllRows()
        {
            int revision = _registry.Store.Revision;
            if (_mainAllRows != null && _mainAllTime == Game1.timeOfDay
                && _mainAllDay == MainCacheDay && _mainAllRevision == revision
                && _mainAllVersion == _registry.TotalNpcListVersion)
                return _mainAllRows;

            // Те же жители, что и во вкладке NPC: без локации строка показывает «неизвестно».
            var rows = new List<MainPresenceRow>(_registry.Villagers.Count);
            foreach (var villager in _registry.Villagers)
            {
                var row = BuildMainPresenceRow(villager.Name,
                    _registry.FindNpc(villager.Name)?.currentLocation?.Name);
                // Житель без расписания не событие: в обзоре остаются только те, у кого есть маршрут.
                if (row.Kind == MainRowKind.NoSchedule) continue;

                rows.Add(row);
            }

            _mainAllRows = rows;
            _mainAllTime = Game1.timeOfDay;
            _mainAllDay = MainCacheDay;
            _mainAllRevision = revision;
            _mainAllVersion = _registry.TotalNpcListVersion;
            return _mainAllRows;
        }

        private List<MainPresenceRow> MainSelectedRows()
        {
            var rows = new List<MainPresenceRow>();
            if (!HasSelection) return rows;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in _state.SelectedNpcNames)
            {
                string canonical = _registry.CanonicalName(name);
                if (!seen.Add(canonical)) continue;

                // Без локации житель остаётся в списке: иначе выбор выглядит пустым.
                string location = _registry.FindNpc(canonical)?.currentLocation?.Name;
                rows.Add(BuildMainPresenceRow(canonical, location));
            }

            return rows;
        }

        // Ближайшее событие: запись расписания или реальная смена тайла, если она раньше.
        private MainPresenceRow BuildMainPresenceRow(string name, string npcLocation)
        {
            if (string.IsNullOrEmpty(npcLocation))
                return new MainPresenceRow(name, null, 0, null, MainRowKind.UnknownLocation);

            var npc = _registry.FindNpc(name);
            if (_registry.HidesVillager(name, null))
                return new MainPresenceRow(name, null, 0, null,
                    MainRowKind.NoSchedule, npcLocation);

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
            if (!finished && spans != null && spans.Count > 0)
            {
                var lastSpan = spans[spans.Count - 1];
                if (lastSpan.Start <= Game1.timeOfDay && !lastSpan.IsOpenEnded)
                    finished = true;
            }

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
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (_state.CurrentNpcList.Count > 0)
            {
                // Один житель — одна строка, даже если у него два внутренних имени.
                foreach (string name in _state.CurrentNpcList)
                {
                    string canonical = _registry.CanonicalName(name);
                    if (seen.Add(canonical)) names.Add(canonical);
                }
                names.Sort(StringComparer.Ordinal);
                return names;
            }

            var characters = Game1.currentLocation?.characters;
            if (characters == null) return names;

            var present = new HashSet<string>(StringComparer.Ordinal);
            foreach (var npc in characters)
            {
                if (npc?.Name != null) present.Add(_registry.CanonicalName(npc.Name));
            }

            foreach (var villager in _registry.Villagers)
            {
                if (present.Contains(villager.Name)) names.Add(villager.Name);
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
            public (int Here, int Arrive, int Leave) LocationCounts;
        }

        private MainFrame BuildMainFrame()
        {
            var viewMode = MainMode;
            // «По локации» не фильтрует по избранному: скрытый scope не должен включать сердечки.
            var scope = viewMode == MainViewMode.Location ? MainScope.All : MainScopeNow;
            int viewTime = viewMode == MainViewMode.AtTime ? MainViewTime : Game1.timeOfDay;
            var here = viewMode == MainViewMode.Schedule
                ? MainHereRows()
                : new List<MainPresenceRow>();
            var locationRows = viewMode == MainViewMode.Location ? MainLocationRows() : null;
            var locationCounts = locationRows != null
                ? MainLocationCounts(locationRows)
                : (Here: 0, Arrive: 0, Leave: 0);
            var rows = viewMode switch
            {
                MainViewMode.AtTime => MainTimeRowsForScope(scope, viewTime),
                MainViewMode.Location => MainLocationFilteredRows(locationRows),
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
                MainViewMode.AtTime => MainTimeCardRow(rows),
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
                && scope == MainScope.Selected && !HasSelection;
            bool showExpand = !MainTableOpen && allRows.Count >= 3;
            int rowH = MainRowH;
            int listBottom = MainListBottomFor(viewMode);
            // Карточка есть во всех режимах, включая «На время»: житель показан отдельно от списка.
            int cardH = MainCardH;
            int listHeaderTop = MainListHeaderTop;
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
                LocationCounts = locationCounts,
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
    }
}
