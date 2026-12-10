using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Tracking;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {

        // Список выровнен по полю локации; первая строка внутри — поле поиска.
        private Rectangle MainLocationDropdownRect(MainFrame frame) =>
            DropdownLayout.ListRect(MainLocationFieldRect(frame),
                Math.Min(_mainLocationDropdownValues.Count, DropdownLayout.MaxRows - 1),
                Frame, MainLocationHeaderRows * DropdownLayout.RowH, alignToField: true);

        // Две служебные строки сверху: поиск и фильтр «только с жителями».
        private static int MainLocationHeaderRows => 2;

        // Полоса прокрутки занимает место, только когда список действительно листается.
        private int MainLocationListReserve(Rectangle list) =>
            _mainLocationDropdownValues.Count > MainLocationDropdownRows(list)
                ? ScrollPane.Inset : 0;

        private Rectangle MainLocationSearchRowRect(Rectangle list) =>
            MainLocationRowRect(list, 0);

        private Rectangle MainLocationFilterRowRect(Rectangle list) =>
            MainLocationRowRect(list, 1);

        private Rectangle MainLocationValueRect(Rectangle list, int row) =>
            MainLocationRowRect(list, row + MainLocationHeaderRows);

        // Строка тянется до правого края рамки, если скроллбара нет.
        private Rectangle MainLocationRowRect(Rectangle list, int row) =>
            new Rectangle(list.X + 8, list.Y + 4 + row * DropdownLayout.RowH,
                Math.Max(1, list.Width - 8 - MainLocationListReserve(list)),
                DropdownLayout.RowH - 2);

        private static int MainLocationDropdownRows(Rectangle list) =>
            Math.Max(0, (list.Height - 8 - MainLocationHeaderRows * DropdownLayout.RowH)
                / DropdownLayout.RowH);

        private int MainLocationDropdownRows(MainFrame frame) =>
            MainLocationDropdownRows(MainLocationDropdownRect(frame));

        private int MainLocationDropdownMaxScroll(MainFrame frame) =>
            UiMath.ScrollMax(_mainLocationDropdownValues.Count,
                MainLocationDropdownRows(frame));

        private void ToggleMainLocationDropdown()
        {
            if (_mainLocationDropdownOpen)
            {
                CloseMainLocationDropdown();
                return;
            }

            OpenMainLocationDropdown();
        }

        private void OpenMainLocationDropdown()
        {
            CloseMainScopeDropdown(false);
            _mainLocationDropdownOpen = true;
            // Ввод сразу попадает в поиск внутри списка.
            _mainSearchFocused = true;
            _searchFocused = false;
            RebuildMainLocationValues();
            RebuildInteractive();
        }

        // Поиск сужает выпадающий список, не меняя сам набор известных локаций.
        private void RefreshMainLocationDropdown()
        {
            if (!_mainLocationDropdownOpen) return;

            RebuildMainLocationValues();
            RebuildInteractive();
        }

        // Курсор встаёт на выбранную локацию, а если поиск её скрыл — на «Текущую».
        private void RebuildMainLocationValues()
        {
            _mainLocationDropdownValues.Clear();
            _mainLocationDropdownValues.Add(string.Empty);
            _mainLocationDropdownValues.AddRange(MainLocationFilteredChoices());

            int selected = string.IsNullOrEmpty(_mainLocationName)
                ? 0
                : _mainLocationDropdownValues.IndexOf(_mainLocationName);
            _mainLocationDropdownIndex = selected >= 0 ? selected : 0;
            _mainLocationDropdownScroll = 0;
        }

        // Поиск локации принимает и имя жителя: тогда видны все места из его расписания.
        private List<string> MainLocationFilteredChoices()
        {
            string query = _state.MainLocationSearch?.Trim();
            var all = MainLocationChoices();
            if (string.IsNullOrEmpty(query))
            {
                var plain = new List<string>(all);
                if (_mainLocationOnlyPopulated)
                    plain.RemoveAll(name => MainLocationPresent(name).Count == 0);

                return plain;
            }

            var npcNames = new List<string>(MainLocationNpcMatches(query));
            var matches = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in all)
            {
                if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || DisplayLocationName(name).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    seen.Add(name);
            }

            var npcLocations = new HashSet<string>(StringComparer.Ordinal);
            foreach (string npc in npcNames)
            {
                foreach (string location in MainNpcLocations(npc))
                {
                    if (npcLocations.Contains(location) || !all.Contains(location)) continue;

                    npcLocations.Add(location);
                }
            }

            // Порядок остаётся порядком списка локаций, а не порядком найденных жителей.
            foreach (string name in all)
                if (seen.Contains(name) || npcLocations.Contains(name)) matches.Add(name);

            // Фильтр «только с жителями» не сужает поиск по имени: там важны и будущие локации.
            if (_mainLocationOnlyPopulated && npcNames.Count == 0)
                matches.RemoveAll(name => MainLocationPresent(name).Count == 0);

            return matches;
        }

        // Жители, чьё имя или подпись содержит запрос: поиск локаций ищет и по NPC.
        private IEnumerable<string> MainLocationNpcMatches(string query)
        {
            foreach (var villager in _registry.Villagers)
            {
                if (villager.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || villager.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    yield return villager.Name;
            }
        }

        // Все места жителя: текущая локация и локации из отрезков его расписания.
        private IEnumerable<string> MainNpcLocations(string npc)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string here = _registry.FindNpc(npc)?.currentLocation?.Name;
            if (!string.IsNullOrEmpty(here) && seen.Add(here)) yield return here;

            var spans = MainSpansFor(npc);
            if (spans == null) yield break;

            foreach (var span in spans)
                if (!string.IsNullOrEmpty(span.Location) && seen.Add(span.Location))
                    yield return span.Location;
        }

        private void CloseMainLocationDropdown(bool rebuild = true)
        {
            if (!_mainLocationDropdownOpen) return;

            _mainLocationDropdownOpen = false;
            _mainLocationDropdownValues.Clear();
            _mainLocationDropdownScroll = 0;
            // Поиск живёт только внутри открытого списка: следующее открытие начинается с полного набора.
            _state.MainLocationSearch = string.Empty;
            _mainSearchFocused = false;
            if (rebuild) RebuildInteractive();
        }

        private void ApplyMainLocation(int index)
        {
            if (index < 0 || index >= _mainLocationDropdownValues.Count) return;

            string value = _mainLocationDropdownValues[index];
            _mainLocationName = string.IsNullOrEmpty(value) ? null : value;
            _mainWorldScroll = 0;
            CloseMainLocationDropdown();
        }

        private void MoveMainLocationDropdown(MainFrame frame, int delta)
        {
            if (!_mainLocationDropdownOpen || _mainLocationDropdownValues.Count == 0
                || MainLocationDropdownRows(frame) <= 0) return;

            _mainLocationDropdownIndex = UiMath.WrapIndex(_mainLocationDropdownIndex, delta,
                _mainLocationDropdownValues.Count);
            EnsureMainLocationDropdownVisible(frame);
            Game1.playSound("smallSelect");
        }

        private void EnsureMainLocationDropdownVisible(MainFrame frame)
        {
            int rows = MainLocationDropdownRows(frame);
            if (rows <= 0)
            {
                _mainLocationDropdownScroll = 0;
                return;
            }
            if (_mainLocationDropdownIndex < _mainLocationDropdownScroll)
                _mainLocationDropdownScroll = _mainLocationDropdownIndex;
            else if (_mainLocationDropdownIndex >= _mainLocationDropdownScroll + rows)
                _mainLocationDropdownScroll = _mainLocationDropdownIndex - rows + 1;

            _mainLocationDropdownScroll = UiMath.ClampScroll(_mainLocationDropdownScroll,
                _mainLocationDropdownValues.Count, rows);
        }

        private void ScrollMainLocationDropdown(int delta)
        {
            if (!_mainLocationDropdownOpen) return;

            int rows = MainLocationDropdownRows(BuildMainFrame());
            if (rows <= 0)
            {
                _mainLocationDropdownScroll = 0;
                return;
            }

            _mainLocationDropdownScroll = UiMath.ClampScroll(
                _mainLocationDropdownScroll + delta,
                _mainLocationDropdownValues.Count,
                MainLocationDropdownRows(BuildMainFrame()));
        }

        private bool ClickMainLocationDropdown(MainFrame frame, int x, int y)
        {
            if (!_mainLocationDropdownOpen) return false;

            var list = MainLocationDropdownRect(frame);
            if (list.Contains(x, y))
            {
                var searchRow = MainLocationSearchRowRect(list);
                if (searchRow.Contains(x, y))
                {
                    if (!string.IsNullOrEmpty(_state.MainLocationSearch)
                        && MainSearchClearRect(searchRow).Contains(x, y))
                    {
                        ClearMainLocationSearch();
                    }
                    else
                    {
                        FocusMainSearch();
                    }
                    return true;
                }

                if (MainLocationFilterRowRect(list).Contains(x, y))
                {
                    ToggleMainLocationOnlyPopulated();
                    return true;
                }

                int row = (y - list.Y - 4
                    - MainLocationHeaderRows * DropdownLayout.RowH) / DropdownLayout.RowH;
                int index = _mainLocationDropdownScroll + row;
                if (row >= 0 && row < MainLocationDropdownRows(frame)
                    && index < _mainLocationDropdownValues.Count)
                    ApplyMainLocation(index);
                return true;
            }

            // Повторный клик по полю только закрывает список; переключатели обрабатываются дальше.
            bool continuesToControls = MainModeSlotAt(frame, x, y) >= 0
                || MainLocationGroupRect(frame).Contains(x, y);
            CloseMainLocationDropdown();
            return !continuesToControls;
        }

        private bool HandleMainLocationDropdownKey(MainFrame frame, Keys key)
        {
            if (!_mainLocationDropdownOpen) return false;

            switch (key)
            {
                case Keys.Up: MoveMainLocationDropdown(frame, -1); return true;
                case Keys.Down: MoveMainLocationDropdown(frame, +1); return true;
                case Keys.Enter:
                case Keys.Space: ApplyMainLocation(_mainLocationDropdownIndex); return true;
                case Keys.Escape: CloseMainLocationDropdown(); return true;
                case Keys.Tab: CloseMainLocationDropdown(); return false;
                default: return false;
            }
        }

        // Фильтр списка локаций: только те, где сейчас стоят жители.
        private void ToggleMainLocationOnlyPopulated()
        {
            _mainLocationOnlyPopulated = !_mainLocationOnlyPopulated;
            _mainLocationDropdownScroll = 0;
            RefreshMainLocationDropdown();
        }

        // Жители строки: в поиске по имени — сам житель, иначе — кто стоит в локации сейчас.
        private List<(string Name, bool Here)> MainLocationRowNpcs(string location)
        {
            location = MainLocationKey(location);
            var result = new List<(string, bool)>();
            string query = _state.MainLocationSearch?.Trim();
            var matched = string.IsNullOrEmpty(query)
                ? new List<string>()
                : new List<string>(MainLocationNpcMatches(query));

            if (matched.Count == 0)
            {
                foreach (string name in MainLocationPresent(location)) result.Add((name, true));
                return result;
            }

            foreach (string npc in matched)
            {
                bool here = SameLocation(_registry.FindNpc(npc)?.currentLocation?.Name, location);
                if (here || MainNpcVisitsLocation(npc, location)) result.Add((npc, here));
            }

            return result;
        }

        private bool MainNpcVisitsLocation(string npc, string location)
        {
            var spans = MainSpansFor(npc);
            if (spans == null) return false;

            foreach (var span in spans)
                if (SameLocation(span.Location, location)) return true;

            return false;
        }

        // Пустое значение списка — текущая локация игрока: её жители показываются так же, как у остальных.
        private static string MainLocationKey(string location) =>
            string.IsNullOrEmpty(location) ? Game1.currentLocation?.Name : location;

        private const int MAIN_LOCATION_ICON = 26;
        private const int MAIN_LOCATION_ICON_GAP = 4;
        private const int MAIN_LOCATION_ARROW_W = 12;
        private const int MAIN_LOCATION_ARROW_GAP = 2;

        private void AddMainLocationDropdownInteractive(MainFrame frame)
        {
            if (!_mainLocationDropdownOpen) return;

            var list = MainLocationDropdownRect(frame);
            if (list.Height <= 8 || MainLocationDropdownRows(frame) <= 0) return;

            var searchRow = MainLocationSearchRowRect(list);
            _interactive.Add((searchRow, FocusMainSearch, T("main.location.search.tip")));
            if (!string.IsNullOrEmpty(_state.MainLocationSearch))
                _interactive.Add((MainSearchClearRect(searchRow),
                    ClearMainLocationSearch, T("main.search.clear.tip")));
            _interactive.Add((MainLocationFilterRowRect(list), ToggleMainLocationOnlyPopulated,
                T("main.location.filter.tip")));
            for (int row = 0; row < MainLocationDropdownRows(frame); row++)
            {
                int index = _mainLocationDropdownScroll + row;
                if (index >= _mainLocationDropdownValues.Count) break;

                int picked = index;
                _interactive.Add((MainLocationValueRect(list, row),
                    () => ApplyMainLocation(picked),
                    MainLocationLabelFor(_mainLocationDropdownValues[index])));
            }
        }

        private void DrawMainLocationDropdown(SpriteBatch b, MainFrame frame)
        {
            if (!_mainLocationDropdownOpen || _mainLocationDropdownValues.Count == 0) return;

            var list = MainLocationDropdownRect(frame);
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = MainLocationDropdownRows(frame);
            if (rows <= 0) return;
            _mainLocationDropdownScroll = UiMath.ClampScroll(_mainLocationDropdownScroll,
                _mainLocationDropdownValues.Count, rows);

            _mainLocationTipValue = null;
            _mainLocationTipNpcs = null;

            // Поиск и фильтр сидят на своей плашке: список под ними начинается за её рамкой.
            var header = new Rectangle(list.X + 8, list.Y + 4,
                Math.Max(1, list.Width - 8 - MainLocationListReserve(list)),
                MainLocationHeaderRows * DropdownLayout.RowH - 2);
            // Служебная плашка нейтральная: пшеничный тон остаётся только у выбранной локации.
            UiTheme.DrawRowFill(b, header, UiColors.Parchment);
            UiTheme.DrawRowFrame(b, header, UiColors.RowFrame);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            DrawMainSearch(b, MainLocationSearchRowRect(list), mouse,
                _state.MainLocationSearch, T("main.location.search.placeholder"),
                T("main.location.search.tip"), _mainSearchFocused, tipWhenFocused: true);

            var filterRow = MainLocationFilterRowRect(list);
            // Наведение не закрашивает нижнюю кромку рамки плашки поиска и фильтра.
            if (filterRow.Contains(mouse))
                UiTheme.DrawRowFill(b, new Rectangle(filterRow.X + 8, filterRow.Y,
                    Math.Max(1, filterRow.Width - 16), filterRow.Height - 8), UiColors.RowHover);
            UiTheme.DrawCheckSprite(b, filterRow.X + 8,
                filterRow.Y + (filterRow.Height - 31) / 2, _mainLocationOnlyPopulated);
            UiText.Draw(b, Game1.smallFont, T("main.location.filter"),
                new Rectangle(filterRow.X + 46, filterRow.Y, filterRow.Width - 46, filterRow.Height),
                UiColors.Ink, UiTextAlign.Left, 1f, false, 0.88f, null);

            for (int row = 0; row < rows; row++)
            {
                int index = _mainLocationDropdownScroll + row;
                if (index >= _mainLocationDropdownValues.Count) break;

                var rect = MainLocationValueRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;

                if (index == _mainLocationDropdownIndex)
                {
                    // Выделение внутри строки: рамка не заходит на кромку списка и скроллбар.
                    var selection = new Rectangle(rect.X + 4, rect.Y + 2,
                        Math.Max(1, rect.Width - 8), Math.Max(1, rect.Height - 4));
                    UiTheme.DrawRowFill(b, selection, UiColors.RowCurrent);
                    UiTheme.DrawRowFrame(b, selection, UiColors.RowFrame);
                }
                else if (rect.Contains(mouse)) UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                DrawMainLocationRow(b, rect, _mainLocationDropdownValues[index], mouse);
            }

            if (MainLocationDropdownMaxScroll(frame) <= 0)
            {
                DrawMainLocationNpcTip(b);
                return;
            }

            // Жёлоб начинается под служебными строками поиска и фильтра.
            var track = DropdownLayout.ScrollTrack(list);
            track = new Rectangle(track.X, track.Y + MainLocationHeaderRows * DropdownLayout.RowH,
                track.Width,
                Math.Max(1, track.Height - MainLocationHeaderRows * DropdownLayout.RowH));
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height,
                _mainLocationDropdownValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _mainLocationDropdownScroll, MainLocationDropdownMaxScroll(frame));
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
            DrawMainLocationNpcTip(b);
        }

        // Строка локации: название, а справа — портреты тех, кто там сейчас или пойдёт туда.
        private void DrawMainLocationRow(SpriteBatch b, Rectangle rect, string location, Point mouse)
        {
            string label = MainLocationLabelFor(location);
            var npcs = MainLocationRowNpcs(location);

            // Не больше двух портретов: остальные показывает «+N», а полный список — в подсказке.
            const int maxIcons = 2;
            const int minTextW = 80;
            int iconUnit = MAIN_LOCATION_ICON + MAIN_LOCATION_ICON_GAP;
            int fit = Math.Min(maxIcons, npcs.Count);
            int overflowW = 0;
            int iconsW = fit * iconUnit;
            while (fit > 0)
            {
                overflowW = npcs.Count > fit
                    ? Math.Max(MAIN_LOCATION_ICON,
                        MainLabelW("+" + (npcs.Count - fit)) + 12)
                    : 0;
                iconsW = fit * iconUnit + overflowW;
                if (rect.Width - 18 - iconsW >= minTextW) break;

                fit--;
            }
            if (fit == 0) iconsW = 0;

            int textW = Math.Max(1, rect.Width - 18 - iconsW);
            string fitLabel = UiText.Fit(Game1.smallFont, label, textW);

            UiText.Draw(b, Game1.smallFont, label,
                new Rectangle(rect.X + 8, rect.Y, textW, rect.Height),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);

            int x = rect.Right - 8 - iconsW;
            for (int i = 0; i < fit; i++)
            {
                var entry = npcs[i];
                var avatar = new Rectangle(x, rect.Y + (rect.Height - MAIN_LOCATION_ICON) / 2,
                    MAIN_LOCATION_ICON, MAIN_LOCATION_ICON);
                var npc = _registry.FindNpc(entry.Name);
                NpcAvatarDraw.TryDraw(b, npc, npc?.Portrait, avatar,
                    preferPortrait: !_config.ShowGameFaces);

                // Стрелка лежит на самом портрете: у длинного ряда видно, чья она.
                if (!entry.Here) DrawMainLocationGoArrow(b, avatar);

                x += iconUnit;
            }

            if (fit > 0 && npcs.Count > fit)
            {
                // Счётчик — маленькая деревянная плашка из текстуры меню, а не голый текст.
                var badge = new Rectangle(x, rect.Y + (rect.Height - MAIN_LOCATION_ICON) / 2,
                    Math.Min(overflowW, Math.Max(1, rect.Right - 8 - x)), MAIN_LOCATION_ICON);
                UiTheme.DrawRowBox(b, badge, Color.White);
                UiText.Draw(b, Game1.smallFont, "+" + (npcs.Count - fit), badge,
                    UiColors.Ink, UiTextAlign.Center, 1f, false, 0.88f, null);
            }

            if (rect.Contains(mouse) && (fitLabel != label || fit < npcs.Count))
            {
                _mainLocationTipValue = MainLocationKey(location);
                _mainLocationTipNpcs = npcs;
            }
        }

        // Стрелка «пойдёт сюда» в правом нижнем углу портрета, а не отдельной колонкой.
        private static void DrawMainLocationGoArrow(SpriteBatch b, Rectangle avatar) =>
            DrawArrow(b, new Rectangle(avatar.Right - MAIN_LOCATION_ARROW_W,
                avatar.Bottom - 11, MAIN_LOCATION_ARROW_W, 11), left: false);

        // Подсказка строки: полное название и все портреты, если в строке они не поместились.
        private void DrawMainLocationNpcTip(SpriteBatch b)
        {
            if (_mainLocationTipNpcs == null || _mainLocationTipNpcs.Count == 0) return;

            const int pad = 16;
            const int icon = 34;
            const int gap = 8;
            const int titleH = 24;
            var font = Game1.smallFont;
            string title = MainLocationLabelFor(_mainLocationTipValue);
            int cols = Math.Min(8, _mainLocationTipNpcs.Count);
            int rows = (_mainLocationTipNpcs.Count + cols - 1) / cols;
            int gridW = cols * icon + (cols - 1) * gap;
            int panelW = Math.Max((int)UiMeasure.Width(font, title) + pad * 2, gridW + pad * 2);
            int panelH = pad * 2 + titleH + rows * icon + (rows - 1) * gap + 6;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            int x = Math.Max(8, Math.Min(mouse.X + 32, Game1.uiViewport.Width - 8 - panelW));
            int y = Math.Max(8, Math.Min(mouse.Y + 26, Game1.uiViewport.Height - 8 - panelH));
            var panel = new Rectangle(x, y, panelW, panelH);
            UiTheme.DrawPanel(b, panel);

            UiText.Draw(b, font, title,
                new Rectangle(panel.X + pad, panel.Y + pad, panel.Width - pad * 2, titleH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.9f, null);

            for (int i = 0; i < _mainLocationTipNpcs.Count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                var rect = new Rectangle(panel.X + pad + col * (icon + gap),
                    panel.Y + pad + titleH + row * (icon + gap), icon, icon);
                var entry = _mainLocationTipNpcs[i];
                var npc = _registry.FindNpc(entry.Name);
                NpcAvatarDraw.TryDraw(b, npc, npc?.Portrait, rect,
                    preferPortrait: !_config.ShowGameFaces);
                if (!entry.Here) DrawMainLocationGoArrow(b, rect);
            }
        }

        // Строка локации: имя, событие второй строкой и время до него справа.

    }
}
