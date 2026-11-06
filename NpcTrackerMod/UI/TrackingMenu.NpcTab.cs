using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>"Residents" tab: search with magnifying glass, filter chips, NPC list with color indicators + location/time, selected NPC info panel.</summary>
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

        private Rectangle NpcResetBtnRect() =>
            new Rectangle(BX + BoxW - PAD - ResetBtnW, BY + 56, ResetBtnW, 42);

        private int NpcFilterY => NpcSearchRect().Bottom + 8;

        private int NpcDividerY => _modChips.Count == 0
            ? NpcFilterY + CHIP_H + 6
            : _modChips[_modChips.Count - 1].rect.Bottom + 8;

        private int NpcCountY => NpcDividerY + 12;
        private int NpcListY => NpcCountY + 24;
        private int NpcInfoY => NpcListY + (NpcVisibleRows * NPC_ROW_H) + 8;

        private Rectangle NpcRowRect(int visualIdx, int listW) =>
            new Rectangle(BX + PAD, NpcListY + visualIdx * NPC_ROW_H, listW, NPC_ROW_H - 2);

        // Filter chips cache
        private List<(string label, string mod, Rectangle rect)> _modChips
            = new List<(string label, string mod, Rectangle rect)>();

        // Portrait cache (built once per rebuild, not per frame)
        private Dictionary<string, Texture2D> _portraitCache
            = new Dictionary<string, Texture2D>();

        // NPC location/time cache for indicators
        private Dictionary<string, (string Location, int Time, NpcStatus Status)> _npcInfoCache
            = new Dictionary<string, (string, int, NpcStatus)>();

        // ── Filter rebuild ───────────────────────────────────────────────────────────

        private void RebuildNpcFilter()
        {
            IEnumerable<string> all = _registry.TotalNpcList.OrderBy(n => n);

            if (!string.IsNullOrEmpty(_npcSearch))
                all = all.Where(n =>
                    n.IndexOf(_npcSearch, StringComparison.OrdinalIgnoreCase) >= 0);

            if (_npcModFilter != null)
                all = all.Where(n =>
                    _registry.NpcModSource.TryGetValue(n, out string src) &&
                    src == _npcModFilter);

            if (_availableOnly)
            {
                var currentLoc = Game1.currentLocation?.Name;
                if (!string.IsNullOrEmpty(currentLoc))
                {
                    all = all.Where(n =>
                    {
                        var npc = FindNpc(n);
                        return npc?.currentLocation?.Name == currentLoc;
                    });
                }
            }

            _filteredNpcs = all.OrderBy(n => n).ToList();
            _npcScrollOffset = Math.Max(0,
                Math.Min(_npcScrollOffset, Math.Max(0, _filteredNpcs.Count - NpcVisibleRows)));

            _modChips = ComputeModChipRects();
            _portraitCache = BuildPortraitCache();
            _npcInfoCache = BuildNpcInfoCache();
        }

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
            foreach (string name in _registry.TotalNpcList)
            {
                var npc = FindNpc(name);
                string loc = npc?.currentLocation?.Name ?? "";
                int time = _state.TimeFilter;
                var status = GetNpcStatus(name, time);
                cache[name] = (loc, time, status);
            }
            return cache;
        }

        private NPC FindNpc(string name)
        {
            if (_registry.GameNpcs == null) return null;
            foreach (var n in _registry.GameNpcs)
            {
                if (n?.Name == name) return n;
            }
            return null;
        }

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
            DrawNpcList(b);
            if (_filteredNpcs.Count > NpcVisibleRows)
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

            float textY = rect.Y + (rect.Height - Game1.smallFont.MeasureString("A").Y) / 2f;
            Utility.drawTextWithShadow(b,
                TruncateToWidth(Game1.smallFont, display, rect.Width - 44),
                Game1.smallFont, new Vector2(rect.X + 34, textY), textColor);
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

                string shown = TruncateToWidth(
                    Game1.smallFont, label, rect.Width - 16);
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

            string shownText = TruncateToWidth(
                Game1.smallFont, text, BoxW - PAD * 2);
            Utility.drawTextWithShadow(b, shownText, Game1.smallFont,
                new Vector2(BX + PAD, NpcCountY), new Color(110, 95, 70));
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

                // Row background
                if (selected)
                    b.Draw(Game1.staminaRect, row, new Color(255, 215, 90, 90));
                else if (row.Contains(mouse))
                    b.Draw(Game1.staminaRect, row, HoverBg);

                bool hasInfo = _npcInfoCache.TryGetValue(npc, out var info);

                int rightReserve = NpcListScrollable ? SCROLLBAR_RESERVE : 4;

                // Правую колонку меряем первой: имя не должно на неё заезжать.
                string locTime = hasInfo ? DisplayLocationName(info.Location) : string.Empty;
                if (!string.IsNullOrEmpty(locTime) && info.Time >= 0)
                    locTime += "  " + FormatGameTime(info.Time);

                int locMaxW = MathHelper.Clamp((int)(listW * 0.40f), 60, Math.Max(60, listW - 170));
                locTime = TruncateToWidth(Game1.smallFont, locTime, locMaxW);

                int locW = string.IsNullOrEmpty(locTime)
                    ? 0
                    : (int)Game1.smallFont.MeasureString(locTime).X + 10 + rightReserve;

                int contentX = row.X + 8;
                float textY = row.Y + (row.Height - Game1.dialogueFont.MeasureString("A").Y) / 2f;

                if (hasInfo)
                {
                    DrawStatusDot(b, contentX, row.Y + (row.Height - INDICATOR_SIZE) / 2,
                        INDICATOR_SIZE, info.Status);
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
                    TruncateToWidth(Game1.dialogueFont, npc, nameMaxW),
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
            int trackX = BX + BoxW - PAD - 6;
            int trackY = NpcListY;
            int trackH = NpcVisibleRows * NPC_ROW_H;
            int thumbH = Math.Max(20, trackH * NpcVisibleRows / Math.Max(1, _filteredNpcs.Count));
            int thumbY = trackY + (trackH - thumbH) * _npcScrollOffset /
                         Math.Max(1, _filteredNpcs.Count - NpcVisibleRows);

            b.Draw(Game1.staminaRect, new Rectangle(trackX, trackY, 6, trackH),
                new Color(180, 165, 140, 100));
            b.Draw(Game1.staminaRect, new Rectangle(trackX, thumbY, 6, thumbH),
                new Color(130, 100, 60, 200));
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

            string label = TruncateToWidth(Game1.smallFont, T("npc.reset"), rect.Width - 14);
            var sz = Game1.smallFont.MeasureString(label);
            Utility.drawTextWithShadow(b, label, Game1.smallFont,
                new Vector2(rect.X + (rect.Width - sz.X) / 2f,
                            rect.Y + (rect.Height - sz.Y) / 2f),
                textColor);
        }

        // ── Click handling ──────────────────────────────────────────────────────────

        private void ClickNpc(int x, int y, bool playSound)
        {
            if (NpcSearchRect().Contains(x, y))
            {
                FocusNpcSearch();
                return;
            }
            _searchFocused = false;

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

            // NPC rows
            int listW = BoxW - PAD * 2;
            for (int i = _npcScrollOffset; i < Math.Min(_npcScrollOffset + NpcVisibleRows, _filteredNpcs.Count); i++)
            {
                var row = NpcRowRect(i - _npcScrollOffset, listW);
                if (!row.Contains(x, y)) continue;

                ToggleNpcRow(i);
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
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
