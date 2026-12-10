using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Настройки»: клики, выбор цвета, переназначение клавиш и сброс.</summary>
    public partial class TrackingMenu
    {
        // ── Обработка кликов ──────────────────────────────────────────────────────────

        private void ClickSettings(int x, int y, bool playSound)
        {
            // Открытая палитра перехватывает клики: внутри — выбор цвета, мимо — закрыть.
            if (_pickingColor != null)
            {
                for (int i = 0; i < PaletteHex.Length; i++)
                {
                    if (!PaletteCellRect(i).Contains(x, y)) continue;
                    ApplyPaletteColor(PaletteHex[i]);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }

                _pickingColor = null;
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // Полоса прокрутки контента — до проверки попадания в поток.
            if (SettingsScrollable && SettingsScrollTrackRect().Contains(x, y))
            {
                _settingsPane.Dragging = true;
                ApplySettingsScrollFromY(y);
                return;
            }

            // Клики за пределами видимой области не должны попадать в уехавшие controls.
            if (y < SettingsContentTop || y >= SettingsContentBottom)
                return;

            // Горячие клавиши
            var keyLabels = SettingsKeybindLabels();
            for (int i = 0; i < keyLabels.Length; i++)
            {
                var labelBounds = _settingsLayout?.KeybindLabel[i] ?? Rectangle.Empty;
                if (labelBounds.Contains(x, y)
                    && UiText.Fit(Game1.smallFont, keyLabels[i], labelBounds.Width,
                        UiTextFit.TruncationTolerance) != keyLabels[i])
                {
                    StartRebind(SettingsKeybindTargets()[i]);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
            }
            if (MenuKeyBtnRect().Contains(x, y))      { StartRebind("menu");   if (playSound) Game1.playSound("smallSelect"); return; }
#if DEV_BUILD
            if (DebugKeyBtnRect().Contains(x, y))     { StartRebind("debug");  if (playSound) Game1.playSound("smallSelect"); return; }
#endif
            if (SelectNpcKeyBtnRect().Contains(x, y)) { StartRebind("select"); if (playSound) Game1.playSound("smallSelect"); return; }

            int routeColorY = _settingsLayout?.RouteColorY ?? -1;
            int posColorY = _settingsLayout?.PosColorY ?? -1;

            // Цвет маршрута
            if (RouteColorYVisible(routeColorY))
            {
                if (ColorPrevBtn(routeColorY).Contains(x, y)) { CycleRouteColor(-1); if (playSound) Game1.playSound("smallSelect"); return; }
                if (ColorNextBtn(routeColorY).Contains(x, y)) { CycleRouteColor(+1); if (playSound) Game1.playSound("smallSelect"); return; }
                if (ColorSwatchRect(routeColorY).Contains(x, y))
                {
                    _pickingColor = "route";
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
            }

            // Цвет позиции
            if (RouteColorYVisible(posColorY))
            {
                if (ColorPrevBtn(posColorY).Contains(x, y)) { CyclePosColor(-1); if (playSound) Game1.playSound("smallSelect"); return; }
                if (ColorNextBtn(posColorY).Contains(x, y)) { CyclePosColor(+1); if (playSound) Game1.playSound("smallSelect"); return; }
                if (ColorSwatchRect(posColorY).Contains(x, y))
                {
                    _pickingColor = "position";
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
            }

            // Игровые лица или обычные портреты
            if (_gameFaceCheck != null && _gameFaceCheck.ContainsPoint(x, y))
            {
                _gameFaceCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_compassCheck != null && _compassCheck.ContainsPoint(x, y))
            {
                _compassCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_compassSelectedCheck != null && _compassSelectedCheck.ContainsPoint(x, y))
            {
                _compassSelectedCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // Карта в инспекторе тайла
            if (_mapCheck != null && _mapCheck.ContainsPoint(x, y))
            {
                _mapCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_layerCheck != null && _layerCheck.ContainsPoint(x, y))
            {
                _layerCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_worldRoutesCheck != null && _worldRoutesCheck.ContainsPoint(x, y))
            {
                _worldRoutesCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_gridCheck != null && _gridCheck.ContainsPoint(x, y))
            {
                _gridCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_mapRoutesCheck != null && _mapRoutesCheck.ContainsPoint(x, y))
            {
                _mapRoutesCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_mapRouteColorsCheck != null && _mapRouteColorsCheck.ContainsPoint(x, y))
            {
                _mapRouteColorsCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (NotifyPrevRect().Contains(x, y))
            {
                CycleAlertMinutes(-1);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (NotifyNextRect().Contains(x, y))
            {
                CycleAlertMinutes(+1);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_quietTodayCheck != null && _quietTodayCheck.ContainsPoint(x, y))
            {
                _quietTodayCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_quietCheck != null && _quietCheck.ContainsPoint(x, y))
            {
                _quietCheck.Toggle();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_muteSelectedButton != null && _muteSelectedButton.ContainsPoint(x, y))
            {
                _muteSelectedButton.Activate();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (_clearMutedButton != null && _clearMutedButton.ContainsPoint(x, y))
            {
                _clearMutedButton.Activate();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // Сброс настроек
            if (ResetSettingsBtnRect().Contains(x, y))
            {
                ResetSettings();
                if (playSound) Game1.playSound("bigDeSelect");
            }
        }

        // ── Общие операции (мышь и геймпад используют один путь) ───────────────────────

        private void StartRebind(string target) => _rebindTarget = target;

        private void CycleRouteColor(int dir)
        {
            _routeColorIndex = UiMath.WrapIndex(_routeColorIndex, dir, CUSTOM_COLOR_INDEX + 1);

            _config.RouteColor = _routeColorIndex >= CUSTOM_COLOR_INDEX
                ? ColorToHex(_customRouteColor)
                : ColorNames[_routeColorIndex];

            _saveConfig();
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
        }

        private void CyclePosColor(int dir)
        {
            _positionColorIndex = UiMath.WrapIndex(_positionColorIndex, dir, CUSTOM_COLOR_INDEX + 1);

            _config.PositionColor = _positionColorIndex >= CUSTOM_COLOR_INDEX
                ? ColorToHex(_customPosColor)
                : ColorNames[_positionColorIndex];

            _saveConfig();
        }

        private void ApplyPaletteColor(string hex)
        {
            var c = ModConfig.ParseColor(hex, Color.White);

            if (_pickingColor == "route")
            {
                _customRouteColor = c;
                _config.RouteColor = hex;
                _routeColorIndex  = CUSTOM_COLOR_INDEX;
                _tiles.Clear();
                _state.SwitchGetNpcPath = true;
            }
            else
            {
                _customPosColor   = c;
                _config.PositionColor = hex;
                _positionColorIndex   = CUSTOM_COLOR_INDEX;
            }

            _saveConfig();
            _pickingColor = null;
        }

        private void ResetSettings()
        {
            _config.ResetToDefaults();
            DisplayText.ShowTechnicalNames = _config.ShowTechnicalNames;
            _saveConfig();

            _routeColorIndex    = 0;  // Green
            _positionColorIndex = 1;  // Blue
            _customRouteColor   = Color.Green;
            _customPosColor     = Color.Blue;
            _timeFilterIndex    = 0;
            _state.TimeFilter   = -1;
            _pickingColor       = null;
            _settingsPane.Reset();
            _settingsPane.Dragging = false;

            _tiles.Clear();
            _state.SwitchGetNpcPath = true;

            UpdateSettingsContent();
        }

        // ── Слайдер-логика ────────────────────────────────────────────────────────────

        // ── Утилиты ───────────────────────────────────────────────────────────────────

        private static string ColorToHex(Color c) =>
            $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        private static int ColorIndexOf(string colorName)
        {
            if (!string.IsNullOrEmpty(colorName) && colorName[0] == '#')
                return CUSTOM_COLOR_INDEX;

            int idx = Array.FindIndex(ColorNames,
                n => string.Equals(n, colorName, StringComparison.OrdinalIgnoreCase));
            return idx >= 0 ? idx : 0;
        }
    }
}
