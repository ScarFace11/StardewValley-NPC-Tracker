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
        // ── Режим списка ──────────────────────────────────────────────────────────────

        private MainScope MainScopeNow => _state.MainListScope;

        private int MainViewTime => _state.MainViewTime > 0
            ? _state.MainViewTime
            : MainTimeFromIndex(MainTimeIndexFor(Game1.timeOfDay));

        private static int MainTimeIndexFor(int time) =>
            Math.Clamp((ScheduleTime.ToMinutes(time) - MAIN_TIME_START_MINUTES)
                / MAIN_TIME_STEP_MINUTES, 0, MAIN_TIME_STEPS);

        private static int MainTimeFromIndex(int index) =>
            ScheduleTime.FromMinutesOfDay(MAIN_TIME_START_MINUTES
                + Math.Clamp(index, 0, MAIN_TIME_STEPS) * MAIN_TIME_STEP_MINUTES);

        private void SetMainViewMode(MainViewMode mode)
        {
            if (MainMode == mode) return;

            MainMode = mode;
            _mainWorldScroll = 0;
            CloseMainScopeDropdown(false);
            CloseMainLocationDropdown(false);
            RebuildInteractive();
        }

        private void SetMainViewTime(int index)
        {
            _state.MainViewTime = MainTimeFromIndex(index);
            bool modeChanged = MainMode != MainViewMode.AtTime;
            MainMode = MainViewMode.AtTime;
            _mainWorldScroll = 0;
            if (modeChanged)
            {
                CloseMainScopeDropdown(false);
                CloseMainLocationDropdown(false);
                RebuildInteractive();
            }
        }

        private string MainScopeLabelFor(MainScope scope) => scope switch
        {
            MainScope.All => T("main.scope.all"),
            MainScope.Selected => T("main.scope.selected"),
            _ => T("main.scope.here"),
        };

        private string MainModeLabel(MainViewMode mode) => mode switch
        {
            MainViewMode.AtTime => T("main.mode.time"),
            MainViewMode.Location => T("main.mode.location"),
            _ => T("main.mode.schedule"),
        };

        private string MainModeTipKey(MainViewMode mode) => mode switch
        {
            MainViewMode.AtTime => "main.mode.time.tip",
            MainViewMode.Location => "main.mode.location.tip",
            _ => "main.mode.schedule.tip",
        };

        // Все три режима доступны всегда: «избранные» показывают пустое состояние, пока никто не выбран.
        private static List<MainScope> MainScopeChoices() =>
            new List<MainScope> { MainScope.Here, MainScope.All, MainScope.Selected };

        // Поле над списком: одно и то же место для фильтра и для выбора локации.
        private int MainListHeaderRight => MainRight;

        private Rectangle MainListFieldRect(int width, MainFrame frame) =>
            new Rectangle(MainListFieldRight(frame) - width,
                frame.ListHeaderTop + (MainListHeaderH - MainScopeFieldH) / 2,
                width, MainScopeFieldH);

        private Rectangle MainScopeFieldRect(MainFrame frame) =>
            MainListFieldRect(MainScopeFieldW, frame);

        private int MainTimeLabelW => Math.Max(44, MainLabelW("00:00") + 8);

        // Каждая кнопка режима получает ширину своей подписи: равные трети резали «Расписание».
        private int MainModeWidthFor(MainViewMode mode) =>
            Math.Max(64, MainLabelW(MainModeLabel(mode)) + 26);

        private int[] MainModeWidths(int available)
        {
            var widths = new int[MainModeOrder.Length];
            int total = (widths.Length - 1) * MainGap;
            for (int i = 0; i < widths.Length; i++)
            {
                widths[i] = MainModeWidthFor(MainModeOrder[i]);
                total += widths[i];
            }

            if (total <= available) return widths;

            // Узкое окно: ширины сжимаются по подписи, но кнопка остаётся нажимаемой.
            int room = Math.Max(widths.Length, available - (widths.Length - 1) * MainGap);
            int sum = 0;
            foreach (int width in widths) sum += width;
            for (int i = 0; i < widths.Length; i++)
                widths[i] = Math.Max(1, widths[i] * room / Math.Max(1, sum));

            return widths;
        }

        // Кнопки разной ширины стоят от левого края во всю строку.
        private Rectangle MainModeRect(MainFrame frame, int slot)
        {
            var widths = MainModeWidths(MainWidth);
            int left = MainLeft;
            for (int i = 0; i < slot; i++) left += widths[i] + MainGap;

            return new Rectangle(left, MainModeTop, widths[slot], MainModeH);
        }

        // Кроссбар — нижняя строка кадра: вкладки или развёрнутой панели.
        private Rectangle MainTimeBarRect() =>
            new Rectangle(MainLeft, MainTimeBarTop, MainWidth, MainTimeBarH);

        // Текущее время есть и кнопкой в полосе, и кликабельным ярлыком в шапке.
        private int MainNowButtonW => MainLabelW(T("main.time.now.button")) + 20;

        private bool MainNowButtonVisible =>
            MainWidth - MainTimeLabelW - MainGap - MainNowButtonW - MainGap >= 120;

        private Rectangle MainNowButtonRect()
        {
            var bar = MainTimeBarRect();
            return new Rectangle(bar.X, bar.Y + (bar.Height - MainScopeFieldH) / 2,
                MainNowButtonW, MainScopeFieldH);
        }

        private int MainNowLabelW => MainLabelW(T("main.time.now",
            new { time = DisplayText.Time(Game1.timeOfDay) })) + 2;

        // В развёрнутой таблице ярлык сидит в строке названия, перед кнопкой возврата.
        private Rectangle? MainNowLabelRect()
        {
            if (!MainTableOpen || MainMode != MainViewMode.AtTime) return null;

            var button = MainTableCollapseRect();
            int x = button.X - MainGap * 2 - MainNowLabelW;
            // Узкая панель оставляет место названию: ярлык не рисуется, время двигают ползунком.
            if (x - MainGap - MainLeft < 90) return null;

            return new Rectangle(x, MainPlaceTitleTop + (MainTitleH - MainLineH) / 2,
                MainNowLabelW, MainLineH);
        }

        private Rectangle MainTimeSliderTrackRect()
        {
            var bar = MainTimeBarRect();
            int left = MainNowButtonVisible ? MainNowButtonW + MainGap : 0;
            int width = Math.Max(1, bar.Width - left - MainTimeLabelW - MainGap);
            return new Rectangle(bar.X + left, bar.Y + (bar.Height - UiTheme.SliderTrackH) / 2,
                width, UiTheme.SliderTrackH);
        }

        private Rectangle MainTimeSliderHitRect()
        {
            var track = MainTimeSliderTrackRect();
            return new Rectangle(track.X - 4, track.Y - 6, track.Width + 8,
                track.Height + 12);
        }

        // Бегунок ходит центром по жёлобу: крайние шаги не прячутся под его половиной.
        private int MainTimeThumbX()
        {
            var track = MainTimeSliderTrackRect();
            return UiMath.SliderThumbCenterX(track.X, track.Width, UiTheme.SliderKnobW,
                MainTimeIndexFor(MainViewTime), MAIN_TIME_STEPS);
        }

        private void ApplyMainTimeX(int mouseX)
        {
            var track = MainTimeSliderTrackRect();
            SetMainViewTime(UiMath.SliderIndexAt(mouseX, track.X, track.Width,
                UiTheme.SliderKnobW, MAIN_TIME_STEPS));
        }

        private void ShiftMainTime(int delta)
        {
            SetMainViewTime(Math.Clamp(MainTimeIndexFor(MainViewTime) + delta, 0, MAIN_TIME_STEPS));
        }

        // Возврат к текущему часу с ярлыка «сейчас» в шапке.
        private void SetMainViewTimeNow() =>
            SetMainViewTime(MainTimeIndexFor(Game1.timeOfDay));

        private Rectangle MainScopeDropdownRect(MainFrame frame) =>
            DropdownLayout.ListRect(MainScopeFieldRect(frame), _mainScopeDropdownValues.Count, Frame);

        private int MainScopeDropdownRows(MainFrame frame) =>
            DropdownLayout.VisibleRows(MainScopeDropdownRect(frame));

        private int MainScopeDropdownMaxScroll(MainFrame frame) =>
            UiMath.ScrollMax(_mainScopeDropdownValues.Count, MainScopeDropdownRows(frame));

        private void ToggleMainScopeDropdown()
        {
            if (_mainScopeDropdownOpen)
            {
                CloseMainScopeDropdown();
                return;
            }

            CloseMainLocationDropdown(false);
            _mainScopeDropdownValues.Clear();
            _mainScopeDropdownValues.AddRange(MainScopeChoices());
            _mainScopeDropdownIndex = Math.Max(0,
                _mainScopeDropdownValues.IndexOf(MainScopeNow));
            _mainScopeDropdownScroll = 0;
            _mainScopeDropdownOpen = true;
            RebuildInteractive();
        }

        private void CloseMainScopeDropdown(bool rebuild = true)
        {
            if (!_mainScopeDropdownOpen) return;

            _mainScopeDropdownOpen = false;
            _mainScopeDropdownValues.Clear();
            _mainScopeDropdownScroll = 0;
            if (rebuild) RebuildInteractive();
        }

        private void MoveMainScopeDropdown(MainFrame frame, int delta)
        {
            if (!_mainScopeDropdownOpen || _mainScopeDropdownValues.Count == 0) return;

            _mainScopeDropdownIndex = UiMath.WrapIndex(_mainScopeDropdownIndex, delta,
                _mainScopeDropdownValues.Count);
            EnsureMainScopeDropdownVisible(frame);
            Game1.playSound("smallSelect");
        }

        private void EnsureMainScopeDropdownVisible(MainFrame frame)
        {
            int rows = MainScopeDropdownRows(frame);
            if (_mainScopeDropdownIndex < _mainScopeDropdownScroll)
                _mainScopeDropdownScroll = _mainScopeDropdownIndex;
            else if (_mainScopeDropdownIndex >= _mainScopeDropdownScroll + rows)
                _mainScopeDropdownScroll = _mainScopeDropdownIndex - rows + 1;

            _mainScopeDropdownScroll = UiMath.ClampScroll(_mainScopeDropdownScroll,
                _mainScopeDropdownValues.Count, rows);
        }

        private void ApplyMainScope(int index)
        {
            if (!_mainScopeDropdownOpen || index < 0
                || index >= _mainScopeDropdownValues.Count) return;

            _state.MainListScope = _mainScopeDropdownValues[index];
            _mainWorldScroll = 0;
            CloseMainScopeDropdown();
        }

        private bool ClickMainScopeDropdown(MainFrame frame, int x, int y)
        {
            if (!_mainScopeDropdownOpen) return false;

            var list = MainScopeDropdownRect(frame);
            if (list.Contains(x, y))
            {
                int row = (y - list.Y - 4) / DropdownLayout.RowH;
                int index = _mainScopeDropdownScroll + row;
                if (row >= 0 && row < MainScopeDropdownRows(frame)
                    && index < _mainScopeDropdownValues.Count)
                    ApplyMainScope(index);
                return true;
            }

            CloseMainScopeDropdown();
            return true;
        }

        private bool HandleMainScopeDropdownKey(MainFrame frame, Keys key)
        {
            if (!_mainScopeDropdownOpen) return false;

            switch (key)
            {
                case Keys.Up:   MoveMainScopeDropdown(frame, -1); return true;
                case Keys.Down: MoveMainScopeDropdown(frame, +1); return true;
                case Keys.Enter:
                case Keys.Space: ApplyMainScope(_mainScopeDropdownIndex); return true;
                case Keys.Escape: CloseMainScopeDropdown(); return true;
                case Keys.Tab: CloseMainScopeDropdown(); return false;
                default: return false;
            }
        }
    }
}
