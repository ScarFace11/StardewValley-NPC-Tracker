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
    /// <summary>Главное меню мода. Четыре боковых вкладки: Главное, NPC, Настройки, Инфо.</summary>
    public partial class TrackingMenu : IClickableMenu
    {
        // ── Размеры ──────────────────────────────────────────────────────────────────
        private const int BOX_W_MAX = 580;
        private const int BOX_H_MAX = 660;
        private const int BOX_W_MIN = 440;
        // Размер полосы вкладок считается по подписям: длинное имя вкладки не должно резаться.
        // Вкладки — горизонтальные плашки слева от панели, ширина по подписи.
        private int[] _tabWidths = new int[4];
        private int   _tabW = 150;
        private const int TAB_H   = 54;
        private const int TAB_GAP = 6;
        private const int PAD       = 22;
        private const int NPC_ROW_H = 52;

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

        // ── Состояние вкладок ─────────────────────────────────────────────────────────
        private string[] _tabLabels;
        private int      _activeTab;

        // Главное
        private ClickableCheckbox    _mainTracker;
        private ClickableCheckbox    _mainGrid;
        private ClickableCheckbox    _mainStep;
        private ClickableStateButton _mainLocations;
        private ClickableStateButton _mainRoute;

        // NPC
        private string       _npcSearch      = string.Empty;
        private string       _npcModFilter;
        private bool         _searchFocused;
        private int          _npcScrollOffset;
        private List<string> _filteredNpcs   = new List<string>();
        private bool         _availableOnly;  // Filter: only NPCs in current location

        // Настройки — клавиши и слайдеры
        private string _rebindTarget;
        private int    _timeFilterIndex;
        private bool   _draggingSlider;
        private int    _routeColorIndex;
        private int    _positionColorIndex;

        // Прокрутка окна, когда оно выше вьюпорта
        private int  _menuScroll;
        private bool _draggingMenuScroll;

        // Кеш группировки NPC по источникам (вкладка «Инфо»).
        private List<(string Source, int Count)> _sourceGroupCache;
        private int _sourceGroupCacheCount = -1;

        // Кнопка закрытия
        private ClickableTextureComponent _closeBtn;

        // Hover-тултип текущего кадра — устанавливается в draw вкладок, рисуется в конце draw (только при наведении, без постоянного текста).
        private string _hoverText;

        // Конфиг пишется на диск при закрытии меню, а не на каждое переключение вкладки.
        private bool _configDirty;

        // Геймпад: интерактивные регионы текущей вкладки + индекс фокуса.
        private readonly List<(Rectangle Rect, Action Action)> _interactive
            = new List<(Rectangle, Action)>();
        private int  _snapIndex;
        private bool _gamepadActive;

        // Короткие ссылки на позиции окна
        private int BX => xPositionOnScreen;
        private int BY => yPositionOnScreen;

        // Текущие размеры окна: ширина подстраивается под вьюпорт, чтобы вкладки остались видимы.
        private int BoxW => width;
        private int BoxH => height;

        // Сколько строк NPC влезает между шапкой списка и нижней подсказкой.
        private int NpcVisibleRows =>
            UiMath.VisibleRows(NpcListY, BY + BoxH - PAD - 36, NPC_ROW_H, 3, 14);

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
            Action<string>      openInspector = null)
            : base(0, 0, BOX_W_MAX, BOX_H_MAX)
        {
            _monitor    = monitor    ?? throw new ArgumentNullException(nameof(monitor));
            _state      = state      ?? throw new ArgumentNullException(nameof(state));
            _registry   = registry   ?? throw new ArgumentNullException(nameof(registry));
            _tiles      = tiles      ?? throw new ArgumentNullException(nameof(tiles));
            _config     = config     ?? throw new ArgumentNullException(nameof(config));
            _openInspector = openInspector;
            _saveConfig = saveConfig ?? throw new ArgumentNullException(nameof(saveConfig));
            _i18n       = i18n;
            _syncState  = syncState;

            _tabLabels = new[]
            {
                T("tab.main"),
                T("tab.npc"),
                T("tab.settings"),
                T("tab.info")
            };
            MeasureTabs();

            // Восстанавливаем UI-индексы из текущего конфига
            int idx = Array.IndexOf(TimeSteps, _state.TimeFilter);
            _timeFilterIndex = idx >= 0 ? idx : 0;

            _routeColorIndex    = ColorIndexOf(_config.RouteColor);
            _positionColorIndex = ColorIndexOf(_config.PositionColor);
            _customRouteColor   = ModConfig.ParseColor(_config.RouteColor, Color.Green);
            _customPosColor     = ModConfig.ParseColor(_config.PositionColor, Color.Blue);

            // Восстанавливаем последнюю открытую вкладку
            int savedTab = _config.LastActiveTab;
            _activeTab = (savedTab >= 0 && savedTab < _tabLabels.Length) ? savedTab : 0;

            Game1.game1.Window.TextInput += OnWindowTextInput;

            InitPosition();
            RebuildTab();
        }

        // ── Локализация ───────────────────────────────────────────────────────────────

        /// <summary>Возвращает перевод по ключу (без токенов).</summary>
        private string T(string key) => LocalizationHelper.Get(_i18n, key);

        /// <summary>Возвращает перевод по ключу с токенами (например, {{count}}).</summary>
        private string T(string key, object tokens) => LocalizationHelper.Get(_i18n, key, tokens);

        /// <summary>True пока поле поиска NPC в фокусе.</summary>
        public bool IsSearchFocused => _searchFocused;

        // ── Инициализация ──────────────────────────────────────────────────────────────

        private void OnWindowTextInput(object sender, TextInputEventArgs e)
        {
            if (!_searchFocused) return;
            if (_npcSearch.Length >= 30) return;
            if (char.IsControl(e.Character)) return;

            _npcSearch += e.Character;
            _npcScrollOffset = 0;
            RebuildNpcFilter();
        }

        protected override void cleanupBeforeExit()
        {
            Game1.game1.Window.TextInput -= OnWindowTextInput;
            CloseModDropdown();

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
            int widest = 106;

            for (int i = 0; i < _tabLabels.Length; i++)
            {
                // Подпись рисуется нативным dialogueFont, ширина меряется без масштаба.
                _tabWidths[i] = MathHelper.Clamp(
                    (int)Game1.dialogueFont.MeasureString(_tabLabels[i]).X + 44,
                    110, 260);

                if (_tabWidths[i] > widest) widest = _tabWidths[i];
            }

            _tabW = widest;
        }

        private void InitPosition()
        {
            // Панель и полоса вкладок должны помещаться целиком даже в узком окне.
            // Полоса вкладок слева не должна отнимать у панели больше, чем позволяет вьюпорт.
            width = Math.Min(Game1.uiViewport.Width - 12,
                Math.Max(240, UiMath.PanelWidth(Game1.uiViewport.Width, _tabW, BOX_W_MAX, 20)));
            height = BOX_H_MAX;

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
                new Rectangle(BX + BoxW - 54, BY + 14, 38, 38),
                Game1.mouseCursors, new Rectangle(337, 494, 12, 12), 3.1f);
        }

        // ── Прокрутка окна (когда оно выше вьюпорта) ─────────────────────────────────

        /// <summary>Насколько окно выше вьюпорта (0 — помещается целиком).</summary>
        private int MaxMenuScroll => UiMath.ScrollMax(BoxH, Game1.uiViewport.Height - 16);

        /// <summary>Полоска прокрутки справа от окна, фиксирована на экране.</summary>
        private Rectangle MenuScrollTrackRect()
        {
            int x = Math.Min(BX + BoxW + 6, Game1.uiViewport.Width - 14);
            return new Rectangle(x, 8, 8, Game1.uiViewport.Height - 16);
        }

        private int MenuScrollThumbH()
        {
            var track = MenuScrollTrackRect();
            return UiMath.ThumbHeight(track.Height, BoxH, track.Height, 20);
        }

        private int MenuScrollThumbY()
        {
            var track = MenuScrollTrackRect();
            return UiMath.ThumbY(track.Y, track.Height, MenuScrollThumbH(), _menuScroll, MaxMenuScroll);
        }

        private void DrawMenuScrollbar(SpriteBatch b)
        {
            var track = MenuScrollTrackRect();
            b.Draw(Game1.staminaRect, track, new Color(180, 165, 140, 100));
            b.Draw(Game1.staminaRect,
                new Rectangle(track.X, MenuScrollThumbY(), track.Width, MenuScrollThumbH()),
                new Color(130, 100, 60, 200));
        }

        private void ApplyMenuScrollFromY(int y)
        {
            int max = MaxMenuScroll;
            if (max <= 0) return;

            var track = MenuScrollTrackRect();
            _menuScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                MenuScrollThumbH(), max);
            yPositionOnScreen = 8 - _menuScroll;
        }

        private void RebuildTab()
        {
            _mainTracker   = null;
            _mainGrid      = null;
            _mainStep      = null;
            _mainLocations = null;
            _mainRoute     = null;

            if (_activeTab == 0) BuildMainControls();
            if (_activeTab == 1) RebuildNpcFilter();
            if (_activeTab == 2) BuildSettingsChecks();

            RebuildInteractive();
        }

        /// <summary>Переключает вкладку (мышь, клавиатура и геймпад используют один путь).</summary>
        private void SwitchTab(int tab)
        {
            int next = (tab + _tabLabels.Length) % _tabLabels.Length;
            if (_activeTab == next) return;

            _activeTab     = next;
            _searchFocused = false;
            CloseModDropdown();
            _draggingSlider = false;
            _rebindTarget  = null;
            _pickingColor  = null;
            RebuildTab();
            Game1.playSound("shwip");

            // Запоминаем вкладку в памяти; запись на диск — при закрытии меню.
            _config.LastActiveTab = next;
            _configDirty = true;
        }

        // ── Геймпад: интерактивные регионы ───────────────────────────────────────

        /// <summary>Пересобирает список интерактивных регионов текущей вкладки.</summary>
        private void RebuildInteractive()
        {
            _interactive.Clear();
            _snapIndex = 0;

            switch (_activeTab)
            {
                case 0:
                    if (_mainTracker == null) break;

                    _interactive.Add((_mainTracker.Bounds,   () => _mainTracker.Toggle()));
                    _interactive.Add((_mainGrid.Bounds,      () => _mainGrid.Toggle()));
                    _interactive.Add((_mainLocations.Bounds, () => _mainLocations.Activate()));
                    _interactive.Add((_mainRoute.Bounds,     () => _mainRoute.Activate()));
                    _interactive.Add((_mainStep.Bounds,      () => _mainStep.Toggle()));
                    _interactive.Add((TimeSliderHitRect(),   () => CycleTimeFilter()));

                    if (StepNavVisible())
                    {
                        int navY = MainStepNavY();
                        _interactive.Add((StepPrevBtn(navY), () => ChangeStep(-1)));
                        _interactive.Add((StepNextBtn(navY), () => ChangeStep(+1)));
                        _interactive.Add((TimelineRect(navY), () => ChangeStepToNext()));
                    }

                    if (VariantsVisible())
                    {
                        int chipStartX = MainLeft;
                        int chipStartY = VariantsBlockY() + 34;
                        int chipMaxW   = BoxW - PAD * 2 - 12;

                        foreach (var (key, rect) in ComputeVariantChipRects(chipStartX, chipStartY, chipMaxW))
                        {
                            string k = key;
                            _interactive.Add((rect, () => SelectVariant(k)));
                        }
                    }
                    break;

                case 1:
                    _interactive.Add((NpcSearchRect(), FocusNpcSearch));
                    _interactive.Add((NpcModBtnRect(), CycleModFilter));
                    _interactive.Add((NpcAvailableRect(), ToggleAvailableOnly));
                    _interactive.Add((NpcSortBtnRect(), CycleNpcSort));
                    _interactive.Add((NpcResetBtnRect(), ResetNpcSelection));

                    if (NpcListScrollable)
                    {
                        _interactive.Add((NpcScrollUpRect(), () => ScrollNpc(-1)));
                        _interactive.Add((NpcScrollDownRect(), () => ScrollNpc(1)));
                    }

                    int listW = BoxW - PAD * 2 - (NpcListScrollable ? SCROLL_W + 8 : 0);
                    for (int i = _npcScrollOffset;
                         i < Math.Min(_npcScrollOffset + NpcVisibleRows, _filteredNpcs.Count);
                         i++)
                    {
                        int idx = i;
                        _interactive.Add((
                            NpcRowRect(idx - _npcScrollOffset, listW),
                            () => ToggleNpcRow(idx)));
                    }
                    break;

                case 2:
                    _interactive.Add((MenuKeyBtnRect(),      () => StartRebind("menu")));
                    _interactive.Add((DebugKeyBtnRect(),     () => StartRebind("debug")));
                    _interactive.Add((SelectNpcKeyBtnRect(), () => StartRebind("select")));
                    _interactive.Add((ColorPrevBtn(RouteColorRowY), () => CycleRouteColor(-1)));
                    _interactive.Add((ColorNextBtn(RouteColorRowY), () => CycleRouteColor(+1)));
                    _interactive.Add((ColorPrevBtn(PosColorRowY),   () => CyclePosColor(-1)));
                    _interactive.Add((ColorNextBtn(PosColorRowY),   () => CyclePosColor(+1)));
                    if (_perfCheck != null)
                        _interactive.Add((_perfCheck.Bounds, () => _perfCheck.Toggle()));
                    if (_mapCheck != null)
                        _interactive.Add((_mapCheck.Bounds, () => _mapCheck.Toggle()));
                    _interactive.Add((ResetSettingsBtnRect(), ResetSettings));
                    break;
            }
        }

        private void MoveSnap(int delta)
        {
            if (_interactive.Count == 0) return;
            _snapIndex = UiMath.WrapIndex(_snapIndex, delta, _interactive.Count);
            Game1.playSound("smallSelect");
        }

        private void ActivateSnapped()
        {
            if (_interactive.Count == 0) return;
            _interactive[_snapIndex].Action?.Invoke();
        }

        public override void receiveGamePadButton(Buttons b)
        {
            _gamepadActive = true;
            try
            {
                switch (b)
                {
                    case Buttons.LeftShoulder:
                    case Buttons.LeftTrigger:
                        SwitchTab(_activeTab - 1);
                        break;
                    case Buttons.RightShoulder:
                    case Buttons.RightTrigger:
                        SwitchTab(_activeTab + 1);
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
                        ActivateSnapped();
                        break;
                    case Buttons.B:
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
                UiTheme.DrawPanel(b, panel);
                UiTheme.DrawTitlePlate(b, panel, T("menu.title"));

                DrawSideTabs(b);

                switch (_activeTab)
                {
                    case 0: DrawMainTab(b);     break;
                    case 1: DrawNpcTab(b);      break;
                    case 2: DrawSettingsTab(b); break;
                    case 3: DrawInfoTab(b);     break;
                }

                DrawSnapFocus(b);

                // Полоска прокрутки, если окно выше вьюпорта.
                if (MaxMenuScroll > 0)
                    DrawMenuScrollbar(b);

                _closeBtn.draw(b);

                // Hover-тултип — только когда курсор над элементом с подсказкой.
                if (!string.IsNullOrEmpty(_hoverText))
                    IClickableMenu.drawHoverText(b, _hoverText, Game1.smallFont);

                drawMouse(b);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка отрисовки меню: {ex.Message}", LogLevel.Error);
                base.draw(b);
                drawMouse(b);
            }
        }

        /// <summary>Рисует золотую рамку вокруг элемента, сфокусированного геймпадом.</summary>
        private void DrawSnapFocus(SpriteBatch b)
        {
            if (!_gamepadActive || _interactive.Count == 0) return;
            if (_snapIndex >= _interactive.Count) return;

            var r = _interactive[_snapIndex].Rect;
            b.Draw(Game1.staminaRect, new Rectangle(r.X - 2, r.Y - 2, r.Width + 4, 2), Color.Gold);
            b.Draw(Game1.staminaRect, new Rectangle(r.X - 2, r.Bottom, r.Width + 4, 2), Color.Gold);
            b.Draw(Game1.staminaRect, new Rectangle(r.X - 2, r.Y - 2, 2, r.Height + 4), Color.Gold);
            b.Draw(Game1.staminaRect, new Rectangle(r.Right, r.Y - 2, 2, r.Height + 4), Color.Gold);
        }

        private void DrawSideTabs(SpriteBatch b)
        {
            // Сначала неактивные, затем активная: она выступает и лежит поверх соседних.
            for (int i = 0; i < _tabLabels.Length; i++)
                if (i != _activeTab) UiTheme.DrawTab(b, TabRect(i), _tabLabels[i], false);

            for (int i = 0; i < _tabLabels.Length; i++)
            {
                if (i != _activeTab) continue;

                var r = TabRect(i);
                UiTheme.DrawTab(b, new Rectangle(r.X - 12, r.Y - 3, r.Width + 12, r.Height + 6),
                    _tabLabels[i], true);
            }
        }

        // ── Обработка ввода ───────────────────────────────────────────────────────────

        /// <summary>Правый клик: на вкладке NPC открывает инспектор тайла для строки под курсором.</summary>
        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
            if (_activeTab != 1) return;

            ClickNpcRight(x, y);
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            try
            {
                // Мышь перехватывает управление: золотая рамка геймпада больше не актуальна.
                _gamepadActive = false;

                base.receiveLeftClick(x, y, playSound);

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

                for (int i = 0; i < _tabLabels.Length; i++)
                {
                    if (!TabRect(i).Contains(x, y)) continue;
                    SwitchTab(i);
                    return;
                }

                switch (_activeTab)
                {
                    case 0: ClickMain(x, y, playSound);     break;
                    case 1: ClickNpc(x, y, playSound);      break;
                    case 2: ClickSettings(x, y, playSound); break;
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
            if (_npcScrollbarDragging) ApplyNpcScrollFromY(y);
            if (_modDropdownOpen) _modDropdown?.leftClickHeld(x, y);

            // Слайдер времени живёт на вкладке «Главное», а не в настройках.
            if (_activeTab == 0 && _draggingSlider) ApplyTimeSliderX(x);
            base.leftClickHeld(x, y);
        }

        public override void releaseLeftClick(int x, int y)
        {
            _draggingMenuScroll    = false;
            _draggingSlider        = false;
            _npcScrollbarDragging  = false;

            // Список закрывается только выбором пункта: отпускание кнопки мыши его не прячет.
            if (_modDropdownOpen && _modDropdown != null && _modDropdownPressOnItem)
            {
                _modDropdown.leftClickReleased(x, y);
                _modDropdownPressOnItem = false;
                _modDropdownOpen = false;
                _modDropdownStartingOption = -1;
                ApplyModDropdownSelection();
            }

            base.releaseLeftClick(x, y);
        }

        public override void receiveKeyPress(Microsoft.Xna.Framework.Input.Keys key)
        {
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

            if (_searchFocused)
            {
                if (key == Microsoft.Xna.Framework.Input.Keys.Escape ||
                    key == Microsoft.Xna.Framework.Input.Keys.Enter)
                {
                    _searchFocused = false;
                }
                else if (key == Microsoft.Xna.Framework.Input.Keys.Back && _npcSearch.Length > 0)
                {
                    _npcSearch = _npcSearch.Substring(0, _npcSearch.Length - 1);
                    RebuildNpcFilter();
                }
                return;
            }

            // На вкладке NPC стрелки и PageUp/PageDown работают со списком.
            if (_activeTab == 1 && !_searchFocused)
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
                SwitchTab(_activeTab + dir);
                return;
            }

            base.receiveKeyPress(key);
        }

        public override void receiveScrollWheelAction(int direction)
        {
            // Главная: скролл листает шаги пошагового режима
            if (_activeTab == 0
                && _state.RouteStepMode
                && _state.SwitchTargetNPC
                && !_state.SwitchGlobalNpcPath
                && _state.RouteStepTotal > 0)
            {
                ChangeStep(direction > 0 ? -1 : 1);
                Game1.playSound("smallSelect");
                return;
            }

            if (_activeTab == 1)
            {
                int delta = direction > 0 ? -1 : 1;

                _npcScrollOffset = UiMath.ClampScroll(
                    _npcScrollOffset + delta, _filteredNpcs.Count, NpcVisibleRows);

                // Регионы строк сдвинулись вместе со списком — иначе геймпад выберет соседа.
                RebuildInteractive();
                return;
            }

            // Настройки: колёсико больше не меняет фильтр времени.
            if (MaxMenuScroll > 0)
            {
                _menuScroll = MathHelper.Clamp(
                    _menuScroll + (direction > 0 ? -24 : 24), 0, MaxMenuScroll);
                yPositionOnScreen = 8 - _menuScroll;
            }
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            InitPosition();
            RebuildTab();
        }
    }
}
