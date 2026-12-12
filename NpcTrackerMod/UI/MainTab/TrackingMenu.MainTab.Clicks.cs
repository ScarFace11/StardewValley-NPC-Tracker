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
        // ── Обработка кликов ──────────────────────────────────────────────────────────

        // Поле поиска: крестик очищает, клик по полю забирает ввод.
        private bool ClickMainSearchField(Rectangle search, int x, int y, bool playSound)
        {
            if (!search.Contains(x, y)) return false;

            if (!string.IsNullOrEmpty(_state.MainSearch)
                && MainSearchClearRect(search).Contains(x, y))
            {
                ClearMainSearch();
                ClickSound(playSound);
                return true;
            }

            FocusMainSearch();
            return true;
        }

        private int MainModeSlotAt(MainFrame frame, int x, int y)
        {
            for (int slot = 0; slot < MainModeOrder.Length; slot++)
                if (MainModeRect(frame, slot).Contains(x, y)) return slot;

            return -1;
        }

        private bool ClickMainModeSlot(MainFrame frame, int x, int y, bool playSound)
        {
            int slot = MainModeSlotAt(frame, x, y);
            if (slot < 0) return false;

            SetMainViewMode(MainModeOrder[slot]);
            ClickSound(playSound);
            return true;
        }

        // Кроссбар, группы «По локации», фильтр расхождений и поле локации: общий код вкладки и панели.
        private bool ClickMainViewControl(int x, int y, MainFrame frame, bool playSound)
        {
            if ((MainNowButtonVisible && MainNowButtonRect().Contains(x, y))
                || (MainNowLabelRect() is Rectangle nowLabel && nowLabel.Contains(x, y)))
            {
                SetMainViewTimeNow();
                ClickSound(playSound);
                return true;
            }

            if (frame.ViewMode == MainViewMode.AtTime && MainTimeSliderHitRect().Contains(x, y))
            {
                _mainTimeDragging = true;
                ApplyMainTimeX(x);
                return true;
            }

            if (frame.ViewMode != MainViewMode.Location) return false;

            if (ClickMainLocationFilter(x, y, playSound)) return true;

            if (!MainLocationFieldRect(frame).Contains(x, y)) return false;

            ToggleMainLocationDropdown();
            ClickSound(playSound);
            return true;
        }

        // ПКМ по карточке или строке «Обзора» открывает инспектор тайла, как во вкладке NPC.
        private void ClickMainRight(int x, int y)
        {
            // Открытый список перехватывает клик, как и у левой кнопки.
            if (_mainScopeDropdownOpen || _mainLocationDropdownOpen)
            {
                CloseMainScopeDropdown(rebuild: false);
                CloseMainLocationDropdown(rebuild: false);
                return;
            }

            var frame = BuildMainFrame();
            string npc = null;

            // Карточка над списком показывает того же жителя: она тоже открывает инспектор.
            if (!frame.EmptySelected && MainCardRect(frame) is Rectangle card && card.Contains(x, y))
                npc = frame.Nearest.NpcName;
            else if (MainRowHit(frame, x, y, out var row, out var rect))
            {
                // Сердечко и кнопка шагов остаются за собой: ПКМ по ним не открывает инспектор.
                bool onFav = frame.Scope == MainScope.Selected && MainFavRect(rect).Contains(x, y);
                bool onSteps = MainHasRoute(row.NpcName) && MainStepHitRect(rect).Contains(x, y);
                if (!onFav && !onSteps) npc = row.NpcName;
            }

            if (string.IsNullOrEmpty(npc)) return;

            exitThisMenu();
            _openInspector?.Invoke(npc);
        }

        private void ClickMain(int x, int y, bool playSound)
        {
            var frame = BuildMainFrame();

            // Клик вне панели закрывает её: окно под ней уже не рисуется.
            if (MainTableOpen && !MainTablePanelRect().Contains(x, y))
            {
                ToggleMainTableExpanded();
                return;
            }

            if (MainTableOpen && MainTableCollapseRect().Contains(x, y))
            {
                ToggleMainTableExpanded();
                ClickSound(playSound);
                return;
            }

            if (MainSearchRect(frame) is Rectangle search
                && ClickMainSearchField(search, x, y, playSound)) return;
            if (_mainSearchFocused) _mainSearchFocused = false;

            if (ClickMainLocationDropdown(frame, x, y)) return;
            if (ClickMainScopeDropdown(frame, x, y)) return;

            if (frame.ShowExpand && MainTableButtonRect(frame).Contains(x, y))
            {
                ToggleMainTableExpanded();
                ClickSound(playSound);
                return;
            }

            if (ClickMainModeSlot(frame, x, y, playSound)) return;
            if (ClickMainViewControl(x, y, frame, playSound)) return;

            if (MainSelectionResetRect is Rectangle reset && reset.Contains(x, y))
            {
                ResetNpcSelection();
                ClickSound(playSound);
                return;
            }

            if (MainCardFavRect(frame) is Rectangle cardFav && cardFav.Contains(x, y))
            {
                ToggleMainFavourite(frame.Nearest.NpcName);
                ClickSound(playSound);
                return;
            }

            // Карточка кликается как строка списка: житель из неё становится целью.
            if (!frame.EmptySelected && frame.Scope != MainScope.Selected
                && !string.IsNullOrEmpty(frame.Nearest.NpcName)
                && MainCardRect(frame) is Rectangle card && card.Contains(x, y))
            {
                if (ActivateMainRow(frame, frame.Nearest.NpcName)) ClickSound(playSound);
                return;
            }

            if (MainScopeFieldRect(frame).Contains(x, y))
            {
                ToggleMainScopeDropdown();
                ClickSound(playSound);
                return;
            }

            if (frame.EmptySelected && MainListHFor(frame) > 0
                && MainEmptySelectRect(frame).Contains(x, y))
            {
                SwitchTab(TabNpc);
                ClickSound(playSound);
                return;
            }

            // Полоса прокрутки списка: перетаскивание бегунка, как в списке NPC.
            if (frame.MaxScroll > 0 && MainWorldTrackRect(frame).Contains(x, y))
            {
                _mainWorldDragging = true;
                ApplyMainWorldScrollFromY(y);
                return;
            }

            // Shift+клик по строке назначает цель HUD, не меняя выбор.
            if (IsShiftHeld() && ClickMainTargetRow(frame, x, y))
            {
                ClickSound(playSound);
                return;
            }

            // Клик по строке, включая закреплённую: флажок избранного, кнопка шагов, метка алертов,
            // иначе — цель HUD.
            if (MainRowHit(frame, x, y, out var hit, out var hitRect))
            {
                if (frame.Scope == MainScope.Selected && MainFavRect(hitRect).Contains(x, y))
                {
                    ToggleMainFavourite(hit.NpcName);
                    ClickSound(playSound);
                    return;
                }

                if (MainHasRoute(hit.NpcName) && MainStepHitRect(hitRect).Contains(x, y))
                {
                    // Смену вкладки озвучивает сам SwitchTab.
                    OpenMainSteps(hit.NpcName);
                    return;
                }

                if (frame.ViewMode == MainViewMode.Schedule
                    && MainAlertMarkRect(hitRect, hit) is Rectangle mark
                    && mark.Contains(x, y))
                {
                    ToggleNpcAlerts(hit.NpcName);
                    ClickSound(playSound);
                    return;
                }

                if (ActivateMainRow(frame, hit.NpcName)) ClickSound(playSound);
            }

        }

        private static void ClickSound(bool playSound)
        {
            if (playSound) Game1.playSound("smallSelect");
        }
    }
}
