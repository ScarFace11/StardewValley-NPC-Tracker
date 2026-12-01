using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Главное меню мода. Пять боковых вкладок: Главное, Маршруты, NPC, Настройки, Инфо.</summary>
    public partial class TrackingMenu : IClickableMenu
    {
        // ── Размеры ──────────────────────────────────────────────────────────────────
        private const int BOX_W = 580;
        internal const int BOX_H = 660;
        // Размер полосы вкладок считается по подписям: длинное имя вкладки не должно резаться.
        private int[] _tabWidths = new int[5];
        private int   _tabW = 150;
        private int TAB_H   => UiMetrics.TabH;
        private int TAB_GAP => UiMetrics.TabGap;
        private int PAD       => UiMetrics.Pad;

        /// <summary>Общая рамка контента: один верх, низ и боковые края у всех вкладок.</summary>
        private MenuFrame Frame => new MenuFrame(new Rectangle(BX, BY, BoxW, BoxH), PAD);
        private int NPC_ROW_H => UiMetrics.NpcRowH;

        // ── Зависимости ──────────────────────────────────────────────────────────────
        private readonly IMonitor            _monitor;
        private readonly ModState            _state;
        private readonly NpcRegistry         _registry;
        private readonly TileRenderer        _tiles;
        private readonly ModConfig           _config;
        private readonly Action              _saveConfig;
        private readonly ITranslationHelper  _i18n;
        private readonly Func<RouteSyncState> _syncState;

        // Правый клик по строке NPC: открыть инспектор тайла (реализация в ModEntry).
        private readonly Action<string> _openInspector;

        // Запрос догрузки дневных маршрутов после выбора NPC в списке шагов.
        private readonly Action _requestNpcRoutes;

        // ── Состояние вкладок ─────────────────────────────────────────────────────────
        private string[] _tabLabels;
        private int      _activeTab;

        // ID вкладок не зависят от порядка: LastActiveTab из старых конфигов остаётся валидным.
        private const int TabMain     = 0;
        private const int TabNpc      = 1;
        private const int TabSettings = 2;
        private const int TabInfo     = 3;
        public const int TabRoutes   = 4;
        private static readonly int[] TabOrder =
            { TabMain, TabRoutes, TabNpc, TabSettings, TabInfo };

        // Маршруты
        private ClickableCheckbox    _mainStep;
        private ClickableCheckbox    _mainStepArrows;
        private ClickableStateButton _routesLocationsCurrent;
        private ClickableStateButton _routesLocationsAll;
        private ClickableStateButton _routesRouteDay;
        private ClickableStateButton _routesRouteAll;

        // Выбор маршрута для пошагового просмотра — собственный список с прокруткой.
        private bool _stepNpcDropdownOpen;
        private int  _stepNpcDropdownSelected;
        private int  _stepNpcDropdownScroll;
        private bool _stepNpcDropdownScrollbarDragging;
        private List<string> _stepNpcDropdownValues = new List<string>();
        private List<string> _stepNpcDropdownFull = new List<string>();
        private List<string> _stepNpcDropdownShort = new List<string>();
        private List<VariantIcon[]> _stepNpcDropdownIcons = new List<VariantIcon[]>();
        private string _stepNpcDropdownNpc;
        private string _stepNpcDropdownActiveKey;
        private int _stepNpcDropdownSeason = -1;
        private List<string> _stepNpcDropdownSource;
        private int _stepNpcDropdownKeyCount = -1;

        // NPC
        private bool         _searchFocused;
        private bool         _mainSearchFocused;

        // Удержание Backspace стирает поиск подряд, а не по одной букве на нажатие.
        private bool _searchBackspaceHeld;
        private int  _searchBackspaceNext;
        private const int SEARCH_BACKSPACE_DELAY  = 22;
        private const int SEARCH_BACKSPACE_REPEAT = 4;

        // Настройки — клавиши и слайдеры
        private string _rebindTarget;
        private int    _timeFilterIndex;
        private bool   _draggingSlider;
        private bool   _draggingTimeline;
        private int    _routeColorIndex;
        private int    _positionColorIndex;

        // Прокрутка окна, когда оно выше вьюпорта
        private int  _menuScroll;
        private bool _draggingMenuScroll;

        // Кеш группировки NPC по источникам (вкладка «Инфо»).

        // Кнопка закрытия
        private ClickableTextureComponent _closeBtn;

        // Hover-тултип текущего кадра — устанавливается в draw вкладок, рисуется в конце draw (только при наведении, без постоянного текста).
        private string _hoverText;

        // Конфиг пишется на диск при закрытии меню, а не на каждое переключение вкладки.
        private bool _configDirty;

        // Интерактивные регионы текущей вкладки, их описания и индекс фокуса (геймпад и клавиатура).
        private readonly List<(Rectangle Rect, Action Action, string Hint)> _interactive
            = new List<(Rectangle, Action, string)>();
        private int  _snapIndex;
        private bool _focusActive;

        // Короткие ссылки на позиции окна
        private int BX => xPositionOnScreen;
        private int BY => yPositionOnScreen;

        // Текущие размеры окна: ширина подстраивается под вьюпорт, чтобы вкладки остались видимы.
        private int BoxW => width;
        private int BoxH => Math.Max(1, height);

        // Сколько строк NPC влезает между шапкой списка и нижней границей окна.
        private int NpcVisibleRows =>
            UiMath.VisibleRows(NpcListY, NpcListBottomY, NPC_ROW_H, 3, 14);

        // ── Конструктор ───────────────────────────────────────────────────────────────

        public TrackingMenu(
            IMonitor            monitor,
            ModState            state,
            NpcRegistry         registry,
            TileRenderer        tiles,
            ModConfig           config,
            Action              saveConfig,
            ITranslationHelper  i18n = null,
            Func<RouteSyncState> syncState = null,
            Action<string>      openInspector = null,
            Action              requestNpcRoutes = null)
            : base(0, 0, BOX_W, BOX_H)
        {
            _monitor    = monitor    ?? throw new ArgumentNullException(nameof(monitor));
            _state      = state      ?? throw new ArgumentNullException(nameof(state));
            _registry   = registry   ?? throw new ArgumentNullException(nameof(registry));
            _tiles      = tiles      ?? throw new ArgumentNullException(nameof(tiles));
            _config     = config     ?? throw new ArgumentNullException(nameof(config));
            _openInspector = openInspector;
            _requestNpcRoutes = requestNpcRoutes;
            _saveConfig = saveConfig ?? throw new ArgumentNullException(nameof(saveConfig));
            _i18n       = i18n;
            _syncState  = syncState;
            _npcTable   = new NpcTableModel(_registry, _state, _i18n);

            _tabLabels = new[]
            {
                T("tab.main"),
                T("tab.routes"),
                T("tab.npc"),
                T("tab.settings"),
                T("tab.info")
            };
            MeasureTabs();

            // Восстанавливаем UI-индексы из текущего конфига
            int idx = Array.IndexOf(TimeSteps.Values, _state.TimeFilter);
            _timeFilterIndex = idx >= 0 ? idx : 0;

            _routeColorIndex    = ColorIndexOf(_config.RouteColor);
            _positionColorIndex = ColorIndexOf(_config.PositionColor);
            _customRouteColor   = ModConfig.ParseColor(_config.RouteColor, Color.Green);
            _customPosColor     = ModConfig.ParseColor(_config.PositionColor, Color.Blue);

            // Восстанавливаем последнюю открытую вкладку по стабильному ID, а не по позиции.
            int savedTab = _config.LastActiveTab;
            _activeTab = Array.IndexOf(TabOrder, savedTab) >= 0 ? savedTab : TabMain;

            Game1.game1.Window.TextInput += OnWindowTextInput;

            InitPosition();
            RebuildTab();
        }

        // ── Локализация ───────────────────────────────────────────────────────────────

        /// <summary>Возвращает перевод по ключу (без токенов).</summary>
        private string T(string key) => LocalizationHelper.Get(_i18n, key);

        /// <summary>Возвращает перевод по ключу с токенами (например, {{count}}).</summary>
        private string T(string key, object tokens) => LocalizationHelper.Get(_i18n, key, tokens);

        /// <summary>True пока поле поиска NPC или «Главного» в фокусе.</summary>
        public bool IsSearchFocused => _searchFocused || _mainSearchFocused;

        /// <summary>True пока в настройках ждём новую клавишу.</summary>
        public bool IsRebinding => _rebindTarget != null;

        // ── Инициализация ──────────────────────────────────────────────────────────────

        private void OnWindowTextInput(object sender, TextInputEventArgs e)
        {
            if (!_searchFocused && !_mainSearchFocused) return;
            if (char.IsControl(e.Character)) return;

            if (_mainSearchFocused)
            {
                if (_mainViewMode == MainViewMode.Location)
                {
                    if (_state.MainLocationSearch.Length >= 30) return;

                    _state.MainLocationSearch += e.Character;
                    RefreshMainLocationDropdown();
                    return;
                }

                if (_state.MainSearch.Length >= 30) return;

                _state.MainSearch += e.Character;
                _mainWorldScroll = 0;
                return;
            }

            if (_npcTable.Search.Length >= 30) return;
            _npcTable.Search += e.Character;
            _npcScrollOffset = 0;
            RebuildNpcFilter();
        }

        protected override void cleanupBeforeExit()
        {
            Game1.game1.Window.TextInput -= OnWindowTextInput;
            CloseNpcDropdown();
            CloseStepNpcDropdown();

            if (_configDirty)
            {
                _saveConfig();
                _configDirty = false;
            }

            base.cleanupBeforeExit();
        }

        /// <summary>Подгоняет ширину каждой вкладки под её подпись.</summary>
        private void MeasureTabs()
        {
            _tabWidths = new int[_tabLabels.Length];
            int widest = 150;

            for (int i = 0; i < _tabLabels.Length; i++)
            {
                // Подпись рисуется нативным dialogueFont, ширина меряется без масштаба.
                int labelWidth = (int)Math.Ceiling(Game1.dialogueFont.MeasureString(_tabLabels[i]).X);
                _tabWidths[i] = MathHelper.Clamp(labelWidth + 44, 110, 260);

                if (_tabWidths[i] > widest) widest = _tabWidths[i];
            }

            _tabW = widest;
        }

        private void InitPosition()
        {
            // Панель и полоса вкладок должны помещаться целиком даже в узком окне.
            // Полоса вкладок слева не должна отнимать у панели больше, чем позволяет вьюпорт.
            width = Math.Min(Game1.uiViewport.Width - 12,
                Math.Max(240, UiMath.PanelWidth(Game1.uiViewport.Width, _tabW, BOX_W, 20)));
            int baseHeight = BOX_H;
            // Main прокручивает тело и держит общую высоту, запас по высоте остаётся только у Routes.
            int requiredHeight = _activeTab == TabRoutes ? RoutesRequiredHeight : 0;
            height = Math.Max(baseHeight, requiredHeight);
            // На низком экране базовая высота не больше вьюпорта: остаток отдаётся общему скроллу.
            height = Math.Max(Math.Min(height, Math.Max(320, Game1.uiViewport.Height - 16)),
                requiredHeight);

            // Вкладки живут слева от панели: leftX — минимальный отступ для них.
            int leftX   = _tabW + 16;
            int maxX    = Math.Max(8, Game1.uiViewport.Width - width - 8);
            int centered = leftX + Math.Max(0, (Game1.uiViewport.Width - _tabW - 20 - width) / 2);
            xPositionOnScreen = MathHelper.Clamp(centered, Math.Min(leftX, maxX), Math.Max(leftX, maxX));

            // По вертикали: если окно помещается целиком — центрируем;
            int visibleH = Game1.uiViewport.Height - 16;
            if (height <= visibleH)
            {
                _menuScroll = 0;
                yPositionOnScreen = Math.Max(8,
                    Math.Min(Game1.uiViewport.Height / 2 - height / 2,
                             Math.Max(8, visibleH - height + 8)));
            }
            else
            {
                _menuScroll = MathHelper.Clamp(_menuScroll, 0, MaxMenuScroll);
                yPositionOnScreen = 8 - _menuScroll;
            }

            // Кнопка закрытия внутри рамки, а не над верхней границей окна.
            _closeBtn = new ClickableTextureComponent(
                CloseButtonRect(),
                Game1.mouseCursors, new Rectangle(337, 494, 12, 12), 3.1f);
        }

        private Rectangle CloseButtonRect() =>
            new Rectangle(BX + BoxW - 54, BY + 14, 38, 38);

        /// <summary>После прокрутки окна построенные контролы должны переехать вместе с панелью.</summary>
        private void RefreshScrolledLayout()
        {
            _closeBtn.bounds = CloseButtonRect();

            if (_activeTab == TabRoutes) BuildRoutesControls();
            else if (_activeTab == TabNpc)
            {
                BuildNpcSettingsChecks();
                SyncModFilterValues();
            }
            else if (_activeTab == TabSettings) UpdateSettingsContent();

            RebuildInteractive();
        }

        // ── Прокрутка окна (когда оно выше вьюпорта) ─────────────────────────────────

        /// <summary>Насколько окно выше вьюпорта (0 — помещается целиком).</summary>
        private int MaxMenuScroll => UiMath.ScrollMax(height, Game1.uiViewport.Height - 16);

        /// <summary>Полоска прокрутки справа от окна, фиксирована на экране.</summary>
        private Rectangle MenuScrollTrackRect()
        {
            int x = Math.Min(BX + BoxW + 6, Game1.uiViewport.Width - 18);
            return new Rectangle(x, 8, 12, Game1.uiViewport.Height - 16);
        }

        private int MenuScrollThumbH()
        {
            var track = MenuScrollTrackRect();
            return UiMath.ThumbHeight(track.Height, height, track.Height, 20);
        }

        private int MenuScrollThumbY()
        {
            var track = MenuScrollTrackRect();
            return UiMath.ThumbY(track.Y, track.Height, MenuScrollThumbH(), _menuScroll, MaxMenuScroll);
        }

        private void DrawMenuScrollbar(SpriteBatch b)
        {
            var track = MenuScrollTrackRect();
            UiTheme.DrawScrollbar(b, track, MenuScrollThumbY(), MenuScrollThumbH());
        }

        private void ApplyMenuScrollFromY(int y)
        {
            int max = MaxMenuScroll;
            if (max <= 0) return;

            var track = MenuScrollTrackRect();
            int previous = _menuScroll;
            _menuScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                MenuScrollThumbH(), max);
            yPositionOnScreen = 8 - _menuScroll;

            if (_menuScroll != previous)
                RefreshScrolledLayout();
        }

        private void RebuildTab()
        {
            CloseStepNpcDropdown();
            CloseMainScopeDropdown(false);
            _mainStep      = null;
            _mainStepArrows = null;
            _routesLocationsCurrent = null;
            _routesLocationsAll     = null;
            _routesRouteDay         = null;
            _routesRouteAll         = null;

            if (_activeTab == TabRoutes) BuildRoutesControls();
            if (_activeTab == TabNpc) RebuildNpcFilter();
            UpdateActiveTabContent();

            // Новая вкладка или новый размер окна начинают фокус с первого элемента.
            RebuildInteractive(keepFocus: false);
        }

        /// <summary>Переключает вкладку по стабильному ID (мышь, клавиатура и геймпад используют один путь).</summary>
        private void SwitchTab(int tab)
        {
            if (Array.IndexOf(TabOrder, tab) < 0 || _activeTab == tab) return;

            _activeTab     = tab;
            _focusActive   = false;
            _searchFocused = false;
            _mainSearchFocused = false;
            _mainTableExpanded = false;
            CloseNpcDropdown();
            CloseMainScopeDropdown(false);
            CloseStepNpcDropdown();
            CloseStepNpcPick();
            _draggingSlider = false;
            _draggingTimeline = false;
            _infoPane.Dragging = false;
            _settingsPane.Dragging = false;
            ResetTabScroll();
            // Новая вкладка открывается сверху: иначе старый скролл оставит первый элемент за экраном.
            _menuScroll = 0;
            _rebindTarget  = null;
            _pickingColor  = null;
            InitPosition();
            RebuildTab();
            Game1.playSound("shwip");

            // Запоминаем вкладку в памяти; запись на диск — при закрытии меню.
            _config.LastActiveTab = tab;
            _configDirty = true;
        }

        /// <summary>Вкладка открывается сверху: позиция не запоминается ни одной вкладкой.</summary>
        private void ResetTabScroll()
        {
            _infoPane.Reset();
            _settingsPane.Reset();
            _npcPane.Reset();
            // Сброс вкладки снимает и зажатый бегунок: иначе список поедет без клика.
            _npcPane.Dragging = false;
        }

        /// <summary>Переключает вкладку по порядку отображения: стрелки, плечи геймпада.</summary>
        private void SwitchRelativeTab(int direction)
        {
            int current = Array.IndexOf(TabOrder, _activeTab);
            if (current < 0) current = 0;

            int next = (current + direction + TabOrder.Length) % TabOrder.Length;
            SwitchTab(TabOrder[next]);
        }

        /// <summary>Номер вкладки по клавише 1–5 или цифровому блоку; -1 для остальных клавиш.</summary>
        private static int HotkeyTabSlot(Keys key)
        {
            switch (key)
            {
                case Keys.D1:
                case Keys.NumPad1: return 0;
                case Keys.D2:
                case Keys.NumPad2: return 1;
                case Keys.D3:
                case Keys.NumPad3: return 2;
                case Keys.D4:
                case Keys.NumPad4: return 3;
                case Keys.D5:
                case Keys.NumPad5: return 4;
                default: return -1;
            }
        }

        // ── Геймпад: интерактивные регионы ───────────────────────────────────────

        /// <summary>Пересобирает интерактивные регионы вкладки, сохраняя фокус на том же месте.</summary>
        private void RebuildInteractive(bool keepFocus = true)
        {
            int focused = keepFocus ? _snapIndex : 0;
            _interactive.Clear();

            switch (_activeTab)
            {
                case TabMain:
                    AddMainInteractive();
                    break;

                case TabRoutes:
                    AddRoutesInteractive();
                    break;

                case TabNpc:
                    _interactive.Add((NpcSettingsBtnRect(), ToggleNpcSettings,
                        T("npc.settings.tip")));
                    if (_npcSettingsOpen && _npcAvailableCheck != null)
                        _interactive.Add((NpcAvailableCheckRect(), () => _npcAvailableCheck.Toggle(),
                            T("npc.filter.available.tip")));
                    if (_npcSettingsOpen && _npcHideNoRouteCheck != null)
                        _interactive.Add((NpcHideNoRouteCheckRect(), () => _npcHideNoRouteCheck.Toggle(),
                            T("npc.filter.hideNoRoute.tip")));
                    if (_npcSettingsOpen && _npcOnlyIssuesCheck != null)
                        _interactive.Add((NpcOnlyIssuesCheckRect(), () => _npcOnlyIssuesCheck.Toggle(),
                            T("npc.filter.onlyIssues.tip")));
                    if (_npcSettingsOpen && _npcSelectedFirstCheck != null)
                        _interactive.Add((NpcSelectedFirstCheckRect(), () => _npcSelectedFirstCheck.Toggle(),
                            T("npc.filter.selectedFirst.tip")));
                    _interactive.Add((NpcSearchRect(), FocusNpcSearch, T("npc.search.tip")));
                    _interactive.Add((NpcModBtnRect(), () => ToggleNpcDropdown(NpcDropdownKind.Mod), null));
                    _interactive.Add((NpcSortBtnRect(), () => ToggleNpcDropdown(NpcDropdownKind.Sort),
                        T("npc.sort.tip", new { mode = NpcSortLabel })));
                    if (HasNpcSelection)
                        _interactive.Add((NpcResetBtnRect(), ResetNpcSelection,
                            T("npc.reset.tip")));
                    AddNpcDropdownInteractive();

                    // Действие строки зависит от её состояния: выбрать или снять выбор.
                    string trackHint   = T("npc.info.track");
                    string untrackHint = T("npc.info.untrack");
                    int listW = NpcListWidth;
                    var settingsPlate = _npcSettingsOpen ? NpcSettingsPanelRect() : Rectangle.Empty;
                    for (int i = _npcScrollOffset;
                         i < Math.Min(_npcScrollOffset + NpcVisibleRows, _npcTable.FilteredNpcs.Count);
                         i++)
                    {
                        var row = NpcRowRect(i - _npcScrollOffset, listW);

                        // Строка под открытой плашкой или за границей списка не должна получать фокус.
                        if (!NpcRowVisible(row) || settingsPlate.Intersects(row))
                            continue;

                        int idx = i;
                        _interactive.Add((row, () => ToggleNpcRow(idx),
                            NpcRowSelected(idx) ? untrackHint : trackHint));
                    }
                    break;

                case TabSettings:
                    if (SettingsScrollable)
                        _interactive.Add((SettingsScrollTrackRect(), () => ScrollSettings(-1), null));

                    _interactive.Add((MenuKeyBtnRect(), () => StartRebind("menu"),
                        T("settings.keybind.tip")));
#if DEV_BUILD
                    _interactive.Add((DebugKeyBtnRect(), () => StartRebind("debug"),
                        T("settings.keybind.tip")));
#endif
                    _interactive.Add((SelectNpcKeyBtnRect(), () => StartRebind("select"),
                        T("settings.keybind.tip")));
                    RegisterClippedSettingsLabels();

                    int routeColorY = _settingsLayout?.RouteColorY ?? -1;
                    int posColorY = _settingsLayout?.PosColorY ?? -1;
                    _interactive.Add((ColorPrevBtn(routeColorY), () => CycleRouteColor(-1),
                        T("settings.routeColor.tip")));
                    _interactive.Add((ColorNextBtn(routeColorY), () => CycleRouteColor(+1),
                        T("settings.routeColor.tip")));
                    _interactive.Add((ColorPrevBtn(posColorY), () => CyclePosColor(-1),
                        T("settings.positionColor.tip")));
                    _interactive.Add((ColorNextBtn(posColorY), () => CyclePosColor(+1),
                        T("settings.positionColor.tip")));
                    if (_gameFaceCheck != null)
                        _interactive.Add((_gameFaceCheck.Bounds, () => _gameFaceCheck.Toggle(),
                            T("settings.gameFaces.tip")));

                    // «Карта и клетки» — обычная секция: строки видны всегда и все в фокусе.
                    if (_layerCheck != null)
                        _interactive.Add((_layerCheck.Bounds, () => _layerCheck.Toggle(),
                            T("settings.routeLayer.tip")));
                    if (_worldRoutesCheck != null)
                        _interactive.Add((_worldRoutesCheck.Bounds, () => _worldRoutesCheck.Toggle(),
                            T("settings.worldRoutes.tip")));
                    if (_gridCheck != null)
                        _interactive.Add((_gridCheck.Bounds, () => _gridCheck.Toggle(),
                            T("settings.grid.tip")));
                    if (_mapRoutesCheck != null)
                        _interactive.Add((_mapRoutesCheck.Bounds, () => _mapRoutesCheck.Toggle(),
                            T("settings.mapRoutes.tip")));
                    if (_mapRouteColorsCheck != null)
                        _interactive.Add((_mapRouteColorsCheck.Bounds,
                            () => _mapRouteColorsCheck.Toggle(),
                            T("settings.mapRoutes.colors.tip")));
                    if (_mapCheck != null)
                        _interactive.Add((_mapCheck.Bounds, () => _mapCheck.Toggle(),
                            T("settings.mapPreview.tip")));

                    _interactive.Add((NotifyPrevRect(), () => CycleAlertMinutes(-1),
                        T("settings.notifications.threshold.tip")));
                    _interactive.Add((NotifyNextRect(), () => CycleAlertMinutes(+1),
                        T("settings.notifications.threshold.tip")));
                    if (_quietTodayCheck != null)
                        _interactive.Add((_quietTodayCheck.Bounds, () => _quietTodayCheck.Toggle(),
                            T("settings.notifications.quietToday.tip")));
                    if (_quietCheck != null)
                        _interactive.Add((_quietCheck.Bounds, () => _quietCheck.Toggle(),
                            T("settings.notifications.quiet.tip")));
                    if (_muteSelectedButton != null)
                        _interactive.Add((_muteSelectedButton.Bounds, _muteSelectedButton.Activate,
                            T(HasNpcSelection
                                ? "settings.notifications.muteSelected.tip"
                                : "settings.notifications.muteSelected.disabled")));
                    if (_clearMutedButton != null && NotifyClearRect().Width > 0)
                        _interactive.Add((_clearMutedButton.Bounds, _clearMutedButton.Activate,
                            T("settings.notifications.clearMuted.tip")));
                    _interactive.Add((ResetSettingsBtnRect(), ResetSettings,
                        T("settings.reset.tip")));
                    break;

                case TabInfo:
                    // Info — режим чтения: фокус ходит по заголовкам секций, а полосы у скроллбара листают текст.
                    if (_infoRows.Count == 0) UpdateInfoContent();
                    foreach (var (offset, label) in InfoSections())
                    {
                        int sectionOffset = offset;
                        _interactive.Add((InfoSectionRect(offset),
                            () => ScrollInfoToSection(sectionOffset), label));
                    }
                    if (_infoPane.Scrollable)
                    {
                        var track = _infoPane.Track(Frame);
                        int half = Math.Max(24, track.Height / 2);
                        _interactive.Add((new Rectangle(track.X - 4, track.Y, track.Width + 8, half),
                            () => ScrollInfo(ScrollPane.Step), T("info.scroll.down")));
                        _interactive.Add((new Rectangle(track.X - 4, track.Y + half,
                                track.Width + 8, track.Height - half),
                            () => ScrollInfo(-ScrollPane.Step), T("info.scroll.up")));
                    }
                    break;
            }

            // Обход идёт сверху вниз и слева направо, как элементы стоят на экране.
            _interactive.Sort((a, b) => a.Rect.Y != b.Rect.Y
                ? a.Rect.Y.CompareTo(b.Rect.Y)
                : a.Rect.X.CompareTo(b.Rect.X));

            _snapIndex = UiMath.FocusIndex(focused, _interactive.Count);
        }

        /// <summary>Фокус клавиатуры по _interactive: Tab и ↑/↓ ходят, Enter/Space активируют.</summary>
        private bool HandleFocusKey(Microsoft.Xna.Framework.Input.Keys key)
        {
            if (_interactive.Count == 0) return false;

            bool up   = key == Microsoft.Xna.Framework.Input.Keys.Up;
            bool down = key == Microsoft.Xna.Framework.Input.Keys.Down;

            // Info — только текст: ↑/↓ сразу листают страницу, не требуя наводить фокус.
            if (_activeTab == TabInfo && (up || down) && MaxInfoScroll > 0)
            {
                ScrollInfo(up ? -ScrollPane.Step : ScrollPane.Step);
                return true;
            }

            // На вкладке NPC ↑/↓ листают строки списка: там фокус ходит только по Tab.
            bool move = key == Microsoft.Xna.Framework.Input.Keys.Tab
                || ((up || down) && _activeTab != TabNpc);
            if (move)
            {
                if (!_focusActive)
                {
                    // Первое нажатие показывает фокус на текущем элементе, а не уводит его.
                    _focusActive = true;
                    EnsureFocusVisible();
                    return true;
                }

                bool back = key == Microsoft.Xna.Framework.Input.Keys.Tab ? IsShiftHeld() : up;
                MoveSnap(back ? -1 : +1);
                return true;
            }

            if (!_focusActive) return false;
            if (key == Microsoft.Xna.Framework.Input.Keys.Enter ||
                key == Microsoft.Xna.Framework.Input.Keys.Space)
            {
                EnsureFocusVisible();
                ActivateSnapped();
                return true;
            }

            return false;
        }

        private static bool IsShiftHeld()
        {
            var keyboard = Microsoft.Xna.Framework.Input.Keyboard.GetState();
            return keyboard.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift)
                || keyboard.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightShift);
        }

        private void MoveSnap(int delta)
        {
            if (_interactive.Count == 0) return;
            _snapIndex = UiMath.WrapIndex(_snapIndex, delta, _interactive.Count);
            EnsureSettingsSnapVisible();
            EnsureInfoSnapVisible();
            EnsureFocusVisible();
            Game1.playSound("smallSelect");
        }

        /// <summary>Подводит прокрутку Settings к элементу, выбранному геймпадом.</summary>
        private void EnsureSettingsSnapVisible()
        {
            if (_activeTab != TabSettings || _settingsLayout == null || _interactive.Count == 0)
                return;

            var rect = _interactive[_snapIndex].Rect;
            var frame = Frame;
            int target = _settingsPane.Offset;
            if (rect.Y < frame.Top)
                target += rect.Y - frame.Top;
            else if (rect.Bottom > frame.Bottom)
                target += rect.Bottom - frame.Bottom;

            if (!_settingsPane.SetOffset(target)) return;

            UpdateSettingsContent();
        }

        /// <summary>Подводит окно к элементу в фокусе на любой вкладке, когда панель выше вьюпорта.</summary>
        private void EnsureFocusVisible()
        {
            int max = MaxMenuScroll;
            if (max <= 0 || _interactive.Count == 0 || _snapIndex >= _interactive.Count) return;

            var rect = _interactive[_snapIndex].Rect;
            int target = UiMath.FocusScroll(rect.Y - BY, rect.Height, _menuScroll, max,
                Game1.uiViewport.Height);
            if (target == _menuScroll) return;

            _menuScroll = target;
            yPositionOnScreen = 8 - _menuScroll;
            RefreshScrolledLayout();
        }

        /// <summary>Контент Info и Settings меряется здесь, а не в draw: отрисовка читает готовое.</summary>
        private void UpdateActiveTabContent()
        {
            if (_activeTab == TabInfo) UpdateInfoContent();
            else if (_activeTab == TabSettings) UpdateSettingsContent();
        }

        private void ActivateSnapped()
        {
            if (_interactive.Count == 0) return;
            _interactive[_snapIndex].Action?.Invoke();
        }

        public override void receiveGamePadButton(Buttons b)
        {
            _focusActive = true;
            try
            {
                // На «Главном» вертикаль водит цель по ленте; фокус ходит боковыми кнопками.
                if (_activeTab == TabMain && MainWorldCount > 0
                    && (b == Buttons.DPadUp || b == Buttons.LeftThumbstickUp
                        || b == Buttons.DPadDown || b == Buttons.LeftThumbstickDown))
                {
                    MoveMainTarget(b == Buttons.DPadUp || b == Buttons.LeftThumbstickUp ? -1 : 1);
                    return;
                }

                switch (b)
                {
                    case Buttons.LeftShoulder:
                    case Buttons.LeftTrigger:
                        SwitchRelativeTab(-1);
                        break;
                    case Buttons.RightShoulder:
                    case Buttons.RightTrigger:
                        SwitchRelativeTab(+1);
                        break;
                    case Buttons.DPadUp:
                    case Buttons.LeftThumbstickUp:
                        MoveSnap(-1);
                        break;
                    case Buttons.DPadDown:
                    case Buttons.LeftThumbstickDown:
                        MoveSnap(+1);
                        break;
                    case Buttons.DPadLeft:
                    case Buttons.LeftThumbstickLeft:
                        MoveSnap(-1);
                        break;
                    case Buttons.DPadRight:
                    case Buttons.LeftThumbstickRight:
                        MoveSnap(+1);
                        break;
                    case Buttons.A:
                        EnsureFocusVisible();
                        ActivateSnapped();
                        break;
                    case Buttons.B:
                        if (_activeTab == TabMain && _mainTableExpanded)
                        {
                            if (_mainLocationDropdownOpen) CloseMainLocationDropdown();
                            else ToggleMainTableExpanded();
                            break;
                        }
                        if (_activeTab == TabNpc && _npcDropdown != NpcDropdownKind.None)
                        {
                            CloseNpcDropdown();
                            break;
                        }
                        if (_activeTab == TabRoutes && (_stepNpcDropdownOpen || _stepNpcPickOpen))
                        {
                            CloseStepNpcDropdown();
                            CloseStepNpcPick();
                            RebuildInteractive();
                            break;
                        }
                        exitThisMenu();
                        Game1.playSound("bigDeSelect");
                        break;
                }
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка обработки геймпада в меню: {ex.Message}", LogLevel.Error);
            }
        }

        // ── Позиции вкладок ───────────────────────────────────────────────────────────

        private Rectangle TabRect(int i)
        {
            int w = _tabWidths != null && i < _tabWidths.Length ? _tabWidths[i] : _tabW;
            int startY = UiMath.TabBlockTop(BY, BoxH, _tabLabels.Length, TAB_H, TAB_GAP, 8);

            // Правый край вкладки уходит под рамку панели, как у ванильных меню.
            int tabX = Math.Max(8, BX - 6 - w);
            return new Rectangle(tabX, startY + i * (TAB_H + TAB_GAP), w, TAB_H);
        }

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        public override void draw(SpriteBatch b)
        {
            try
            {
                _hoverText = null;

                var panel = new Rectangle(BX, BY, BoxW, BoxH);
                // Большая таблица рисуется поверх окна: его рамку, заголовок и вкладки не дублируем.
                bool fullTable = _activeTab == TabMain && _mainTableExpanded;
                if (!fullTable)
                {
                    UiTheme.DrawPanel(b, panel);
                    UiTheme.DrawTitlePlate(b, panel, T("menu.title"));
                    DrawSideTabs(b);
                }

                switch (_activeTab)
                {
                    case TabMain:     DrawMainTab(b);     break;
                    case TabRoutes:   DrawRoutesTab(b);   break;
                    case TabNpc:      DrawNpcTab(b);      break;
                    case TabSettings: DrawSettingsTab(b); break;
                    case TabInfo:     DrawInfoTab(b);     break;
                }

                DrawSnapFocus(b);

                // Полоска прокрутки, если окно выше вьюпорта.
                if (!fullTable && MaxMenuScroll > 0)
                    DrawMenuScrollbar(b);

                if (!fullTable) _closeBtn.draw(b);

                // Hover-тултип — только когда курсор над элементом с подсказкой.
                if (!string.IsNullOrEmpty(_hoverText))
                    IClickableMenu.drawHoverText(b, WrapHoverText(_hoverText), Game1.smallFont);

                drawMouse(b);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка отрисовки меню: {ex.Message}", LogLevel.Error);
                base.draw(b);
                drawMouse(b);
            }
        }

        /// <summary>Переносит hover-подсказку по словам: drawHoverText не переносит строки и обрезается краем экрана.</summary>
        private static string WrapHoverText(string text)
        {
            // Плашка стоит на 32 px правее курсора и добавляет по 16 px отступа с каждой стороны.
            int width = Math.Min(Game1.uiViewport.Width, Utility.getSafeArea().Width);
            int maxWidth = Math.Max(160, width - 96);
            return string.Join("\n", UiText.Wrap(Game1.smallFont, text, maxWidth));
        }

        /// <summary>Рисует рамку фокуса (геймпад или клавиатура) и описание элемента, если оно задано.</summary>
        private void DrawSnapFocus(SpriteBatch b)
        {
            if (!_focusActive || _interactive.Count == 0) return;
            if (_snapIndex >= _interactive.Count) return;

            var entry = _interactive[_snapIndex];
            var r = entry.Rect;
            UiTheme.DrawInkBox(b, new Rectangle(r.X - 4, r.Y - 4, r.Width + 8, r.Height + 8),
                new Color(255, 236, 170));

            // Мышь и фокус — разные устройства ввода: hover над другим элементом плашку не скрывает.
            if (string.IsNullOrEmpty(entry.Hint)) return;
            DrawFocusHint(b, r, entry.Hint);
        }

        /// <summary>Плашка с описанием элемента под фокусом: тот же деревянный стиль, без новых полос.</summary>
        private void DrawFocusHint(SpriteBatch b, Rectangle focus, string hint)
        {
            int pad = Math.Max(12, UiMetrics.Gap + 6);
            // Панель может быть выше вьюпорта: плашка не должна уходить за экран.
            int left   = Math.Max(BX + PAD, 8);
            int right  = Math.Min(BX + BoxW - PAD, Game1.uiViewport.Width - 8);
            int viewTop = Math.Max(BY + PAD, 8);
            int viewBottom = Math.Min(BY + BoxH - PAD, Game1.uiViewport.Height - 8);

            int width = Math.Max(160, Math.Min(420, right - left));
            int lineH = Math.Max(1, UiMetrics.SmallLineH);
            int maxLines = Math.Max(1, (viewBottom - viewTop - pad * 2) / lineH);

            var lines = UiText.Wrap(Game1.smallFont, hint, width - pad * 2);
            if (lines.Count > maxLines)
            {
                // Высота плашки ограничена панелью; полный текст длинного варианта остаётся в hover.
                lines.RemoveRange(maxLines, lines.Count - maxLines);
                lines[maxLines - 1] = UiText.Fit(Game1.smallFont,
                    lines[maxLines - 1] + "...", width - pad * 2);
            }

            int height = lines.Count * lineH + pad * 2;

            int x = MathHelper.Clamp(focus.X, left, Math.Max(left, right - width));
            int y = focus.Bottom + 8;
            if (y + height > viewBottom)
                y = focus.Y - height - 8;
            y = MathHelper.Clamp(y, viewTop, Math.Max(viewTop, viewBottom - height));

            var plate = new Rectangle(x, y, width, height);
            UiTheme.DrawPanel(b, plate);

            for (int i = 0; i < lines.Count; i++)
            {
                UiText.Draw(b, Game1.smallFont, lines[i],
                    new Rectangle(plate.X + pad, plate.Y + pad + i * lineH,
                        plate.Width - pad * 2, lineH),
                    UiColors.Ink, UiTextAlign.Left, 1f, false, 0.9f);
            }
        }

        private void DrawSideTabs(SpriteBatch b)
        {
            // Сначала неактивные, затем активная: она выступает и лежит поверх соседних.
            for (int i = 0; i < TabOrder.Length; i++)
                if (TabOrder[i] != _activeTab) UiTheme.DrawTab(b, TabRect(i), _tabLabels[i], false);

            for (int i = 0; i < TabOrder.Length; i++)
            {
                if (TabOrder[i] != _activeTab) continue;

                var r = TabRect(i);
                UiTheme.DrawTab(b, new Rectangle(r.X - 12, r.Y - 3, r.Width + 12, r.Height + 6),
                    _tabLabels[i], true);
            }

        }

        // ── Обработка ввода ───────────────────────────────────────────────────────────

        /// <summary>Правый клик: «Главное» делает строку целью HUD, вкладка NPC открывает инспектор тайла.</summary>
        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
            if (_activeTab == TabMain)
            {
                if (ClickMainTargetRow(BuildMainFrame(), x, y)) ClickSound(playSound);
                return;
            }

            if (_activeTab != TabNpc) return;

            ClickNpcRight(x, y);
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            try
            {
                // Мышь перехватывает управление: золотая рамка фокуса больше не актуальна.
                _focusActive = false;

                base.receiveLeftClick(x, y, playSound);

                // В большой таблице нет вкладок и крестика окна: все клики достаются ей.
                if (_activeTab == TabMain && _mainTableExpanded)
                {
                    ClickMain(x, y, playSound);
                    return;
                }

                if (_closeBtn.containsPoint(x, y))
                {
                    exitThisMenu();
                    if (playSound) Game1.playSound("bigDeSelect");
                    return;
                }

                // Полоска прокрутки окна
                if (MaxMenuScroll > 0 && MenuScrollTrackRect().Contains(x, y))
                {
                    _draggingMenuScroll = true;
                    ApplyMenuScrollFromY(y);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }

                for (int i = 0; i < TabOrder.Length; i++)
                {
                    if (!TabRect(i).Contains(x, y)) continue;
                    SwitchTab(TabOrder[i]);
                    return;
                }

                switch (_activeTab)
                {
                    case TabMain:     ClickMain(x, y, playSound);     break;
                    case TabRoutes:   ClickRoutes(x, y, playSound);   break;
                    case TabNpc:      ClickNpc(x, y, playSound);      break;
                    case TabSettings: ClickSettings(x, y, playSound); break;
                    case TabInfo:     ClickInfo(x, y);                break;
                }
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка клика в меню: {ex.Message}", LogLevel.Error);
            }
        }

        public override void leftClickHeld(int x, int y)
        {
            if (_draggingMenuScroll) ApplyMenuScrollFromY(y);
            if (_npcPane.Dragging) ApplyNpcScrollFromY(y);
            if (_activeTab == TabInfo && _infoPane.Dragging)
                _infoPane.ApplyFromY(y, Frame);
            if (_activeTab == TabSettings && _settingsPane.Dragging)
                ApplySettingsScrollFromY(y);
            if (_activeTab == TabRoutes && _stepNpcDropdownScrollbarDragging)
                ApplyStepNpcScrollFromY(y);
            if (_activeTab == TabRoutes && _stepNpcPickDragging)
                ApplyStepNpcPickFromY(y);
            if (_activeTab == TabMain && _mainWorldDragging)
                ApplyMainWorldScrollFromY(y);
            if (_activeTab == TabMain && _mainTimeDragging)
                ApplyMainTimeX(x);

            // Слайдер времени и таймлайн шагов живут на вкладке «Маршруты».
            if (_activeTab == TabRoutes && _draggingSlider) ApplyTimeSliderX(x);
            if (_activeTab == TabRoutes && _draggingTimeline && StepNavVisible())
                ChangeStepFromX(x, MainStepNavY());
            base.leftClickHeld(x, y);
        }

        public override void releaseLeftClick(int x, int y)
        {
            _draggingMenuScroll    = false;
            _draggingSlider        = false;
            _draggingTimeline      = false;
            _npcPane.Dragging       = false;
            _infoPane.Dragging = false;
            _settingsPane.Dragging = false;
            _stepNpcDropdownScrollbarDragging = false;
            _stepNpcPickDragging = false;
            // Прокрутка ленты сдвигает строки: действия в _interactive привязаны к ним.
            if (_mainWorldDragging || _mainTimeDragging) RebuildInteractive();
            _mainWorldDragging = false;
            _mainTimeDragging = false;

            base.releaseLeftClick(x, y);
        }

        public override void receiveKeyPress(Microsoft.Xna.Framework.Input.Keys key)
        {
            if (_pickingColor != null && key == Microsoft.Xna.Framework.Input.Keys.Escape)
            {
                _pickingColor = null;
                return;
            }

            if (_rebindTarget != null)
            {
                if (key != Microsoft.Xna.Framework.Input.Keys.Escape)
                {
                    var btn = (SButton)(int)key;
                    if      (_rebindTarget == "menu")   _config.MenuKey      = btn;
                    else if (_rebindTarget == "debug")  _config.DebugKey     = btn;
                    else if (_rebindTarget == "select") _config.SelectNpcKey = btn;
                    _saveConfig();
                }
                _rebindTarget = null;
                return;
            }

            if (_activeTab == TabMain && _mainTableExpanded && !_mainLocationDropdownOpen
                && key == Microsoft.Xna.Framework.Input.Keys.Escape)
            {
                ToggleMainTableExpanded();
                return;
            }

            if (_searchFocused || _mainSearchFocused)
            {
                // Поиск внутри списка локаций: стрелки и Enter работают по списку.
                if (_mainSearchFocused && _activeTab == TabMain && _mainLocationDropdownOpen)
                {
                    if (key == Microsoft.Xna.Framework.Input.Keys.Up ||
                        key == Microsoft.Xna.Framework.Input.Keys.Down)
                    {
                        HandleMainLocationDropdownKey(BuildMainFrame(), key);
                        return;
                    }
                    if (key == Microsoft.Xna.Framework.Input.Keys.Enter)
                    {
                        ApplyMainLocation(_mainLocationDropdownIndex);
                        return;
                    }
                    if (key == Microsoft.Xna.Framework.Input.Keys.Escape)
                    {
                        CloseMainLocationDropdown();
                        return;
                    }
                }

                if (key == Microsoft.Xna.Framework.Input.Keys.Escape ||
                    key == Microsoft.Xna.Framework.Input.Keys.Enter)
                {
                    _searchFocused = false;
                    _mainSearchFocused = false;
                }
                else if (key == Microsoft.Xna.Framework.Input.Keys.Back)
                {
                    if (_mainSearchFocused) DeleteMainSearchLastChar();
                    else if (_npcTable.Search.Length > 0) DeleteSearchLastChar();
                }
                return;
            }

            // Цифры 1–5 переключают вкладки; модальные выборы цвета и уведомления их не перехватывают.
            if (_pickingColor == null)
            {
                int hotkeyTab = HotkeyTabSlot(key);
                if (hotkeyTab >= 0)
                {
                    SwitchTab(TabOrder[hotkeyTab]);
                    return;
                }
            }

            // Открытый фокусом список забирает стрелки, Enter и Esc до навигации фокуса.
            if (_activeTab == TabNpc && HandleNpcDropdownKey(key)) return;
            if (_activeTab == TabMain && _mainScopeDropdownOpen
                && HandleMainScopeDropdownKey(BuildMainFrame(), key)) return;
            if (_activeTab == TabMain && _mainLocationDropdownOpen
                && HandleMainLocationDropdownKey(BuildMainFrame(), key)) return;

            // «Главное»: ↑/↓ водят цель по ленте «Сейчас в мире», фокус остаётся на Tab.
            if (_activeTab == TabMain && _pickingColor == null && MainWorldCount > 0
                && (key == Microsoft.Xna.Framework.Input.Keys.Up
                    || key == Microsoft.Xna.Framework.Input.Keys.Down))
            {
                MoveMainTarget(key == Microsoft.Xna.Framework.Input.Keys.Up ? -1 : 1);
                return;
            }

            // Tab и ↑/↓ водят клавиатурный фокус; на вкладке NPC ↑/↓ остаются за списком.
            if (_pickingColor == null && HandleFocusKey(key)) return;

            // На вкладке NPC стрелки и PageUp/PageDown работают со списком.
            if (_activeTab == TabNpc && !_searchFocused)
            {
                switch (key)
                {
                    case Microsoft.Xna.Framework.Input.Keys.Up:
                        MoveNpcSelection(-1);
                        return;
                    case Microsoft.Xna.Framework.Input.Keys.Down:
                        MoveNpcSelection(+1);
                        return;
                    case Microsoft.Xna.Framework.Input.Keys.PageUp:
                        ScrollNpc(-NpcVisibleRows);
                        return;
                    case Microsoft.Xna.Framework.Input.Keys.PageDown:
                        ScrollNpc(+NpcVisibleRows);
                        return;
                    case Microsoft.Xna.Framework.Input.Keys.Enter:
                    case Microsoft.Xna.Framework.Input.Keys.Space:
                        ActivateNpcSelection();
                        return;
                }
            }

            // Стрелки ◄ ► переключают вкладки — удобно без мыши.
            if (key == Microsoft.Xna.Framework.Input.Keys.Left ||
                key == Microsoft.Xna.Framework.Input.Keys.Right)
            {
                int dir = key == Microsoft.Xna.Framework.Input.Keys.Right ? 1 : -1;
                SwitchRelativeTab(dir);
                return;
            }

            base.receiveKeyPress(key);
        }

        public override void update(GameTime time)
        {
            base.update(time);

            UpdateActiveTabContent();

            bool held = (_searchFocused || _mainSearchFocused)
                && Microsoft.Xna.Framework.Input.Keyboard.GetState()
                    .IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Back);

            if (!held)
            {
                _searchBackspaceHeld = false;
                _searchBackspaceNext = 0;
                return;
            }

            // Первое нажатие уже стёрло символ: повтор идёт после короткой паузы.
            if (!_searchBackspaceHeld)
            {
                _searchBackspaceHeld = true;
                _searchBackspaceNext = SEARCH_BACKSPACE_DELAY;
                return;
            }

            if (--_searchBackspaceNext > 0) return;

            _searchBackspaceNext = SEARCH_BACKSPACE_REPEAT;
            if (_mainSearchFocused) DeleteMainSearchLastChar();
            else DeleteSearchLastChar();
        }

        public override void receiveScrollWheelAction(int direction)
        {
            // Раскрытый список режима листается колесом, как список фильтра NPC.
            if (_activeTab == TabMain && _mainScopeDropdownOpen)
            {
                _mainScopeDropdownScroll = UiMath.ClampScroll(
                    _mainScopeDropdownScroll + (direction > 0 ? -1 : 1),
                    _mainScopeDropdownValues.Count, MainScopeDropdownRows(BuildMainFrame()));
                return;
            }

            if (_activeTab == TabMain && _mainLocationDropdownOpen)
            {
                ScrollMainLocationDropdown(direction > 0 ? -1 : 1);
                return;
            }

            // Главное: колесо листает список, остальное тело вкладки не прокручивается.
            if (_activeTab == TabMain)
            {
                var mainFrame = BuildMainFrame();
                if (mainFrame.MaxScroll > 0)
                {
                    ScrollMainWorld(mainFrame, direction > 0 ? -1 : 1);
                    RebuildInteractive();
                    return;
                }
            }

            // Открытые списки шагов листаются колесом, не меняя шаг.
            if (_activeTab == TabRoutes && _stepNpcPickOpen)
            {
                ScrollStepNpcPick(direction > 0 ? -1 : 1);
                return;
            }
            if (_activeTab == TabRoutes && _stepNpcDropdownOpen)
            {
                ScrollStepNpcDropdown(direction > 0 ? -1 : 1);
                return;
            }

            // Маршруты: скролл листает шаги пошагового режима.
            if (_activeTab == TabRoutes
                && _state.RouteStepMode
                && _state.SwitchTargetNPC
                && !_state.SwitchGlobalNpcPath
                && _state.RouteStepTotal > 0)
            {
                ChangeStep(direction > 0 ? -1 : 1);
                Game1.playSound("smallSelect");
                return;
            }

            if (_activeTab == TabNpc && _npcDropdown != NpcDropdownKind.None)
            {
                // Открытый фокусом список листается по строкам, а не по страницам.
                _npcDropdownScroll = UiMath.ClampScroll(
                    _npcDropdownScroll + (direction > 0 ? -1 : 1),
                    _npcDropdownValues.Count, NpcDropdownVisibleRows());
                return;
            }

            if (_activeTab == TabNpc)
            {
                // Шаг колеса общий, в строках списка это одна страница прокрутки.
                ScrollNpc(direction > 0 ? -NpcWheelRows : NpcWheelRows);
                return;
            }

            // Инфо: колёсико листает содержимое, если оно не помещается.
            if (_activeTab == TabInfo && MaxInfoScroll > 0)
            {
                ScrollInfo(ScrollPane.WheelDelta(direction));
                return;
            }

            // Настройки: сначала прокручиваем собственный контент вкладки.
            if (_activeTab == TabSettings && SettingsScrollable)
            {
                ScrollSettings(direction);
                return;
            }

            // Если контент помещается, остаётся общий скролл высокого окна.
            if (MaxMenuScroll > 0)
            {
                int previous = _menuScroll;
                _menuScroll = MathHelper.Clamp(
                    _menuScroll + ScrollPane.WheelDelta(direction), 0, MaxMenuScroll);
                yPositionOnScreen = 8 - _menuScroll;

                if (_menuScroll != previous)
                    RefreshScrolledLayout();
            }
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            MeasureTabs();
            InitPosition();
            RebuildTab();
        }
    }
}
