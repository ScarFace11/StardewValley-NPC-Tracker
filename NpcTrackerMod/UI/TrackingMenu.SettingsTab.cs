using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Настройки»: горячие клавиши, фильтр времени и цвета.</summary>
    public partial class TrackingMenu
    {
        // ── Данные вкладки ────────────────────────────────────────────────────────────
        private static readonly string[] ColorNames =
        {
            "Green", "Blue", "Red", "Yellow", "Orange", "Purple", "White", "Cyan", "Pink"
        };

        // Индекс «Свой цвет» (HEX-строка из палитры) — последняя позиция цикла.
        private const int CUSTOM_COLOR_INDEX = 9;

        // Палитра из 36 цветов: 12 колонок × 3 строки.
        private static readonly string[] PaletteHex =
        {
            "#B71C1C", "#D32F2F", "#F44336", "#E53935", "#FF7043", "#FF9800",
            "#FFA726", "#F57C00", "#FFB300", "#FFD54F", "#FFEE58", "#FDD835",
            "#9CCC65", "#7CB342", "#8BC34A", "#43A047", "#4CAF50", "#26A69A",
            "#009688", "#00ACC1", "#00BCD4", "#0288D1", "#039BE5", "#29B6F6",
            "#5C6BC0", "#3F51B5", "#7E57C2", "#9C27B0", "#AB47BC", "#EC407A",
            "#F06292", "#AD1457", "#8D6E63", "#795548", "#607D8B", "#9E9E9E"
        };

        private static readonly int[] TimeSteps =
        {
            -1,
            600, 700, 800, 900, 1000, 1100, 1200,
            1300, 1400, 1500, 1600, 1700, 1800,
            1900, 2000, 2100, 2200, 2300, 2400, 2500, 2600
        };

        // Актуальные цвета «Свой цвет» (заполняются из конфига при открытии меню).
        private Color _customRouteColor = Color.Green;
        private Color _customPosColor   = Color.Blue;

        // Какая строка цвета открыла палитру ("route"/"position"/null).
        private string _pickingColor;

        // ── Позиции горячих клавиш ────────────────────────────────────────────────────
        private Rectangle MenuKeyBtnRect()      => new Rectangle(BX + BoxW - 199, BY + 112, 176, 40);
        private Rectangle DebugKeyBtnRect()     => new Rectangle(BX + BoxW - 199, BY + 162, 176, 40);
        private Rectangle SelectNpcKeyBtnRect() => new Rectangle(BX + BoxW - 199, BY + 212, 176, 40);

        // ── Позиции секции «Внешний вид» ─────────────────────────────────────────────
        private int AppearanceSectionY => BY + 276;
        private int RouteColorRowY     => AppearanceSectionY + 56;
        private int PosColorRowY       => RouteColorRowY + 46;

        // Колонка цвета: [◄] [свотч] [название] [►], всё прижато к правому краю строки.
        private const int COLOR_NAME_W = 92;
        private int ColorNameRight => BX + BoxW - PAD - 30;
        private int ColorSwatchX   => ColorNameRight - COLOR_NAME_W - 6 - 30;
        private int ColorPrevX     => ColorSwatchX - 6 - 24;

        private Rectangle ColorPrevBtn(int rowY) =>
            new Rectangle(ColorPrevX, rowY + 5, 24, 24);
        private Rectangle ColorNextBtn(int rowY) =>
            new Rectangle(BX + BoxW - PAD - 24, rowY + 5, 24, 24);

        // Свотч цвета (клик — открыть палитру)
        private Rectangle ColorSwatchRect(int rowY) =>
            new Rectangle(ColorSwatchX, rowY + 5, 30, 24);

        // ── Нижняя строка: сброс настроек ────────────────────────────────────────────
        private int ResetSettingsBtnW =>
            Math.Min(BoxW - PAD * 2,
                Math.Max(180, (int)Game1.smallFont.MeasureString(T("settings.reset")).X + 44));

        private Rectangle ResetSettingsBtnRect() =>
            new Rectangle(BX + (BoxW - ResetSettingsBtnW) / 2, BY + BoxH - 62,
                ResetSettingsBtnW, 40);

        // ── Диагностика производительности и карта в инспекторе ──────────────────────
        private ClickableCheckbox _perfCheck;
        private int PerfRowY => PosColorRowY + 46;

        private ClickableCheckbox _mapCheck;
        private int MapPreviewRowY => PerfRowY + 46;

        private void BuildSettingsChecks()
        {
            _perfCheck = new ClickableCheckbox(
                new Rectangle(BX + PAD, PerfRowY, BoxW - PAD * 2, 46),
                T("settings.perf"),
                _config.PerfDiagnostics,
                v =>
                {
                    _config.PerfDiagnostics = v;
                    LogSettings.Verbose = v;
                    _saveConfig();
                });

            _mapCheck = new ClickableCheckbox(
                new Rectangle(BX + PAD, MapPreviewRowY, BoxW - PAD * 2, 46),
                T("settings.mapPreview"),
                _config.ShowMapPreview,
                v =>
                {
                    _config.ShowMapPreview = v;
                    _saveConfig();
                });
        }

        // ── Палитра цветов ────────────────────────────────────────────────────────────
        private Rectangle PalettePanelRect() =>
            new Rectangle(BX + PAD, BY + 474, BoxW - PAD * 2, 118);

        private Rectangle PaletteCellRect(int index)
        {
            var panel = PalettePanelRect();
            int col   = index % 12;
            int row   = index / 12;
            return new Rectangle(panel.X + 8 + col * 42, panel.Y + 36 + row * 24, 40, 20);
        }

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawSettingsTab(SpriteBatch b)
        {
            int x = BX + PAD;
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            // Горячие клавиши
            DrawSectionHeader(b, T("settings.keybinds"), x, BY + 52);
            DrawKeybind(b, x, BY + 112, T("settings.keybind.menu"),      FormatKeyBinding(_config.MenuKey),      "menu",   MenuKeyBtnRect());
            DrawKeybind(b, x, BY + 162, T("settings.keybind.debug"),     FormatKeyBinding(_config.DebugKey),     "debug",  DebugKeyBtnRect());
            DrawKeybind(b, x, BY + 212, T("settings.keybind.selectNpc"), FormatKeyBinding(_config.SelectNpcKey), "select", SelectNpcKeyBtnRect());

            TipIfHover(b, MenuKeyBtnRect(),      "settings.keybind.tip");
            TipIfHover(b, DebugKeyBtnRect(),     "settings.keybind.tip");
            TipIfHover(b, SelectNpcKeyBtnRect(), "settings.keybind.tip");

            // Внешний вид
            DrawDivider(b, AppearanceSectionY - 12);
            DrawSectionHeader(b, T("settings.appearance"), x, AppearanceSectionY);

            DrawColorRow(b, T("settings.routeColor"),    isRoute: true,  RouteColorRowY);
            DrawColorRow(b, T("settings.positionColor"), isRoute: false, PosColorRowY);

            TipIfHover(b, ColorPrevBtn(RouteColorRowY), "settings.routeColor.tip");
            TipIfHover(b, ColorNextBtn(RouteColorRowY), "settings.routeColor.tip");
            TipIfHover(b, ColorSwatchRect(RouteColorRowY), "settings.routeColor.tip");
            TipIfHover(b, ColorPrevBtn(PosColorRowY), "settings.positionColor.tip");
            TipIfHover(b, ColorNextBtn(PosColorRowY), "settings.positionColor.tip");
            TipIfHover(b, ColorSwatchRect(PosColorRowY), "settings.positionColor.tip");

            // Диагностика производительности
            _perfCheck?.Draw(b);
            if (_perfCheck != null)
                TipIfHover(b, _perfCheck.Bounds, "settings.perf.tip");

            // Карта в инспекторе тайла
            _mapCheck?.Draw(b);
            if (_mapCheck != null)
                TipIfHover(b, _mapCheck.Bounds, "settings.mapPreview.tip");

            // Нижняя строка: сброс настроек
            DrawResetSettingsButton(b);

            // Палитра — поверх секции внешнего вида, пока открыта
            if (_pickingColor != null)
                DrawPalette(b);
        }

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
            int labelMax = ColorPrevX - 12 - (BX + PAD);
            b.DrawString(Game1.smallFont,
                TruncateToWidth(Game1.smallFont, label, labelMax),
                new Vector2(BX + PAD, rowY + 7), UiColors.Ink,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

            DrawArrow(b, ColorPrevBtn(rowY), left: true);

            b.Draw(Game1.staminaRect, ColorSwatchRect(rowY), xnaColor);

            float nameW = Math.Min(Game1.smallFont.MeasureString(colorName).X, COLOR_NAME_W);
            b.DrawString(Game1.smallFont, colorName,
                new Vector2(ColorNameRight - nameW, rowY + 7), UiColors.Ink,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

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

        private void DrawKeybind(SpriteBatch b, int x, int y, string label, string key,
            string target, Rectangle btnRect)
        {
            bool waiting = _rebindTarget == target;

            b.DrawString(Game1.smallFont, label,
                new Vector2(x, y + 12), UiColors.Ink,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

            string keyText = waiting ? T("settings.keybind.waiting") : key;
            UiTheme.DrawButton(b, btnRect, keyText, waiting,
                waiting ? new Color(160, 80, 0) : Game1.textColor);
        }

        private void DrawResetSettingsButton(SpriteBatch b)
        {
            var  rect = ResetSettingsBtnRect();
            bool hov  = rect.Contains(Game1.getMouseX(), Game1.getMouseY());

            // Сброс — деревянная кнопка с тёмно-красной подписью, как на вкладке NPC.
            UiTheme.DrawButton(b, rect, T("settings.reset"), hov, new Color(146, 44, 30));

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
            Utility.drawTextWithShadow(b, title, Game1.smallFont,
                new Vector2(panel.X + (panel.Width - sz.X) / 2f, panel.Y + 10),
                new Color(90, 70, 50));

            for (int i = 0; i < PaletteHex.Length; i++)
            {
                var rect = PaletteCellRect(i);
                b.Draw(Game1.staminaRect, rect,
                    ModConfig.ParseColor(PaletteHex[i], Color.White));

                if (rect.Contains(mouse.X, mouse.Y))
                    b.Draw(Game1.staminaRect,
                        new Rectangle(rect.X - 2, rect.Y - 2, rect.Width + 4, 2), Color.White);
            }
        }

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

            // Горячие клавиши
            if (MenuKeyBtnRect().Contains(x, y))      { StartRebind("menu");   if (playSound) Game1.playSound("smallSelect"); return; }
            if (DebugKeyBtnRect().Contains(x, y))     { StartRebind("debug");  if (playSound) Game1.playSound("smallSelect"); return; }
            if (SelectNpcKeyBtnRect().Contains(x, y)) { StartRebind("select"); if (playSound) Game1.playSound("smallSelect"); return; }

            // Цвет маршрута
            if (ColorPrevBtn(RouteColorRowY).Contains(x, y)) { CycleRouteColor(-1); if (playSound) Game1.playSound("smallSelect"); return; }
            if (ColorNextBtn(RouteColorRowY).Contains(x, y)) { CycleRouteColor(+1); if (playSound) Game1.playSound("smallSelect"); return; }
            if (ColorSwatchRect(RouteColorRowY).Contains(x, y))
            {
                _pickingColor = "route";
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // Цвет позиции
            if (ColorPrevBtn(PosColorRowY).Contains(x, y)) { CyclePosColor(-1); if (playSound) Game1.playSound("smallSelect"); return; }
            if (ColorNextBtn(PosColorRowY).Contains(x, y)) { CyclePosColor(+1); if (playSound) Game1.playSound("smallSelect"); return; }
            if (ColorSwatchRect(PosColorRowY).Contains(x, y))
            {
                _pickingColor = "position";
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // Диагностика производительности
            if (_perfCheck != null && _perfCheck.ContainsPoint(x, y))
            {
                _perfCheck.Toggle();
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
            _saveConfig();

            _routeColorIndex    = 0;  // Green
            _positionColorIndex = 1;  // Blue
            _customRouteColor   = Color.Green;
            _customPosColor     = Color.Blue;
            _timeFilterIndex    = 0;
            _state.TimeFilter   = -1;
            _pickingColor       = null;

            _tiles.Clear();
            _state.SwitchGetNpcPath = true;

            BuildSettingsChecks();
            RebuildInteractive();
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
