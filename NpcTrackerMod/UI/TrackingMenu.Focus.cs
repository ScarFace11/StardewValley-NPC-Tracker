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
    public partial class TrackingMenu
    {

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
#if DEBUG
                    if (_npcSettingsOpen && _npcOnlyIssuesCheck != null)
                        _interactive.Add((NpcOnlyIssuesCheckRect(), () => _npcOnlyIssuesCheck.Toggle(),
                            T("npc.filter.onlyIssues.tip")));
#endif
                    _interactive.Add((NpcSearchRect(), FocusNpcSearch, T("npc.search.tip")));
                    _interactive.Add((NpcModBtnRect(), () => ToggleNpcDropdown(NpcDropdownKind.Mod), null));
                    _interactive.Add((NpcSortBtnRect(), () => ToggleNpcDropdown(NpcDropdownKind.Sort),
                        T("npc.sort.tip", new { mode = NpcSortLabel })));
                    if (HasSelection)
                        _interactive.Add((NpcResetBtnRect(), ResetNpcSelection,
                            NpcSelectionButtonTip));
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
                    if (_compassCheck != null)
                        _interactive.Add((_compassCheck.Bounds, () => _compassCheck.Toggle(),
                            T("settings.compass.tip")));
                    if (_compassSelectedCheck != null)
                        _interactive.Add((_compassSelectedCheck.Bounds,
                            () => _compassSelectedCheck.Toggle(),
                            T("settings.compass.selectedOnly.tip")));

                    // «Карта и клетки» — обычная секция: строки видны всегда и все в фокусе.
                    if (_layerCheck != null)
                        _interactive.Add((_layerCheck.Bounds, () => _layerCheck.Toggle(),
                            T("settings.routeLayer.tip")));
                    if (_worldRoutesCheck != null)
                        _interactive.Add((_worldRoutesCheck.Bounds, () => _worldRoutesCheck.Toggle(),
                            T("settings.worldRoutes.tip")));
                    if (_festivalRoutesCheck != null)
                        _interactive.Add((_festivalRoutesCheck.Bounds,
                            () => _festivalRoutesCheck.Toggle(),
                            T("settings.festivalRoutes.tip")));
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

                    _interactive.Add((ResetSettingsBtnRect(), ResetSettings,
                        T("settings.reset.tip")));
                    break;

#if DEBUG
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
#endif
            }

            // Обход идёт сверху вниз и слева направо, как элементы стоят на экране.
            _interactive.Sort((a, b) => a.Rect.Y != b.Rect.Y
                ? a.Rect.Y.CompareTo(b.Rect.Y)
                : a.Rect.X.CompareTo(b.Rect.X));

            _snapIndex = UiMath.FocusIndex(focused, _interactive.Count);
        }

        private static MenuKey ToMenuKey(Keys key) => key switch
        {
            Keys.W => MenuKey.W,
            Keys.A => MenuKey.A,
            Keys.S => MenuKey.S,
            Keys.D => MenuKey.D,
            Keys.Up => MenuKey.Up,
            Keys.Down => MenuKey.Down,
            Keys.Enter => MenuKey.Enter,
            Keys.Space => MenuKey.Space,
            Keys.Escape => MenuKey.Escape,
            Keys.Tab => MenuKey.Tab,
            _ => MenuKey.None
        };

        /// <summary>Фокус клавиатуры по _interactive: WASD и ↑/↓ ходят, Enter/Space активируют.</summary>
        private bool HandleFocusKey(Keys key)
        {
            if (_interactive.Count == 0) return false;

            bool infoScroll = false;
#if DEBUG
            // Info — только текст: ↑/↓ сразу листают страницу, не требуя наводить фокус.
            infoScroll = _activeTab == TabInfo && MaxInfoScroll > 0;
#endif
            var decision = MenuInput.Focus(ToMenuKey(key), _focusActive,
                arrowsMoveFocus: _activeTab != TabNpc, infoScroll: infoScroll);

            switch (decision.Action)
            {
                case MenuFocusAction.ShowFocus:
                    // Первое нажатие показывает фокус на текущем элементе, а не уводит его.
                    _focusActive = true;
                    EnsureFocusVisible();
                    return true;
                case MenuFocusAction.MoveLinear:
                    MoveSnap(decision.Delta);
                    return true;
                case MenuFocusAction.MoveSpatial:
                    MoveFocusSpatial(decision.Dx, decision.Dy);
                    return true;
                case MenuFocusAction.Activate:
                    EnsureFocusVisible();
                    ActivateSnapped();
                    return true;
                case MenuFocusAction.ScrollInfo:
#if DEBUG
                    ScrollInfo(decision.Delta < 0 ? -ScrollPane.Step : ScrollPane.Step);
#endif
                    return true;
                default:
                    return false;
            }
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
#if DEBUG
            EnsureInfoSnapVisible();
#endif
            EnsureFocusVisible();
            Game1.playSound("smallSelect");
        }

        private void MoveFocusSpatial(int dx, int dy)
        {
            if (_interactive.Count == 0) return;

            var rects = new List<UiRect>(_interactive.Count);
            foreach (var item in _interactive)
                rects.Add(new UiRect(item.Rect.X, item.Rect.Y, item.Rect.Width, item.Rect.Height));

            int next = UiMath.SpatialFocusIndex(rects, _snapIndex, dx, dy);
            if (next == _snapIndex) return;

            _snapIndex = next;
            EnsureSettingsSnapVisible();
#if DEBUG
            EnsureInfoSnapVisible();
#endif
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
#if DEBUG
            if (_activeTab == TabInfo) UpdateInfoContent();
#endif
            if (_activeTab == TabSettings) UpdateSettingsContent();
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
                        if (_activeTab == TabMain && MainTableOpen)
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
    }
}
