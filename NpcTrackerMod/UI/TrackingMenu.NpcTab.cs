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
        private const int CHIP_H = 28;
        private const int CHIP_GAP = 6;
        private const int INDICATOR_SIZE = 12;

        // Место справа под полоску прокрутки: иначе длинная локация рисуется под ней.
        private const int SCROLLBAR_RESERVE = 16;

        // ── Element positions ─────────────────────────────────────────────────────────
        // Кнопка сброса меряется по тексту и занимает не больше половины строки.
        private int ResetBtnW => MathHelper.Clamp(
            (int)Game1.smallFont.MeasureString(T("npc.reset")).X + 26,
            96,
            Math.Max(96, (BoxW - PAD * 2) / 2));

        /// <summary>Список прокручивается, поэтому справа нужно место под полоску.</summary>
        private bool NpcListScrollable => _filteredNpcs.Count > NpcVisibleRows;

        private Rectangle NpcSearchRect() =>
            new Rectangle(BX + PAD, BY + 56,
                Math.Max(70, BoxW - PAD * 2 - ResetBtnW - 10), 42);

        /// <summary>Крестик очистки внутри поля поиска.</summary>
        private Rectangle NpcSearchClearRect()
        {
            var search = NpcSearchRect();
            return new Rectangle(search.Right - 32, search.Y + 9, 24, 24);
        }

        private Rectangle NpcResetBtnRect() =>
            new Rectangle(BX + BoxW - PAD - ResetBtnW, BY + 56, ResetBtnW, 42);

        private int NpcFilterY => NpcSearchRect().Bottom + 8;

        private int NpcDividerY => _modChips.Count == 0
            ? NpcFilterY + CHIP_H + 6
            : _modChips[_modChips.Count - 1].rect.Bottom + 8;

        private int NpcCountY => NpcDividerY + 12;
        private int NpcListY => NpcCountY + 24;

        private Rectangle NpcRowRect(int visualIdx, int listW) =>
            new Rectangle(BX + PAD, NpcListY + visualIdx * NPC_ROW_H, listW, NPC_ROW_H - 2);

        private Rectangle NpcScrollTrackRect() =>
            new Rectangle(BX + BoxW - PAD - 6, NpcListY, 8, NpcVisibleRows * NPC_ROW_H);

        // ── Состояние списка ──────────────────────────────────────────────────────────
        private int _npcSortMode;              // 0 — имя, 1 — доступные, 2 — локация, 3 — источник
        private bool _npcScrollbarDragging;
        private int  _npcKeyboardIndex = -1;

        private static readonly string[] NpcSortKeys =
        {
            "npc.sort.name", "npc.sort.available", "npc.sort.location", "npc.sort.source"
        };

        private string NpcSortLabel =>
            T("npc.sort.prefix", new { mode = T(NpcSortKeys[_npcSortMode]) });

        private int NpcSortBtnW =>
            Math.Min((int)Game1.smallFont.MeasureString(NpcSortLabel).X + 20, BoxW - PAD * 2);

        private Rectangle NpcSortBtnRect()
        {
            int w = NpcSortBtnW;
            return new Rectangle(BX + BoxW - PAD - w, NpcCountY - 3, w, 24);
        }

        // Кеши списка
        private List<(string label, string mod, Rectangle rect)> _modChips
            = new List<(string label, string mod, Rectangle rect)>();

        private Dictionary<string, Texture2D> _portraitCache
            = new Dictionary<string, Texture2D>();

        private Dictionary<string, (string Location, int Time, NpcStatus Status)> _npcInfoCache
            = new Dictionary<string, (string, int, NpcStatus)>();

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
            _npcScrollOffset = Math.Max(0,
                Math.Min(_npcScrollOffset, Math.Max(0, _filteredNpcs.Count - NpcVisibleRows)));
            // Подсветка клавиатуры не включается сама: рамка появляется после первой стрелки.
            _npcKeyboardIndex = _filteredNpcs.Count == 0 || _npcKeyboardIndex < 0
                ? -1
                : Math.Min(_npcKeyboardIndex, _filteredNpcs.Count - 1);

            _modChips = ComputeModChipRects();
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
                case 3:
                    return source.OrderBy(SourceKey, cmp).ThenBy(n => n, cmp);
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

        private string SourceKey(string name) =>
            _registry.NpcModSource.TryGetValue(name, out string source) ? source : "~";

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

        private Dictionary<string, (string Location, int Time, NpcStatus Status)> BuildNpcInfoCache()
        {
            var cache = new Dictionary<string, (string, int, NpcStatus)>();
            int time = _state.TimeFilter;

            foreach (string name in _registry.TotalNpcList)
            {
                string loc = FindNpc(name)?.currentLocation?.Name ?? string.Empty;
                cache[name] = (loc, time, GetNpcStatus(name, time));
            }
            return cache;
        }

        private NPC FindNpc(string name) =>
            _npcByName.TryGetValue(name, out var npc) ? npc : null;

        private List<(string label, string mod, Rectangle rect)> ComputeModChipRects()
        {
            var result = new List<(string label, string mod, Rectangle rect)>();

            int cx = BX + PAD;
            int cy = NpcFilterY;
            int maxW = BX + PAD + (BoxW - PAD * 2);

            AddModChip(ref cx, ref cy, maxW, result, T("npc.filter.all"), null);
            AddModChip(ref cx, ref cy, maxW, result, T("npc.filter.available"), "__available__");
            foreach (string g in ModGroups())
                AddModChip(ref cx, ref cy, maxW, result, g, g);

            return result;
        }

        private void AddModChip(ref int cx, ref int cy, int maxW,
            List<(string label, string mod, Rectangle rect)> list, string label, string mod)
        {
            // Ширина чипа ограничена краем панели — иначе длинное имя мода вылезало за рамку.
            int right = Math.Min(maxW, BX + BoxW - PAD - 6);
            int w = Math.Min((int)Game1.smallFont.MeasureString(label).X + 20, right - (BX + PAD));

            if (cx + w > right && cx != BX + PAD)
            {
                cx = BX + PAD;
                cy += CHIP_H + 6;
            }

            w = Math.Max(40, Math.Min(w, right - cx));
            list.Add((label, mod, new Rectangle(cx, cy, w, CHIP_H)));
            cx += w + CHIP_GAP;
        }

        // ── Draw ─────────────────────────────────────────────────────────────────────

        private void DrawNpcTab(SpriteBatch b)
        {
            DrawSearchBox(b);
            DrawModChips(b);
            DrawResetButton(b);
            DrawDivider(b, NpcDividerY);
            DrawNpcCount(b);
            DrawSortButton(b);
            DrawNpcList(b);
            if (NpcListScrollable)
                DrawScrollbar(b);
        }

        private void DrawSearchBox(SpriteBatch b)
        {
            var rect = NpcSearchRect();

            drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                rect.X, rect.Y, rect.Width, rect.Height,
                _searchFocused ? Color.White : new Color(245, 240, 228), 1f, false);

            // Magnifying glass icon
            DrawSearchIcon(b, rect.X + 8, rect.Y + 10, 22);

            bool empty = string.IsNullOrEmpty(_npcSearch);
            string placeholder = T("npc.search.placeholder");
            string display = empty && !_searchFocused
                ? placeholder
                : _npcSearch + (_searchFocused ? "|" : "");
            Color textColor = empty && !_searchFocused ? Color.Gray : Game1.textColor;

            int textMax = rect.Width - 44 - (empty ? 0 : 24);
            float textY = rect.Y + (rect.Height - Game1.smallFont.MeasureString("A").Y) / 2f;
            Utility.drawTextWithShadow(b,
                UiTextFit.Fit(Game1.smallFont, display, textMax),
                Game1.smallFont, new Vector2(rect.X + 34, textY), textColor);

            if (!empty)
            {
                var clear = NpcSearchClearRect();
                b.Draw(Game1.mouseCursors, clear,
                    new Rectangle(337, 494, 12, 12), Color.White);
            }
        }

        private void DrawModChips(SpriteBatch b)
        {
            foreach (var (label, mod, rect) in _modChips)
            {
                bool active = mod == _npcModFilter ||
                              (mod == "__available__" && _availableOnly);

                var bg = active
                    ? new Color(255, 215, 120)
                    : new Color(215, 205, 188);

                drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                    rect.X, rect.Y, rect.Width, rect.Height, bg, 0.85f, false);

                string shown = UiTextFit.Fit(Game1.smallFont, label, rect.Width - 16);
                var sz = Game1.smallFont.MeasureString(shown);
                Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                    new Vector2(rect.X + 8, rect.Y + (rect.Height - sz.Y) / 2f),
                    active ? new Color(110, 65, 15) : Game1.textColor);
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

            int reserved = NpcSortBtnW + 12;
            string shownText = UiTextFit.Fit(
                Game1.smallFont, text, BoxW - PAD * 2 - reserved);
            Utility.drawTextWithShadow(b, shownText, Game1.smallFont,
                new Vector2(BX + PAD, NpcCountY), new Color(110, 95, 70));
        }

        private void DrawSortButton(SpriteBatch b)
        {
            var rect = NpcSortBtnRect();
            bool hover = rect.Contains(Game1.getMouseX(), Game1.getMouseY());

            drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                rect.X, rect.Y, rect.Width, rect.Height,
                hover ? new Color(255, 240, 200) : new Color(245, 240, 228), 0.8f, false);

            string label = UiTextFit.Fit(Game1.smallFont, NpcSortLabel, rect.Width - 10);
            var sz = Game1.smallFont.MeasureString(label);
            Utility.drawTextWithShadow(b, label, Game1.smallFont,
                new Vector2(rect.X + (rect.Width - sz.X) / 2f,
                            rect.Y + (rect.Height - sz.Y) / 2f),
                Game1.textColor);
        }

        private void DrawNpcList(SpriteBatch b)
        {
            int listW = BoxW - PAD * 2;
            int end = Math.Min(_npcScrollOffset + NpcVisibleRows, _filteredNpcs.Count);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            for (int i = _npcScrollOffset; i < end; i++)
            {
                string npc = _filteredNpcs[i];
                bool selected = _state.SwitchTargetNPC && _registry.SelectedNpcNames.Contains(npc);
                var row = NpcRowRect(i - _npcScrollOffset, listW);

                if (selected)
                    b.Draw(Game1.staminaRect, row, new Color(255, 215, 90, 90));
                else if (row.Contains(mouse))
                    b.Draw(Game1.staminaRect, row, new Color(200, 195, 180, 80));

                if (i == _npcKeyboardIndex)
                    UiTheme.Border(b, row, Color.Gold, 2);

                bool hasInfo = _npcInfoCache.TryGetValue(npc, out var info);

                int rightReserve = NpcListScrollable ? SCROLLBAR_RESERVE : 4;

                // Правую колонку меряем первой: имя не должно на неё заезжать.
                string locTime = hasInfo ? DisplayLocationName(info.Location) : string.Empty;
                if (!string.IsNullOrEmpty(locTime) && info.Time >= 0)
                    locTime += "  " + FormatGameTime(info.Time);

                int locMaxW = MathHelper.Clamp((int)(listW * 0.40f), 60, Math.Max(60, listW - 170));
                locTime = UiTextFit.Fit(Game1.smallFont, locTime, locMaxW);

                int locW = string.IsNullOrEmpty(locTime)
                    ? 0
                    : (int)Game1.smallFont.MeasureString(locTime).X + 10 + rightReserve;

                int contentX = row.X + 8;
                float textY = row.Y + (row.Height - Game1.dialogueFont.MeasureString("A").Y) / 2f;

                if (hasInfo)
                {
                    var dot = new Rectangle(contentX,
                        row.Y + (row.Height - INDICATOR_SIZE) / 2,
                        INDICATOR_SIZE, INDICATOR_SIZE);

                    DrawStatusDot(b, dot.X, dot.Y, dot.Width, info.Status);

                    // Подсказка по точке: цвет без легенды не читается.
                    if (dot.Contains(mouse.X, mouse.Y))
                        _hoverText = T("npc.status." + info.Status.ToString().ToLowerInvariant());
                }
                contentX += INDICATOR_SIZE + 10;

                int ava = Math.Min((int)Game1.dialogueFont.MeasureString("A").Y, row.Height - 6);
                var avaRect = new Rectangle(contentX, row.Y + (row.Height - ava) / 2, ava, ava);

                if (_portraitCache.TryGetValue(npc, out Texture2D portrait) && portrait != null)
                {
                    // Берём только первый кадр: у модов портрет бывает полосой из нескольких кадров.
                    PortraitDraw.Draw(b, portrait, avaRect);
                }
                else
                {
                    b.Draw(Game1.staminaRect, avaRect, new Color(198, 178, 142));
                    string initial = npc.Length > 0 ? npc.Substring(0, 1).ToUpperInvariant() : "?";
                    var insz = Game1.smallFont.MeasureString(initial);
                    Utility.drawTextWithShadow(b, initial, Game1.smallFont,
                        new Vector2(avaRect.X + (ava - insz.X) / 2f,
                                    avaRect.Y + (ava - insz.Y) / 2f),
                        new Color(110, 90, 65));
                }

                contentX = avaRect.Right + 8;

                int nameMaxW = row.Right - 10 - locW - contentX;
                if (nameMaxW < 60) nameMaxW = 60;

                Utility.drawTextWithShadow(b,
                    UiTextFit.Fit(Game1.dialogueFont, npc, nameMaxW),
                    Game1.dialogueFont, new Vector2(contentX, textY),
                    selected ? new Color(120, 70, 10) : Game1.textColor);

                if (!string.IsNullOrEmpty(locTime))
                {
                    var locSz = Game1.smallFont.MeasureString(locTime);
                    Utility.drawTextWithShadow(b, locTime, Game1.smallFont,
                        new Vector2(row.Right - locSz.X - 10 - rightReserve,
                                    row.Y + (row.Height - locSz.Y) / 2f),
                        new Color(140, 128, 110));
                }
            }

            if (_filteredNpcs.Count == 0)
            {
                string msg = _registry.TotalNpcList.Count == 0
                    ? T("npc.empty.waitForDay")
                    : T("npc.empty.notFound");
                DrawCentered(b, msg, Game1.smallFont, NpcListY + 60, Color.Gray);
            }
            else if (!(_state.SwitchTargetNPC && _registry.SelectedNpcNames.Count > 0))
            {
                int hintY = Math.Min(
                    NpcListY + Math.Min(NpcVisibleRows, _filteredNpcs.Count) * NPC_ROW_H + 10,
                    BY + BoxH - PAD - 26);
                DrawCentered(b, T("npc.hint.noSelection"), Game1.smallFont,
                    hintY, new Color(120, 110, 90));
            }
        }

        private void DrawScrollbar(SpriteBatch b)
        {
            var track = NpcScrollTrackRect();
            int count = Math.Max(1, _filteredNpcs.Count);
            int thumbH = Math.Max(20, track.Height * NpcVisibleRows / count);
            int maxOff = Math.Max(1, _filteredNpcs.Count - NpcVisibleRows);
            int thumbY = track.Y + (track.Height - thumbH) * _npcScrollOffset / maxOff;

            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
        }

        private void DrawResetButton(SpriteBatch b)
        {
            var rect = NpcResetBtnRect();
            bool hasSelection = _state.SwitchTargetNPC && _registry.SelectedNpcNames.Count > 0;

            var bgColor = hasSelection
                ? new Color(200, 80, 60)
                : new Color(180, 165, 140, 120);
            var textColor = hasSelection ? Color.White : new Color(140, 130, 115);

            drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                rect.X, rect.Y, rect.Width, rect.Height, bgColor, 0.85f, false);

            string label = UiTextFit.Fit(Game1.smallFont, T("npc.reset"), rect.Width - 14);
            var sz = Game1.smallFont.MeasureString(label);
            Utility.drawTextWithShadow(b, label, Game1.smallFont,
                new Vector2(rect.X + (rect.Width - sz.X) / 2f,
                            rect.Y + (rect.Height - sz.Y) / 2f),
                textColor);
        }

        // ── Click handling ──────────────────────────────────────────────────────────

        private void ClickNpc(int x, int y, bool playSound)
        {
            // Крестик очистки поиска.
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

            // Сортировка.
            if (NpcSortBtnRect().Contains(x, y))
            {
                _npcSortMode = (_npcSortMode + 1) % NpcSortKeys.Length;
                RebuildNpcFilter();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // Filter chips
            foreach (var (_, mod, rect) in _modChips)
            {
                if (!rect.Contains(x, y)) continue;

                if (mod == "__available__")
                {
                    _availableOnly = !_availableOnly;
                    RebuildNpcFilter();
                }
                else
                {
                    ToggleModFilter(mod);
                }
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // Reset button
            if (NpcResetBtnRect().Contains(x, y))
            {
                ResetNpcSelection();
                if (playSound) Game1.playSound("bigDeSelect");
                return;
            }

            // Полоска прокрутки — тянется мышью.
            if (NpcListScrollable && NpcScrollTrackRect().Contains(x, y))
            {
                _npcScrollbarDragging = true;
                ApplyNpcScrollFromY(y);
                if (playSound) Game1.playSound("smallSelect");
                return;
            }

            // NPC rows
            int listW = BoxW - PAD * 2;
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

            if (_npcKeyboardIndex < 0) _npcKeyboardIndex = _npcScrollOffset;
            _npcKeyboardIndex = MathHelper.Clamp(_npcKeyboardIndex + delta, 0, _filteredNpcs.Count - 1);

            if (_npcKeyboardIndex < _npcScrollOffset)
                _npcScrollOffset = _npcKeyboardIndex;
            else if (_npcKeyboardIndex >= _npcScrollOffset + NpcVisibleRows)
                _npcScrollOffset = _npcKeyboardIndex - NpcVisibleRows + 1;

            Game1.playSound("smallSelect");
        }

        private void ScrollNpc(int delta)
        {
            _npcScrollOffset = MathHelper.Clamp(
                _npcScrollOffset + delta, 0,
                Math.Max(0, _filteredNpcs.Count - NpcVisibleRows));
        }

        private void ActivateNpcSelection()
        {
            if (_npcKeyboardIndex < 0 || _npcKeyboardIndex >= _filteredNpcs.Count) return;
            ToggleNpcRow(_npcKeyboardIndex);
            Game1.playSound("drumkit6");
        }

        private void ApplyNpcScrollFromY(int y)
        {
            int maxOff = _filteredNpcs.Count - NpcVisibleRows;
            if (maxOff <= 0) return;

            var track = NpcScrollTrackRect();
            int thumbH = Math.Max(20, track.Height * NpcVisibleRows /
                                      Math.Max(1, _filteredNpcs.Count));
            int range = Math.Max(1, track.Height - thumbH);

            float t = MathHelper.Clamp(
                (float)(y - track.Y - thumbH / 2f) / range, 0f, 1f);
            _npcScrollOffset = (int)Math.Round(t * maxOff);
        }

        // ── Operations ──────────────────────────────────────────────────────────────

        private void FocusNpcSearch() => _searchFocused = true;

        private void ToggleModFilter(string mod)
        {
            _npcModFilter = _npcModFilter == mod ? null : mod;
            _availableOnly = false;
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
