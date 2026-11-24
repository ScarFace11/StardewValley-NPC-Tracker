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

        // Палитра из 36 цветов; число колонок зависит от ширины панели.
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

        // ── Измеряемая раскладка Settings ────────────────────────────────────────────
        private const int SETTINGS_GAP_MIN = 14;

        // Рамка и прокрутка общие с Info: одна ширина, инсет, шаг и минимальный бегунок.
        private readonly ScrollPane _settingsPane = new ScrollPane();

        private int SettingsContentTop    => Frame.Top;
        private int SettingsContentBottom => Frame.Bottom;
        private int SettingsViewportH     => Frame.Height;
        private int SettingsContentLeft   => Frame.Left;
        private int SettingsContentRight  => Frame.Right;
        private int SettingsContentWidth  => Frame.Width;

        private SettingsLayout _settingsLayout;

        // Подпись уже построенной раскладки: без её изменения мерить нечего.
        private bool _settingsBuilt;
        private int  _builtTop    = -1;
        private int  _builtBottom = -1;
        private int  _builtLeft   = -1;
        private int  _builtRight  = -1;
        private int  _builtOffset = -1;
        private int  _builtMuted  = -1;

#if DEV_BUILD
        private const int KeybindRows = 3;
        private const int SelectKeybindIndex = 2;
#else
        private const int KeybindRows = 2;
        private const int SelectKeybindIndex = 1;
#endif

        private bool SettingsScrollable => _settingsPane.Scrollable;
        private int SettingsScrollMax => _settingsPane.MaxOffset;

        /// <summary>Кэш измеренных координат: высоты зависят от шрифта и выбранной секции.</summary>
        private sealed class SettingsLayout
        {
            public int ContentHeight;
            public int KeybindHeaderY;
            public int[] KeybindLabelY = new int[KeybindRows];
            public Rectangle[] KeybindLabel = new Rectangle[KeybindRows];
            public Rectangle[] KeybindBtn = new Rectangle[KeybindRows];
            public int NpcHeaderY;
            public Rectangle GameFace;
            public int RouteHeaderY;
            public int RouteColorY;
            public int PosColorY;
            public int VisualsHeaderY;
            public int VisualsHintY;
            public Rectangle Layer;
            public Rectangle Grid;
            public Rectangle MapRoutes;
            public Rectangle MapRouteColors;
            public Rectangle Map;
            public Rectangle NotifyPrev;
            public Rectangle NotifyNext;
            public Rectangle NotifyCooldownPrev;
            public Rectangle NotifyCooldownNext;
            public Rectangle NotifyQuietToday;
            public Rectangle NotifyQuiet;
            public Rectangle NotifyMute;
            public Rectangle NotifyClear;
            public int NotifyHeaderY;
            public int NotifyThresholdY;
            public int NotifyCooldownY;
            public int NotifyMutedHeaderY;
            public int NotifyListTop;
            public Rectangle Reset;
        }

        private int SettingsLineH =>
            Math.Max(18, (int)Math.Ceiling(Game1.smallFont.MeasureString("Ag").Y));

        private int SettingsHeaderH => UiMetrics.SectionHeaderH;

        private int SettingsGap => Math.Max(SETTINGS_GAP_MIN, SettingsLineH / 2);
        // Одна высота строки на все элементы Settings: ритм совпадает с Info.
        private int SettingsKeybindRowH => UiMetrics.RowH;
        private int SettingsColorRowH => UiMetrics.RowH;
        private int SettingsCheckRowH => UiMetrics.RowH;
        private int SettingsActionH => UiMetrics.RowH;
        private int SettingsButtonH => Math.Max(40, SettingsLineH + 18);
        private int SettingsNotifyListRowH => Math.Max(22, SettingsLineH + 4);

        private int SettingsKeyBtnW
        {
            get
            {
                int measured = (int)Math.Ceiling(
                    Game1.smallFont.MeasureString(T("settings.keybind.waiting")).X) + 28;
                int maxW = Math.Min(220, Math.Max(80, SettingsContentWidth / 2));
                return MathHelper.Clamp(measured, Math.Min(140, maxW), maxW);
            }
        }

        private int ColorNameW
        {
            get
            {
                int measured = 0;
                for (int i = 0; i < ColorNames.Length; i++)
                    measured = Math.Max(measured,
                        (int)Math.Ceiling(Game1.smallFont.MeasureString(
                            T("settings.color." + ColorNames[i].ToLowerInvariant())).X));
                measured = Math.Max(measured,
                    (int)Math.Ceiling(Game1.smallFont.MeasureString(T("settings.custom")).X));
                int maxW = Math.Min(150, Math.Max(60, SettingsContentWidth - 120));
                return MathHelper.Clamp(measured + 12, Math.Min(92, maxW), maxW);
            }
        }

        private int ResetSettingsBtnW =>
            Math.Min(SettingsContentWidth,
                Math.Max(180, (int)Game1.smallFont.MeasureString(T("settings.reset")).X + 44));

        // Колонка цвета: [◄] [свотч] [название] [►], всё прижато к правому краю строки.
        private int ColorNameRight => SettingsContentRight - 30;
        private int ColorSwatchX   => ColorNameRight - ColorNameW - 6 - 30;
        private int ColorPrevX     => ColorSwatchX - 6 - 24;

        private Rectangle ColorPrevBtn(int rowY) =>
            new Rectangle(ColorPrevX, rowY + 5, 24, 24);
        private Rectangle ColorNextBtn(int rowY) =>
            new Rectangle(SettingsContentRight - 24, rowY + 5, 24, 24);

        // Свотч цвета (клик — открыть палитру)
        private Rectangle ColorSwatchRect(int rowY) =>
            new Rectangle(ColorSwatchX, rowY + 5, 30, 24);

        private Rectangle MenuKeyBtnRect()      => SettingsKeyBtnRect(0);
#if DEV_BUILD
        private Rectangle DebugKeyBtnRect()     => SettingsKeyBtnRect(1);
#endif
        private Rectangle SelectNpcKeyBtnRect() => SettingsKeyBtnRect(SelectKeybindIndex);

        private Rectangle SettingsKeyBtnRect(int index) =>
            _settingsLayout != null && index >= 0 && index < _settingsLayout.KeybindBtn.Length
                ? _settingsLayout.KeybindBtn[index]
                : Rectangle.Empty;

        private Rectangle GameFaceCheckRect() =>
            _settingsLayout?.GameFace ?? Rectangle.Empty;

        private Rectangle MapCheckRect() =>
            _settingsLayout?.Map ?? Rectangle.Empty;

        private Rectangle LayerCheckRect() =>
            _settingsLayout?.Layer ?? Rectangle.Empty;

        private Rectangle GridCheckRect() =>
            _settingsLayout?.Grid ?? Rectangle.Empty;

        private Rectangle MapRoutesCheckRect() =>
            _settingsLayout?.MapRoutes ?? Rectangle.Empty;

        private Rectangle MapRouteColorsCheckRect() =>
            _settingsLayout?.MapRouteColors ?? Rectangle.Empty;

        private Rectangle ResetSettingsBtnRect() =>
            _settingsLayout?.Reset ?? Rectangle.Empty;

        // ── Карта, слой и дополнительные настройки ───────────────────────────────────
        private ClickableCheckbox _quietCheck;
        private ClickableCheckbox _quietTodayCheck;
        private ClickableStateButton _muteSelectedButton;
        private ClickableStateButton _clearMutedButton;

        private static readonly int[] DepartureAlertSteps = { 5, 10, 15 };
        private static readonly int[] CooldownSteps = { 0, 5, 15, 30, 60, 90 };

        private ClickableCheckbox _gameFaceCheck;
        private ClickableCheckbox _mapCheck;
        private ClickableCheckbox _layerCheck;
        private ClickableCheckbox _gridCheck;
        private ClickableCheckbox _mapRoutesCheck;
        private ClickableCheckbox _mapRouteColorsCheck;

        private Rectangle NotifyPrevRect() =>
            _settingsLayout?.NotifyPrev ?? Rectangle.Empty;

        private Rectangle NotifyNextRect() =>
            _settingsLayout?.NotifyNext ?? Rectangle.Empty;

        private Rectangle QuietCheckRect() =>
            _settingsLayout?.NotifyQuiet ?? Rectangle.Empty;

        private Rectangle QuietTodayRect() =>
            _settingsLayout?.NotifyQuietToday ?? Rectangle.Empty;

        private Rectangle CooldownPrevRect() =>
            _settingsLayout?.NotifyCooldownPrev ?? Rectangle.Empty;

        private Rectangle CooldownNextRect() =>
            _settingsLayout?.NotifyCooldownNext ?? Rectangle.Empty;

        private Rectangle NotifyMuteRect() =>
            _settingsLayout?.NotifyMute ?? Rectangle.Empty;

        private Rectangle NotifyClearRect() =>
            _settingsLayout?.NotifyClear ?? Rectangle.Empty;

        private int AlertMinutesIndex()
        {
            int index = Array.IndexOf(DepartureAlertSteps, _config.DepartureAlertMinutes);
            return index >= 0 ? index : 1;
        }

        private int CooldownIndex()
        {
            int index = Array.IndexOf(CooldownSteps, _config.DepartureAlertCooldownMinutes);
            return index >= 0 ? index : 3;
        }

        private bool HasSelectedNpcs() =>
            _state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0;

        private bool AllSelectedNpcsMuted()
        {
            if (!HasSelectedNpcs()) return false;

            var muted = _config.DepartureAlertMutedNpcs;
            if (muted == null) return false;

            foreach (string npc in _state.SelectedNpcNames)
                if (!muted.Contains(npc)) return false;

            return true;
        }

        private void ToggleSelectedNpcsMuted()
        {
            if (!HasSelectedNpcs()) return;

            bool mute = !AllSelectedNpcsMuted();
            _config.DepartureAlertMutedNpcs ??= new System.Collections.Generic.List<string>();

            foreach (string npc in _state.SelectedNpcNames)
            {
                if (mute)
                {
                    if (!_config.DepartureAlertMutedNpcs.Contains(npc))
                        _config.DepartureAlertMutedNpcs.Add(npc);
                }
                else
                {
                    _config.DepartureAlertMutedNpcs.Remove(npc);
                }
            }

            _saveConfig();
            UpdateSettingsContent();
            RebuildInteractive();
        }

        private void ClearMutedNpcs()
        {
            if (_config.DepartureAlertMutedNpcs == null
                || _config.DepartureAlertMutedNpcs.Count == 0) return;

            _config.DepartureAlertMutedNpcs.Clear();
            _saveConfig();
            UpdateSettingsContent();
            RebuildInteractive();
        }

        private List<string> MutedNpcNames() =>
            (_config.DepartureAlertMutedNpcs ?? new List<string>())
                .Where(n => !string.IsNullOrEmpty(n))
                .Distinct()
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToList();

        private string MuteSelectedLabel()
        {
            int count = _state.SwitchTargetNPC ? _state.SelectedNpcNames.Count : 0;
            if (count == 0) return T("settings.notifications.noSelection");

            return T(AllSelectedNpcsMuted()
                ? "settings.notifications.unmuteSelected"
                : "settings.notifications.muteSelectedCount", new { count });
        }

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
            y += checkRowH + gap;

            layout.RouteHeaderY = y;
            y += headerH;

            layout.RouteColorY = y;
            y += colorRowH;
            layout.PosColorY = y;
            y += colorRowH;

            // «Карта и клетки» — обычная секция с заголовком: все строки видны сразу.
            y += gap;
            layout.VisualsHeaderY = y;
            y += headerH;
            layout.VisualsHintY = y;
            y += lineH + 6;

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

            layout.MapRouteColors = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            layout.Map = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH + gap;

            // Уведомления — такая же секция без сворачивания.
            layout.NotifyHeaderY = y;
            y += headerH;

            layout.NotifyThresholdY = y;
            int arrowY = y + Math.Max(0, (lineH - 24) / 2);
            layout.NotifyNext = new Rectangle(
                SettingsContentRight - 24, arrowY, 24, 24);
            layout.NotifyPrev = new Rectangle(
                layout.NotifyNext.X - 8 - 24, arrowY, 24, 24);
            y += lineH + 12;

            layout.NotifyCooldownY = y;
            int cooldownArrowY = y + Math.Max(0, (lineH - 24) / 2);
            layout.NotifyCooldownNext = new Rectangle(
                SettingsContentRight - 24, cooldownArrowY, 24, 24);
            layout.NotifyCooldownPrev = new Rectangle(
                layout.NotifyCooldownNext.X - 8 - 24, cooldownArrowY, 24, 24);
            y += lineH + 12;

            layout.NotifyQuietToday = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            layout.NotifyQuiet = new Rectangle(
                SettingsContentLeft, y, contentWidth, checkRowH);
            y += checkRowH;

            layout.NotifyMute = new Rectangle(
                SettingsContentLeft, y, contentWidth, actionH);
            y += actionH + 10;

            layout.NotifyMutedHeaderY = y;
            y += lineH + 6;
            layout.NotifyListTop = y;

            var muted = MutedNpcNames();
            if (muted.Count == 0)
            {
                y += lineH;
            }
            else
            {
                y += muted.Count * SettingsNotifyListRowH;
                layout.NotifyClear = new Rectangle(
                    SettingsContentLeft, y + 6, contentWidth, actionH);
                y += actionH + 6;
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
            int muted = _config.DepartureAlertMutedNpcs?.Count ?? 0;

            if (_settingsBuilt
                && _builtTop == frame.Top && _builtBottom == frame.Bottom
                && _builtLeft == frame.Left && _builtRight == frame.Right
                && _builtOffset == _settingsPane.Offset && _builtMuted == muted)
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
            _builtMuted = muted;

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

            _quietCheck = new ClickableCheckbox(
                QuietCheckRect(), T("settings.notifications.quiet"),
                () => _config.QuietMode,
                v =>
                {
                    _config.QuietMode = v;
                    _saveConfig();
                });

            _quietTodayCheck = new ClickableCheckbox(
                QuietTodayRect(), T("settings.notifications.quietToday"),
                () => _state.QuietToday,
                v => _state.QuietToday = v);

            _muteSelectedButton = new ClickableStateButton(
                NotifyMuteRect(), MuteSelectedLabel,
                AllSelectedNpcsMuted,
                ToggleSelectedNpcsMuted);

            _clearMutedButton = new ClickableStateButton(
                NotifyClearRect(), () => T("settings.notifications.clearMuted"),
                () => false, ClearMutedNpcs);

            _gameFaceCheck = new ClickableCheckbox(
                GameFaceCheckRect(), T("settings.gameFaces"),
                !_config.ShowGameFaces,
                v =>
                {
                    _config.ShowGameFaces = !v;
                    _saveConfig();
                });

            _mapCheck = new ClickableCheckbox(
                MapCheckRect(),
                T("settings.mapPreview"),
                _config.ShowMapPreview,
                v =>
                {
                    _config.ShowMapPreview = v;
                    _saveConfig();
                });

            _layerCheck = new ClickableCheckbox(
                LayerCheckRect(),
                T("settings.routeLayer"),
                _config.DrawRoutesOnTop,
                v =>
                {
                    _config.DrawRoutesOnTop = v;
                    _saveConfig();
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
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
                _config.ShowMapRoutes,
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

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void CycleAlertMinutes(int direction)
        {
            int index = UiMath.WrapIndex(AlertMinutesIndex(), direction, DepartureAlertSteps.Length);
            _config.DepartureAlertMinutes = DepartureAlertSteps[index];
            _saveConfig();
        }

        private void CycleCooldown(int direction)
        {
            int index = UiMath.WrapIndex(CooldownIndex(), direction, CooldownSteps.Length);
            _config.DepartureAlertCooldownMinutes = CooldownSteps[index];
            _saveConfig();
        }

        private string CooldownLabel() => _config.DepartureAlertCooldownMinutes <= 0
            ? T("settings.notifications.cooldownOff")
            : T("settings.notifications.minutes",
                new { minutes = _config.DepartureAlertCooldownMinutes });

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

            // Визуал маршрута
            if (SettingsHeaderVisible(layout.RouteHeaderY))
                DrawSettingsHeader(b, T("settings.routeVisual"), layout.RouteHeaderY);

            DrawSettingsColorRow(b, layout.RouteColorY, T("settings.routeColor"),
                isRoute: true, "settings.routeColor.tip");
            DrawSettingsColorRow(b, layout.PosColorY, T("settings.positionColor"),
                isRoute: false, "settings.positionColor.tip");

            // «Карта и клетки» — обычная секция с заголовком, строки видны всегда.
            if (SettingsHeaderVisible(layout.VisualsHeaderY))
                DrawSettingsHeader(b, T("settings.visual.title"), layout.VisualsHeaderY);
            if (SettingsRowVisible(new Rectangle(SettingsContentLeft, layout.VisualsHintY,
                    BoxW - PAD * 2, SettingsLineH)))
                UiText.Draw(b, Game1.smallFont, T("settings.map.hint"),
                    new Rectangle(SettingsContentLeft, layout.VisualsHintY,
                        Math.Max(1, BoxW - PAD * 2), SettingsLineH),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
            DrawSettingsVisuals(b);

            // Уведомления — такая же секция с заголовком.
            if (SettingsHeaderVisible(layout.NotifyHeaderY))
                DrawSettingsHeader(b, T("settings.notifications.title"), layout.NotifyHeaderY);
            DrawSettingsNotifications(b, layout);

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

            int cooldownW = Math.Max(80, CooldownPrevRect().X - 10 - SettingsContentLeft);
            UiText.Draw(b, Game1.smallFont, T("settings.notifications.cooldown"),
                new Rectangle(SettingsContentLeft, layout.NotifyCooldownY,
                    cooldownW, SettingsLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);

            if (SettingsRowVisible(CooldownPrevRect()) && SettingsRowVisible(CooldownNextRect()))
            {
                UiText.Draw(b, Game1.smallFont, CooldownLabel(),
                    new Rectangle(CooldownPrevRect().X - 100, layout.NotifyCooldownY,
                        94, SettingsLineH),
                    UiColors.Ink, UiTextAlign.Right, 1f, false, 0.87f,
                    full => _hoverText = full);

                DrawArrow(b, CooldownPrevRect(), left: true);
                DrawArrow(b, CooldownNextRect(), left: false);
                TipIfHover(b, CooldownPrevRect(), "settings.notifications.cooldown.tip");
                TipIfHover(b, CooldownNextRect(), "settings.notifications.cooldown.tip");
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
                TipIfHover(b, _muteSelectedButton.Bounds, HasSelectedNpcs()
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

            if (CooldownPrevRect().Contains(x, y))
            {
                CycleCooldown(-1);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (CooldownNextRect().Contains(x, y))
            {
                CycleCooldown(+1);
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
