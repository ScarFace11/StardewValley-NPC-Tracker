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
    /// <summary>Главное меню: клики, клавиши, колесо, геймпад и размер окна.</summary>
    public partial class TrackingMenu
    {
        // ── Обработка ввода ───────────────────────────────────────────────────────────

        /// <summary>Правый клик: «Обзор» и вкладка NPC открывают инспектор тайла.</summary>
        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
            if (_activeTab == TabMain)
            {
                ClickMainRight(x, y);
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
                if (_activeTab == TabMain && MainTableOpen)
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
#if DEBUG
                    case TabInfo:     ClickInfo(x, y);                break;
#endif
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
#if DEBUG
            if (_activeTab == TabInfo && _infoPane.Dragging)
                _infoPane.ApplyFromY(y, Frame);
#endif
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
#if DEBUG
            _infoPane.Dragging = false;
#endif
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

            // Tab больше не навигация: не даём клавише уйти в старые пути или базу.
            if (key == Microsoft.Xna.Framework.Input.Keys.Tab) return;

            if (_activeTab == TabMain && MainTableOpen && !_mainLocationDropdownOpen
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

            // Цифры 1–4 (1–5 в Debug-сборке) переключают вкладки; модальные выборы их не перехватывают.
            if (_pickingColor == null)
            {
                int hotkeyTab = HotkeyTabSlot(key);
                if (hotkeyTab >= 0 && hotkeyTab < TabOrder.Length)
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

            // WASD и ↑/↓ водят клавиатурный фокус; на вкладке NPC ↑/↓ остаются за списком.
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

#if DEBUG
            // Инфо: колёсико листает содержимое, если оно не помещается.
            if (_activeTab == TabInfo && MaxInfoScroll > 0)
            {
                ScrollInfo(ScrollPane.WheelDelta(direction));
                return;
            }
#endif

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
