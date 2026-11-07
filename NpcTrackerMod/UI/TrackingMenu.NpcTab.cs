using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «NPC»: поиск, фильтры, сортировка и список жителей с локацией и статусом.</summary>
    public partial class TrackingMenu
    {
        // ── Layout constants ──────────────────────────────────────────────────────────
        private const int CTRL_H         = 44;   // поле поиска и основные кнопки
        private const int MOD_BTN_H      = 40;
        private const int MOD_ITEM_H     = 30;
        private const int MOD_MAX_ROWS   = 8;
        private const int INDICATOR_SIZE = 12;
        private const float NAME_SCALE   = 0.92f;
        private const float LOC_SCALE    = 0.78f;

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
                Math.Max(70, BoxW - PAD * 2 - ResetBtnW - 10), CTRL_H);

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

        private string _modLabelCache;
        private string _modLabelName;
        private bool   _modLabelCached;

        /// <summary>Подпись фильтра по моду тоже не пересобирается каждый кадр.</summary>
        private string ModFilterLabel
        {
            get
            {
                if (_modLabelCached && _modLabelName == _npcModFilter)
                    return _modLabelCache;

                _modLabelCached = true;
                _modLabelName   = _npcModFilter;
                _modLabelCache  = T("npc.filter.mods",
                    new { name = _npcModFilter ?? T("npc.filter.allMods") });
                return _modLabelCache;
            }
        }

        private int ModBtnW => MathHelper.Clamp(
            (int)MeasureSmall(ModFilterLabel) + 46, 150,
            Math.Max(150, BoxW - PAD * 2 - AvailableBtnW - 10));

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

        /// <summary>Выпадающий список модов: рамка под кнопкой фильтра.</summary>
        private Rectangle NpcModListRect()
        {
            var btn = NpcModBtnRect();
            int rows = Math.Min(_modGroups.Count + 1, MOD_MAX_ROWS);
            int w = Math.Min(Math.Max(btn.Width, 210), BX + BoxW - PAD - btn.X);
            return new Rectangle(btn.X, btn.Bottom + 2, w, rows * MOD_ITEM_H + 8);
        }

        private Rectangle NpcModItemRect(int index)
        {
            var list = NpcModListRect();
            return new Rectangle(list.X + 4, list.Y + 4 + index * MOD_ITEM_H,
                list.Width - 8, MOD_ITEM_H);
        }

        // ── Состояние списка ──────────────────────────────────────────────────────────
        private int  _npcSortMode;             // 0 — имя, 1 — доступные, 2 — локация
        private bool _npcScrollbarDragging;
        private int  _npcKeyboardIndex = -1;
        private bool _npcKeyboardActive;

        private bool _modDropdownOpen;
        private int  _modDropdownScroll;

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
                _sortLabelCache = T("npc.sort.prefix", new { mode = T(NpcSortKeys[_npcSortMode]) });
                return _sortLabelCache;
            }
        }

        private int NpcSortBtnW =>
            Math.Min((int)(UiMeasure.Width(Game1.dialogueFont, NpcSortLabel) * 0.75f) + 34,
                BoxW - PAD * 2);

        private Rectangle NpcSortBtnRect()
        {
            int w = NpcSortBtnW;
            return new Rectangle(BX + BoxW - PAD - w, NpcCountY + 6, w, 36);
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

            IEnumerable<string> all = _registry.TotalNpcList;

            string query = _npcSearch?.Trim() ?? string.Empty;
            if (query.Length > 0)
                all = all.Where(n => MatchesSearch(n, query));

            if (_npcModFilter != null)
                all = all.Where(n =>
                    _registry.NpcModSource.TryGetValue(n, out string src) &&
                    src == _npcModFilter);

            if (_availableOnly)
            {
                var currentLoc = Game1.currentLocation?.Name;
                if (!string.IsNullOrEmpty(currentLoc))
                {
                    all = all.Where(n => _npcByName.TryGetValue(n, out var npc)
                                         && npc?.currentLocation?.Name == currentLoc);
                }
            }

            _filteredNpcs = SortNpcs(all).ToList();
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

        private bool MatchesSearch(string name, string query)
        {
            if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            if (_registry.NpcModSource.TryGetValue(name, out string source)
                && source.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (_npcByName.TryGetValue(name, out var npc) && npc?.currentLocation?.Name != null)
            {
                string raw = npc.currentLocation.Name;
                return raw.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || DisplayLocationName(raw).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            return false;
        }

        private IEnumerable<string> SortNpcs(IEnumerable<string> source)
        {
            var cmp = StringComparer.Ordinal;

            switch (_npcSortMode)
            {
                case 1:
                    return source.OrderBy(StatusRank).ThenBy(n => n, cmp);
                case 2:
                    return source.OrderBy(LocationKey, cmp).ThenBy(n => n, cmp);
                default:
                    return source.OrderBy(n => n, cmp);
            }
        }

        private int StatusRank(string name) =>
            _npcInfoCache.TryGetValue(name, out var info)
                ? info.Status switch
                {
                    NpcStatus.Available   => 0,
                    NpcStatus.Leaving     => 1,
                    NpcStatus.Unavailable => 2,
                    _                     => 3
                }
                : 3;

        private string LocationKey(string name) =>
            _npcInfoCache.TryGetValue(name, out var info) && !string.IsNullOrEmpty(info.Location)
                ? DisplayLocationName(info.Location)
                : "~";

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

            _modDropdownScroll = Math.Max(0, Math.Min(_modDropdownScroll,
                Math.Max(0, _modGroups.Count + 1 - MOD_MAX_ROWS)));
        }

        /// <summary>Выбирает мод в фильтре и закрывает список.</summary>
        private void SetModFilter(string mod)
        {
            _npcModFilter = mod;
            _availableOnly = false;
            _modDropdownOpen = false;
            _modDropdownScroll = 0;
            RebuildNpcFilter();
        }

        // ── Draw ─────────────────────────────────────────────────────────────────────

        private void DrawNpcTab(SpriteBatch b)
        {
            DrawSearchBox(b);
            DrawModFilter(b);
            DrawResetButton(b);
            DrawDivider(b, NpcDividerY);
            DrawTableFrame(b);
            DrawNpcCount(b);
            DrawSortButton(b);
            DrawNpcList(b);
            if (NpcListScrollable)
                DrawScrollbar(b);

            // Список модов рисуется последним, чтобы перекрывать строки NPC.
            if (_modDropdownOpen) DrawModDropdown(b);
        }

        /// <summary>Рамка таблицы вокруг счётчика, сортировки и списка.</summary>
        private Rectangle NpcTableRect()
        {
            int rows   = Math.Min(NpcVisibleRows, Math.Max(1, _filteredNpcs.Count));
            int top    = NpcCountY - 6;
            int bottom = Math.Min(NpcListY + rows * NPC_ROW_H + 6, BY + BoxH - PAD - 4);

            return new Rectangle(BX + PAD - 8, top, BoxW - PAD * 2 + 16,
                Math.Max(60, bottom - top));
        }

        /// <summary>Пергаментная таблица в деревянной рамке: список отделён от общей панели.</summary>
        private void DrawTableFrame(SpriteBatch b)
        {
            var r = NpcTableRect();

            // Тёплый пергамент и полосатая шапка — список читается как игровая таблица.
            b.Draw(Game1.staminaRect, r, new Color(250, 231, 188));
            UiTheme.Border(b, r, UiColors.Wood, 2);
            UiTheme.Border(b, new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6),
                UiColors.Gold, 1);

            int headH = NpcListY - r.Y - 6;
            if (headH > 0)
                b.Draw(Game1.staminaRect, new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, headH),
                    new Color(234, 204, 148));
        }

        private void DrawSearchBox(SpriteBatch b)
        {
            var rect = NpcSearchRect();

            // Поле поиска — светлая плашка меню, как у полей ввода игры.
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                rect.X, rect.Y, rect.Width, rect.Height,
                _searchFocused ? Color.White : new Color(244, 236, 220), 0.72f, false);

            DrawSearchIcon(b, rect.X + 10, rect.Y + (rect.Height - 22) / 2, 22);

            bool empty = string.IsNullOrEmpty(_npcSearch);
            string display = empty && !_searchFocused
                ? T("npc.search.placeholder")
                : _npcSearch + (_searchFocused ? "|" : "");

            Color textColor = empty && !_searchFocused
                ? new Color(122, 104, 82) : new Color(64, 46, 26);

            const float searchScale = 0.72f;
            float textY = rect.Y + (rect.Height - Game1.dialogueFont.MeasureString("A").Y * searchScale) / 2f;
            // Текст не заезжает под крестик очистки.
            int textMax = rect.Width - 40 - (empty ? 14 : 38);
            DrawTextScaled(b, Game1.dialogueFont,
                UiTextFit.Fit(Game1.dialogueFont, display, textMax / searchScale),
                new Vector2(rect.X + 40, textY), searchScale, textColor);

            if (!empty)
                b.Draw(Game1.mouseCursors, NpcSearchClearRect(),
                    new Rectangle(337, 494, 12, 12), Color.White);
        }

        /// <summary>Поле фильтра по моду со стрелкой и флажок «только доступные» в одной строке.</summary>
        private void DrawModFilter(SpriteBatch b)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            var btn  = NpcModBtnRect();
            var cell = new Rectangle(btn.Right - 30, btn.Y + 2, 28, btn.Height - 4);
            const float modScale = 0.66f;
            string full  = ModFilterLabel;
            string shown = UiTextFit.Fit(Game1.dialogueFont, full, (btn.Width - 44) / modScale);

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                btn.X, btn.Y, btn.Width, btn.Height,
                _modDropdownOpen ? Color.White : new Color(244, 236, 220), 0.66f, false);
            b.Draw(Game1.staminaRect,
                new Rectangle(cell.X, cell.Y + 2, 1, cell.Height - 4), new Color(190, 158, 112));

            float textY = btn.Y + (btn.Height - Game1.dialogueFont.MeasureString("A").Y * modScale) / 2f;
            b.DrawString(Game1.dialogueFont, shown, new Vector2(btn.X + 13, textY + 1.5f),
                new Color(70, 44, 20) * 0.3f, 0f, Vector2.Zero, modScale, SpriteEffects.None, 0.88f);
            b.DrawString(Game1.dialogueFont, shown, new Vector2(btn.X + 11, textY),
                UiColors.Ink, 0f, Vector2.Zero, modScale, SpriteEffects.None, 0.89f);

            if (btn.Contains(mouse) && shown != full) _hoverText = full;

            // Стрелка живёт внутри ячейки: вниз для закрытого списка, вверх для открытого.
            b.Draw(Game1.mouseCursors,
                new Vector2(cell.X + 8, cell.Y + (cell.Height - 11) / 2f),
                new Rectangle(365, 495, 12, 11), Color.White, 0f, Vector2.Zero, 1f,
                _modDropdownOpen ? SpriteEffects.FlipVertically : SpriteEffects.None, 0.89f);

            // «Только доступные» — флажок с подписью, как на вкладке «Главное».
            var avail  = NpcAvailableRect();
            bool hover = avail.Contains(mouse);
            var box    = new Rectangle(avail.X, avail.Y + (avail.Height - 31) / 2, 31, 31);

            CheckBoxDraw.Draw(b, box, _availableOnly, hover);

            string availFull = T("npc.filter.available");
            const float availScale = 0.66f;
            string label = UiTextFit.Fit(Game1.dialogueFont, availFull,
                (avail.Right - (box.Right + 10)) / availScale);

            DrawTextScaled(b, Game1.dialogueFont, label,
                new Vector2(box.Right + 10,
                            avail.Y + (avail.Height - Game1.dialogueFont.MeasureString("A").Y * availScale) / 2f),
                availScale, _availableOnly ? new Color(64, 82, 36) : UiColors.Ink);

            if (hover && label != availFull) _hoverText = availFull;
        }

        /// <summary>Выпадающий список модов поверх списка NPC.</summary>
        private void DrawModDropdown(SpriteBatch b)
        {
            var list  = NpcModListRect();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            b.Draw(Game1.staminaRect, list, new Color(246, 234, 212));
            UiTheme.Border(b, list, new Color(150, 104, 54), 2);

            int total = _modGroups.Count + 1;
            int shown = Math.Min(total, MOD_MAX_ROWS);

            for (int i = 0; i < shown; i++)
            {
                int index = i + _modDropdownScroll;
                if (index >= total) break;

                string mod    = index == 0 ? null : _modGroups[index - 1];
                string label  = mod ?? T("npc.filter.allMods");
                var    item   = NpcModItemRect(i);
                bool   active = _npcModFilter == mod;
                bool   hover  = item.Contains(mouse);

                if (active)
                    b.Draw(Game1.staminaRect, item, new Color(216, 186, 138));
                else if (hover)
                    b.Draw(Game1.staminaRect, item, new Color(240, 224, 196));

                const float itemScale = 0.64f;
                string itemShown = UiTextFit.Fit(Game1.dialogueFont, label,
                    (item.Width - 14) / itemScale);
                DrawTextScaled(b, Game1.dialogueFont, itemShown,
                    new Vector2(item.X + 8,
                        item.Y + (item.Height - Game1.dialogueFont.MeasureString("A").Y * itemScale) / 2f),
                    itemScale, active ? UiColors.Leaf : new Color(78, 58, 36));

                if (hover && itemShown != label) _hoverText = label;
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

            if (_state.SwitchTargetNPC && _registry.SelectedNpcNames.Count > 0)
                text += "   ·   " + T("npc.selectedCount",
                    new { count = _registry.SelectedNpcNames.Count });

            // Счётчик — заголовок секции крупным шрифтом, как «Игрок:» в ванильных меню.
            int reserved = NpcSortBtnW + 12;
            string shownText = UiTextFit.Fit(Game1.dialogueFont, text,
                (BoxW - PAD * 2 - reserved) / 0.9f);
            DrawTextScaled(b, Game1.dialogueFont, shownText,
                new Vector2(BX + PAD, NpcCountY), 0.9f, UiColors.Ink);
        }

        private void DrawSortButton(SpriteBatch b)
        {
            var rect  = NpcSortBtnRect();
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            bool hover = rect.Contains(mouse);

            // Сортировка — такая же деревянная кнопка, как остальные элементы меню.
            string full  = NpcSortLabel;
            string label = UiTextFit.Fit(Game1.dialogueFont, full, (rect.Width - 28) / 0.7f);

            UiTheme.DrawButton(b, rect, label, hover,
                hover ? UiColors.Gold : UiColors.Ink, 0.7f);

            if (hover && label != full) _hoverText = full;
        }

        private void DrawNpcList(SpriteBatch b)
        {
            int listW = BoxW - PAD * 2 - (NpcListScrollable ? SCROLL_W + 8 : 0);
            int end = Math.Min(_npcScrollOffset + NpcVisibleRows, _filteredNpcs.Count);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            for (int i = _npcScrollOffset; i < end; i++)
            {
                string npc = _filteredNpcs[i];
                bool selected = _state.SwitchTargetNPC && _registry.SelectedNpcNames.Contains(npc);
                var row = NpcRowRect(i - _npcScrollOffset, listW);
                bool hovered = row.Contains(mouse);

                if (selected)
                {
                    // Выбранная строка — тёплый тон с акцентной полосой, без яркой заливки.
                    b.Draw(Game1.staminaRect, row, new Color(150, 96, 44, 105));
                    b.Draw(Game1.staminaRect, new Rectangle(row.X, row.Y, 4, row.Height),
                        new Color(190, 124, 30));
                }
                else if (hovered)
                {
                    b.Draw(Game1.staminaRect, row, new Color(150, 96, 44, 34));
                }
                else if ((i - _npcScrollOffset) % 2 == 1)
                {
                    // Чересстрочная подложка: строки читаются как таблица.
                    b.Draw(Game1.staminaRect, row, new Color(255, 243, 210, 120));
                }

                // Рамку показывает только клавиатура: после клика мышью она не остаётся.
                if (_npcKeyboardActive && i == _npcKeyboardIndex)
                    UiTheme.Border(b, row, new Color(214, 164, 50), 2);

                bool hasInfo = _npcInfoCache.TryGetValue(npc, out var info);
                int rightReserve = NpcListScrollable ? SCROLLBAR_RESERVE : 4;

                // Правую колонку меряем первой: имя не должно на неё заезжать.
                string locFull = hasInfo ? info.Label : string.Empty;

                float locMaxW = MathHelper.Clamp(listW * 0.42f, 70, Math.Max(70, listW - 200));
                string locShown = string.IsNullOrEmpty(locFull)
                    ? string.Empty
                    : FitScaled(Game1.dialogueFont, locFull, locMaxW, LOC_SCALE);

                float locW = string.IsNullOrEmpty(locShown)
                    ? 0
                    : Game1.dialogueFont.MeasureString(locShown).X * LOC_SCALE + rightReserve;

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

                const int AVA = 40;
                var avaRect = new Rectangle(contentX, row.Y + (row.Height - AVA) / 2, AVA, AVA);

                // Портрет на пергаментной плашке: жёсткая обводка спорила с деревянной панелью.
                b.Draw(Game1.staminaRect, avaRect, UiColors.Parchment);

                var  frame  = new Rectangle(avaRect.X + 3, avaRect.Y + 3, AVA - 6, AVA - 6);
                bool hasArt = _portraitCache.TryGetValue(npc, out Texture2D portrait)
                              && PortraitDraw.IsUsable(portrait);

                if (hasArt)
                {
                    // Берём только первый кадр: у модов портрет бывает полосой из нескольких кадров.
                    PortraitDraw.Draw(b, portrait, frame);
                }
                else
                {
                    string initial = npc.Length > 0 ? npc.Substring(0, 1).ToUpperInvariant() : "?";
                    var    label   = Game1.dialogueFont.MeasureString(initial) * 0.8f;
                    DrawTextScaled(b, Game1.dialogueFont, initial,
                        new Vector2(frame.X + (frame.Width - label.X) / 2f,
                                    frame.Y + (frame.Height - label.Y) / 2f),
                        0.8f, new Color(170, 132, 82));
                }

                // Мягкая рамка: светлая линия и тень снизу вместо жёсткого квадрата.
                UiTheme.Border(b, avaRect, new Color(202, 170, 118), 1);
                b.Draw(Game1.staminaRect,
                    new Rectangle(avaRect.X + 1, avaRect.Bottom - 2, AVA - 2, 1),
                    new Color(168, 132, 88));
                contentX = avaRect.Right + 10;

                float nameMaxW = row.Right - 10 - locW - contentX;
                if (nameMaxW < 70) nameMaxW = 70;

                string nameShown = FitScaled(Game1.dialogueFont, npc, nameMaxW, NAME_SCALE);
                float nameY = row.Y +
                    (row.Height - Game1.dialogueFont.MeasureString("A").Y * NAME_SCALE) / 2f;

                DrawTextScaled(b, Game1.dialogueFont, nameShown,
                    new Vector2(contentX, nameY), NAME_SCALE,
                    selected ? new Color(64, 36, 10) : UiColors.Ink);

                if (!string.IsNullOrEmpty(locShown))
                {
                    float locX = row.Right - 10 - rightReserve -
                        Game1.dialogueFont.MeasureString(locShown).X * LOC_SCALE;
                    float locY = row.Y +
                        (row.Height - Game1.dialogueFont.MeasureString("A").Y * LOC_SCALE) / 2f;

                    DrawTextScaled(b, Game1.dialogueFont, locShown,
                        new Vector2(locX, locY), LOC_SCALE,
                        selected ? new Color(96, 66, 34) : new Color(126, 106, 82));
                }

                // Обрезанные строки: полный текст показывается в тултипе.
                if (hovered && (nameShown != npc || locShown != locFull))
                {
                    string source = _registry.NpcModSource.TryGetValue(npc, out string src) ? src : null;
                    _hoverText = npc
                        + (source != null ? " · " + source : string.Empty)
                        + (string.IsNullOrEmpty(locFull) ? string.Empty : " · " + locFull);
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
                DrawCentered(b, msg, Game1.dialogueFont, NpcListY + 60, UiColors.InkSoft, 0.72f);
            }
            else if (!(_state.SwitchTargetNPC && _registry.SelectedNpcNames.Count > 0))
            {
                int hintY = Math.Min(
                    NpcListY + Math.Min(NpcVisibleRows, _filteredNpcs.Count) * NPC_ROW_H + 10,
                    BY + BoxH - PAD - 26);
                DrawCentered(b, T("npc.hint.noSelection"), Game1.dialogueFont,
                    hintY, UiColors.Neutral, 0.68f);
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

            UiTheme.DrawVanillaScrollbar(b, up, down, track, thumbY, thumbH,
                up.Contains(mouse), down.Contains(mouse));
        }

        private void DrawResetButton(SpriteBatch b)
        {
            bool hasSelection = _state.SwitchTargetNPC && _registry.SelectedNpcNames.Count > 0;
            bool hover = NpcResetBtnRect().Contains(Game1.getMouseX(), Game1.getMouseY());

            // Сброс — деревянная кнопка с тёмно-красной подписью; без выбора она бледнеет.
            UiTheme.DrawButton(b, NpcResetBtnRect(), T("npc.reset"), hover,
                hasSelection ? new Color(146, 44, 30) : new Color(158, 136, 114));
        }

        // ── Click handling ──────────────────────────────────────────────────────────

        private void ClickNpc(int x, int y, bool playSound)
        {
            // Открытый список модов перехватывает клики.
            if (_modDropdownOpen)
            {
                int total = _modGroups.Count + 1;
                int shown = Math.Min(total, MOD_MAX_ROWS);

                for (int i = 0; i < shown; i++)
                {
                    int index = i + _modDropdownScroll;
                    if (index >= total) break;
                    if (!NpcModItemRect(i).Contains(x, y)) continue;

                    SetModFilter(index == 0 ? null : _modGroups[index - 1]);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }

                if (!NpcModBtnRect().Contains(x, y) && !NpcModListRect().Contains(x, y))
                {
                    _modDropdownOpen = false;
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

            if (NpcModBtnRect().Contains(x, y))
            {
                ToggleModDropdown();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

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

            Game1.playSound("smallSelect");
        }

        private void ScrollNpc(int delta) =>
            _npcScrollOffset = UiMath.ClampScroll(
                _npcScrollOffset + delta, _filteredNpcs.Count, NpcVisibleRows);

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
        }

        // ── Operations ──────────────────────────────────────────────────────────────

        private void FocusNpcSearch() => _searchFocused = true;

        private void ToggleModDropdown() => _modDropdownOpen = !_modDropdownOpen;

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
            _registry.SelectedNpcNames.Clear();
            _registry.CurrentNpcName = null;
            _state.SwitchTargetNPC = false;
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tiles.Clear();
            _registry.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
            _state.SwitchListFull = false;
        }

        private void ToggleNpcRow(int index)
        {
            if (index < 0 || index >= _filteredNpcs.Count) return;

            string name = _filteredNpcs[index];
            if (_state.SwitchTargetNPC && _registry.SelectedNpcNames.Contains(name))
            {
                _registry.SelectedNpcNames.Remove(name);
                if (_registry.SelectedNpcNames.Count == 0)
                {
                    _state.SwitchTargetNPC = false;
                    _registry.CurrentNpcName = null;
                }
            }
            else
            {
                _state.SwitchTargetNPC = true;
                _registry.SelectedNpcNames.Add(name);
                _registry.CurrentNpcName = name;
                _state.NpcSelected = index;
            }

            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;

            _tiles.Clear();
            _registry.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
            _state.SwitchListFull = false;
        }

        // ── Utilities ───────────────────────────────────────────────────────────────

        private IEnumerable<string> ModGroups() =>
            _registry.NpcModSource.Values.Distinct().OrderBy(s => s);
    }
}
