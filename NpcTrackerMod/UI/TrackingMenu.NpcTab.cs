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
        private const int CTRL_H         = 44;   // поле поиска и основные кнопки
        private const int MOD_BTN_H      = 44;
        private const int INDICATOR_SIZE = 12;
        private const int AVATAR_SIZE    = 40;

        // Место справа под стрелки и полоску прокрутки.
        private const int SCROLLBAR_RESERVE = 34;
        private const int SCROLL_W          = 22;
        private const int SCROLL_ARROW_H    = 24;

        // ── Element positions ─────────────────────────────────────────────────────────
        private static float MeasureSmall(string text) =>
            UiMeasure.Width(Game1.smallFont, text);

        private int ResetBtnW => MathHelper.Clamp(
            (int)MeasureSmall(T("npc.reset")) + 26,
            96,
            Math.Max(96, (BoxW - PAD * 2) / 2));

        /// <summary>Список прокручивается, поэтому справа нужно место под стрелки и полоску.</summary>
        private bool NpcListScrollable => _filteredNpcs.Count > NpcVisibleRows;

        private Rectangle NpcSearchRect() =>
            new Rectangle(BX + PAD, BY + 66,
                Math.Max(70, BoxW - PAD * 2 - ResetBtnW - 18), CTRL_H);

        /// <summary>Крестик очистки внутри поля поиска.</summary>
        private Rectangle NpcSearchClearRect()
        {
            var search = NpcSearchRect();
            return new Rectangle(search.Right - 32, search.Y + 10, 24, 24);
        }

        private Rectangle NpcResetBtnRect() =>
            new Rectangle(BX + BoxW - PAD - ResetBtnW, BY + 66, ResetBtnW, CTRL_H);

        private int NpcFilterY  => NpcSearchRect().Bottom + 8;
        private int NpcDividerY => NpcFilterY + MOD_BTN_H + 8;
        private int NpcCountY   => NpcDividerY + 6;
        private int NpcListY    => NpcCountY + 48;
        private int NpcListBottomY => NpcListY + NpcVisibleRows * NPC_ROW_H;

        private int AvailableBtnW => MathHelper.Clamp(
            (int)MeasureSmall(T("npc.filter.available")) + 54, 110, BoxW - PAD * 2);

        private int ModBtnW
        {
            get
            {
                int w = (int)MeasureSmall(T("npc.filter.allMods")) + 78;
                foreach (string mod in _modGroups)
                    w = Math.Max(w, (int)MeasureSmall(mod) + 78);

                return MathHelper.Clamp(w, 190,
                    Math.Max(190, BoxW - PAD * 2 - AvailableBtnW - 10));
            }
        }

        private Rectangle NpcModBtnRect() =>
            new Rectangle(BX + PAD, NpcFilterY, ModBtnW, MOD_BTN_H);

        private Rectangle NpcAvailableRect() =>
            new Rectangle(BX + BoxW - PAD - AvailableBtnW, NpcFilterY, AvailableBtnW, MOD_BTN_H);

        private Rectangle NpcRowRect(int visualIdx, int listW) =>
            new Rectangle(BX + PAD, NpcListY + visualIdx * NPC_ROW_H, listW, NPC_ROW_H - 2);

        private Rectangle NpcScrollUpRect() =>
            new Rectangle(BX + BoxW - PAD - SCROLL_W, NpcListY, SCROLL_W, SCROLL_ARROW_H);

        private Rectangle NpcScrollDownRect() =>
            new Rectangle(BX + BoxW - PAD - SCROLL_W,
                NpcListBottomY - SCROLL_ARROW_H, SCROLL_W, SCROLL_ARROW_H);

        private Rectangle NpcScrollTrackRect() =>
            new Rectangle(BX + BoxW - PAD - SCROLL_W + 2, NpcListY + SCROLL_ARROW_H + 4,
                SCROLL_W - 4,
                Math.Max(10, NpcVisibleRows * NPC_ROW_H - SCROLL_ARROW_H * 2 - 8));

        // ── Состояние списка ──────────────────────────────────────────────────────────
        private int  _npcSortMode;             // 0 — имя, 1 — доступные, 2 — локация
        private bool _npcScrollbarDragging;
        private int  _npcKeyboardIndex = -1;
        private bool _npcKeyboardActive;

        private bool _modDropdownOpen;
        private bool _modDropdownPressOnItem;
        private int  _modDropdownStartingOption = -1;
        private OptionsDropDown _modDropdown;
        private List<string> _modDropdownValues = new List<string>();

        // Полные названия модов: подписи в списке усечены, а подсказка должна их расшифровывать.
        private List<string> _modDropdownFull = new List<string>();

        private static readonly string[] NpcSortKeys =
        {
            "npc.sort.name", "npc.sort.available", "npc.sort.location"
        };

        private string _sortLabelCache;
        private int    _sortLabelMode = -1;

        /// <summary>Подпись сортировки собирается один раз на режим, а не каждый кадр.</summary>
        private string NpcSortLabel
        {
            get
            {
                if (_sortLabelMode == _npcSortMode && _sortLabelCache != null)
                    return _sortLabelCache;

                _sortLabelMode  = _npcSortMode;
                // В кнопке только режим: фраза «Сортировка: ...» в неё не влезает.
                _sortLabelCache = T(NpcSortKeys[_npcSortMode]);
                return _sortLabelCache;
            }
        }

        private int NpcSortBtnW =>
            Math.Min((int)UiMeasure.Width(Game1.smallFont, NpcSortLabel) + 34,
                BoxW - PAD * 2);

        private Rectangle NpcSortBtnRect()
        {
            int w = NpcSortBtnW;
            const int h = 36;

            // Кнопка выравнивается по центру строки счётчика, иначе они висят на разной высоте.
            int textH = (int)Math.Round(Game1.dialogueFont.MeasureString("A").Y);
            int y = NpcCountY + Math.Max(0, (textH - h) / 2);

            return new Rectangle(BX + BoxW - PAD - w, y, w, h);
        }

        // Кеши списка
        private List<string> _modGroups = new List<string>();

        private Dictionary<string, Texture2D> _portraitCache
            = new Dictionary<string, Texture2D>();

        // Label — готовая подпись правой колонки, чтобы не форматировать её каждый кадр.
        private Dictionary<string, (string Location, int Time, NpcStatus Status, string Label)> _npcInfoCache
            = new Dictionary<string, (string, int, NpcStatus, string)>();

        // Индекс по имени: поиск статуса больше не перебирает GameNpcs для каждого NPC.
        private readonly Dictionary<string, NPC> _npcByName =
            new Dictionary<string, NPC>(StringComparer.Ordinal);

        // Кеши пересобираются только при смене состава NPC, дня или игрового времени.
        private List<NPC> _cacheNpcSource;
        private int  _cacheNpcCount;
        private int  _cacheTotalCount;
        private int  _cacheTime = int.MinValue;
        private int  _cacheTimeFilter = int.MinValue;
        private string _cacheDay;

        // ── Filter rebuild ───────────────────────────────────────────────────────────

        private void RebuildNpcFilter()
        {
            EnsureNpcCaches();

            var rows = NpcListQuery.FilterAndSort(
                BuildNpcRows(),
                _npcSearch?.Trim() ?? string.Empty,
                _npcModFilter,
                _availableOnly ? Game1.currentLocation?.Name : null,
                _npcSortMode);

            _filteredNpcs = rows.Select(r => r.Name).ToList();
            _npcScrollOffset = UiMath.ClampScroll(_npcScrollOffset, _filteredNpcs.Count, NpcVisibleRows);
            // Подсветка клавиатуры не включается сама: рамка появляется после первой стрелки.
            _npcKeyboardIndex = _filteredNpcs.Count == 0 || _npcKeyboardIndex < 0
                ? -1
                : Math.Min(_npcKeyboardIndex, _filteredNpcs.Count - 1);

            RefreshModGroups();
        }

        /// <summary>Пересобирает индекс, портреты и статусы только когда они действительно устарели.</summary>
        private void EnsureNpcCaches()
        {
            var npcs     = _registry.GameNpcs;
            int npcCount = npcs?.Count ?? 0;
            int total    = _registry.TotalNpcList.Count;

            bool compositionChanged = !ReferenceEquals(npcs, _cacheNpcSource)
                || npcCount != _cacheNpcCount
                || total    != _cacheTotalCount;

            if (compositionChanged)
            {
                _cacheNpcSource   = npcs;
                _cacheNpcCount    = npcCount;
                _cacheTotalCount  = total;
                BuildNpcIndex();
                _portraitCache    = BuildPortraitCache();
            }

            string day = $"{Game1.year}/{Game1.currentSeason}/{Game1.dayOfMonth}";
            bool infoChanged = compositionChanged
                || Game1.timeOfDay != _cacheTime
                || _state.TimeFilter != _cacheTimeFilter
                || day != _cacheDay;

            if (!infoChanged) return;

            _cacheTime       = Game1.timeOfDay;
            _cacheTimeFilter = _state.TimeFilter;
            _cacheDay        = day;
            _npcInfoCache    = BuildNpcInfoCache();
        }

        private void BuildNpcIndex()
        {
            _npcByName.Clear();
            if (_registry.GameNpcs == null) return;

            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name != null)
                    _npcByName[npc.Name] = npc;
            }
        }

        /// <summary>Собирает строки списка из кешей: имя, мод, локация и ранг статуса.</summary>
        private List<NpcRow> BuildNpcRows()
        {
            // Один персонаж бывает и ванильным, и модовым (Marlon / MarlonFay): в списке он должен быть один.
            var byDisplay = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in _registry.TotalNpcList)
            {
                string display = DisplayNpcName(name);
                if (!byDisplay.TryGetValue(display, out string kept))
                {
                    byDisplay[display] = name;
                    continue;
                }

                // Оставляем запись с построенным маршрутом, иначе — ту, что попалась первой.
                if (HasRoute(name) && !HasRoute(kept))
                    byDisplay[display] = name;
            }

            var rows = new List<NpcRow>(byDisplay.Count);
            foreach (string name in byDisplay.Values)
            {
                _registry.NpcModSource.TryGetValue(name, out string mod);
                _npcInfoCache.TryGetValue(name, out var info);

                string raw     = info.Location ?? string.Empty;
                string display = string.IsNullOrEmpty(raw) ? "~" : DisplayLocationName(raw);

                rows.Add(new NpcRow(name, mod, raw, display, RankOfStatus(info.Status), display));
            }

            return rows;
        }

        /// <summary>Имя для склейки дублей: DisplayName персонажа, иначе его внутреннее имя.</summary>
        private string DisplayNpcName(string name)
        {
            string display = FindNpc(name)?.displayName;
            return string.IsNullOrWhiteSpace(display) ? name : display;
        }

        private bool HasRoute(string name) =>
            _registry.Store.DayPaths.ContainsKey(name)
            || _registry.Store.TimedDayPaths.ContainsKey(name)
            || _registry.Store.GlobalPaths.ContainsKey(name);

        private static int RankOfStatus(NpcStatus status) =>
            status switch
            {
                NpcStatus.Available   => 0,
                NpcStatus.Leaving     => 1,
                NpcStatus.Unavailable => 2,
                _                     => 3
            };

        private Dictionary<string, Texture2D> BuildPortraitCache()
        {
            var cache = new Dictionary<string, Texture2D>();
            if (_registry.GameNpcs == null) return cache;

            foreach (var npc in _registry.GameNpcs)
            {
                if (npc?.Name == null || cache.ContainsKey(npc.Name)) continue;
                if (npc.Portrait != null)
                    cache[npc.Name] = npc.Portrait;
            }
            return cache;
        }

        private Dictionary<string, (string Location, int Time, NpcStatus Status, string Label)> BuildNpcInfoCache()
        {
            var cache = new Dictionary<string, (string, int, NpcStatus, string)>();
            int time = _state.TimeFilter;

            foreach (string name in _registry.TotalNpcList)
            {
                string loc = FindNpc(name)?.currentLocation?.Name ?? string.Empty;

                // Подпись правой колонки собирается здесь раз на смену дня/времени/фильтра.
                string label = string.Empty;
                if (!string.IsNullOrEmpty(loc))
                {
                    label = DisplayLocationName(loc);
                    if (time >= 0) label += "  " + FormatGameTime(time);
                }

                cache[name] = (loc, time, GetNpcStatus(name, time), label);
            }
            return cache;
        }

        private NPC FindNpc(string name) =>
            _npcByName.TryGetValue(name, out var npc) ? npc : null;

        /// <summary>Пересобирает список групп модов для выпадающего фильтра.</summary>
        private void RefreshModGroups()
        {
            _modGroups = ModGroups().ToList();

            // Активный мод мог исчезнуть: возвращаемся к «Все моды».
            if (_npcModFilter != null && !_modGroups.Contains(_npcModFilter))
                _npcModFilter = null;

            SyncModDropdown();
        }

        /// <summary>Закрывает список модов и сбрасывает его внутреннее состояние выбора.</summary>
        private void CloseModDropdown()
        {
            if (_modDropdown == null) return;

            // 0,0 всегда вне списка: ванильный компонент сбрасывает выбор, не применяя его.
            if (_modDropdownOpen)
                _modDropdown.leftClickReleased(0, 0);

            _modDropdownOpen = false;
            _modDropdownPressOnItem = false;
            _modDropdownStartingOption = -1;
        }

        /// <summary>Собирает ванильный список модов и синхронизирует выбранный пункт.</summary>
        private void SyncModDropdown()
        {
            var values = new List<string> { T("npc.filter.allMods") };
            values.AddRange(_modGroups);

            int selected = _npcModFilter == null ? 0 : values.IndexOf(_npcModFilter);
            if (selected < 0) selected = 0;

            if (_modDropdown == null || !_modDropdownValues.SequenceEqual(values))
            {
                _modDropdown = new OptionsDropDown(string.Empty, -999)
                {
                    dropDownOptions = new List<string>(values),
                    dropDownDisplayOptions = new List<string>(values)
                };
                _modDropdownValues = values;
                _modDropdownFull   = values;
            }

            _modDropdown.selectedOption = Math.Min(selected, _modDropdown.dropDownOptions.Count - 1);
            _modDropdown.bounds = NpcModBtnRect();
            _modDropdown.RecalculateBounds();

            // Ванильный список растягивается по самой длинной подписи — не даём выйти за панель.
            int maxW = Math.Max(120, NpcAvailableRect().X - 10 - _modDropdown.bounds.X);
            if (_modDropdown.bounds.Width > maxW)
            {
                _modDropdown.bounds.Width = maxW;
                _modDropdown.dropDownBounds.Width = Math.Max(60, maxW - 48);
            }

            // Список живёт под полем: первый пункт не совпадает с кнопкой и его можно выбрать.
            _modDropdown.dropDownBounds.Y = _modDropdown.bounds.Bottom + 2;

            // Длинный список модов не должен уходить за нижний край экрана.
            int maxBottom = Game1.uiViewport.Height - 8;
            if (_modDropdown.dropDownBounds.Bottom > maxBottom)
                _modDropdown.dropDownBounds.Y = Math.Max(8, maxBottom - _modDropdown.dropDownBounds.Height);

            // Ванильный элемент не умеет обрезать подписи: показываем усечённые, храним полные.
            int textW = Math.Max(40, _modDropdown.bounds.Width - 56);
            _modDropdown.dropDownDisplayOptions = new List<string>(values.Count);
            foreach (string value in values)
                _modDropdown.dropDownDisplayOptions.Add(UiTextFit.Fit(Game1.smallFont, value, textW));
        }

        /// <summary>Применяет выбранный в ванильном списке мод к фильтру.</summary>
        private void ApplyModDropdownSelection()
        {
            if (_modDropdown == null) return;

            int index = _modDropdown.selectedOption;
            // -1 = отпустили кнопку вне списка: фильтр не меняем.
            if (index < 0) return;

            string mod = index == 0 || index > _modGroups.Count ? null : _modGroups[index - 1];
            if (mod == _npcModFilter) return;

            _npcModFilter = mod;
            _availableOnly = false;
            RebuildNpcFilter();
        }

        /// <summary>Геймпад: следующий мод в списке.</summary>
        private void CycleModFilter()
        {
            if (_modDropdown == null || _modDropdown.dropDownOptions.Count == 0) return;

            _modDropdown.selectedOption =
                (_modDropdown.selectedOption + 1) % _modDropdown.dropDownOptions.Count;
            ApplyModDropdownSelection();
        }

        // ── Draw ─────────────────────────────────────────────────────────────────────

        private void DrawNpcTab(SpriteBatch b)
        {
            DrawSearchBox(b);
            DrawModFilter(b);
            DrawResetButton(b);
            DrawDivider(b, NpcDividerY);
            DrawNpcCount(b);
            DrawSortButton(b);
            DrawNpcList(b);
            if (NpcListScrollable)
                DrawScrollbar(b);

            // Пока список открыт, поле фильтра остаётся видимым; сам список рисуется поверх строк NPC.
            if (_modDropdownOpen) DrawModField(b);
            _modDropdown?.draw(b, 0, 0);

            SetModDropdownHover();
        }

        private void DrawSearchBox(SpriteBatch b)
        {
            var rect = NpcSearchRect();

            // Поле поиска — светлая плашка меню, текст — нативный smallFont, как у полей ввода игры.
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                rect.X, rect.Y, rect.Width, rect.Height,
                _searchFocused ? Color.White : new Color(244, 236, 220), 0.72f, false);

            DrawSearchIcon(b, rect.X + 10, rect.Y + (rect.Height - 22) / 2, 22);

            bool empty = string.IsNullOrEmpty(_npcSearch);
            // Курсор мигает раз в полсекунды — как в текстовых полях самой игры.
            bool cursorOn = (int)(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 500) % 2 == 0;
            string display = empty && !_searchFocused
                ? T("npc.search.placeholder")
                : _npcSearch + (_searchFocused && cursorOn ? "|" : "");

            Color textColor = empty && !_searchFocused
                ? new Color(122, 104, 82) : new Color(64, 46, 26);

            var font = Game1.smallFont;
            string shown = UiTextFit.Fit(font, display, rect.Width - 84);
            float textY = rect.Y + (rect.Height - font.MeasureString("A").Y) / 2f;

            b.DrawString(font, shown, new Vector2(rect.X + 40, (int)textY), textColor,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);

            if (!empty)
                b.Draw(Game1.mouseCursors, NpcSearchClearRect(),
                    new Rectangle(337, 494, 12, 12), Color.White);

            // Подсказка по полю: что именно ищется.
            if (!_searchFocused && rect.Contains(Game1.getMouseX(), Game1.getMouseY()))
                _hoverText = T("npc.search.tip");
        }

        /// <summary>Подсказка с полным названием мода, если подпись в открытом списке обрезана.</summary>
        private void SetModDropdownHover()
        {
            var dd = _modDropdown;
            if (!_modDropdownOpen || dd == null) return;

            var list = dd.dropDownBounds;
            int count = dd.dropDownDisplayOptions?.Count ?? 0;
            if (count == 0 || list.Height <= 0) return;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (!list.Contains(mouse)) return;

            // Ванильный список раскладывает пункты равными долями своей высоты.
            int rowH  = Math.Max(1, list.Height / count);
            int index = (mouse.Y - list.Y) / rowH;
            if (index < 0 || index >= count) return;

            string shown = dd.dropDownDisplayOptions[index];
            string full  = index < _modDropdownFull.Count ? _modDropdownFull[index] : shown;
            if (full != shown) _hoverText = full;
        }

        /// <summary>Поле фильтра в открытом состоянии: ванильный компонент рисует только список.</summary>
        private void DrawModField(SpriteBatch b)
        {
            var dd = _modDropdown;
            if (dd == null) return;

            var bounds = dd.bounds;
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                bounds.X, bounds.Y, bounds.Width - 48, bounds.Height, Color.White, 4f, false);

            string shown = dd.selectedOption >= 0 && dd.selectedOption < dd.dropDownDisplayOptions.Count
                ? dd.dropDownDisplayOptions[dd.selectedOption]
                : string.Empty;
            b.DrawString(Game1.smallFont, shown,
                new Vector2(bounds.X + 4, bounds.Y + 8), Game1.textColor,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);

            b.Draw(Game1.mouseCursors,
                new Vector2(bounds.X + bounds.Width - 48, bounds.Y),
                OptionsDropDown.dropDownButtonSource, Color.White,
                0f, Vector2.Zero, 4f, SpriteEffects.None, 0.88f);
        }

        /// <summary>Флажок «только доступные» справа от ванильного списка модов.</summary>
        private void DrawModFilter(SpriteBatch b)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            var avail = NpcAvailableRect();
            bool hover = avail.Contains(mouse);

            // +2 — оптический центр галочки: рамка спрайта толще сверху, без сдвига галочка смотрит выше подписи.
            var box = new Rectangle(avail.X, avail.Y + (avail.Height - 31) / 2 + 2, 31, 31);

            CheckBoxDraw.Draw(b, box, _availableOnly, hover);

            string full = T("npc.filter.available");
            int textX = box.Right + 10;
            string label = UiTextFit.Fit(Game1.smallFont, full, avail.Right - textX);
            b.DrawString(Game1.smallFont, label,
                new Vector2(textX, (int)Math.Round(avail.Y + (avail.Height - Game1.smallFont.MeasureString("A").Y) / 2f)),
                _availableOnly ? new Color(64, 82, 36) : UiColors.Ink,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);

            if (hover)
            {
                string tip = T("npc.filter.available.tip");
                _hoverText = label != full ? full + " · " + tip : tip;
            }
        }

        private void DrawNpcCount(SpriteBatch b)
        {
            int total = _registry.TotalNpcList.Count;
            int shown = _filteredNpcs.Count;
            bool filtered = _npcModFilter != null || !string.IsNullOrEmpty(_npcSearch) || _availableOnly;

            string text = filtered
                ? T("npc.countFiltered", new { shown, total })
                : T("npc.count", new { count = total });

            if (_state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0)
                text += "   ·   " + T("npc.selectedCount",
                    new { count = _state.SelectedNpcNames.Count });

            // Счётчик — заголовок секции крупным шрифтом, как «Игрок:» в ванильных меню.
            int reserved = NpcSortBtnW + 12;
            string shownText = UiTextFit.Fit(Game1.dialogueFont, text,
                BoxW - PAD * 2 - reserved);
            DrawTextScaled(b, Game1.dialogueFont, shownText,
                new Vector2(BX + PAD, NpcCountY), 1f, UiColors.Ink);
        }

        private void DrawSortButton(SpriteBatch b)
        {
            var rect  = NpcSortBtnRect();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            bool hover = rect.Contains(mouse);

            // Сортировка — такая же деревянная кнопка, как остальные элементы меню.
            string full  = NpcSortLabel;
            string label = UiTextFit.Fit(Game1.smallFont, full, rect.Width - 28);

            UiTheme.DrawButton(b, rect, label, hover,
                hover ? UiColors.Gold : UiColors.Ink);

            if (hover) _hoverText = T("npc.sort.tip", new { mode = full });
        }

        private void DrawNpcList(SpriteBatch b)
        {
            int listW = BoxW - PAD * 2 - (NpcListScrollable ? SCROLL_W + 8 : 0);
            int end = Math.Min(_npcScrollOffset + NpcVisibleRows, _filteredNpcs.Count);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            for (int i = _npcScrollOffset; i < end; i++)
            {
                string npc = _filteredNpcs[i];
                bool selected = _state.SwitchTargetNPC && _state.SelectedNpcNames.Contains(npc);
                var row = NpcRowRect(i - _npcScrollOffset, listW);
                bool hovered = row.Contains(mouse);

                // Ванильная подсветка: пшеничный тон без полос и второй рамки.
                if (selected)
                {
                    b.Draw(Game1.staminaRect, row, Color.Wheat * 0.7f);
                    b.Draw(Game1.staminaRect, new Rectangle(row.X, row.Y, 3, row.Height),
                        new Color(190, 124, 30));
                }
                else if (hovered)
                {
                    b.Draw(Game1.staminaRect, row, Color.Wheat * 0.35f);
                }

                // Рамку показывает только клавиатура: после клика мышью она не остаётся.
                if (_npcKeyboardActive && i == _npcKeyboardIndex)
                    UiTheme.Border(b, row, new Color(214, 164, 50), 2);

                bool hasInfo = _npcInfoCache.TryGetValue(npc, out var info);
                int rightReserve = NpcListScrollable ? SCROLLBAR_RESERVE : 4;

                // Метки: приблизительное расписание и полностью отсутствующий маршрут.
                bool approx = _registry.ApproximatePaths.Contains(npc);
                bool noRoute = !_registry.Store.DayPaths.ContainsKey(npc)
                               && !_registry.Store.TimedDayPaths.ContainsKey(npc)
                               && !_registry.Store.GlobalPaths.ContainsKey(npc);

                // Правую колонку меряем первой: имя не должно на неё заезжать.
                string locFull = hasInfo ? info.Label : string.Empty;

                float locMaxW = MathHelper.Clamp(listW * 0.42f, 70, Math.Max(70, listW - 200));
                string locShown = string.IsNullOrEmpty(locFull)
                    ? string.Empty
                    : UiTextFit.Fit(Game1.smallFont, locFull, locMaxW);

                float locW = string.IsNullOrEmpty(locShown)
                    ? 0
                    : Game1.smallFont.MeasureString(locShown).X + rightReserve;

                int contentX = row.X + 8;
                var dot = Rectangle.Empty;

                if (hasInfo)
                {
                    dot = new Rectangle(contentX,
                        row.Y + (row.Height - INDICATOR_SIZE) / 2,
                        INDICATOR_SIZE, INDICATOR_SIZE);

                    DrawStatusDot(b, dot.X, dot.Y, dot.Width, info.Status);
                }
                contentX += INDICATOR_SIZE + 10;

                var avaRect = new Rectangle(contentX, row.Y + (row.Height - AVATAR_SIZE) / 2,
                    AVATAR_SIZE, AVATAR_SIZE);

                // Портрет рисуется без подложки: фон строки остаётся прозрачным.
                var frame = new Rectangle(avaRect.X, avaRect.Y, AVATAR_SIZE, AVATAR_SIZE);
                bool hasArt = _portraitCache.TryGetValue(npc, out Texture2D portrait)
                              && PortraitDraw.IsUsable(portrait);

                if (hasArt)
                {
                    // Берём только первый кадр: у модов портрет бывает полосой из нескольких кадров.
                    PortraitDraw.Draw(b, portrait, frame);

                    // У портретов с запечённым фоном рамка отделяет квадрат от строки.
                    if (!PortraitDraw.HasTransparency(portrait))
                        UiTheme.Border(b, frame, new Color(120, 88, 50), 1);
                }
                else
                {
                    string initial = npc.Length > 0 ? npc.Substring(0, 1).ToUpperInvariant() : "?";
                    var    label   = Game1.dialogueFont.MeasureString(initial);
                    DrawTextScaled(b, Game1.dialogueFont, initial,
                        new Vector2(frame.X + (frame.Width - label.X) / 2f,
                                    frame.Y + (frame.Height - label.Y) / 2f),
                        1f, new Color(170, 132, 82));
                }

                // Мягкая рамка: светлая линия и тень снизу вместо жёсткого квадрата.
                contentX = avaRect.Right + 10;

                float nameMaxW = row.Right - 10 - locW - contentX;
                if (approx || noRoute) nameMaxW -= 18;
                if (nameMaxW < 70) nameMaxW = 70;

                string nameShown = UiTextFit.Fit(Game1.dialogueFont, npc, nameMaxW);
                float nameY = row.Y +
                    (row.Height - Game1.dialogueFont.MeasureString("A").Y) / 2f;

                b.DrawString(Game1.dialogueFont, nameShown,
                    new Vector2((int)contentX, (int)nameY),
                    selected ? new Color(64, 36, 10) : UiColors.Ink,
                    0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

                // Вопросик после имени: янтарный — условие непроверяемое, серый — маршрута нет.
                if (approx || noRoute)
                {
                    float markX = contentX + Game1.dialogueFont.MeasureString(nameShown).X + 6;
                    b.DrawString(Game1.smallFont, "?",
                        new Vector2((int)markX, row.Y +
                            (row.Height - Game1.smallFont.MeasureString("A").Y) / 2f),
                        approx ? new Color(176, 120, 20) : new Color(120, 104, 88),
                        0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
                }

                if (!string.IsNullOrEmpty(locShown))
                {
                    float locX = row.Right - 10 - rightReserve -
                        Game1.smallFont.MeasureString(locShown).X;
                    float locY = row.Y +
                        (row.Height - Game1.smallFont.MeasureString("A").Y) / 2f;

                    b.DrawString(Game1.smallFont, locShown,
                        new Vector2((int)locX, (int)locY),
                        selected ? new Color(74, 48, 22) : new Color(96, 74, 52),
                        0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
                }

                // Подсказка есть у каждой строки, но без повтора того, что уже видно.
                if (hovered)
                {
                    string source = _registry.NpcModSource.TryGetValue(npc, out string src) ? src : null;
                    string next = ScheduleDisplayHelper.GetNextDestinationLabel(FindNpc(npc), _i18n);

                    _hoverText = BuildNpcRowTip(npc, locFull, source, next, approx, noRoute);
                }

                // Подсказка по точке важнее подсказки строки.
                if (hasInfo && dot.Contains(mouse))
                    _hoverText = T("npc.status." + info.Status.ToString().ToLowerInvariant());
            }

            if (_filteredNpcs.Count == 0)
            {
                string msg = _registry.TotalNpcList.Count == 0
                    ? T("npc.empty.waitForDay")
                    : T("npc.empty.notFound");
                DrawCentered(b, msg, Game1.smallFont, NpcListY + 40, UiColors.InkSoft, 1f);
            }
            else if (!(_state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0))
            {
                int hintY = Math.Min(
                    NpcListY + Math.Min(NpcVisibleRows, _filteredNpcs.Count) * NPC_ROW_H + 10,
                    BY + BoxH - PAD - 26);
                DrawCentered(b, T("npc.hint.noSelection"), Game1.smallFont,
                    hintY, UiColors.Neutral, 1f);
            }
        }

        private void DrawScrollbar(SpriteBatch b)
        {
            var track = NpcScrollTrackRect();
            var up    = NpcScrollUpRect();
            var down  = NpcScrollDownRect();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            int thumbH = NpcScrollThumbH(track);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _npcScrollOffset, MaxNpcScroll);

            // Стрелки — обычные кнопки прокрутки, поэтому у них есть подсказки.
            if (up.Contains(mouse)) _hoverText = T("npc.scroll.up");
            if (down.Contains(mouse)) _hoverText = T("npc.scroll.down");

            UiTheme.DrawVanillaScrollbar(b, up, down, track, thumbY, thumbH,
                up.Contains(mouse), down.Contains(mouse));
        }

        private void DrawResetButton(SpriteBatch b)
        {
            bool hasSelection = _state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0;
            bool hover = NpcResetBtnRect().Contains(Game1.getMouseX(), Game1.getMouseY());

            // Сброс — деревянная кнопка с тёмно-красной подписью; без выбора она бледнеет.
            UiTheme.DrawButton(b, NpcResetBtnRect(), T("npc.reset"), hover,
                hasSelection ? new Color(146, 44, 30) : new Color(158, 136, 114));

            if (hover) _hoverText = T("npc.reset.tip");
        }

        /// <summary>Подсказка строки NPC в едином формате: имя, текущая локация, источник, следующая остановка, пометки.</summary>
        private string BuildNpcRowTip(string npc, string location, string source,
            string next, bool approx, bool noRoute)
        {
            var lines = new List<string>(7) { npc };

            if (!string.IsNullOrEmpty(location))
                lines.Add(T("npc.row.tip.current", new { location }));

            if (!string.IsNullOrEmpty(source))
                lines.Add(T("npc.row.tip.source", new { source }));

            if (!string.IsNullOrEmpty(next))
                lines.Add(T("npc.row.tip.next", new { next }));

            if (approx)  lines.Add(T("npc.approx.tip"));
            if (noRoute) lines.Add(T("npc.noRoute.tip"));
            lines.Add(T("npc.row.inspect"));

            return string.Join("\n", lines);
        }

        // ── Click handling ──────────────────────────────────────────────────────────

        /// <summary>Правый клик по строке: инспектор тайла с текущей позицией этого NPC.</summary>
        private void ClickNpcRight(int x, int y)
        {
            if (_openInspector == null) return;

            int listW = BoxW - PAD * 2 - (NpcListScrollable ? SCROLL_W + 8 : 0);
            int end   = Math.Min(_npcScrollOffset + NpcVisibleRows, _filteredNpcs.Count);

            for (int i = _npcScrollOffset; i < end; i++)
            {
                if (!NpcRowRect(i - _npcScrollOffset, listW).Contains(x, y)) continue;

                string npc = _filteredNpcs[i];
                exitThisMenu();
                _openInspector(npc);
                return;
            }
        }

        private void ClickNpc(int x, int y, bool playSound)
        {
            if (_modDropdown != null)
            {
                if (_modDropdownOpen)
                {
                    // Повторный клик по полю закрывает список без изменения фильтра.
                    if (_modDropdown.bounds.Contains(x, y))
                    {
                        _modDropdown.leftClickReleased(x, y);
                        _modDropdown.selectedOption = _modDropdownStartingOption >= 0
                            ? _modDropdownStartingOption
                            : _modDropdown.selectedOption;
                        _modDropdownOpen = false;
                        _modDropdownStartingOption = -1;
                        return;
                    }

                    // Клик по пункту выбирает его; список закроется при отпускании.
                    if (_modDropdown.dropDownBounds.Contains(x, y))
                    {
                        _modDropdown.receiveLeftClick(x, y);
                        _modDropdownPressOnItem = true;
                        return;
                    }

                    // Клик мимо списка закрывает его без изменения фильтра.
                    _modDropdown.leftClickReleased(x, y);
                    _modDropdown.selectedOption = _modDropdownStartingOption >= 0
                        ? _modDropdownStartingOption
                        : _modDropdown.selectedOption;
                    _modDropdownOpen = false;
                    _modDropdownStartingOption = -1;
                }
                else if (_modDropdown.bounds.Contains(x, y))
                {
                    // Открываем по нажатию: отпускание кнопки список больше не закрывает.
                    _modDropdownStartingOption = _modDropdown.selectedOption;
                    _modDropdown.receiveLeftClick(x, y);

                    // Нажатие на поле не должно сбрасывать текущий фильтр на первый пункт.
                    _modDropdown.selectedOption = _modDropdownStartingOption;
                    _modDropdownOpen = true;
                    _modDropdownPressOnItem = false;
                    return;
                }
            }

            // Любой клик мышью снимает клавиатурный фокус.
            _npcKeyboardActive = false;

            if (_npcSearch.Length > 0 && NpcSearchClearRect().Contains(x, y))
            {
                _npcSearch = string.Empty;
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

            if (NpcAvailableRect().Contains(x, y))
            {
                ToggleAvailableOnly();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (NpcSortBtnRect().Contains(x, y))
            {
                CycleNpcSort();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            if (NpcResetBtnRect().Contains(x, y))
            {
                ResetNpcSelection();
                if (playSound) Game1.playSound("bigDeSelect");
                return;
            }

            // Стрелки полосы прокрутки двигают список по одной строке.
            if (NpcListScrollable)
            {
                if (NpcScrollUpRect().Contains(x, y))
                {
                    ScrollNpc(-1);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
                if (NpcScrollDownRect().Contains(x, y))
                {
                    ScrollNpc(1);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
                if (NpcScrollTrackRect().Contains(x, y))
                {
                    _npcScrollbarDragging = true;
                    ApplyNpcScrollFromY(y);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }
            }

            // NPC rows
            int listW = BoxW - PAD * 2 - (NpcListScrollable ? SCROLL_W + 8 : 0);
            for (int i = _npcScrollOffset; i < Math.Min(_npcScrollOffset + NpcVisibleRows, _filteredNpcs.Count); i++)
            {
                var row = NpcRowRect(i - _npcScrollOffset, listW);
                if (!row.Contains(x, y)) continue;

                _npcKeyboardIndex = i;
                ToggleNpcRow(i);
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
        }

        // ── Клавиатура и прокрутка ──────────────────────────────────────────────────

        private void MoveNpcSelection(int delta)
        {
            if (_filteredNpcs.Count == 0) return;

            // Рамка фокуса принадлежит клавиатуре, а не мыши.
            _npcKeyboardActive = true;

            if (_npcKeyboardIndex < 0) _npcKeyboardIndex = _npcScrollOffset;
            _npcKeyboardIndex = MathHelper.Clamp(_npcKeyboardIndex + delta, 0, _filteredNpcs.Count - 1);

            if (_npcKeyboardIndex < _npcScrollOffset)
                _npcScrollOffset = _npcKeyboardIndex;
            else if (_npcKeyboardIndex >= _npcScrollOffset + NpcVisibleRows)
                _npcScrollOffset = _npcKeyboardIndex - NpcVisibleRows + 1;

            RebuildInteractive();
            Game1.playSound("smallSelect");
        }

        private void ScrollNpc(int delta)
        {
            _npcScrollOffset = UiMath.ClampScroll(
                _npcScrollOffset + delta, _filteredNpcs.Count, NpcVisibleRows);

            // Строки переехали: регионы для геймпада нужно пересобрать.
            RebuildInteractive();
        }

        private void ActivateNpcSelection()
        {
            if (_npcKeyboardIndex < 0 || _npcKeyboardIndex >= _filteredNpcs.Count) return;
            ToggleNpcRow(_npcKeyboardIndex);
            Game1.playSound("drumkit6");
        }

        // Предел прокрутки списка NPC.
        private int MaxNpcScroll => UiMath.ScrollMax(_filteredNpcs.Count, NpcVisibleRows);

        // Высота бегунка одна и та же при отрисовке и перетаскивании.
        private int NpcScrollThumbH(Rectangle track) =>
            UiMath.ThumbHeight(track.Height, _filteredNpcs.Count, NpcVisibleRows, 24);

        private void ApplyNpcScrollFromY(int y)
        {
            if (MaxNpcScroll <= 0) return;

            var track = NpcScrollTrackRect();
            _npcScrollOffset = UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                NpcScrollThumbH(track), MaxNpcScroll);

            RebuildInteractive();
        }

        // ── Operations ──────────────────────────────────────────────────────────────

        private void FocusNpcSearch() => _searchFocused = true;

        private void ToggleAvailableOnly()
        {
            _availableOnly = !_availableOnly;
            _npcModFilter = null;
            RebuildNpcFilter();
        }

        private void CycleNpcSort()
        {
            _npcSortMode = UiMath.WrapIndex(_npcSortMode, 1, NpcSortKeys.Length);
            RebuildNpcFilter();
        }

        private void ResetNpcSelection()
        {
            _state.SelectedNpcNames.Clear();
            _state.CurrentNpcName = null;
            _state.SwitchTargetNPC = false;
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tiles.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        private void ToggleNpcRow(int index)
        {
            if (index < 0 || index >= _filteredNpcs.Count) return;

            string name = _filteredNpcs[index];
            if (_state.SwitchTargetNPC && _state.SelectedNpcNames.Contains(name))
            {
                _state.SelectedNpcNames.Remove(name);
                if (_state.SelectedNpcNames.Count == 0)
                {
                    _state.SwitchTargetNPC = false;
                    _state.CurrentNpcName = null;
                }
            }
            else
            {
                _state.SwitchTargetNPC = true;
                _state.SelectedNpcNames.Add(name);
                _state.CurrentNpcName = name;
                _state.NpcSelected = index;
            }

            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;

            _tiles.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        // ── Utilities ───────────────────────────────────────────────────────────────

        private IEnumerable<string> ModGroups() =>
            _registry.NpcModSource.Values.Distinct().OrderBy(s => s);
    }
}
