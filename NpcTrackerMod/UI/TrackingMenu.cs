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
    /// <summary>Главное меню мода: Обзор, Маршруты, NPC и Настройки; «Инфо» есть только в Debug-сборке.</summary>
    public partial class TrackingMenu : IClickableMenu
    {
        // ── Размеры ──────────────────────────────────────────────────────────────────
        private const int BOX_W = 580;
        internal const int BOX_H = 660;
        // Размер полосы вкладок считается по подписям: длинное имя вкладки не должно резаться.
        private int[] _tabWidths = new int[TabOrder.Length];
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

        // Сброс выбора живёт в ModEntry, чтобы карта и меню сбрасывали одно и то же.
        private readonly Action _resetSelection;

        // Запрос догрузки дневных маршрутов после выбора NPC в списке шагов.
        private readonly Action _requestNpcRoutes;

        // ── Состояние вкладок ─────────────────────────────────────────────────────────
        private string[] _tabLabels;
        private int      _activeTab;

        // ID вкладок не зависят от порядка: LastActiveTab из старых конфигов остаётся валидным.
        private const int TabMain     = 0;
        private const int TabNpc      = 1;
        private const int TabSettings = 2;
#if DEBUG
        private const int TabInfo     = 3;
#endif
        public const int TabRoutes   = 4;
        // «Инфо» — вкладка диагностики: в релизе её нет, и старый LastActiveTab = 3 падает на «Обзор».
        private static readonly int[] TabOrder =
#if DEBUG
            { TabMain, TabRoutes, TabNpc, TabSettings, TabInfo };
#else
            { TabMain, TabRoutes, TabNpc, TabSettings };
#endif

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
            Action              resetSelection,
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
            _resetSelection = resetSelection ?? throw new ArgumentNullException(nameof(resetSelection));
            _saveConfig = saveConfig ?? throw new ArgumentNullException(nameof(saveConfig));
            _i18n       = i18n;
            _syncState  = syncState;
            _npcTable   = new NpcTableModel(_registry, _state, _i18n);

            // Фильтры списка NPC приходят из config.json: игрок не выставляет их заново после запуска.
            _state.NpcAvailableOnly = _config.NpcAvailableOnly;
            _state.NpcHideNoRoute = _config.NpcHideNoRoute;
#if DEBUG
            _state.NpcOnlyIssues = _config.NpcOnlyIssues;
#endif
            _state.NpcSortMode = MathHelper.Clamp(_config.NpcSortMode, 0,
                NpcTableModel.SortKeys.Length - 1);

            _tabLabels = new[]
            {
                T("tab.main"),
                T("tab.routes"),
                T("tab.npc"),
                T("tab.settings"),
#if DEBUG
                T("tab.info"),
#endif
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
                if (MainMode == MainViewMode.Location)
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
            CloseTransientLists();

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
            // Одна высота у всех вкладок: Routes сжимает свои просветы, а не растягивает окно.
            height = Math.Min(BOX_H, Math.Max(320, Game1.uiViewport.Height - 16));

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
            return UiMath.ThumbHeight(track.Height, height, track.Height, ScrollPane.MinThumb);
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

        // Закрывает все временные списки перед сменой вкладки, размером окна или выходом.
        private void CloseTransientLists()
        {
            CloseNpcDropdown(false);
            CloseMainScopeDropdown(false);
            CloseMainLocationDropdown(false);
            CloseStepNpcDropdown();
            CloseStepNpcPick();
        }

        private void RebuildTab()
        {
            CloseTransientLists();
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
            _searchFocused = false;
            _mainSearchFocused = false;
            MainTableOpen = false;
            _draggingSlider = false;
            _draggingTimeline = false;
#if DEBUG
            _infoPane.Dragging = false;
#endif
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
#if DEBUG
            _infoPane.Reset();
#endif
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
                bool fullTable = _activeTab == TabMain && MainTableOpen;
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
#if DEBUG
                    case TabInfo:     DrawInfoTab(b);     break;
#endif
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
            // Рамка фокуса — только обводка: заливка закрывала подпись и рамку элемента.
            UiTheme.DrawRowBorder(b, new Rectangle(r.X - 4, r.Y - 4, r.Width + 8, r.Height + 8),
                UiColors.RowFrame, 3);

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

    }
}
