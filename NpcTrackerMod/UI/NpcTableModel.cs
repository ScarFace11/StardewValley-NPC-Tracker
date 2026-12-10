using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.UI
{
    /// <summary>Данные и кэши таблицы NPC: фильтры, сортировка, портреты и статусы.</summary>
    internal sealed class NpcTableModel
    {
        internal static readonly string[] SortKeys =
        {
            "npc.sort.name", "npc.sort.available", "npc.sort.location"
        };

        private readonly NpcRegistry _registry;
        private readonly ModState _state;
        private readonly ITranslationHelper _i18n;

        private readonly Dictionary<string, NPC> _npcByName =
            new Dictionary<string, NPC>(StringComparer.Ordinal);

        private List<NPC> _cacheNpcSource;
        private int _cacheNpcCount;
        private int _cacheTotalCount;
        private int _cacheTime = int.MinValue;
        private int _cacheTimeFilter = int.MinValue;
        private string _cacheDay;

        // Фильтры и сортировка живут в ModState: закрытие меню не должно их сбрасывать.
        public string Search
        {
            get => _state.NpcSearch;
            set => _state.NpcSearch = value ?? string.Empty;
        }

        public string ModFilter
        {
            get => _state.NpcModFilter;
            set => _state.NpcModFilter = value;
        }

        public bool AvailableOnly
        {
            get => _state.NpcAvailableOnly;
            set => _state.NpcAvailableOnly = value;
        }

        public bool HideNoRoute
        {
            get => _state.NpcHideNoRoute;
            set => _state.NpcHideNoRoute = value;
        }

        public bool OnlyIssues
        {
            get => _state.NpcOnlyIssues;
            set => _state.NpcOnlyIssues = value;
        }

        public int SortMode
        {
            get => _state.NpcSortMode;
            set => _state.NpcSortMode = value;
        }

        public List<string> FilteredNpcs { get; } = new List<string>();
        public List<string> ModGroups { get; private set; } = new List<string>();
        public Dictionary<string, Texture2D> Portraits { get; private set; } =
            new Dictionary<string, Texture2D>();
        public Dictionary<string, (string Location, int Time, NpcStatus Status, string Label)> Info { get; private set; } =
            new Dictionary<string, (string, int, NpcStatus, string)>();

        public string SortLabel => T(SortKeys[SortMode]);

        public NpcTableModel(NpcRegistry registry, ModState state, ITranslationHelper i18n)
        {
            _registry = registry;
            _state = state;
            _i18n = i18n;
        }

        /// <summary>Пересобирает строки и кэши; вызывается при смене фильтра, сортировки или дня.</summary>
        public void Rebuild()
        {
            EnsureCaches();

            var rows = NpcListQuery.FilterAndSort(
                BuildRows(),
                Search?.Trim() ?? string.Empty,
                ModFilter,
                AvailableOnly ? Game1.currentLocation?.Name : null,
                SortMode,
                _state.SelectedNpcNames,
                // Выбранные всегда идут первыми: тумблера в списке больше нет.
                selectedFirst: true);

#if DEBUG
            // Разработческий фильтр: в обычной сборке его нет и в настройках.
            if (OnlyIssues)
                rows.RemoveAll(row => !_registry.IsProblem(row.Name));
#endif

            FilteredNpcs.Clear();
            foreach (var row in rows)
                FilteredNpcs.Add(row.Name);

            RefreshModGroups();
        }

        public bool HasRoute(string name) => _registry.Store.HasRoute(name);

        public bool IsApproximate(string name) => _registry.ApproximatePaths.Contains(name);

        public NpcScheduleIssue GetIssue(string name) => _registry.GetIssues(name);

        /// <summary>Короткая локализованная причина для строки NPC; null — причина не найдена.</summary>
        public string DescribeIssue(string name)
        {
            NpcScheduleIssue issue = GetIssue(name);
            var labels = new List<string>(4);

            if ((issue & NpcScheduleIssue.Building) != 0)
                labels.Add(T(_registry.HasScheduleData(name)
                    ? "npc.issue.routePending" : "npc.issue.building"));
            if ((issue & NpcScheduleIssue.BuildError) != 0) labels.Add(T("npc.issue.error"));
            if ((issue & NpcScheduleIssue.NpcNotFound) != 0) labels.Add(T("npc.issue.npcNotFound"));
            if ((issue & NpcScheduleIssue.TokenSkipped) != 0) labels.Add(T("npc.issue.tokenSkipped"));
            if ((issue & NpcScheduleIssue.ConditionUnverified) != 0) labels.Add(T("npc.issue.condition"));
            if ((issue & NpcScheduleIssue.ConditionFalse) != 0) labels.Add(T("npc.issue.conditionFalse"));
            if ((issue & NpcScheduleIssue.SourceSkipped) != 0) labels.Add(T("npc.issue.sourceSkipped"));
            // Путь, который никто не заказывал, — не ошибка: маршрут строится только для нужных NPC.
            if (_registry.HasMissingRoute(name))
            {
                labels.Add(T(_registry.HasScheduleData(name)
                    ? "npc.issue.routeMissing" : "npc.issue.noSchedule"));
            }

            return labels.Count > 0 ? string.Join(", ", labels) : null;
        }

        public string LastBuildError => _registry.BuildStatus.LastError;
        public string LastBuildErrorNpc => _registry.BuildStatus.LastErrorNpc;

        public NPC FindNpc(string name) =>
            _npcByName.TryGetValue(name, out var npc) ? npc : null;

        public bool TryGetInfo(string name,
            out (string Location, int Time, NpcStatus Status, string Label) info) =>
            Info.TryGetValue(name, out info);

        public bool TryGetPortrait(string name, out Texture2D portrait) =>
            Portraits.TryGetValue(name, out portrait);

        public string DisplayLocationName(string name) => DisplayText.Location(name, _i18n);

        public string FormatTime(int time) =>
            time < 0 ? T("time.all") : DisplayText.Time(time);

        private string T(string key) => LocalizationHelper.Get(_i18n, key);

        private void EnsureCaches()
        {
            var npcs = _registry.GameNpcs;
            int npcCount = npcs?.Count ?? 0;
            int total = _registry.TotalNpcList.Count;

            bool compositionChanged = !ReferenceEquals(npcs, _cacheNpcSource)
                || npcCount != _cacheNpcCount
                || total != _cacheTotalCount;

            if (compositionChanged)
            {
                _cacheNpcSource = npcs;
                _cacheNpcCount = npcCount;
                _cacheTotalCount = total;
                BuildNpcIndex();
                Portraits = BuildPortraitCache();
            }

            string day = $"{Game1.year}/{Game1.currentSeason}/{Game1.dayOfMonth}";
            bool infoChanged = compositionChanged
                || Game1.timeOfDay != _cacheTime
                || _state.TimeFilter != _cacheTimeFilter
                || day != _cacheDay;

            if (!infoChanged) return;

            _cacheTime = Game1.timeOfDay;
            _cacheTimeFilter = _state.TimeFilter;
            _cacheDay = day;
            Info = BuildNpcInfoCache();
        }

        private void BuildNpcIndex()
        {
            _npcByName.Clear();
            if (_registry.GameNpcs == null) return;

            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name != null)
                    _npcByName[npc.Name] = npc;
            }
        }

        private List<NpcRow> BuildRows()
        {
            // Список жителей общий с «Обзором»: дедуп по отображаемому имени уже сделан в реестре.
            var rows = new List<NpcRow>(_registry.Villagers.Count);
            foreach (var villager in _registry.Villagers)
            {
                string name = villager.Name;
                if (HideNoRoute && !_state.SelectedNpcNames.Contains(name)
                    && !_registry.HasScheduleOrRoute(name))
                    continue;

                _registry.NpcModSource.TryGetValue(name, out string mod);
                Info.TryGetValue(name, out var info);

                string raw = info.Location ?? string.Empty;
                string display = string.IsNullOrEmpty(raw) ? "—" : DisplayLocationName(raw);

                rows.Add(new NpcRow(name, mod, raw, display, RankOfStatus(info.Status), display,
                    villager.DisplayName));
            }

            return rows;
        }

        private static int RankOfStatus(NpcStatus status) =>
            status switch
            {
                NpcStatus.Available => 0,
                NpcStatus.Unavailable => 1,
                _ => 2
            };

        private Dictionary<string, Texture2D> BuildPortraitCache()
        {
            var cache = new Dictionary<string, Texture2D>();
            if (_registry.GameNpcs == null) return cache;

            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name == null || cache.ContainsKey(npc.Name)) continue;
                if (npc.Portrait != null)
                    cache[npc.Name] = npc.Portrait;
            }
            return cache;
        }

        private Dictionary<string, (string Location, int Time, NpcStatus Status, string Label)> BuildNpcInfoCache()
        {
            var cache = new Dictionary<string, (string, int, NpcStatus, string)>();
            int time = _state.TimeFilter;

            foreach (string name in _registry.TotalNpcList)
            {
                string loc = FindNpc(name)?.currentLocation?.Name ?? string.Empty;

                string label = string.Empty;
                if (!string.IsNullOrEmpty(loc))
                {
                    label = DisplayLocationName(loc);
                    if (time >= 0) label += "  " + FormatTime(time);
                }
                else if (FindNpc(name) == null)
                {
                    // Имя есть в списке, но NPC нет в мире: тот же текст, что в «Обзоре».
                    label = T("main.now.unknownLocation");
                }

                cache[name] = (loc, time, GetNpcStatus(name, Game1.timeOfDay), label);
            }
            return cache;
        }

        private NpcStatus GetNpcStatus(string npcName, int currentTime)
        {
            NPC character = FindNpc(npcName);
            if (character == null) return NpcStatus.Offline;
            if (character.currentLocation == null) return NpcStatus.Offline;

            bool isInLocation = Game1.currentLocation != null &&
                                character.currentLocation.Name == Game1.currentLocation.Name;
            if (!isInLocation) return NpcStatus.Offline;

            if (currentTime >= 0 && currentTime > _state.TimeFilter && _state.TimeFilter >= 0)
                return NpcStatus.Unavailable;

            return NpcStatus.Available;
        }

        private void RefreshModGroups()
        {
            ModGroups = _registry.NpcModSource.Values
                .Distinct()
                .OrderBy(s => s)
                .ToList();

            // Активный мод мог исчезнуть: возвращаемся к «Все моды».
            if (ModFilter != null && !ModGroups.Contains(ModFilter))
                ModFilter = null;
        }
    }
}
