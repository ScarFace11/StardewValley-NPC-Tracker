using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «NPC»: клики, клавиатура, прокрутка и выбор жителей.</summary>
    public partial class TrackingMenu
    {
        // ── Click handling ──────────────────────────────────────────────────────────

        /// <summary>Правый клик по строке: инспектор тайла с текущей позицией этого NPC.</summary>
        private void ClickNpcRight(int x, int y)
        {
            if (_openInspector == null) return;

            int listW = NpcListWidth;
            int end   = Math.Min(_npcScrollOffset + NpcVisibleRows, _npcTable.FilteredNpcs.Count);

            for (int i = _npcScrollOffset; i < end; i++)
            {
                if (!NpcRowRect(i - _npcScrollOffset, listW).Contains(x, y)) continue;

                string npc = _npcTable.FilteredNpcs[i];
                exitThisMenu();
                _openInspector(npc);
                return;
            }
        }

        private void ClickNpc(int x, int y, bool playSound)
        {
            // Список, открытый фокусом, перехватывает клики первым.
            if (ClickNpcDropdown(x, y)) return;

            // Любой клик мышью снимает клавиатурный фокус.
            _npcKeyboardActive = false;

            // Открытая плашка настроек перехватывает клики; клик мимо закрывает её.
            if (_npcSettingsOpen)
            {
                if (NpcSettingsPanelRect().Contains(x, y))
                {
                    if (_npcAvailableCheck != null
                        && _npcAvailableCheck.ContainsPoint(x, y))
                    {
                        _npcAvailableCheck.Toggle();
                        if (playSound) Game1.playSound("smallSelect");
                    }
                    else if (_npcHideNoRouteCheck != null
                        && _npcHideNoRouteCheck.ContainsPoint(x, y))
                    {
                        _npcHideNoRouteCheck.Toggle();
                        if (playSound) Game1.playSound("smallSelect");
                    }
                    else if (_npcSelectedFirstCheck != null
                        && _npcSelectedFirstCheck.ContainsPoint(x, y))
                    {
                        _npcSelectedFirstCheck.Toggle();
                        if (playSound) Game1.playSound("smallSelect");
                    }
                    else if (_npcOnlyIssuesCheck != null
                        && _npcOnlyIssuesCheck.ContainsPoint(x, y))
                    {
                        _npcOnlyIssuesCheck.Toggle();
                        if (playSound) Game1.playSound("smallSelect");
                    }

                    return;
                }

                _npcSettingsOpen = false;
                RebuildInteractive();
                // Закрывающий клик не должен попадать в строки списка под плашкой.
                return;
            }

            if (NpcSettingsBtnRect().Contains(x, y))
            {
                ToggleNpcSettings();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_npcTable.Search.Length > 0
                && NpcSearchClearRect().Contains(x, y))
            {
                _npcTable.Search = string.Empty;
                _npcScrollOffset = 0;
                RebuildNpcFilter();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (NpcSearchRect().Contains(x, y))
            {
                FocusNpcSearch();
                return;
            }
            _searchFocused = false;

            if (NpcModBtnRect().Contains(x, y))
            {
                ToggleNpcDropdown(NpcDropdownKind.Mod);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (NpcSortBtnRect().Contains(x, y))
            {
                ToggleNpcDropdown(NpcDropdownKind.Sort);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (HasSelection && NpcResetBtnRect().Contains(x, y))
            {
                ResetNpcSelection();
                if (playSound) Game1.playSound("bigDeSelect");
                return;
            }

            // Полоска прокрутки двигает список перетаскиванием, как в инспекторе.
            if (NpcListScrollable && _npcPane.Track(NpcScrollArea).Contains(x, y))
            {
                _npcPane.Dragging = true;
                ApplyNpcScrollFromY(y);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // NPC rows
            int listW = NpcListWidth;
            for (int i = _npcScrollOffset; i < Math.Min(_npcScrollOffset + NpcVisibleRows, _npcTable.FilteredNpcs.Count); i++)
            {
                var row = NpcRowRect(i - _npcScrollOffset, listW);
                if (!NpcRowVisible(row)) continue;
                if (!row.Contains(x, y)) continue;

                _npcKeyboardIndex = i;
                ToggleNpcRow(i);
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
        }

        // ── Клавиатура и прокрутка ──────────────────────────────────────────────────



        private bool NpcRowSelected(int filteredIndex) =>
            filteredIndex >= 0 && filteredIndex < _npcTable.FilteredNpcs.Count
            && HasSelection
            && _state.SelectedNpcNames.Any(name =>
                _registry.SameVillager(name, _npcTable.FilteredNpcs[filteredIndex]));

        private void MoveNpcSelection(int delta)
        {
            if (_npcTable.FilteredNpcs.Count == 0) return;

            // Рамка фокуса принадлежит клавиатуре, а не мыши.
            _npcKeyboardActive = true;

            if (_npcKeyboardIndex < 0) _npcKeyboardIndex = _npcScrollOffset;
            _npcKeyboardIndex = MathHelper.Clamp(_npcKeyboardIndex + delta, 0, _npcTable.FilteredNpcs.Count - 1);

            if (_npcKeyboardIndex < _npcScrollOffset)
                _npcScrollOffset = _npcKeyboardIndex;
            else if (_npcKeyboardIndex >= _npcScrollOffset + NpcVisibleRows)
                _npcScrollOffset = _npcKeyboardIndex - NpcVisibleRows + 1;

            RebuildInteractive();
            Game1.playSound("smallSelect");
        }

        private void ScrollNpc(int delta)
        {
            if (!_npcPane.ScrollBy(delta)) return;

            // Строки переехали: регионы для геймпада нужно пересобрать.
            RebuildInteractive();
        }

        private void ActivateNpcSelection()
        {
            if (_npcKeyboardIndex < 0 || _npcKeyboardIndex >= _npcTable.FilteredNpcs.Count) return;
            ToggleNpcRow(_npcKeyboardIndex);
            Game1.playSound("drumkit6");
        }

        private void ApplyNpcScrollFromY(int y)
        {
            if (!_npcPane.ApplyFromY(y, NpcScrollArea)) return;

            RebuildInteractive();
        }

        // ── Operations ──────────────────────────────────────────────────────────────

        private void FocusNpcSearch() => _searchFocused = true;

        private void ToggleNpcSettings()
        {
            _npcSettingsOpen = !_npcSettingsOpen;
            BuildNpcSettingsChecks();
            _npcPane.Measure(_npcTable.FilteredNpcs.Count, NpcVisibleRows);
            RebuildInteractive();
        }

        private void ToggleAvailableOnly()
        {
            _npcTable.AvailableOnly = !_npcTable.AvailableOnly;
            _npcTable.ModFilter = null;
            _npcScrollOffset = 0;
            RebuildNpcFilter();
            RebuildInteractive();
        }

        private void ToggleNoRouteFilter()
        {
            _npcTable.HideNoRoute = !_npcTable.HideNoRoute;
            _npcScrollOffset = 0;
            RebuildNpcFilter();
            RebuildInteractive();
        }

        /// <summary>Стирает последний символ поиска; удержание клавиши повторяет вызов из update.</summary>
        private void DeleteSearchLastChar()
        {
            if (_npcTable.Search.Length == 0) return;

            _npcTable.Search = _npcTable.Search.Substring(0, _npcTable.Search.Length - 1);
            _npcScrollOffset = 0;
            RebuildNpcFilter();
        }

        private void ResetNpcSelection()
        {
            _state.SelectedNpcNames.Clear();
            _state.NotifySelectedNpcNamesChanged();
            _state.CurrentNpcName = null;
            _state.StepNpcName = null;
            _state.SwitchTargetNPC = false;
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tiles.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
            // Сброс меняет подписи строк и порядок «сначала выбранные»: список и фокус пересобираются.
            RebuildNpcFilter();
        }

        private void ToggleNpcRow(int index)
        {
            if (index < 0 || index >= _npcTable.FilteredNpcs.Count) return;

            string name = _npcTable.FilteredNpcs[index];
            var selected = _state.SelectedNpcNames
                .Where(selectedName => _registry.SameVillager(selectedName, name)).ToList();
            if (_state.SwitchTargetNPC && selected.Count > 0)
            {
                foreach (string alias in selected)
                    _state.SelectedNpcNames.Remove(alias);
                if (_state.SelectedNpcNames.Count == 0)
                    _state.SwitchTargetNPC = false;
            }
            else
            {
                _state.SwitchTargetNPC = true;
                _state.SelectedNpcNames.Add(name);
                _state.CurrentNpcName = name;
                // Шаги идут за последним выбранным NPC; другой можно выбрать в списке на «Маршрутах».
                _state.StepNpcName = name;
                _state.NpcSelected = index;
            }

            _state.NotifySelectedNpcNamesChanged();
            _state.CurrentNpcName = NpcSelection.ResolveCurrentAfterRemoval(
                _state.SelectedNpcNames, _state.CurrentNpcName);
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;

            _tiles.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
            // Подсказка строки меняется с «отслеживать» на «снять выбор».
            RebuildInteractive();
        }
    }
}
