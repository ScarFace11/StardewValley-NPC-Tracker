using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {
        private Rectangle? MainSearchRect(MainFrame frame)
        {
            if (frame.ViewMode == MainViewMode.Location
                || (frame.ViewMode == MainViewMode.Schedule && frame.Scope == MainScope.Here))
                return null;

            var field = MainScopeFieldRect(frame);
            int width = field.X - MainGap - MainLeft;
            if (width < 140) return null;

            return new Rectangle(MainLeft, field.Y, width, field.Height);
        }

        // Поиск ищет имя, текущее место и следующую локацию: правило живёт в MainTabLayout и покрыто тестами.
        private List<MainPresenceRow> MainSearchRows(List<MainPresenceRow> rows) =>
            MainTabLayout.FilterSearch(rows, _state.MainSearch, DisplayLocationName);

        // Другого поиска в «По локации» нет: клик по полю открывает список локаций.
        private void FocusMainSearch()
        {
            _mainSearchFocused = true;
            _searchFocused = false;
            if (MainMode == MainViewMode.Location && !_mainLocationDropdownOpen)
                OpenMainLocationDropdown();
        }

        private void ClearMainSearch()
        {
            _state.MainSearch = string.Empty;
            _mainWorldScroll = 0;
            _mainSearchFocused = true;
            _searchFocused = false;
            RebuildInteractive();
        }

        private void ClearMainLocationSearch()
        {
            _state.MainLocationSearch = string.Empty;
            _mainSearchFocused = true;
            _searchFocused = false;
            RefreshMainLocationDropdown();
        }

        private void DeleteMainSearchLastChar()
        {
            if (MainMode == MainViewMode.Location)
            {
                if (string.IsNullOrEmpty(_state.MainLocationSearch)) return;

                _state.MainLocationSearch = _state.MainLocationSearch.Substring(0,
                    _state.MainLocationSearch.Length - 1);
                RefreshMainLocationDropdown();
                return;
            }

            if (string.IsNullOrEmpty(_state.MainSearch)) return;

            _state.MainSearch = _state.MainSearch.Substring(0, _state.MainSearch.Length - 1);
            _mainWorldScroll = 0;
        }

        private static Rectangle MainSearchClearRect(Rectangle field)
        {
            const int size = 24;
            return new Rectangle(field.Right - 32, field.Y + (field.Height - size) / 2,
                size, size);
        }

        private void DrawMainSearch(SpriteBatch b, Rectangle rect, Point mouse, string text,
            string placeholder, string tipKey, bool focused, bool tipWhenFocused = false)
        {
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                rect.X, rect.Y, rect.Width, rect.Height,
                _mainSearchFocused ? Color.White : new Color(244, 236, 220), 0.72f, false);

            text ??= string.Empty;
            bool empty = text.Length == 0;
            bool cursorOn = (int)(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 500) % 2 == 0;
            var font = Game1.smallFont;
            int textX = rect.X + 12;
            // Справа место под крестик, как в поле поиска на вкладке NPC.
            int textW = Math.Max(1, rect.Right - 44 - textX);
            int textY = rect.Y + (int)((rect.Height - font.MeasureString("A").Y) / 2f);

            if (empty && !focused)
            {
                // Подсказка занимает всю внутренность поля: крестику место нужно только вместе с вводом.
                int hintW = Math.Max(1, rect.Right - 12 - textX);
                UiText.DrawFaded(b, font, placeholder, new Vector2(textX, textY), hintW,
                    new Color(122, 104, 82));
            }
            else
            {
                // В фокусе поле показывает хвост строки и мигающий курсор, а не placeholder.
                string shown = SearchTextTail(font,
                    text + (focused && cursorOn ? "|" : ""), textW);
                b.DrawString(font, shown, new Vector2(textX, textY),
                    new Color(64, 46, 26), 0f, Vector2.Zero, 1f, SpriteEffects.None, 0.88f);
            }

            if (!empty)
                b.Draw(Game1.mouseCursors, MainSearchClearRect(rect),
                    new Rectangle(337, 494, 12, 12), Color.White);

            if (!empty && MainSearchClearRect(rect).Contains(mouse))
                _hoverText = T("main.search.clear.tip");
            else if (_hoverText == null && rect.Contains(mouse) && (!focused || tipWhenFocused))
                _hoverText = tipKey;
        }

        private void DrawMainListHeader(SpriteBatch b, MainFrame frame, Point mouse)
        {
            if (frame.ViewMode == MainViewMode.Location)
            {
                DrawMainLocationHeader(b, frame, mouse);
                return;
            }

            var field = MainScopeFieldRect(frame);

            if (MainSearchRect(frame) is Rectangle search)
                DrawMainSearch(b, search, mouse, _state.MainSearch,
                    T("main.search.placeholder"), T("main.search.tip"), _mainSearchFocused);

            DropdownLayout.DrawField(b, field, MainScopeLabelFor(frame.Scope));
            if (field.Contains(mouse)) _hoverText = T("main.scope.tip");
        }

        // Список режимов рисуется поверх таблицы, как фильтр на вкладке NPC.
        private void DrawMainScopeDropdown(SpriteBatch b, MainFrame frame)
        {
            if (!_mainScopeDropdownOpen || _mainScopeDropdownValues.Count == 0) return;

            var list = MainScopeDropdownRect(frame);
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = MainScopeDropdownRows(frame);
            _mainScopeDropdownScroll = UiMath.ClampScroll(_mainScopeDropdownScroll,
                _mainScopeDropdownValues.Count, rows);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            for (int row = 0; row < rows; row++)
            {
                int index = _mainScopeDropdownScroll + row;
                if (index >= _mainScopeDropdownValues.Count) break;

                var rect = DropdownLayout.RowRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;

                if (index == _mainScopeDropdownIndex) UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (rect.Contains(mouse)) UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                UiText.Draw(b, Game1.smallFont,
                    MainScopeLabelFor(_mainScopeDropdownValues[index]), rect,
                    UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);
            }

            if (MainScopeDropdownMaxScroll(frame) <= 0) return;

            var track = DropdownLayout.ScrollTrack(list);
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height, _mainScopeDropdownValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _mainScopeDropdownScroll, MainScopeDropdownMaxScroll(frame));
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
        }

        private void DrawMainWorld(SpriteBatch b, MainFrame frame)
        {
            if (frame.EmptySelected)
            {
                DrawMainEmptySelection(b, frame);
                return;
            }

            if (frame.RowCapacity <= 0) return;

            var rows = frame.Rows;
            if (rows.Count == 0)
            {
                DrawMainEmpty(b, frame);
                return;
            }

            int count = rows.Count;
            int shown = frame.Shown;
            _mainWorldScroll = UiMath.ClampScroll(_mainWorldScroll, count, shown);

            // Общая плашка таблицы: строки лежат на ней, как карточки в макете.
            int rowH = MainRowH;
            var listBox = new Rectangle(frame.ListLeft + MainListOffsetFor(frame), frame.TableTop,
                MainListWidthFor(frame),
                Math.Min(frame.ListBottom - frame.TableTop, MAIN_TABLE_TOP_PAD + shown * rowH));
            UiTheme.DrawRowBox(b, listBox, Color.White);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (frame.ShowExpand) DrawMainTableButton(b, frame);
            // Открытый список поверх строк не должен подсвечивать фон под собой.
            bool rowHover = !_mainScopeDropdownOpen && !_mainLocationDropdownOpen;

            int from = _mainWorldScroll;
            for (int i = from; i < count && i - from < shown; i++)
                DrawMainRowSlot(b, frame, MainWorldRowRect(frame, i - from), rows[i],
                    mouse, rowHover);

            if (frame.MaxScroll == 0) return;

            var track = MainWorldTrackRect(frame);
            int thumbH = MainWorldThumbH(frame);
            UiTheme.DrawScrollbar(b, track,
                UiMath.ThumbY(track.Y, track.Height, thumbH, _mainWorldScroll, frame.MaxScroll), thumbH);
        }

        private void DrawMainEmptySelection(SpriteBatch b, MainFrame frame)
        {
            if (MainListHFor(frame) <= 0) return;

            var rect = MainEmptySelectRect(frame);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            bool hover = rect.Contains(mouse);
            UiTheme.DrawButton(b, rect, T("main.emptySelect.button"), hover,
                hover ? UiColors.Gold : UiColors.Ink, style: UiTheme.ButtonStyle.Primary);
            if (hover) _hoverText = T("main.emptySelect.tip");
        }

        private void DrawMainEmpty(SpriteBatch b, MainFrame frame)
        {
            string empty = frame.ViewMode switch
            {
                MainViewMode.AtTime => T("main.time.empty"),
                // Пустую локацию уже назвала сводка: список остаётся чистым.
                MainViewMode.Location => null,
                _ => frame.Scope switch
                {
                    MainScope.All => T(_registry.BuildStatus.IsRunning
                        ? "main.now.building" : "main.now.emptyDepartures"),
                    MainScope.Selected => T("main.now.emptySelected"),
                    // Пустую локацию уже назвала сводка: в списке остаётся только подсказка.
                    _ => T("main.now.emptyHint"),
                },
            };
            if (string.IsNullOrEmpty(empty)) return;

            var lines = UiText.Wrap(Game1.smallFont, empty, frame.ListWidth);
            int maxLines = Math.Max(0, MainListHFor(frame) / MainLineH);
            int drawn = 0;

            foreach (string line in lines)
            {
                if (drawn >= maxLines) break;

                UiText.Draw(b, Game1.smallFont, line,
                    new Rectangle(frame.ListLeft, frame.ListTop + drawn * MainLineH,
                        frame.ListWidth, MainLineH),
                    drawn == 0 ? UiColors.Ink : UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full, 0f);
                drawn++;
            }
        }
    }
}
