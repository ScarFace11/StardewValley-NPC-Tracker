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
    /// <summary>Вкладка «NPC»: отрисовка шапки, списка и подсказок строк.</summary>
    public partial class TrackingMenu
    {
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
            DropdownLayout.DrawField(b, field, label);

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
            int total = _registry.Villagers.Count;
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
                string displayName = _registry.DisplayNameOf(npc);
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
                    UiTheme.DrawRowFrame(b, group, UiColors.RowFrame);
                }
                else if (!selected && (hovered
                    || (_npcKeyboardActive && i == _npcKeyboardIndex)))
                {
                    // Наведение и клавиатура используют ту же рамку, что и выбранные строки.
                    if (hovered)
                        UiTheme.DrawRowFill(b, row, Color.Wheat * 0.35f);
                    UiTheme.DrawRowFrame(b, row, UiColors.RowFrame);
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
                    string initial = displayName.Length > 0
                        ? displayName.Substring(0, 1).ToUpperInvariant() : "?";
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

                string nameShown = UiText.Fit(Game1.dialogueFont, displayName, nameMaxW);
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
                    _hoverText = BuildNpcRowTip(displayName, npc, locFull, source, next, approx,
                        noRoute, issue, error);
                }

            }

            if (_npcTable.FilteredNpcs.Count == 0)
            {
                string msg = _registry.Villagers.Count == 0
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
                    bool selected = HasSelection;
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
            if (!HasSelection) return;

            var rect = NpcResetBtnRect();
            bool hover = rect.Contains(Game1.getMouseX(), Game1.getMouseY());

            // Нейтральная деревянная кнопка: сброс выбора — не ошибка и не удаление.
            UiTheme.DrawButton(b, rect, T("npc.reset"), hover);

            if (hover) _hoverText = T("npc.reset.tip");
        }

        /// <summary>Подсказка строки NPC в едином формате: имя, текущая локация, источник, следующая остановка, пометки.</summary>
        private string BuildNpcRowTip(string displayName, string internalName, string location,
            string source, string next, bool approx, bool noRoute, string issue, string error)
        {
            var lines = new List<string>(8) { displayName };
            // Внутреннее имя — только здесь: по нему ищутся файлы расписаний и диагностика.
            if (!string.Equals(displayName, internalName, StringComparison.Ordinal))
                lines.Add("(" + internalName + ")");

            if (!string.IsNullOrEmpty(location))
                lines.Add(T("npc.row.tip.current", new { location }));

            NPC character = _registry.FindNpc(internalName);
            if (character == null) lines.Add(T("npc.row.tip.state", new { state = T("npc.state.notInWorld") }));
            else if (character.currentLocation == null)
                lines.Add(T("npc.row.tip.state", new { state = T("npc.state.unknown") }));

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
    }
}
