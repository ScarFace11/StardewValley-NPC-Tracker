using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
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
            public Rectangle Compass;
            public Rectangle CompassSelected;
            public int RouteHeaderY;
            public int RouteColorY;
            public int PosColorY;
            public int VisualsHeaderY;
            public Rectangle Layer;
            public Rectangle WorldRoutes;
            public Rectangle Grid;
            public Rectangle MapRoutes;
            public Rectangle MapRouteColors;
            public Rectangle Map;
            public Rectangle NotifyPrev;
            public Rectangle NotifyNext;

            public Rectangle NotifyQuietToday;
            public Rectangle NotifyQuiet;
            public Rectangle NotifyMute;
            public Rectangle NotifyClear;
            public int NotifyHeaderY;
            public int NotifyThresholdY;
            public int NotifyMutedHeaderY;
            public int NotifyListTop;
            public int NetworkHeaderY;
            public Rectangle NetworkRow;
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

        private Rectangle CompassCheckRect() =>
            _settingsLayout?.Compass ?? Rectangle.Empty;

        private Rectangle CompassSelectedCheckRect() =>
            _settingsLayout?.CompassSelected ?? Rectangle.Empty;

        private Rectangle MapCheckRect() =>
            _settingsLayout?.Map ?? Rectangle.Empty;

        private Rectangle LayerCheckRect() =>
            _settingsLayout?.Layer ?? Rectangle.Empty;

        private Rectangle WorldRoutesCheckRect() =>
            _settingsLayout?.WorldRoutes ?? Rectangle.Empty;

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

        private ClickableCheckbox _gameFaceCheck;
        private ClickableCheckbox _compassCheck;
        private ClickableCheckbox _compassSelectedCheck;
        private ClickableCheckbox _mapCheck;
        private ClickableCheckbox _layerCheck;
        private ClickableCheckbox _worldRoutesCheck;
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

        private Rectangle NotifyMuteRect() =>
            _settingsLayout?.NotifyMute ?? Rectangle.Empty;

        private Rectangle NotifyClearRect() =>
            _settingsLayout?.NotifyClear ?? Rectangle.Empty;

        private int AlertMinutesIndex()
        {
            int index = Array.IndexOf(DepartureAlertSteps, _config.DepartureAlertMinutes);
            return index >= 0 ? index : 1;
        }

        private bool AllSelectedNpcsMuted()
        {
            if (!HasSelection) return false;

            var muted = _config.DepartureAlertMutedNpcs;
            if (muted == null) return false;

            foreach (string npc in _state.SelectedNpcNames)
                if (!muted.Contains(npc)) return false;

            return true;
        }

        private void ToggleSelectedNpcsMuted()
        {
            if (!HasSelection) return;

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
            int count = HasSelection ? _state.SelectedNpcNames.Count : 0;
            if (count == 0) return T("settings.notifications.noSelection");

            return T(AllSelectedNpcsMuted()
                ? "settings.notifications.unmuteSelected"
                : "settings.notifications.muteSelectedCount", new { count });
        }

        // ── Сеть ───────────────────────────────────────────────────────────────

        /// <summary>Состояние синхронизации маршрутов берётся из того же делегата, что передал ModEntry.</summary>
        private RouteSyncState CurrentSyncState() =>
            _syncState?.Invoke() ?? RouteSyncState.Singleplayer;

        private string SyncStateLabel(RouteSyncState state) =>
            state switch
            {
                RouteSyncState.WaitingForHost    => T("settings.network.waiting"),
                RouteSyncState.Synced            => T(StardewModdingAPI.Context.IsMainPlayer
                    ? "settings.network.hostSynced" : "settings.network.synced"),
                RouteSyncState.Fallback          => T("settings.network.fallback"),
                RouteSyncState.VersionMismatch   => T("settings.network.versionMismatch"),
                RouteSyncState.SnapshotTooLarge  => T("settings.network.snapshotTooLarge"),
                RouteSyncState.SendFailed        => T("settings.network.sendFailed"),
                _                                => T("settings.network.waiting")
            };

    }
}
