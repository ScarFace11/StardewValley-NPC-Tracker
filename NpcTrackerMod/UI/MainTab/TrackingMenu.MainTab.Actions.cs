using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {
        // ── Действия ──────────────────────────────────────────────────────────────────

        /// <summary>Клик по строке вне «избранных»: только избранное, цель HUD не меняется.</summary>
        private void ToggleMainFavourite(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            if (MainIsSelected(npc)) RemoveMainFavourite(npc);
            else AddMainFavourite(npc);
        }

        private void AddMainFavourite(string npc)
        {
            // Вариант с тем же отображаемым именем уже выбран — второй записи не нужно.
            if (_state.SelectedNpcNames.Any(name => _registry.SameVillager(name, npc))) return;
            if (!_state.SelectedNpcNames.Add(npc)) return;

            _state.NotifySelectedNpcNamesChanged();
            _state.SwitchTargetNPC = true;
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
            RebuildInteractive();
        }

        private void RemoveMainFavourite(string npc)
        {
            var aliases = _state.SelectedNpcNames
                .Where(name => _registry.SameVillager(name, npc)).ToList();
            if (aliases.Count == 0) return;
            foreach (string alias in aliases)
                _state.SelectedNpcNames.Remove(alias);

            _state.NotifySelectedNpcNamesChanged();
            if (_state.SelectedNpcNames.Count == 0)
            {
                _state.SwitchTargetNPC = false;
                // Шагам больше не за кем идти: режим оставался включённым при пустом выборе.
                if (_state.RouteStepMode) SetRouteStepMode(false);
            }

            // Шаги снятого жителя не должны остаться висеть на нём.
            if (string.Equals(_state.StepNpcName, npc, StringComparison.Ordinal))
                _state.StepNpcName = null;

            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
            RebuildInteractive();
        }

        /// <summary>Тот же переход в пошаговый режим, что у флажка на «Маршрутах».</summary>
        private void SetRouteStepMode(bool on)
        {
            if (_state.RouteStepMode == on) return;

            if (on && _state.SwitchGlobalNpcPath)
                _state.SwitchGlobalNpcPath = false;
            if (!on) CloseStepNpcDropdown();

            _state.RouteStepMode        = on;
            _state.RouteStepIndex       = 0;
            _state.RouteStepSnapToTime  = on;
            _state.RouteStepScheduleKey = null;
            _state.SelectedVariantKey   = null;
            _state.SwitchBuildVariant   = false;
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        // Цель HUD ставится явно: Shift+клик, правый клик или строка в самих «избранных».
        private void SelectMainTarget(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            // Второе имя того же жителя не должно стать отдельной целью.
            string existing = _state.SelectedNpcNames.FirstOrDefault(
                name => _registry.SameVillager(name, npc));
            if (existing != null)
                npc = existing;
            else if (_state.SelectedNpcNames.Add(npc))
                _state.NotifySelectedNpcNamesChanged();
            _state.CurrentNpcName = npc;
            _state.SwitchTargetNPC = true;
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
            RebuildInteractive();
        }

        // «Шаги» из строки: тот же пошаговый режим, что открывает кнопка инспектора.
        private void OpenMainSteps(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            if (!_state.SelectedNpcNames.Contains(npc)) SelectMainTarget(npc);

            bool stepModeOn = _state.RouteStepMode;
            _state.StepNpcName = npc;
            _state.SwitchGlobalNpcPath = false;
            SetRouteStepMode(true);
            if (stepModeOn)
            {
                // Режим уже был включён: сбрасываем шаг на текущий для нового NPC.
                _state.RouteStepIndex = 0;
                _state.RouteStepSnapToTime = true;
                _state.RouteStepScheduleKey = null;
                _tiles.Clear();
                _state.SwitchGetNpcPath = true;
            }

            // Шаги для этого NPC могли не строиться, пока он не был выбран.
            _requestNpcRoutes?.Invoke();

            _tiles.Clear();
            _state.CurrentNpcList.Clear();

            _config.LastActiveTab = TabRoutes;
            _saveConfig();
            SwitchTab(TabRoutes);
        }

        // Клик по метке «оповещения выкл.»: переключает HUD-алерты ухода для этого NPC.
        private void ToggleNpcAlerts(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            _config.DepartureAlertMutedNpcs ??= new List<string>();
            if (!_config.DepartureAlertMutedNpcs.Remove(npc))
                _config.DepartureAlertMutedNpcs.Add(npc);

            _saveConfig();
            RebuildInteractive();
        }

        /// <summary>Цель HUD из быстрых действий, без снятия выбора.</summary>
        private void SetMainTarget(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;
            if (string.Equals(npc, _state.CurrentNpcName, StringComparison.Ordinal)) return;

            _state.CurrentNpcName = npc;
            _state.SwitchTargetNPC = _state.SelectedNpcNames.Count > 0;
            _tiles.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
            RebuildInteractive();
        }

        // ── Геймпад и клавиатура ──────────────────────────────────────────────────────

        private void AddMainInteractive()
        {
            var frame = BuildMainFrame();

            if (MainTableOpen)
                _interactive.Add((MainTableCollapseRect(), ToggleMainTableExpanded,
                    T("main.table.collapse.tip")));

            AddMainModesInteractive(frame);
            AddMainViewControlInteractive(frame);

            if (frame.ViewMode != MainViewMode.Location)
            {
                if (MainSearchRect(frame) is Rectangle search)
                {
                    _interactive.Add((search, FocusMainSearch, T("main.search.tip")));
                    if (!string.IsNullOrEmpty(_state.MainSearch))
                        _interactive.Add((MainSearchClearRect(search),
                            ClearMainSearch, T("main.search.clear.tip")));
                }
                _interactive.Add((MainScopeFieldRect(frame), ToggleMainScopeDropdown,
                    T("main.scope.tip")));
                AddMainScopeDropdownInteractive(frame);
            }

            AddMainRowsInteractive(frame);
        }

        private void AddMainModesInteractive(MainFrame frame)
        {
            for (int slot = 0; slot < MainModeOrder.Length; slot++)
            {
                var mode = MainModeOrder[slot];
                _interactive.Add((MainModeRect(frame, slot), () => SetMainViewMode(mode),
                    T(MainModeTipKey(mode))));
            }
        }

        // Кроссбар и выбор локации попадают в фокус одинаково на вкладке и в панели.
        private void AddMainViewControlInteractive(MainFrame frame)
        {
            if (frame.ViewMode == MainViewMode.AtTime)
            {
                if (MainNowButtonVisible)
                    _interactive.Add((MainNowButtonRect(), SetMainViewTimeNow,
                        T("main.time.now.tip")));
                if (MainNowLabelRect() is Rectangle nowLabel)
                    _interactive.Add((nowLabel, SetMainViewTimeNow, T("main.time.now.tip")));
                _interactive.Add((MainTimeSliderHitRect(),
                    () => ShiftMainTime(1), T("main.time.tip")));
            }

            if (frame.ViewMode != MainViewMode.Location) return;

            _interactive.Add((MainLocationModeRect(frame), ToggleMainLocationToday,
                T("main.location.mode.tip")));
            if (MainLocationToday && MainLocationHorizonsFit)
            {
                for (int slot = 0; slot < MainLocationHorizonOrder.Length; slot++)
                {
                    var horizon = MainLocationHorizonOrder[slot];
                    _interactive.Add((MainLocationHorizonRect(frame, slot),
                        () => SetMainLocationHorizon(horizon), T("main.location.horizon.tip")));
                }
            }
            _interactive.Add((MainLocationFieldRect(frame), ToggleMainLocationDropdown,
                T("main.location.tip")));
            AddMainLocationDropdownInteractive(frame);
        }

        private void AddMainRowsInteractive(MainFrame frame)
        {
            if (frame.ShowExpand)
                _interactive.Add((MainTableButtonRect(frame), ToggleMainTableExpanded,
                    T("main.table.expand.tip")));

            // Карточка кликается как строка списка: житель из неё становится целью.
            if (frame.Scope != MainScope.Selected && !frame.EmptySelected
                && !string.IsNullOrEmpty(frame.Nearest.NpcName)
                && MainCardRect(frame) is Rectangle cardRect)
            {
                string cardNpc = frame.Nearest.NpcName;
                _interactive.Add((cardRect, () => ActivateMainRow(frame, cardNpc),
                    MainRowTipKey(frame, cardNpc)));
            }

            if (frame.EmptySelected && MainListHFor(frame) > 0)
            {
                _interactive.Add((MainEmptySelectRect(frame), () => SwitchTab(TabNpc),
                    T("main.emptySelect.tip")));
            }
            else
            {
                if (frame.RowCapacity > 0)
                {
                    int from = _mainWorldScroll;
                    for (int i = from; i < frame.Rows.Count && i - from < frame.Shown; i++)
                        AddMainWorldHit(frame, i, i - from);
                }
            }

            // Дорожка листает список с геймпада и клавиатуры: половины вверх и вниз.
            if (frame.MaxScroll > 0)
            {
                var track = MainWorldTrackRect(frame);
                int half = Math.Max(24, track.Height / 2);
                _interactive.Add((new Rectangle(track.X - 4, track.Y, track.Width + 8, half),
                    () => ScrollMainWorld(-1), T("main.scroll.up")));
                _interactive.Add((new Rectangle(track.X - 4, track.Y + half,
                    track.Width + 8, track.Height - half),
                    () => ScrollMainWorld(1), T("main.scroll.down")));
            }
        }

        private void AddMainScopeDropdownInteractive(MainFrame frame)
        {
            if (!_mainScopeDropdownOpen) return;

            var list = MainScopeDropdownRect(frame);
            for (int row = 0; row < MainScopeDropdownRows(frame); row++)
            {
                int index = _mainScopeDropdownScroll + row;
                if (index >= _mainScopeDropdownValues.Count) break;

                int idx = index;
                _interactive.Add((DropdownLayout.RowRect(list, row),
                    () => ApplyMainScope(idx),
                    MainScopeLabelFor(_mainScopeDropdownValues[index])));
            }
        }

        // Клик по строке меняет избранное; в самих «избранных» строка не выбирается.
        private bool ActivateMainRow(MainFrame frame, string npc)
        {
            if (frame.Scope == MainScope.Selected) return false;
            ToggleMainFavourite(npc);
            return true;
        }

        // Подсказка строки: вне избранного — добавить или снять, в избранном её нет.
        private string MainRowTipKey(MainFrame frame, string npc) =>
            frame.Scope == MainScope.Selected ? null : MainFavTip(npc);

        // Строка под курсором: закреплённая первая или одна из прокручиваемых.
        private bool MainRowHit(MainFrame frame, int x, int y, out MainPresenceRow row,
            out Rectangle rect)
        {
            if (frame.RowCapacity > 0)
            {
                for (int i = _mainWorldScroll; i < frame.Rows.Count
                    && i - _mainWorldScroll < frame.Shown; i++)
                {
                    rect = MainWorldRowRect(frame, i - _mainWorldScroll);
                    if (!rect.Contains(x, y)) continue;
                    row = frame.Rows[i];
                    return true;
                }
            }

            row = default;
            rect = default;
            return false;
        }

        // Shift+клик по строке вне «избранных»: цель HUD без смены выбора.
        private bool ClickMainTargetRow(MainFrame frame, int x, int y)
        {
            if (frame.Scope == MainScope.Selected) return false;
            if (!MainRowHit(frame, x, y, out var row, out _)) return false;

            if (MainIsSelected(row.NpcName)) SetMainTarget(row.NpcName);
            else SelectMainTarget(row.NpcName);
            return true;
        }

        private void AddMainWorldHit(MainFrame frame, int index, int shown)
        {
            string npc = frame.Rows[index].NpcName;
            var rowRect = MainWorldRowRect(frame, shown);
            _interactive.Add((rowRect, () => ActivateMainRow(frame, npc),
                MainRowTipKey(frame, npc)));
            if (frame.Scope == MainScope.Selected)
                _interactive.Add((MainFavRect(rowRect), () => ToggleMainFavourite(npc),
                    MainFavTip(npc)));
        }

        /// <summary>Стрелки и геймпад водят цель по списку, начиная с закреплённой строки.</summary>
        private void MoveMainTarget(int delta)
        {
            var frame = BuildMainFrame();
            if (delta == 0) return;

            // Строка карточки (закреплённая в «На время») идёт первой в обходе: в frame.Rows её нет.
            var (nav, cardOffset) = MainTabLayout.NavRows(frame.Rows, frame.Nearest);
            if (nav.Count == 0) return;

            int index = nav.FindIndex(row => string.Equals(row.NpcName,
                _state.CurrentNpcName, StringComparison.Ordinal));
            // Цели нет в списке — Down открывает первую строку, а не вторую.
            if (index < 0) index = delta < 0 ? 0 : -1;
            int next = Math.Max(0, Math.Min(nav.Count - 1, index + delta));
            if (next == index) return;

            SetMainTarget(nav[next].NpcName);
            // Прокрутка живёт на frame.Rows: у строки карточки номер -1, она и так видна.
            int scrollIndex = next - cardOffset;
            if (scrollIndex < 0) _mainWorldScroll = 0;
            else ScrollMainWorldTo(frame, scrollIndex);
            Game1.playSound("smallSelect");
        }

        // Цель всегда видна: список подводится к её строке.
        private void ScrollMainWorldTo(MainFrame frame, int index)
        {
            if (index < _mainWorldScroll) _mainWorldScroll = index;
            else if (index >= _mainWorldScroll + frame.Shown)
                _mainWorldScroll = index - frame.Shown + 1;

            _mainWorldScroll = UiMath.ClampScroll(_mainWorldScroll,
                frame.Rows.Count, frame.Shown);
        }
    }
}
