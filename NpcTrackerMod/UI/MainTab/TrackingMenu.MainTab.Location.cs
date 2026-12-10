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
        private int _mainLocationVersion = -1;
        // Группа и фильтр переживают закрытие меню: вкладка открывается в том же виде.
        private MainLocationFilter MainLocationGroup
        {
            get => _state.MainLocationFilter;
            set => _state.MainLocationFilter = value;
        }

        private List<(string Npc, IReadOnlyList<ScheduleSpan> Spans)> _mainSpans;
        private int _mainSpansDay = -1;
        private int _mainSpansRevision = -1;
        private int _mainSpansVersion = -1;
        private List<string> _mainLocationChoices;
        private int _mainLocationChoicesDay = -1;
        private int _mainLocationChoicesRevision = -1;
        private int _mainLocationChoicesTime = -1;
        private int _mainLocationChoicesVersion = -1;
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

            // «Пути нет» кешируется тоже: иначе FindPath считается каждый кадр.
            if (_mainTravelDay == MainCacheDay
                && string.Equals(_mainTravelFrom, from, StringComparison.Ordinal)
                && string.Equals(_mainTravelTo, to, StringComparison.Ordinal))
                return _mainTravelMinutes >= 0 ? _mainTravelMinutes : (int?)null;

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
                && _mainSpansRevision == revision
                && _mainSpansVersion == _registry.TotalNpcListVersion) return _mainSpans;

            var spans = new List<(string Npc, IReadOnlyList<ScheduleSpan> Spans)>();
            foreach (var villager in _registry.Villagers)
            {
                var npc = _registry.FindNpc(villager.Name);
                if (npc == null) continue;

                spans.Add((villager.Name, TileInspectProvider.BuildSchedule(_registry, _state,
                    npc, villager.Name, preferSelectedVariant: false)));
            }

            _mainSpans = spans;
            _mainSpansDay = MainCacheDay;
            _mainSpansRevision = revision;
            _mainSpansVersion = _registry.TotalNpcListVersion;
            return _mainSpans;
        }

        // Места, где жители стоят сейчас: их знает вкладка NPC, поэтому «По локации» добавляет их тоже.
        private IEnumerable<string> MainCurrentLocations()
        {
            foreach (var villager in _registry.Villagers)
                yield return _registry.FindNpc(villager.Name)?.currentLocation?.Name;
        }

        private List<string> MainLocationChoices()
        {
            int revision = _registry.Store.Revision;
            if (_mainLocationChoices != null && _mainLocationChoicesDay == MainCacheDay
                && _mainLocationChoicesRevision == revision
                && _mainLocationChoicesTime == Game1.timeOfDay
                && _mainLocationChoicesVersion == _registry.TotalNpcListVersion)
                return _mainLocationChoices;

            _mainLocationChoices = LocationEventBuilder.LocationNames(
                MainScheduleSpans(), MainCurrentLocations());
            _mainLocationChoicesDay = MainCacheDay;
            _mainLocationChoicesRevision = revision;
            _mainLocationChoicesTime = Game1.timeOfDay;
            _mainLocationChoicesVersion = _registry.TotalNpcListVersion;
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
                    if (!NpcRegistry.IsVillager(npc)) continue;
                    if (!SameLocation(npc.currentLocation?.Name, location)) continue;

                    string canonical = _registry.CanonicalName(npc.Name);
                    if (seen.Add(canonical)) names.Add(canonical);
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

        // Скорость жителя для оценок пути: та же, что в подробностях инспектора.
        private double MainSpeed(string npc)
        {
            var character = _registry.FindNpc(npc);
            return character == null
                ? NpcTravelTime.DefaultSpeed
                : Math.Max(1.0, character.Speed + character.addedSpeed);
        }

        // Время прихода туда, куда расписание уже поставило жителя: тот же расчёт, что в инспекторе.
        private int? MainArrivalTime(string npc, IReadOnlyList<ScheduleSpan> spans, string location)
        {
            int now = Game1.timeOfDay;
            foreach (var span in spans)
            {
                if (!SameLocation(span.Location, location)) continue;

                bool current = now >= ScheduleClock.Normalize(span.Start)
                    && (span.IsOpenEnded || now <= ScheduleClock.Normalize(span.End));
                if (!current) continue;

                if (_registry.Store.TimedDaySteps.TryGetValue(npc, out var steps)
                    && steps.TryGetValue(span.Start, out var segments)
                    && segments != null && segments.Count > 0)
                {
                    return NpcTravelTime.Estimate(span.Start, segments, MainSpeed(npc),
                        _state.RealMillisecondsPerGameMinute).DestinationTime;
                }

                return span.Start;
            }

            return null;
        }

        // Остаток пути от фактической локации жителя: нужен, когда оценка расписания уже прошла.
        private int MainRemainingArrivalMinutes(string npc, string from, string location)
        {
            if (string.IsNullOrEmpty(from) || SameLocation(from, location)) return 0;

            var path = LocationTravel.FindPath(from, location);
            if (path == null || path.Count <= 1) return 0;

            return NpcTravelTime.PlayerMinutes(path.Count - 1, MainSpeed(npc),
                _state.RealMillisecondsPerGameMinute);
        }

        // Конец стоянки берётся только из отрезков: утро до первой записи уже покрыто домом.
        private MainPresenceRow MainLocationHereRow(string npc, string location,
            HashSet<string> present)
        {
            if (_registry.HidesVillager(npc, null))
                return new MainPresenceRow(npc, null, 0, null,
                    MainRowKind.NoSchedule, location);

            var spans = MainSpansFor(npc);
            if (spans != null && ScheduleSpanPicker.TryGetStay(spans, Game1.timeOfDay,
                    out string current, out int endTime, out string destination))
            {
                if (SameLocation(current, location))
                {
                    if (present.Contains(npc))
                    {
                        // Открытая последняя запись длится до конца игрового дня (02:00).
                        const int dayEnd = 2600;
                        int leaveTime = endTime > 0 ? endTime : dayEnd;
                        return new MainPresenceRow(npc,
                            ScheduleTime.MinutesUntil(Game1.timeOfDay, leaveTime), leaveTime,
                            destination, MainRowKind.Here, location);
                    }

                    // По расписанию уже здесь, но физически ещё в пути: показываем оценку прихода.
                    int now = Game1.timeOfDay;
                    string from = _registry.FindNpc(npc)?.currentLocation?.Name;
                    int arrival = MainArrivalTime(npc, spans, location) ?? now;
                    // Прошедшую оценку заменяет «сейчас плюс остаток пути», а не сутки вперёд.
                    arrival = ArrivalForecast.ArrivalAt(now, arrival,
                        MainRemainingArrivalMinutes(npc, from, location));
                    int left = ArrivalForecast.MinutesLeft(now, arrival);
                    return new MainPresenceRow(npc, left > 0 ? left : (int?)null, arrival,
                        location, MainRowKind.Arrive, from);
                }

                // Фактическая локация не совпала с расписанием: причина важнее пустого времени.
                return new MainPresenceRow(npc, null, 0, null, MainRowKind.Here, location,
                    scheduleElsewhere: string.IsNullOrEmpty(current) ? null : current);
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
                && _mainLocationVersion == _registry.TotalNpcListVersion
                && _mainLocationTime == Game1.timeOfDay && _mainLocationDay == MainCacheDay
                && string.Equals(_mainLocationRowsName, location, StringComparison.Ordinal))
                return _mainLocationRows;

            var rows = new List<MainPresenceRow>();
            var presentList = MainLocationPresent(location);
            var present = new HashSet<string>(presentList, StringComparer.Ordinal);
            foreach (var item in LocationEventBuilder.Build(location, Game1.timeOfDay,
                MainScheduleSpans(), presentList))
            {
                switch (item.Kind)
                {
                    case LocationEventKind.Here:
                        rows.Add(MainLocationHereRow(item.NpcName, location, present));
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

            // Житель без расписания не событие: в обзоре остаются только те, у кого есть маршрут.
            rows.RemoveAll(row => row.Kind == MainRowKind.NoSchedule);

            _mainLocationRows = rows;
            _mainLocationRowsName = location;
            _mainLocationRevision = revision;
            _mainLocationVersion = _registry.TotalNpcListVersion;
            _mainLocationTime = Game1.timeOfDay;
            _mainLocationDay = MainCacheDay;
            return _mainLocationRows;
        }

        // Группы считаются до фильтра: счётчики остаются на виду, даже когда выбрана одна.
        private (int Here, int Arrive, int Leave) MainLocationCounts(
            List<MainPresenceRow> rows) => MainTabLayout.CountLocationGroups(rows);

        // «Все» показывает весь набор, остальные группы — только свои строки.
        private List<MainPresenceRow> MainLocationFilteredRows(List<MainPresenceRow> rows) =>
            MainTabLayout.FilterLocationRows(rows, MainLocationGroup);

        private static readonly MainLocationFilter[] MainLocationFilterOrder =
        {
            MainLocationFilter.All, MainLocationFilter.Here,
            MainLocationFilter.Arrive, MainLocationFilter.Leave,
        };

        // Счётчиков в подписях нет: кнопка одна, а число сбивало с толку.
        private string MainLocationGroupLabel(MainLocationFilter filter) =>
            filter switch
            {
                MainLocationFilter.All => T("main.location.group.all"),
                MainLocationFilter.Here => T("main.location.group.here"),
                MainLocationFilter.Arrive => T("main.location.group.arrive"),
                _ => T("main.location.group.leave"),
            };

        private string MainLocationGroupTip(MainLocationFilter filter) => filter switch
        {
            MainLocationFilter.All => T("main.location.group.all.tip"),
            MainLocationFilter.Here => T("main.location.group.here.tip"),
            MainLocationFilter.Arrive => T("main.location.group.arrive.tip"),
            _ => T("main.location.group.leave.tip"),
        };

        // Одна кнопка на все группы: подпись подбирается по самой длинной, чтобы она не прыгала.
        private int MainLocationGroupW()
        {
            float widest = 0f;
            foreach (var filter in MainLocationFilterOrder)
                widest = Math.Max(widest, UiMeasure.Width(Game1.smallFont, MainLocationGroupLabel(filter)));

            return Math.Min(MainWidth, (int)Math.Ceiling(widest) + 56);
        }

        private Rectangle MainLocationGroupRect(MainFrame frame) =>
            new Rectangle(MainLeft, MainSummaryTop, MainLocationGroupW(), MainSummaryH);

        private void DrawMainLocationSummary(SpriteBatch b, MainFrame frame, Point mouse)
        {
            var rect = MainLocationGroupRect(frame);
            if (!MainRowVisible(rect)) return;

            bool hover = rect.Contains(mouse);
            UiTheme.DrawStateButton(b, rect, MainLocationGroupLabel(MainLocationGroup), true, hover);
            if (hover) _hoverText = MainLocationGroupTip(MainLocationGroup);
        }

        // Клик по единственной кнопке листает группы по кругу: значение и текст меняются вместе.
        private void CycleMainLocationFilter()
        {
            int index = Array.IndexOf(MainLocationFilterOrder, MainLocationGroup);
            if (index < 0) index = 0;

            SetMainLocationFilter(MainLocationFilterOrder[
                (index + 1) % MainLocationFilterOrder.Length]);
        }

        private void SetMainLocationFilter(MainLocationFilter filter)
        {
            if (MainLocationGroup == filter) return;

            MainLocationGroup = filter;
            _mainWorldScroll = 0;
            RebuildInteractive();
        }

        private bool ClickMainLocationFilter(int x, int y, bool playSound)
        {
            if (!MainLocationGroupRect(BuildMainFrame()).Contains(x, y)) return false;

            CycleMainLocationFilter();
            ClickSound(playSound);
            return true;
        }

        // Карточка локации: ближайшее событие, иначе выбранный или первый посетитель.
        private static MainPresenceRow MainLocationCardRow(List<MainPresenceRow> rows, string target)
        {
            var nearest = MainTabLayout.NearestHereRow(rows);
            if (!string.IsNullOrEmpty(nearest.NpcName)) return nearest;

            foreach (var row in rows)
            {
                if (row.Kind == MainRowKind.NoSchedule) continue;
                if (string.Equals(row.NpcName, target, StringComparison.Ordinal)) return row;
            }

            foreach (var row in rows)
                if (row.Kind != MainRowKind.NoSchedule) return row;

            return default(MainPresenceRow);
        }

        // Поле занимает всю оставшуюся строку: длинные названия локаций больше не режутся.
        private Rectangle MainLocationFieldRect(MainFrame frame)
        {
            int y = frame.ListHeaderTop + (MainListHeaderH - MainScopeFieldH) / 2;
            return new Rectangle(MainLeft, y,
                Math.Max(1, MainListFieldRight(frame) - MainLeft), MainScopeFieldH);
        }

        private void DrawMainLocationHeader(SpriteBatch b, MainFrame frame, Point mouse)
        {
            var field = MainLocationFieldRect(frame);
            DropdownLayout.DrawField(b, field, MainLocationLabelFor(MainLocationNow));
            if (field.Contains(mouse)) _hoverText = T("main.location.tip");
        }

    }
}
