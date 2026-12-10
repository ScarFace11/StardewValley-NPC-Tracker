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
    /// <summary>Вкладка «NPC»: поиск, фильтры, сортировка и список жителей с локацией и статусом.</summary>
    public partial class TrackingMenu
    {
        // ── Layout constants ──────────────────────────────────────────────────────────
        private int CTRL_H         => UiMetrics.ControlH;
        private int MOD_BTN_H      => UiMetrics.ControlH;
        private const int SEARCH_ICON_SIZE = 20;
        private const int EMPTY_ICON_SIZE  = 32;
        private int AVATAR_SIZE    => UiMetrics.AvatarSize;
        private int FOOTER_H       => UiMetrics.FooterH;
        private const int NPC_SORT_MODES = 3;

        // Фильтры раскрываются ниже кнопки; лишнее уезжает под панель и доступно прокруткой.
        private int NPC_SETTINGS_CHECK_H   => Math.Max(32, UiMetrics.SmallLineH + 6);
        private int NPC_SETTINGS_CHECK_STEP => Math.Max(40, NPC_SETTINGS_CHECK_H + 8);

        // Один цвет для наведения, клавиатурного фокуса и выбранных строк.

        // Список прокручивается через общую полосу вкладок.
        private readonly ScrollPane _npcPane = new ScrollPane();

        /// <summary>Позиция списка в строках; смещение и клампинг живут в общей панели.</summary>
        private int _npcScrollOffset
        {
            get => _npcPane.Offset;
            set => _npcPane.SetOffset(value);
        }

        // ── Element positions ─────────────────────────────────────────────────────────
        private static float MeasureSmall(string text) =>
            UiMeasure.Width(Game1.smallFont, text);

        private int ResetBtnW => MathHelper.Clamp(
            (int)MeasureSmall(T("npc.reset")) + 26,
            96,
            Math.Max(96, Frame.Width / 2));

        // В полосе под списком одна кнопка — снять выбор со всех NPC.
        private string NpcSelectionButtonLabel => T("npc.reset");

        private string NpcSelectionButtonTip => T("npc.reset.tip");

        /// <summary>Список прокручивается, когда строк больше высоты списка.</summary>
        private bool NpcListScrollable => _npcPane.Scrollable;

        /// <summary>Шаг колеса над списком в строках: одна страница колеса из общего шага.</summary>
        private int NpcWheelRows => Math.Max(1, ScrollPane.Step / Math.Max(1, NPC_ROW_H));

        // Верхняя строка идёт от общего верха контента, как на остальных вкладках.
        private int NpcTop => Frame.Top;

        // Один вертикальный отступ между блоками шапки: поиск, фильтр и счётчик не слипаются.
        private int NpcBlockGap => Math.Max(12, UiMetrics.Gap + 4);

        // Сброс живёт в полосе под списком: шапке он больше не мешает, а поиск занимает всю строку.
        private int ResetBtnH => Math.Max(32, UiMetrics.SmallH + 6);

        /// <summary>Полоса под списком: слева подсказка, справа кнопка сброса.</summary>
        private Rectangle NpcSelectionStripRect() =>
            new Rectangle(Frame.Left, NpcSettingsBtnBaseRect().Y - 44, Frame.Width,
                Math.Max(ResetBtnH, UiMetrics.SmallLineH + 4));

        private Rectangle NpcResetBtnRect()
        {
            var strip = NpcSelectionStripRect();
            return new Rectangle(Frame.Right - ResetBtnW,
                strip.Y + (strip.Height - ResetBtnH) / 2, ResetBtnW, ResetBtnH);
        }

        private Rectangle NpcSearchRect() =>
            new Rectangle(Frame.Left, NpcTop, Frame.Width, CTRL_H);

        /// <summary>Крестик очистки внутри поля поиска.</summary>
        private Rectangle NpcSearchClearRect() => UiSearchField.ClearRect(NpcSearchRect());

        private int NpcFilterY => NpcTop + CTRL_H + NpcBlockGap;

        private Rectangle NpcModBtnRect() =>
            new Rectangle(Frame.Left, NpcFilterY, Frame.Width, MOD_BTN_H);

        // Кнопка остаётся на месте; настройки открываются плашкой поверх списка.
        private int NpcSettingsBaseY => BY + BoxH - PAD - FOOTER_H;
        private Rectangle NpcSettingsBtnBaseRect() =>
            new Rectangle(Frame.Left, NpcSettingsBaseY, Frame.Width, FOOTER_H);
        private Rectangle NpcSettingsBtnRect() => NpcSettingsBtnBaseRect();

        // Фильтры — отдельная плашка поверх списка, без второй прокрутки.
        private int NpcSettingsHeaderH => Math.Max(52, UiMetrics.DialogueLineH + 12);

        private Rectangle NpcSettingsPanelRect()
        {
            int width = Math.Min(380, Frame.Width);
            int height = NpcSettingsHeaderH + NPC_SETTINGS_CHECK_STEP * NpcSettingsCheckCount + 10;
            int y = Math.Max(Frame.Top, NpcSettingsBtnBaseRect().Y - height - 8);
            return new Rectangle(Frame.Left + (Frame.Width - width) / 2, y, width, height);
        }

        private Rectangle NpcSettingsCheckRect(int index)
        {
            var panel = NpcSettingsPanelRect();
            return new Rectangle(panel.X + 16, panel.Y + NpcSettingsHeaderH
                + index * NPC_SETTINGS_CHECK_STEP, panel.Width - 32, NPC_SETTINGS_CHECK_H);
        }

        // «Только проблемные» — инструмент разработчика: в обычной сборке его нет.
#if DEBUG
        private int NpcSettingsCheckCount => 3;
#else
        private int NpcSettingsCheckCount => 2;
#endif

        private Rectangle NpcAvailableCheckRect() => NpcSettingsCheckRect(0);
        private Rectangle NpcHideNoRouteCheckRect() => NpcSettingsCheckRect(1);
#if DEBUG
        private Rectangle NpcOnlyIssuesCheckRect() => NpcSettingsCheckRect(2);
#endif

        private int NpcCountY  => NpcFilterY + MOD_BTN_H + NpcBlockGap;
        private int NpcListY   => NpcCountY + Math.Max(56, UiMetrics.DialogueLineH + 20);
        // Под списком остаётся полоса подсказки: строка не должна печататься поверх неё.
        private int NpcListBottomY => NpcSettingsBtnBaseRect().Y - 44;

        // Ширина списка не зависит от появления полосы: место под неё зарезервировано рамкой.
        private int NpcListWidth => Frame.Width;

        private Rectangle NpcRowRect(int visualIdx, int listW) =>
            new Rectangle(Frame.Left, NpcListY + visualIdx * NPC_ROW_H,
                listW, NPC_ROW_H - 6);

        /// <summary>Область списка: жёлоб прижимается к правому краю панели, как на остальных вкладках.</summary>
        private Rectangle NpcScrollArea => new Rectangle(Frame.Left, NpcListY,
            Frame.Panel.Right - Frame.Left, Math.Max(1, NpcListBottomY - NpcListY));

        private bool NpcRowVisible(Rectangle row) =>
            row.Y >= NpcListY && row.Bottom <= NpcListBottomY;

        // ── Состояние списка ──────────────────────────────────────────────────────────
        private NpcTableModel _npcTable;
        private bool _npcSettingsOpen;
        private ClickableCheckbox _npcAvailableCheck;
        private ClickableCheckbox _npcHideNoRouteCheck;
#if DEBUG
        private ClickableCheckbox _npcOnlyIssuesCheck;
#endif
        private int  _npcKeyboardIndex = -1;
        private bool _npcKeyboardActive;

        // Один список на мышь, клавиатуру и геймпад: фильтр модов и режим сортировки.
        private enum NpcDropdownKind { None, Mod, Sort }

        // Полные названия модов: в поле и строках они усечены, а подсказка расшифровывает.
        private List<string> _modFilterValues = new List<string>();

        private NpcDropdownKind _npcDropdown;
        private int _npcDropdownIndex;
        private int _npcDropdownScroll;
        private readonly List<string> _npcDropdownValues = new List<string>();

        private string NpcSortLabel => _npcTable?.SortLabel ?? string.Empty;

        // Ширина по самой длинной подписи режима: кнопка не сужается и не растёт при смене сортировки.
        private int NpcSortBtnW
        {
            get
            {
                float widest = 0f;
                foreach (string key in NpcTableModel.SortKeys)
                    widest = Math.Max(widest, MeasureSmall(T(key)));
                return Math.Min((int)Math.Ceiling(widest) + 34, Frame.Width);
            }
        }

        private Rectangle NpcSortBtnRect()
        {
            int w = NpcSortBtnW;
            int h = Math.Max(36, UiMetrics.SmallH + 14);

            // Кнопка выравнивается по центру строки счётчика, иначе они висят на разной высоте.
            int textH = (int)Math.Round(Game1.dialogueFont.MeasureString("A").Y);
            int y = NpcCountY + Math.Max(0, (textH - h) / 2);

            return new Rectangle(Frame.Right - w, y, w, h);
        }


        // ── Filter rebuild ───────────────────────────────────────────────────────────

        private void RebuildNpcFilter()
        {
            _npcTable.Rebuild();

            // Состав списка изменился: мерим его здесь, а не в отрисовке.
            _npcPane.Measure(_npcTable.FilteredNpcs.Count, NpcVisibleRows);
            // Подсветка клавиатуры не включается сама: рамка появляется после первой стрелки.
            _npcKeyboardIndex = _npcTable.FilteredNpcs.Count == 0 || _npcKeyboardIndex < 0
                ? -1
                : Math.Min(_npcKeyboardIndex, _npcTable.FilteredNpcs.Count - 1);

            EnsureNpcSettingsChecks();
            SyncModFilterValues();
            // Состав списка изменился: регионы фокуса и их подсказки строятся заново.
            RebuildInteractive();
        }

        private void EnsureNpcSettingsChecks()
        {
            bool ready = _npcAvailableCheck != null && _npcHideNoRouteCheck != null;
#if DEBUG
            ready = ready && _npcOnlyIssuesCheck != null;
#endif
            if (ready) return;
            BuildNpcSettingsChecks();
        }

        private void BuildNpcSettingsChecks()
        {
            _npcAvailableCheck = new ClickableCheckbox(
                NpcSettingsCheckRect(0), T("npc.filter.available"),
                () => _npcTable.AvailableOnly,
                v =>
                {
                    _npcTable.AvailableOnly = v;
                    _npcTable.ModFilter = null;
                    _npcScrollOffset = 0;
                    SaveNpcFilters();
                    RebuildNpcFilter();
                    RebuildInteractive();
                });

            _npcHideNoRouteCheck = new ClickableCheckbox(
                NpcSettingsCheckRect(1), T("npc.filter.hideNoRoute"),
                () => _npcTable.HideNoRoute,
                v =>
                {
                    _npcTable.HideNoRoute = v;
                    _npcScrollOffset = 0;
                    SaveNpcFilters();
                    RebuildNpcFilter();
                    RebuildInteractive();
                });

#if DEBUG
            _npcOnlyIssuesCheck = new ClickableCheckbox(
                NpcOnlyIssuesCheckRect(), T("npc.filter.onlyIssues"),
                () => _npcTable.OnlyIssues,
                v =>
                {
                    _npcTable.OnlyIssues = v;
                    _npcScrollOffset = 0;
                    SaveNpcFilters();
                    RebuildNpcFilter();
                    RebuildInteractive();
                });
#endif
        }

        /// <summary>Фильтры вкладки NPC сохраняются в config.json и восстанавливаются при запуске.</summary>
        private void SaveNpcFilters()
        {
            _config.NpcAvailableOnly = _state.NpcAvailableOnly;
            _config.NpcHideNoRoute = _state.NpcHideNoRoute;
#if DEBUG
            _config.NpcOnlyIssues = _state.NpcOnlyIssues;
#endif
            _config.NpcSortMode = _state.NpcSortMode;
            _saveConfig();
        }

        /// <summary>Собирает пункты фильтра модов: «Все моды» и группы из реестра.</summary>
        private void SyncModFilterValues()
        {
            var values = new List<string> { T("npc.filter.allMods") };
            values.AddRange(_npcTable.ModGroups);

            if (_modFilterValues.SequenceEqual(values)) return;

            _modFilterValues = values;
        }

        /// <summary>Подпись текущего фильтра в поле: «Все моды» или выбранный мод.</summary>
        private string ModFilterLabel()
        {
            int index = _npcTable.ModFilter == null
                ? 0 : _modFilterValues.IndexOf(_npcTable.ModFilter);
            if (index < 0) index = 0;

            return index < _modFilterValues.Count ? _modFilterValues[index] : string.Empty;
        }


    }
}
