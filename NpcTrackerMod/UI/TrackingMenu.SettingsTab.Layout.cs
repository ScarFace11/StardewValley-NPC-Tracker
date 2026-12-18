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
    /// <summary>Вкладка «Настройки»: раскладка секций, прокрутка и палитра.</summary>
    public partial class TrackingMenu
    {
        // Подчинённый флажок встаёт ровно на отступ подписи: его квадрат стоит под подписью родителя.
        private const int SettingsSubIndent = ClickableCheckbox.LabelOffset;

        /// <summary>
        /// Считает вертикальный поток секции по фактическим шрифтам. Панель не
        /// зависит от фиксированных Y: строки растут вместе с текстом и UI-масштабом.
        /// </summary>
        private void BuildSettingsLayout()
        {
            var layout = new SettingsLayout();
            int lineH = SettingsLineH;
            int headerH = SettingsHeaderH;
            int gap = SettingsGap;
            int keyRowH = SettingsKeybindRowH;
            int colorRowH = SettingsColorRowH;
            int checkRowH = SettingsCheckRowH;
            int actionH = SettingsActionH;
            int contentWidth = SettingsContentWidth;
            int flowTop = SettingsContentTop - _settingsPane.Offset;
            int y = flowTop;

            layout.KeybindHeaderY = y;
            y += headerH;

            int keyBtnW = SettingsKeyBtnW;
            int keyBtnH = SettingsButtonH;
            for (int i = 0; i < KeybindRows; i++)
            {
                layout.KeybindLabelY[i] = y + Math.Max(0, (keyRowH - lineH) / 2);
                layout.KeybindBtn[i] = new Rectangle(
                    SettingsContentRight - keyBtnW,
                    y + (keyRowH - keyBtnH) / 2,
                    keyBtnW, keyBtnH);
                layout.KeybindLabel[i] = new Rectangle(
                    SettingsContentLeft, layout.KeybindLabelY[i],
                    Math.Max(0, layout.KeybindBtn[i].X - SettingsContentLeft - 12), lineH);
                y += keyRowH;
            }

            y += gap;
            layout.NpcHeaderY = y;
            y += headerH;

            layout.GameFace = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            layout.Compass = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            // Подчинённая строка компаса: отступ ставит её квадрат под подписью родителя.
            layout.CompassSelected = new Rectangle(
                SettingsContentLeft + SettingsSubIndent, y,
                contentWidth - SettingsSubIndent, checkRowH);
            y += checkRowH + gap;

            layout.RouteHeaderY = y;
            y += headerH;

            // Показ маршрутов в мире — главный выключатель оверлея, поэтому он первый в своём разделе.
            layout.WorldRoutes = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            // Фестивальные расписания: в глобальном маршруте всегда или только в день фестиваля.
            layout.FestivalRoutes = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            layout.RouteColorY = y;
            y += colorRowH;
            layout.PosColorY = y;
            y += colorRowH;

            // «Карта и клетки» — обычная секция с заголовком: все строки видны сразу.
            y += gap;
            layout.VisualsHeaderY = y;
            y += headerH;

            layout.Layer = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            // Сетка живёт рядом со слоем клеток: это такой же отладочный оверлей над тайлами.
            layout.Grid = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            layout.MapRoutes = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            // Подчинённая строка маршрутов карты: тот же отступ, что у строки компаса.
            layout.MapRouteColors = new Rectangle(
                SettingsContentLeft + SettingsSubIndent, y,
                contentWidth - SettingsSubIndent, checkRowH);
            y += checkRowH + gap;

            // Сеть есть только в мультиплеере; в одиночной игре секции нет.
            if (StardewModdingAPI.Context.IsMultiplayer)
            {
                y += gap;
                layout.NetworkHeaderY = y;
                y += headerH;
                layout.NetworkRow = new Rectangle(SettingsContentLeft, y, contentWidth, checkRowH);
                y += checkRowH;
            }

            y += gap;

            int resetW = Math.Min(contentWidth, ResetSettingsBtnW);
            int resetH = SettingsButtonH;
            layout.Reset = new Rectangle(
                SettingsContentLeft + (contentWidth - resetW) / 2, y, resetW, resetH);
            y += resetH;

            layout.ContentHeight = y - flowTop;
            _settingsLayout = layout;
        }

        /// <summary>Меряет раскладку Settings в update; отрисовка и клики читают готовые координаты.</summary>
        private void UpdateSettingsContent()
        {
            var frame = Frame;

            if (_settingsBuilt
                && _builtTop == frame.Top && _builtBottom == frame.Bottom
                && _builtLeft == frame.Left && _builtRight == frame.Right
                && _builtOffset == _settingsPane.Offset)
                return;

            BuildSettingsLayout();

            if (_settingsPane.Measure(_settingsLayout.ContentHeight, SettingsViewportH))
                BuildSettingsLayout();

            _settingsBuilt = true;
            _builtTop = frame.Top;
            _builtBottom = frame.Bottom;
            _builtLeft = frame.Left;
            _builtRight = frame.Right;
            _builtOffset = _settingsPane.Offset;

            // Геометрия изменилась — контролы и регионы фокуса строятся заново.
            BuildSettingsChecks();
            RebuildInteractive();
        }

        private Rectangle SettingsScrollTrackRect() => _settingsPane.Track(Frame);

        private void DrawSettingsScrollbar(SpriteBatch b) => _settingsPane.Draw(b, Frame);

        private void ScrollSettings(int direction)
        {
            if (!_settingsPane.ScrollBy(ScrollPane.WheelDelta(direction)))
                return;

            UpdateSettingsContent();
        }

        private void ApplySettingsScrollFromY(int y)
        {
            if (!_settingsPane.ApplyFromY(y, Frame)) return;

            UpdateSettingsContent();
        }

        private bool SettingsRowVisible(Rectangle rect) => Frame.RowVisible(rect);

        private bool SettingsHeaderVisible(int y) => Frame.HeaderVisible(y, SettingsHeaderH);

        private void BuildSettingsChecks()
        {

            _gameFaceCheck = new ClickableCheckbox(
                GameFaceCheckRect(), T("settings.gameFaces"),
                () => !_config.ShowGameFaces,
                v =>
                {
                    _config.ShowGameFaces = !v;
                    _saveConfig();
                });

            _compassCheck = new ClickableCheckbox(
                CompassCheckRect(), T("settings.compass"),
                () => _config.ShowNpcCompass,
                v =>
                {
                    _config.ShowNpcCompass = v;
                    _saveConfig();
                });

            _compassSelectedCheck = new ClickableCheckbox(
                CompassSelectedCheckRect(), T("settings.compass.selectedOnly"),
                () => _config.NpcCompassSelectedOnly,
                v =>
                {
                    _config.NpcCompassSelectedOnly = v;
                    _saveConfig();
                },
                () => _config.ShowNpcCompass);

            _layerCheck = new ClickableCheckbox(
                LayerCheckRect(),
                T("settings.routeLayer"),
                () => _config.DrawRoutesOnTop,
                v =>
                {
                    _config.DrawRoutesOnTop = v;
                    _saveConfig();
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });

            _worldRoutesCheck = new ClickableCheckbox(
                WorldRoutesCheckRect(),
                T("settings.worldRoutes"),
                () => _state.EnableDisplay,
                v =>
                {
                    _state.EnableDisplay = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });

            _festivalRoutesCheck = new ClickableCheckbox(
                FestivalRoutesCheckRect(),
                T("settings.festivalRoutes"),
                () => _config.FestivalRoutesGlobal,
                v =>
                {
                    _config.FestivalRoutesGlobal = v;
                    _saveConfig();
                });

            _gridCheck = new ClickableCheckbox(
                GridCheckRect(),
                T("settings.grid"),
                () => _state.DisplayGrid,
                v =>
                {
                    _state.DisplayGrid = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });

            _mapRoutesCheck = new ClickableCheckbox(
                MapRoutesCheckRect(),
                T("settings.mapRoutes"),
                () => _config.ShowMapRoutes,
                v =>
                {
                    _config.ShowMapRoutes = v;
                    _saveConfig();
                });

            _mapRouteColorsCheck = new ClickableCheckbox(
                MapRouteColorsCheckRect(),
                T("settings.mapRoutes.colors"),
                () => !_config.MapRoutesSingleColor,
                v =>
                {
                    _config.MapRoutesSingleColor = !v;
                    _saveConfig();
                },
                () => _config.ShowMapRoutes);
        }

        // ── Палитра цветов ────────────────────────────────────────────────────────────
        private int PaletteColumns =>
            Math.Max(1, Math.Min(12, (BoxW - PAD * 2 - 16) / 42));

        private int PaletteRows => (PaletteHex.Length + PaletteColumns - 1) / PaletteColumns;

        private Rectangle PalettePanelRect()
        {
            int width = BoxW - PAD * 2;
            int height = 36 + PaletteRows * 24 + 8;
            int top = SettingsContentTop
                + Math.Max(8, (SettingsViewportH - height) / 2);
            return new Rectangle(BX + PAD, top, width, height);
        }

        private Rectangle PaletteCellRect(int index)
        {
            var panel = PalettePanelRect();
            int col   = index % PaletteColumns;
            int row   = index / PaletteColumns;
            return new Rectangle(panel.X + 8 + col * 42, panel.Y + 36 + row * 24, 40, 20);
        }
    }
}
