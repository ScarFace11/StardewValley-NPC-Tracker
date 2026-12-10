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
    public partial class TrackingMenu
    {

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void CycleAlertMinutes(int direction)
        {
            int index = UiMath.WrapIndex(AlertMinutesIndex(), direction, DepartureAlertSteps.Length);
            _config.DepartureAlertMinutes = DepartureAlertSteps[index];
            _saveConfig();
        }

        private void DrawSettingsTab(SpriteBatch b)
        {
            if (_settingsLayout == null) return;

            var layout = _settingsLayout;

            // Горячие клавиши
            if (SettingsHeaderVisible(layout.KeybindHeaderY))
                DrawSettingsHeader(b, T("settings.keybinds"), layout.KeybindHeaderY);

            string[] keyLabels = SettingsKeybindLabels();
            string[] keyValues =
#if DEV_BUILD
            {
                FormatKeyBinding(_config.MenuKey),
                FormatKeyBinding(_config.DebugKey),
                FormatKeyBinding(_config.SelectNpcKey)
            };
#else
            {
                FormatKeyBinding(_config.MenuKey),
                FormatKeyBinding(_config.SelectNpcKey)
            };
#endif
            string[] keyTargets = SettingsKeybindTargets();
            for (int i = 0; i < keyLabels.Length; i++)
            {
                var button = layout.KeybindBtn[i];
                if (!SettingsRowVisible(button)) continue;
                DrawKeybind(b, layout.KeybindLabel[i], keyLabels[i], keyValues[i],
                    keyTargets[i], button);
                TipIfHover(b, button, "settings.keybind.tip");
            }

            // NPC
            if (SettingsHeaderVisible(layout.NpcHeaderY))
                DrawSettingsHeader(b, T("settings.npc"), layout.NpcHeaderY);

            if (_gameFaceCheck != null && SettingsRowVisible(_gameFaceCheck.Bounds))
            {
                _gameFaceCheck.Draw(b, text => _hoverText = text);
                TipIfHover(b, _gameFaceCheck.Bounds, "settings.gameFaces.tip");
            }

            if (_compassCheck != null && SettingsRowVisible(_compassCheck.Bounds))
            {
                _compassCheck.Draw(b, text => _hoverText = text);
                TipIfHover(b, _compassCheck.Bounds, "settings.compass.tip");
            }

            if (_compassSelectedCheck != null && SettingsRowVisible(_compassSelectedCheck.Bounds))
            {
                _compassSelectedCheck.Draw(b, text => _hoverText = text);
                TipIfHover(b, _compassSelectedCheck.Bounds, "settings.compass.selectedOnly.tip");
            }

            // Визуал маршрута
            if (SettingsHeaderVisible(layout.RouteHeaderY))
                DrawSettingsHeader(b, T("settings.routeVisual"), layout.RouteHeaderY);

            if (_worldRoutesCheck != null && SettingsRowVisible(_worldRoutesCheck.Bounds))
            {
                _worldRoutesCheck.Draw(b, text => _hoverText = text);
                TipIfHover(b, _worldRoutesCheck.Bounds, "settings.worldRoutes.tip");
            }

            DrawSettingsColorRow(b, layout.RouteColorY, T("settings.routeColor"),
                isRoute: true, "settings.routeColor.tip");
            DrawSettingsColorRow(b, layout.PosColorY, T("settings.positionColor"),
                isRoute: false, "settings.positionColor.tip");

            // «Карта и клетки» — обычная секция с заголовком, строки видны всегда.
            if (SettingsHeaderVisible(layout.VisualsHeaderY))
                DrawSettingsHeader(b, T("settings.visual.title"), layout.VisualsHeaderY);
            DrawSettingsVisuals(b);

            // Уведомления — такая же секция с заголовком.
            if (SettingsHeaderVisible(layout.NotifyHeaderY))
                DrawSettingsHeader(b, T("settings.notifications.title"), layout.NotifyHeaderY);
            DrawSettingsNotifications(b, layout);

            // Сеть: только в мультиплеере, здесь же состояние синхронизации маршрутов.
            if (StardewModdingAPI.Context.IsMultiplayer)
                DrawSettingsNetwork(b, layout);

            // Сброс настроек — последняя строка потока, а не фиксированный футер.
            if (_settingsLayout != null && SettingsRowVisible(_settingsLayout.Reset))
                DrawResetSettingsButton(b);

            // Собственная полоса прокрутки контента.
            DrawSettingsScrollbar(b);

            // Палитра — поверх секции внешнего вида, пока открыта
            if (_pickingColor != null)
                DrawPalette(b);
        }

        private void DrawSettingsHeader(SpriteBatch b, string text, int y) =>
            UiTheme.DrawSectionHeader(b, text,
                new Rectangle(SettingsContentLeft, y, SettingsContentWidth, SettingsHeaderH),
                full => _hoverText = full);

        /// <summary>Развёрнутый блок «Карта и клетки»: превью карты, маршруты на карте, цвета и слой.</summary>
        private void DrawSettingsVisuals(SpriteBatch b)
        {
            // Слой клеток маршрута: поверх мира или на полу.
            if (_layerCheck != null && SettingsRowVisible(_layerCheck.Bounds))
            {
                _layerCheck.Draw(b, text => _hoverText = text);
                TipIfHover(b, _layerCheck.Bounds, "settings.routeLayer.tip");
            }

            if (_gridCheck != null && SettingsRowVisible(_gridCheck.Bounds))
            {
                _gridCheck.Draw(b, text => _hoverText = text);
                TipIfHover(b, _gridCheck.Bounds, "settings.grid.tip");
            }

            if (_mapRoutesCheck != null && SettingsRowVisible(_mapRoutesCheck.Bounds))
            {
                _mapRoutesCheck.Draw(b, text => _hoverText = text);
                TipIfHover(b, _mapRoutesCheck.Bounds, "settings.mapRoutes.tip");
            }

            if (_mapRouteColorsCheck != null
                && SettingsRowVisible(_mapRouteColorsCheck.Bounds))
            {
                _mapRouteColorsCheck.Draw(b, text => _hoverText = text);
                TipIfHover(b, _mapRouteColorsCheck.Bounds, "settings.mapRoutes.colors.tip");
            }

            if (_mapCheck != null && SettingsRowVisible(_mapCheck.Bounds))
            {
                _mapCheck.Draw(b, text => _hoverText = text);
                TipIfHover(b, _mapCheck.Bounds, "settings.mapPreview.tip");
            }
        }

        /// <summary>Развёрнутая секция уведомлений: порог, тихий режим, выбранные NPC и список отключённых.</summary>
        private void DrawSettingsNotifications(SpriteBatch b, SettingsLayout layout)
        {
            var muted = MutedNpcNames();

            int thresholdW = Math.Max(80, NotifyPrevRect().X - 10 - SettingsContentLeft);
            UiText.Draw(b, Game1.smallFont, T("settings.notifications.threshold"),
                new Rectangle(SettingsContentLeft, layout.NotifyThresholdY,
                    thresholdW, SettingsLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);

            if (SettingsRowVisible(NotifyPrevRect()) && SettingsRowVisible(NotifyNextRect()))
            {
                string minutes = T("settings.notifications.minutes", new
                {
                    minutes = DepartureAlertSteps[AlertMinutesIndex()]
                });
                UiText.Draw(b, Game1.smallFont, minutes,
                    new Rectangle(NotifyPrevRect().X - 100, layout.NotifyThresholdY,
                        94, SettingsLineH),
                    UiColors.Ink, UiTextAlign.Right, 1f, false, 0.87f,
                    full => _hoverText = full);

                DrawArrow(b, NotifyPrevRect(), left: true);
                DrawArrow(b, NotifyNextRect(), left: false);
                TipIfHover(b, NotifyPrevRect(), "settings.notifications.threshold.tip");
                TipIfHover(b, NotifyNextRect(), "settings.notifications.threshold.tip");
            }

            if (_quietTodayCheck != null && SettingsRowVisible(_quietTodayCheck.Bounds))
            {
                _quietTodayCheck.Draw(b, full => _hoverText = full);
                TipIfHover(b, _quietTodayCheck.Bounds, "settings.notifications.quietToday.tip");
            }

            if (_quietCheck != null && SettingsRowVisible(_quietCheck.Bounds))
            {
                _quietCheck.Draw(b, full => _hoverText = full);
                TipIfHover(b, _quietCheck.Bounds, "settings.notifications.quiet.tip");
            }

            if (_muteSelectedButton != null && SettingsRowVisible(_muteSelectedButton.Bounds))
            {
                _muteSelectedButton.Draw(b, _muteSelectedButton.Bounds.Contains(
                    Game1.getMouseX(), Game1.getMouseY()));
                TipIfHover(b, _muteSelectedButton.Bounds, HasSelection
                    ? "settings.notifications.muteSelected.tip"
                    : "settings.notifications.muteSelected.disabled");
            }

            int mutedHeaderY = layout.NotifyMutedHeaderY;
            if (mutedHeaderY >= SettingsContentTop && mutedHeaderY + SettingsLineH <= SettingsContentBottom)
            {
                UiText.Draw(b, Game1.smallFont,
                    T("settings.notifications.mutedTitle", new { count = muted.Count }),
                    new Rectangle(SettingsContentLeft, mutedHeaderY,
                        SettingsContentWidth, SettingsLineH),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
            }

            int rowH = SettingsNotifyListRowH;
            int rowY = layout.NotifyListTop;
            if (muted.Count == 0)
            {
                if (rowY >= SettingsContentTop && rowY + SettingsLineH <= SettingsContentBottom)
                {
                    UiText.Draw(b, Game1.smallFont, T("settings.notifications.mutedEmpty"),
                        new Rectangle(SettingsContentLeft, rowY, SettingsContentWidth, SettingsLineH),
                        UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                        full => _hoverText = full);
                }
            }
            else
            {
                foreach (string npc in muted)
                {
                    if (rowY >= SettingsContentTop && rowY + rowH <= SettingsContentBottom)
                    {
                        UiText.Draw(b, Game1.smallFont, npc,
                            new Rectangle(SettingsContentLeft, rowY,
                                SettingsContentWidth, rowH),
                            UiColors.Ink, UiTextAlign.Left, 1f, false, 0.87f,
                            full => _hoverText = full);
                    }

                    rowY += rowH;
                }
            }

            if (_clearMutedButton != null && muted.Count > 0
                && SettingsRowVisible(_clearMutedButton.Bounds))
            {
                _clearMutedButton.Draw(b, _clearMutedButton.Bounds.Contains(
                    Game1.getMouseX(), Game1.getMouseY()));
                TipIfHover(b, _clearMutedButton.Bounds, "settings.notifications.clearMuted.tip");
            }
        }

        /// <summary>Секция сети: строка только для чтения, состояние приходит из ModEntry.</summary>
        private void DrawSettingsNetwork(SpriteBatch b, SettingsLayout layout)
        {
            if (SettingsHeaderVisible(layout.NetworkHeaderY))
                DrawSettingsHeader(b, T("settings.network"), layout.NetworkHeaderY);

            if (!SettingsRowVisible(layout.NetworkRow)) return;

            string label = T("settings.network.routes");
            string value = SyncStateLabel(CurrentSyncState());
            float measured = Game1.smallFont.MeasureString(label + ":").X + 12f;
            float labelWidth = MathHelper.Clamp(measured, 80f,
                Math.Max(80f, SettingsContentWidth * 0.65f));
            int rowY = layout.NetworkRow.Y;
            DrawKV(b, label, value, SettingsContentLeft, ref rowY, SettingsContentRight, labelWidth);
        }

        private void DrawSettingsColorRow(SpriteBatch b, int rowY, string label,
            bool isRoute, string tipKey)
        {
            if (!RouteColorYVisible(rowY))
                return;

            DrawColorRow(b, label, isRoute, rowY);
            TipIfHover(b, ColorPrevBtn(rowY), tipKey);
            TipIfHover(b, ColorNextBtn(rowY), tipKey);
            TipIfHover(b, ColorSwatchRect(rowY), tipKey);
        }

        private bool RouteColorYVisible(int rowY) =>
            rowY >= SettingsContentTop && rowY + 24 <= SettingsContentBottom;

        private void TipIfHover(SpriteBatch b, Rectangle rect, string key)
        {
            if (_hoverText != null) return;
            if (rect.Contains(Game1.getMouseX(), Game1.getMouseY()))
                _hoverText = T(key);
        }

        /// <summary>Рисует строку выбора цвета: [Метка] [◄] [▓] [Name] [►] (свотч кликабелен).</summary>
        private void DrawColorRow(SpriteBatch b, string label, bool isRoute, int rowY)
        {
            int colorIdx = isRoute ? _routeColorIndex : _positionColorIndex;
            var xnaColor = EffectiveColor(isRoute);
            string colorName = ColorLabel(colorIdx);

            // Подпись строки не должна наезжать на колонку управления.
            int labelMax = Math.Max(0, ColorPrevX - 12 - SettingsContentLeft);
            UiText.Draw(b, Game1.smallFont, label,
                new Rectangle(SettingsContentLeft, rowY + 7, labelMax, SettingsLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);

            DrawArrow(b, ColorPrevBtn(rowY), left: true);

            b.Draw(Game1.staminaRect, ColorSwatchRect(rowY), xnaColor);

            float nameMax = ColorNameRight - ColorSwatchRect(rowY).Right - 6;
            UiText.Draw(b, Game1.smallFont, colorName,
                new Rectangle(ColorSwatchRect(rowY).Right + 6, rowY + 7,
                    Math.Max(0, (int)nameMax), SettingsLineH),
                UiColors.Ink, UiTextAlign.Right, 1f, false, 0.87f,
                full => _hoverText = full);

            DrawArrow(b, ColorNextBtn(rowY), left: false);
        }

        /// <summary>Локализованное имя цвета по индексу палитры.</summary>
        private string ColorLabel(int idx) =>
            idx >= CUSTOM_COLOR_INDEX
                ? T("settings.custom")
                : T("settings.color." + ColorNames[idx].ToLowerInvariant());

        /// <summary>Актуальный цвет строки (именованный или «Свой цвет»).</summary>
        private Color EffectiveColor(bool isRoute) =>
            isRoute
                ? (_routeColorIndex >= CUSTOM_COLOR_INDEX
                    ? _customRouteColor
                    : ModConfig.ParseColor(ColorNames[_routeColorIndex], Color.White))
                : (_positionColorIndex >= CUSTOM_COLOR_INDEX
                    ? _customPosColor
                    : ModConfig.ParseColor(ColorNames[_positionColorIndex], Color.White));

        private void DrawKeybind(SpriteBatch b, Rectangle labelBounds, string label, string key,
            string target, Rectangle btnRect)
        {
            bool waiting = _rebindTarget == target;

            UiText.Draw(b, Game1.smallFont, label, labelBounds,
                UiColors.Ink, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);

            string keyText = waiting ? T("settings.keybind.waiting") : key;
            UiTheme.DrawButton(b, btnRect, keyText, waiting,
                waiting ? new Color(160, 80, 0) : Game1.textColor);
        }

        /// <summary>Регистрирует в фокусе обрезанные подписи клавиш: они тоже запускают переназначение.</summary>
        private void RegisterClippedSettingsLabels()
        {
            if (_settingsLayout == null) return;

            var labels = SettingsKeybindLabels();
            for (int i = 0; i < labels.Length; i++)
            {
                var bounds = _settingsLayout.KeybindLabel[i];
                if (!SettingsRowVisible(bounds)) continue;
                if (UiText.Fit(Game1.smallFont, labels[i], bounds.Width,
                    UiTextFit.TruncationTolerance) == labels[i]) continue;

                string target = SettingsKeybindTargets()[i];
                UiText.Register(_interactive, bounds, () => StartRebind(target),
                    T("settings.keybind.tip"));
            }
        }

        private string[] SettingsKeybindLabels() =>
#if DEV_BUILD
            new[] { T("settings.keybind.menu"), T("settings.keybind.debug"), T("settings.keybind.selectNpc") };
#else
            new[] { T("settings.keybind.menu"), T("settings.keybind.selectNpc") };
#endif

        private static string[] SettingsKeybindTargets() =>
#if DEV_BUILD
            new[] { "menu", "debug", "select" };
#else
            new[] { "menu", "select" };
#endif

        private void DrawResetSettingsButton(SpriteBatch b)
        {
            var  rect = ResetSettingsBtnRect();
            bool hov  = rect.Contains(Game1.getMouseX(), Game1.getMouseY());

            // Сброс — деревянная кнопка с тёмно-красной подписью, как на вкладке NPC.
            UiTheme.DrawButton(b, rect, T("settings.reset"), hov, new Color(146, 44, 30),
                style: UiTheme.ButtonStyle.Danger);

            if (hov) _hoverText = T("settings.reset.tip");
        }

        /// <summary>Рисует палитру 12×3 цветов поверх секции внешнего вида.</summary>
        private void DrawPalette(SpriteBatch b)
        {
            var panel = PalettePanelRect();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            UiTheme.DrawPanel(b, panel);

            string title = T("settings.palette.title");
            var    sz    = Game1.smallFont.MeasureString(title);
            UiTheme.DrawText(b, title, Game1.smallFont,
                new Vector2(panel.X + (panel.Width - sz.X) / 2f, panel.Y + 10),
                new Color(90, 70, 50));

            for (int i = 0; i < PaletteHex.Length; i++)
            {
                var rect = PaletteCellRect(i);
                b.Draw(Game1.staminaRect, rect,
                    ModConfig.ParseColor(PaletteHex[i], Color.White));

                if (rect.Contains(mouse.X, mouse.Y))
                    UiTheme.DrawInkBox(b, new Rectangle(rect.X - 3, rect.Y - 3,
                        rect.Width + 6, rect.Height + 6), Color.White);
            }
    }
    }
}
