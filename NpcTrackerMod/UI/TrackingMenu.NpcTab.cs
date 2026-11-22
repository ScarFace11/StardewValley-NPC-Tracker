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
        private static readonly Color NpcRowFrameColor = new Color(214, 164, 50);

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
        private Rectangle NpcSearchClearRect()
        {
            var search = NpcSearchRect();
            const int size = 24;
            return new Rectangle(search.Right - 32, search.Y + (search.Height - size) / 2,
                size, size);
        }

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
            int height = NpcSettingsHeaderH + NPC_SETTINGS_CHECK_STEP * 4 + 10;
            int y = Math.Max(Frame.Top, NpcSettingsBtnBaseRect().Y - height - 8);
            return new Rectangle(Frame.Left + (Frame.Width - width) / 2, y, width, height);
        }

        private Rectangle NpcSettingsCheckRect(int index)
        {
            var panel = NpcSettingsPanelRect();
            return new Rectangle(panel.X + 16, panel.Y + NpcSettingsHeaderH
                + index * NPC_SETTINGS_CHECK_STEP, panel.Width - 32, NPC_SETTINGS_CHECK_H);
        }

        private Rectangle NpcAvailableCheckRect() => NpcSettingsCheckRect(0);
        private Rectangle NpcHideNoRouteCheckRect() => NpcSettingsCheckRect(1);
        private Rectangle NpcOnlyIssuesCheckRect() => NpcSettingsCheckRect(2);
        private Rectangle NpcSelectedFirstCheckRect() => NpcSettingsCheckRect(3);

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
        private ClickableCheckbox _npcOnlyIssuesCheck;
        private ClickableCheckbox _npcSelectedFirstCheck;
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
            if (_npcAvailableCheck != null && _npcHideNoRouteCheck != null
                && _npcOnlyIssuesCheck != null && _npcSelectedFirstCheck != null) return;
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
                    RebuildNpcFilter();
                    RebuildInteractive();
                });

            _npcOnlyIssuesCheck = new ClickableCheckbox(
                NpcOnlyIssuesCheckRect(), T("npc.filter.onlyIssues"),
                () => _npcTable.OnlyIssues,
                v =>
                {
                    _npcTable.OnlyIssues = v;
                    _npcScrollOffset = 0;
                    RebuildNpcFilter();
                    RebuildInteractive();
                });

            _npcSelectedFirstCheck = new ClickableCheckbox(
                NpcSelectedFirstCheckRect(), T("npc.filter.selectedFirst"),
                () => _npcTable.SelectedFirst,
                v =>
                {
                    _npcTable.SelectedFirst = v;
                    RebuildNpcFilter();
                    RebuildInteractive();
                });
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

        // ── Список фильтра и сортировки: мышь, клавиатура и геймпад ───────────────────

        private Rectangle NpcDropdownFieldRect() =>
            _npcDropdown == NpcDropdownKind.Mod ? NpcModBtnRect() : NpcSortBtnRect();

        private Rectangle NpcDropdownRect() =>
            DropdownListRect(NpcDropdownFieldRect(), _npcDropdownValues.Count);

        private int NpcDropdownVisibleRows() => DropdownVisibleRows(NpcDropdownRect());

        private int NpcDropdownMaxScroll =>
            UiMath.ScrollMax(_npcDropdownValues.Count, NpcDropdownVisibleRows());

        /// <summary>Открывает список под полем и тем же действием закрывает его.</summary>
        private void ToggleNpcDropdown(NpcDropdownKind kind)
        {
            if (_npcDropdown == kind)
            {
                CloseNpcDropdown();
                return;
            }

            _npcDropdown = kind;
            _npcDropdownValues.Clear();

            if (kind == NpcDropdownKind.Mod)
            {
                SyncModFilterValues();
                _npcDropdownValues.AddRange(_modFilterValues);
                _npcDropdownIndex = _npcTable.ModFilter == null
                    ? 0 : Math.Max(0, _modFilterValues.IndexOf(_npcTable.ModFilter));
            }
            else
            {
                foreach (string key in NpcTableModel.SortKeys)
                    _npcDropdownValues.Add(T(key));
                _npcDropdownIndex = _npcTable.SortMode;
            }

            _npcDropdownIndex = MathHelper.Clamp(_npcDropdownIndex, 0,
                Math.Max(0, _npcDropdownValues.Count - 1));
            EnsureNpcDropdownVisible();
            RebuildInteractive();
        }

        private void CloseNpcDropdown()
        {
            if (_npcDropdown == NpcDropdownKind.None) return;

            _npcDropdown = NpcDropdownKind.None;
            _npcDropdownValues.Clear();
            _npcDropdownScroll = 0;
            RebuildInteractive();
        }

        private void MoveNpcDropdown(int delta)
        {
            if (_npcDropdown == NpcDropdownKind.None || _npcDropdownValues.Count == 0) return;

            _npcDropdownIndex = UiMath.WrapIndex(_npcDropdownIndex, delta, _npcDropdownValues.Count);
            EnsureNpcDropdownVisible();
            Game1.playSound("smallSelect");
        }

        /// <summary>Держит подсвеченную строку в видимой части раскрытого списка.</summary>
        private void EnsureNpcDropdownVisible()
        {
            int visible = NpcDropdownVisibleRows();
            if (_npcDropdownIndex < _npcDropdownScroll) _npcDropdownScroll = _npcDropdownIndex;
            else if (_npcDropdownIndex >= _npcDropdownScroll + visible)
                _npcDropdownScroll = _npcDropdownIndex - visible + 1;

            _npcDropdownScroll = UiMath.ClampScroll(_npcDropdownScroll,
                _npcDropdownValues.Count, visible);
        }

        /// <summary>Применяет пункт списка: фильтр модов или режим сортировки.</summary>
        private void ApplyNpcDropdown(int index)
        {
            if (_npcDropdown == NpcDropdownKind.None || index < 0 || index >= _npcDropdownValues.Count)
                return;

            if (_npcDropdown == NpcDropdownKind.Mod)
            {
                // Первый пункт — «все моды»: фильтр снимается.
                string mod = index == 0 ? null : _npcTable.ModGroups[index - 1];
                _npcTable.ModFilter = mod;
                _npcTable.AvailableOnly = false;
            }
            else
            {
                _npcTable.SortMode = index;
            }

            _npcDropdown = NpcDropdownKind.None;
            _npcDropdownValues.Clear();
            _npcDropdownScroll = 0;
            RebuildNpcFilter();
        }

        /// <summary>Клик по открытому списку: строка выбирает, клик мимо закрывает.</summary>
        private bool ClickNpcDropdown(int x, int y)
        {
            if (_npcDropdown == NpcDropdownKind.None) return false;

            var list = NpcDropdownRect();
            if (list.Contains(x, y))
            {
                int row = (y - list.Y - 4) / STEP_ROUTE_ROW_H;
                int index = _npcDropdownScroll + row;
                if (row >= 0 && row < NpcDropdownVisibleRows() && index < _npcDropdownValues.Count)
                    ApplyNpcDropdown(index);
                return true;
            }

            CloseNpcDropdown();
            return true;
        }

        /// <summary>Стрелки, Enter и Esc внутри списка, открытого фокусом.</summary>
        private bool HandleNpcDropdownKey(Microsoft.Xna.Framework.Input.Keys key)
        {
            if (_npcDropdown == NpcDropdownKind.None) return false;

            switch (key)
            {
                case Microsoft.Xna.Framework.Input.Keys.Up:
                    MoveNpcDropdown(-1);
                    return true;
                case Microsoft.Xna.Framework.Input.Keys.Down:
                    MoveNpcDropdown(+1);
                    return true;
                case Microsoft.Xna.Framework.Input.Keys.Enter:
                case Microsoft.Xna.Framework.Input.Keys.Space:
                    ApplyNpcDropdown(_npcDropdownIndex);
                    return true;
                case Microsoft.Xna.Framework.Input.Keys.Escape:
                    CloseNpcDropdown();
                    return true;
                case Microsoft.Xna.Framework.Input.Keys.Tab:
                    // Tab уводит фокус с поля: список больше не к чему привязать.
                    CloseNpcDropdown();
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>Строки открытого списка участвуют в геймпад-навигации, как списки Routes.</summary>
        private void AddNpcDropdownInteractive()
        {
            if (_npcDropdown == NpcDropdownKind.None) return;

            var list = NpcDropdownRect();
            for (int row = 0; row < NpcDropdownVisibleRows(); row++)
            {
                int index = _npcDropdownScroll + row;
                if (index >= _npcDropdownValues.Count) break;

                int idx = index;
                _interactive.Add((DropdownRowRect(list, row), () => ApplyNpcDropdown(idx),
                    _npcDropdownValues[index]));
            }
        }

        /// <summary>Раскрытый фокусом список поверх строк: та же плашка, что у списков мыши.</summary>
        private void DrawNpcDropdown(SpriteBatch b)
        {
            if (_npcDropdown == NpcDropdownKind.None || _npcDropdownValues.Count == 0) return;

            var list = NpcDropdownRect();
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = NpcDropdownVisibleRows();
            _npcDropdownScroll = UiMath.ClampScroll(_npcDropdownScroll,
                _npcDropdownValues.Count, rows);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            for (int row = 0; row < rows; row++)
            {
                int index = _npcDropdownScroll + row;
                if (index >= _npcDropdownValues.Count) break;

                var rect = DropdownRowRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;

                if (index == _npcDropdownIndex)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (rect.Contains(mouse))
                    UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                string full = _npcDropdownValues[index];
                string shown = UiText.Fit(Game1.smallFont, full, Math.Max(20, rect.Width - 16));
                UiText.Draw(b, Game1.smallFont, shown, rect,
                    UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);

                // Обрезанную строку подсказка показывает целиком, как поле фильтра.
                if (shown != full && rect.Contains(mouse)) _hoverText = full;
            }

            int maxScroll = NpcDropdownMaxScroll;
            if (maxScroll <= 0) return;

            var track = StepNpcDropdownScrollTrack(list);
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height, _npcDropdownValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH, _npcDropdownScroll, maxScroll);
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
        }

        // ── Draw ─────────────────────────────────────────────────────────────────────

        private void DrawNpcTab(SpriteBatch b)
        {
            DrawSearchBox(b);
            DrawResetButton(b);
            DrawNpcCount(b);
            DrawSortButton(b);
            DrawNpcList(b);
            DrawNpcSettings(b);
            DrawScrollbar(b);

            // Поле фильтра и раскрытый список рисуются поверх строк NPC.
            DrawModFilterField(b);
            DrawNpcDropdown(b);
        }

        private void DrawSearchBox(SpriteBatch b)
        {
            var rect = NpcSearchRect();

            // Поле поиска — светлая плашка меню, текст — нативный smallFont, как у полей ввода игры.
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                rect.X, rect.Y, rect.Width, rect.Height,
                _searchFocused ? Color.White : new Color(244, 236, 220), 0.72f, false);

            bool empty = string.IsNullOrEmpty(_npcTable.Search);
            // Курсор мигает раз в полсекунды — как в текстовых полях самой игры.
            bool cursorOn = (int)(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 500) % 2 == 0;

            // Справа поле уступает крестику очистки; слева текст начинается без значка.
            int textX = rect.X + 12;
            int textW = Math.Max(1, rect.Right - 44 - textX);
            var font  = Game1.smallFont;
            int textY = rect.Y + (int)((rect.Height - font.MeasureString("A").Y) / 2f);

            if (empty && !_searchFocused)
            {
                b.DrawString(font, T("npc.search.placeholder"), new Vector2(textX, textY),
                    new Color(122, 104, 82), 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);
            }
            else
            {
                // Поле показывает хвост строки: введённое остаётся у курсора, а не тонет в многоточии.
                string shown = SearchTextTail(font,
                    _npcTable.Search + (_searchFocused && cursorOn ? "|" : ""), textW);
                b.DrawString(font, shown, new Vector2(textX, textY),
                    new Color(64, 46, 26), 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);
            }

            if (!empty)
                b.Draw(Game1.mouseCursors, NpcSearchClearRect(),
                    new Rectangle(337, 494, 12, 12), Color.White);

            // Подсказка по полю: что именно ищется.
            if (_hoverText == null && !_searchFocused
                && rect.Contains(Game1.getMouseX(), Game1.getMouseY()))
                _hoverText = T("npc.search.tip");
        }

        /// <summary>Хвост строки, который влезает в поле: старое уезжает влево без многоточия.</summary>
        private static string SearchTextTail(SpriteFont font, string text, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0f) return text;
            if (font.MeasureString(text).X <= maxWidth) return text;

            int start = text.Length - 1;
            while (start > 0 && font.MeasureString(text.Substring(start - 1)).X <= maxWidth)
                start--;

            return text.Substring(start);
        }

        /// <summary>Поле фильтра модов: то же раскрывающееся поле, что у списка NPC на маршрутах.</summary>
        private void DrawModFilterField(SpriteBatch b)
        {
            var field = NpcModBtnRect();
            string label = ModFilterLabel();
            DrawPlainDropField(b, field, label);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (!field.Contains(mouse)) return;

            // Обрезанную подпись подсказка показывает полным названием мода.
            if (label != UiText.Fit(Game1.smallFont, label, field.Width - 68))
                _hoverText = label;
        }

        private void DrawNpcSettings(SpriteBatch b)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            var button = NpcSettingsBtnRect();
            bool hover = button.Contains(mouse);

            UiTheme.DrawButton(b, button, T("npc.settings"), hover,
                hover ? UiColors.Gold : UiColors.Ink);
            if (hover) _hoverText = T("npc.settings.tip");

            if (!_npcSettingsOpen) return;

            // Плашка настроек рисуется поверх списка: отдельная прокрутка не нужна.
            var panel = NpcSettingsPanelRect();
            UiTheme.DrawPanel(b, panel);
            DrawGroupHeader(b, T("npc.settings.title"), panel.X + 16, panel.Y + 10);

            EnsureNpcSettingsChecks();
            _npcAvailableCheck?.Draw(b);
            _npcHideNoRouteCheck?.Draw(b);
            _npcOnlyIssuesCheck?.Draw(b);
            _npcSelectedFirstCheck?.Draw(b);

            if (_npcAvailableCheck != null
                && _npcAvailableCheck.ContainsPoint(mouse.X, mouse.Y))
                _hoverText = T("npc.filter.available.tip");
            if (_npcHideNoRouteCheck != null
                && _npcHideNoRouteCheck.ContainsPoint(mouse.X, mouse.Y))
                _hoverText = T("npc.filter.hideNoRoute.tip");
            if (_npcOnlyIssuesCheck != null
                && _npcOnlyIssuesCheck.ContainsPoint(mouse.X, mouse.Y))
                _hoverText = T("npc.filter.onlyIssues.tip");
            if (_npcSelectedFirstCheck != null
                && _npcSelectedFirstCheck.ContainsPoint(mouse.X, mouse.Y))
                _hoverText = T("npc.filter.selectedFirst.tip");
        }

        private void DrawNpcCount(SpriteBatch b)
        {
            int total = _registry.TotalNpcList.Count;
            int shown = _npcTable.FilteredNpcs.Count;
            bool filtered = _npcTable.ModFilter != null || !string.IsNullOrEmpty(_npcTable.Search)
                || _npcTable.AvailableOnly || _npcTable.HideNoRoute || _npcTable.OnlyIssues;

            string text = filtered
                ? T("npc.countFiltered", new { shown, total })
                : T("npc.count", new { count = total });

            // Счётчик — заголовок секции крупным шрифтом, как «Игрок:» в ванильных меню.
            int reserved = NpcSortBtnW + 12;
            int countH = (int)Math.Ceiling(Game1.dialogueFont.MeasureString("Ag").Y);
            UiText.Draw(b, Game1.dialogueFont, text,
                new Rectangle(Frame.Left, NpcCountY,
                    Math.Max(0, Frame.Width - reserved), countH),
                UiColors.Ink, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        private void DrawSortButton(SpriteBatch b)
        {
            var rect  = NpcSortBtnRect();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            bool hover = rect.Contains(mouse);

            // Сортировка — такая же деревянная кнопка, как остальные элементы меню.
            string full  = NpcSortLabel;
            string label = UiText.Fit(Game1.smallFont, full, rect.Width - 28);

            UiTheme.DrawButton(b, rect, label, hover,
                hover ? UiColors.Gold : UiColors.Ink);

            // Подпись режима уже на кнопке: отдельная подсказка только мешает.
        }

        private void DrawNpcList(SpriteBatch b)
        {
            int listW = NpcListWidth;
            int end = Math.Min(_npcScrollOffset + NpcVisibleRows, _npcTable.FilteredNpcs.Count);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            // Плашка фильтров и открытый список модов накрывают список: строки под ними не подсвечиваются.
            bool covered = _npcSettingsOpen || _npcDropdown != NpcDropdownKind.None;

            for (int i = _npcScrollOffset; i < end; i++)
            {
                string npc = _npcTable.FilteredNpcs[i];
                bool selected = NpcRowSelected(i);
                var row = NpcRowRect(i - _npcScrollOffset, listW);

                // Строка ушла под шапку или под кнопку настроек — не рисуем её поверх соседей.
                if (!NpcRowVisible(row))
                    continue;

                bool hovered = !covered && row.Contains(mouse);

                // Соседние выбранные строки получают одну общую рамку: внутренние края не рисуются.
                if (selected && (i == _npcScrollOffset || !NpcRowSelected(i - 1)))
                {
                    int last = i;
                    while (last + 1 < end && NpcRowSelected(last + 1)
                        && NpcRowVisible(NpcRowRect(last + 1 - _npcScrollOffset, listW)))
                        last++;

                    var firstRow = NpcRowRect(i - _npcScrollOffset, listW);
                    var lastRow = NpcRowRect(last - _npcScrollOffset, listW);
                    var group = new Rectangle(firstRow.X, firstRow.Y, firstRow.Width,
                        lastRow.Bottom - firstRow.Y);

                    UiTheme.DrawRowFill(b, group, Color.Wheat * 0.7f);
                    UiTheme.DrawRowFrame(b, group, NpcRowFrameColor);
                }
                else if (!selected && (hovered
                    || (_npcKeyboardActive && i == _npcKeyboardIndex)))
                {
                    // Наведение и клавиатура используют ту же рамку, что и выбранные строки.
                    if (hovered)
                        UiTheme.DrawRowFill(b, row, Color.Wheat * 0.35f);
                    UiTheme.DrawRowFrame(b, row, NpcRowFrameColor);
                }

                bool hasInfo = _npcTable.TryGetInfo(npc, out var info);
                const int rightReserve = 4;

                // Метки: приблизительное расписание, очередь и отсутствующий маршрут.
                bool approx = _registry.ApproximatePaths.Contains(npc);
                bool noRoute = !_npcTable.HasRoute(npc);
                string issue = _npcTable.DescribeIssue(npc);
                bool hasIssue = !string.IsNullOrEmpty(issue);
                bool amber = approx || (_npcTable.GetIssue(npc)
                    & (NpcScheduleIssue.ConditionUnverified | NpcScheduleIssue.TokenSkipped)) != 0;

                // Правую колонку меряем первой: имя не должно на неё заезжать.
                string locFull = hasInfo ? info.Label : string.Empty;

                float locMaxW = MathHelper.Clamp(listW * 0.52f, 90, Math.Max(90, listW - 248));
                string locShown = string.IsNullOrEmpty(locFull)
                    ? string.Empty
                    : UiText.Fit(Game1.smallFont, locFull, locMaxW);

                float locW = string.IsNullOrEmpty(locShown)
                    ? 0
                    : Game1.smallFont.MeasureString(locShown).X + rightReserve;

                int contentX = row.X + 12;

                var avaRect = new Rectangle(contentX, row.Y + (row.Height - AVATAR_SIZE) / 2,
                    AVATAR_SIZE, AVATAR_SIZE);

                // Лицо или портрет — по настройке; без портрета всегда голова из спрайта.
                var frame = new Rectangle(avaRect.X, avaRect.Y, AVATAR_SIZE, AVATAR_SIZE);
                _npcTable.TryGetPortrait(npc, out Texture2D portrait);
                bool hasAvatar = NpcAvatarDraw.TryDraw(b, _npcTable.FindNpc(npc), portrait, frame,
                    preferPortrait: !_config.ShowGameFaces);

                if (!hasAvatar)
                {
                    string initial = npc.Length > 0 ? npc.Substring(0, 1).ToUpperInvariant() : "?";
                    var    label   = Game1.dialogueFont.MeasureString(initial);
                    DrawTextScaled(b, Game1.dialogueFont, initial,
                        new Vector2(frame.X + (frame.Width - label.X) / 2f,
                                    frame.Y + (frame.Height - label.Y) / 2f),
                        1f, new Color(170, 132, 82));
                }

                // Мягкая рамка: светлая линия и тень снизу вместо жёсткого квадрата.
                contentX = avaRect.Right + 12;

                float nameMaxW = row.Right - 12 - locW - contentX;
                if (hasIssue) nameMaxW -= 18;
                if (nameMaxW < 70) nameMaxW = 70;

                string nameShown = UiText.Fit(Game1.dialogueFont, npc, nameMaxW);
                float nameY = row.Y +
                    (row.Height - Game1.dialogueFont.MeasureString("A").Y) / 2f;

                b.DrawString(Game1.dialogueFont, nameShown,
                    new Vector2((int)contentX, (int)nameY),
                    selected ? new Color(64, 36, 10) : UiColors.Ink,
                    0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

                // Вопросик после имени: янтарный — условие/токен, серый — маршрута нет.
                if (hasIssue)
                {
                    float markX = contentX + Game1.dialogueFont.MeasureString(nameShown).X + 6;
                    float markY = nameY + (Game1.dialogueFont.MeasureString("A").Y
                        - Game1.smallFont.MeasureString("?").Y) / 2f;
                    b.DrawString(Game1.smallFont, "?",
                        new Vector2((int)markX, (int)markY),
                        amber ? new Color(176, 120, 20) : new Color(120, 104, 88),
                        0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
                }

                // Название мода и причина остаются только в подсказке строки.
                string source = _registry.NpcModSource.TryGetValue(npc, out string src) ? src : null;

                if (!string.IsNullOrEmpty(locShown))
                {
                    float locX = row.Right - 12 - rightReserve -
                        Game1.smallFont.MeasureString(locShown).X;
                    float locY = row.Y +
                        (row.Height - Game1.smallFont.MeasureString("A").Y) / 2f;

                    b.DrawString(Game1.smallFont, locShown,
                        new Vector2((int)locX, (int)locY),
                        selected ? new Color(74, 48, 22) : new Color(96, 74, 52),
                        0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
                }

                // Подсказка есть у каждой строки, но без повтора того, что уже видно.
                if (hovered && _npcDropdown == NpcDropdownKind.None)
                {
                    string next = ScheduleDisplayHelper.GetNextDestinationLabel(_npcTable.FindNpc(npc), _i18n);

                    string error = _npcTable.LastBuildErrorNpc == npc
                        ? _npcTable.LastBuildError : null;
                    _hoverText = BuildNpcRowTip(npc, locFull, source, next, approx,
                        noRoute, issue, error);
                }

            }

            if (_npcTable.FilteredNpcs.Count == 0)
            {
                string msg = _registry.TotalNpcList.Count == 0
                    ? T("npc.empty.waitForDay")
                    : T("npc.empty.notFound");
                int iconX = Frame.Left + (Frame.Width - EMPTY_ICON_SIZE) / 2;
                int iconY = NpcListY + 16;
                DrawSearchIcon(b, iconX, iconY, EMPTY_ICON_SIZE);
                DrawCentered(b, msg, Game1.smallFont,
                    iconY + EMPTY_ICON_SIZE + 10, UiColors.InkSoft, 1f);
            }
            else
            {
                // Та же полоса на два случая: выбор печатает «выбрано N», пустой — как начать.
                var strip = NpcSelectionStripRect();
                if (strip.Y >= NpcListY)
                {
                    bool selected = HasNpcSelection;
                    int hintW = selected
                        ? Math.Max(1, NpcResetBtnRect().X - 12 - strip.X)
                        : strip.Width;
                    UiText.Draw(b, Game1.smallFont,
                        selected
                            ? T("npc.selectedHint", new { count = _state.SelectedNpcNames.Count })
                            : T("npc.hint.noSelection"),
                        new Rectangle(strip.X, strip.Y, hintW, strip.Height),
                        selected ? UiColors.Ink : UiColors.Neutral,
                        UiTextAlign.Left, 1f, true, 0.87f, null);
                }
            }
        }

        private void DrawScrollbar(SpriteBatch b) => _npcPane.Draw(b, NpcScrollArea);

        private void DrawResetButton(SpriteBatch b)
        {
            // Нет выбора — нет кнопки: полоса остаётся под подсказку.
            if (!HasNpcSelection) return;

            var rect = NpcResetBtnRect();
            bool hover = rect.Contains(Game1.getMouseX(), Game1.getMouseY());

            // Нейтральная деревянная кнопка: сброс выбора — не ошибка и не удаление.
            UiTheme.DrawButton(b, rect, T("npc.reset"), hover);

            if (hover) _hoverText = T("npc.reset.tip");
        }

        /// <summary>Подсказка строки NPC в едином формате: имя, текущая локация, источник, следующая остановка, пометки.</summary>
        private string BuildNpcRowTip(string npc, string location, string source,
            string next, bool approx, bool noRoute, string issue, string error)
        {
            var lines = new List<string>(8) { npc };

            if (!string.IsNullOrEmpty(location))
                lines.Add(T("npc.row.tip.current", new { location }));

            if (!string.IsNullOrEmpty(source))
                lines.Add(T("npc.row.tip.source", new { source }));

            if (!string.IsNullOrEmpty(next))
                lines.Add(T("npc.row.tip.next", new { next }));

            if (!string.IsNullOrEmpty(issue))
                lines.Add(T("npc.row.tip.reason", new { reason = issue }));
            else
            {
                if (approx)  lines.Add(T("npc.approx.tip"));
                if (noRoute) lines.Add(T("npc.noRoute.tip"));
            }

            if (!string.IsNullOrEmpty(error))
                lines.Add(T("npc.row.tip.error", new { error }));
            lines.Add(T("npc.row.inspect"));

            return string.Join("\n", lines);
        }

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

            if (HasNpcSelection && NpcResetBtnRect().Contains(x, y))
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

        private bool HasNpcSelection =>
            _state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0;

        private bool NpcRowSelected(int filteredIndex) =>
            filteredIndex >= 0 && filteredIndex < _npcTable.FilteredNpcs.Count
            && HasNpcSelection
            && _state.SelectedNpcNames.Contains(_npcTable.FilteredNpcs[filteredIndex]);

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
            if (_state.SwitchTargetNPC && _state.SelectedNpcNames.Contains(name))
            {
                _state.SelectedNpcNames.Remove(name);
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
