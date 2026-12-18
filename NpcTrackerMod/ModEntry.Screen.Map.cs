using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Tracking;
using NpcTrackerMod.UI;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod
{
    public partial class ModEntry
    {
        // Прокрутка списка NPC на карте: панель слева, строки с аватаром и именем.
        private int _mapPanelScroll;
        private int _mapPanelMaxScroll;
        private bool _mapRoutesDrawnBeforeLabels;
        private readonly ThumbDrag _mapPanelDrag = new ThumbDrag();

        // Жёлоб прокрутки у обоих списков карты один: ширина и зазор до строк.
        private const int MapScrollW = 16;
        private const int MapScrollGap = 6;

        // Строки панели за последний кадр: клик ищет NPC по ним.
        private readonly List<(Rectangle Rect, string Name)> _mapPanelRows
            = new List<(Rectangle, string)>();
        private Rectangle _mapPanelSearchRect;
        private Rectangle _mapPanelClearRect;
        private Rectangle _mapFavHeaderRect;
        private bool _mapFavOpen;
        private readonly List<(Rectangle Rect, string Name)> _mapFavRows
            = new List<(Rectangle, string)>();
        private Rectangle _mapFavResetRect;
        private Rectangle _mapFavArea;
        private readonly ThumbDrag _mapFavDrag = new ThumbDrag();
        private int _mapFavScroll;
        private int _mapFavMaxScroll;
        private bool _mapPanelSearchFocused;
        private bool _mapTextInputHooked;

        // Список панели пересобирается только при смене состава, поиска или выбора.
        private readonly List<VillagerEntry> _mapPanelList = new List<VillagerEntry>();
        private string _mapPanelKey;

        /// <summary>Рисует маршруты на карте после её текстуры, но до легенды и подсказок.</summary>
        internal void DrawMapRoutesBeforeLabels(MapPage page, SpriteBatch batch)
        {
            if (!Context.IsWorldReady || !_config.ShowMapRoutes || !_state.EnableDisplay) return;
            _mapRoutesDrawnBeforeLabels = _worldMapRouteRenderer.Draw(batch, page);
        }

        /// <summary>Дорисовывает маршруты и панель выбора поверх ванильной карты в GameMenu.</summary>
        private void OnRenderedActiveMenu(object sender, RenderedActiveMenuEventArgs e)
        {
            bool routesAlreadyDrawn = _mapRoutesDrawnBeforeLabels;
            _mapRoutesDrawnBeforeLabels = false;

            if (!Context.IsWorldReady || !_config.ShowMapRoutes) return;

            MapPage page = GetVisibleMapPage();
            if (page == null)
            {
                _worldMapRouteRenderer.PanelBounds = Rectangle.Empty;
                _mapPanelMaxScroll = 0;
                _mapPanelSearchFocused = false;
                _mapFavOpen = false;
                _mapFavScroll = 0;
                return;
            }

            EnsureMapTextInput();

            try
            {
                // Патч MapPage.drawMap уже нарисовал слой: повторный Draw удвоил бы прозрачность.
                if (!routesAlreadyDrawn && _state.EnableDisplay)
                    _worldMapRouteRenderer.Draw(e.SpriteBatch, page);

                DrawMapNpcPanel(e.SpriteBatch, page);
                DrawMapRouteTooltip(e.SpriteBatch);
                page.drawMouse(e.SpriteBatch);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ошибка отрисовки маршрута на карте: {ex.Message}", LogLevel.Error);
            }
        }

        /// <summary>Ставит панель снаружи карты, если есть место; иначе оставляет больший отступ внутри.</summary>
        private static Rectangle MapPanelRect(MapPage page, int panelW, int panelH)
        {
            int mapX = page.mapBounds.X;
            int mapY = page.mapBounds.Y;
            int mapW = page.mapBounds.Width * WorldMapProjection.MapPixelZoom;

            const int gap = 24;
            int top = Math.Max(8, mapY);
            int outsideH = Math.Max(120, Math.Min(panelH, Game1.uiViewport.Height - top - 8));

            int leftX = mapX - panelW - gap;
            if (leftX >= 8)
                return new Rectangle(leftX, top, panelW, outsideH);

            int rightX = mapX + mapW + gap;
            if (rightX + panelW <= Game1.uiViewport.Width - 8)
                return new Rectangle(rightX, top, panelW, outsideH);

            int x = Math.Max(64, mapX + Math.Max(28, gap + 4));
            int y = Math.Max(8, mapY + Math.Max(24, gap));
            int width = Math.Min(panelW, Math.Max(140, Game1.uiViewport.Width - x - 8));
            int height = Math.Min(panelH, Math.Max(120, Game1.uiViewport.Height - y - 8));
            return new Rectangle(x, y, width, height);
        }

        /// <summary>Список панели: жители с точкой на этой карте, отфильтрованные поиском; кешируется по ключу.</summary>
        private List<VillagerEntry> MapPanelList(MapPage page)
        {
            string key = KeyText.Format(page.mapRegion.Id) + "|" + _registry.TotalNpcListVersion + "|" + _registry.Store.Revision
                + "|" + _state.SelectedNpcVersion + "|" + KeyText.Format(_state.MapSearch);

            if (string.Equals(key, _mapPanelKey, StringComparison.Ordinal)) return _mapPanelList;

            _mapPanelKey = key;
            _mapPanelList.Clear();

            var villagers = _registry.Villagers;
            for (int i = 0; i < villagers.Count; i++)
            {
                var villager = villagers[i];

                // Только те, чей маршрут виден на этой карте: иначе выбор ничего не изменит.
                if (_registry.Store.HasRoute(villager.Name)
                    && NpcListQuery.MatchesName(villager.Name, villager.DisplayName, _state.MapSearch)
                    && _worldMapRouteRenderer.HasPointOnMap(page, villager.Name))
                    _mapPanelList.Add(villager);
            }

            // Порядок только по имени: выбранная строка остаётся на месте и не исчезает.
            _mapPanelList.Sort((a, b) =>
                string.Compare(a.DisplayName ?? a.Name, b.DisplayName ?? b.Name,
                    StringComparison.CurrentCultureIgnoreCase));

            return _mapPanelList;
        }

        /// <summary>Панель слева: поиск, счётчик выбранных и строки NPC с отметкой выбора.</summary>
        private void DrawMapNpcPanel(SpriteBatch batch, MapPage page)
        {
            var entries = MapPanelList(page);

            SpriteFont small = Game1.smallFont;
            const int pad = 16;
            const int headerGap = 8;
            int searchH = Math.Max(34, UiMetrics.ControlH);
            int rowH = Math.Max(44, UiMetrics.SmallLineH + 18);
            const int avatar = 30;
            const int swatch = 12;
            const int swatchFrame = 22;
            int mapW = page.mapBounds.Width * WorldMapProjection.MapPixelZoom;
            int mapH = page.mapBounds.Height * WorldMapProjection.MapPixelZoom;

            int panelW = Math.Min(320, Math.Max(240, mapW / 3));
            panelW = Math.Min(panelW, Math.Max(140, mapW - 24));
            int panelH = Math.Max(160, mapH - 24);
            var panel = MapPanelRect(page, panelW, panelH);
            _worldMapRouteRenderer.PanelBounds = panel;

            UiTheme.DrawPanel(batch, panel);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            // Поле поиска как в остальных списках: светлая плашка, мигающий курсор, крестик.
            int searchY = panel.Y + pad;
            _mapPanelSearchRect = new Rectangle(panel.X + pad, searchY,
                panel.Width - pad * 2, searchH);
            _mapPanelClearRect = UiSearchField.Draw(batch, _mapPanelSearchRect, _state.MapSearch,
                LocalizationHelper.Get(Helper.Translation, "map.panel.search"),
                _mapPanelSearchFocused);

            // «Избранное (N)»: жёлтая плашка под поиском, она не уезжает при прокрутке списка.
            string favLabel = LocalizationHelper.Get(Helper.Translation, "map.panel.favorites",
                new { count = _state.SelectedNpcNames.Count });
            _mapFavHeaderRect = new Rectangle(panel.X + pad, _mapPanelSearchRect.Bottom + headerGap,
                panel.Width - pad * 2, searchH);
            IClickableMenu.drawTextureBox(batch, Game1.menuTexture, UiTheme.BoxSource,
                _mapFavHeaderRect.X, _mapFavHeaderRect.Y, _mapFavHeaderRect.Width,
                _mapFavHeaderRect.Height,
                _mapFavHeaderRect.Contains(mouse) ? Color.White : UiColors.RowSelected, 0.72f, false);
            CutMapPlateCorners(batch, _mapFavHeaderRect);

            // Стрелка на правом краю говорит, что плашка раскрывает список.
            const int chevronW = 24;
            DrawMapChevron(batch, new Rectangle(
                _mapFavHeaderRect.Right - chevronW - 8, _mapFavHeaderRect.Y,
                chevronW, _mapFavHeaderRect.Height), UiColors.Ink, _mapFavOpen);

            int labelW = Math.Max(1, _mapFavHeaderRect.Width - chevronW - 30);
            UiText.Draw(batch, small, UiText.Fit(small, favLabel, labelW),
                new Rectangle(_mapFavHeaderRect.X + 14, _mapFavHeaderRect.Y,
                    labelW, _mapFavHeaderRect.Height),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);

            int listTop = _mapFavHeaderRect.Bottom + headerGap;
            int listBottom = panel.Bottom - pad;
            int visibleRows = Math.Max(1, (listBottom - listTop) / rowH);
            int listH = visibleRows * rowH;
            int maxScroll = Math.Max(0, entries.Count - visibleRows);
            _mapPanelMaxScroll = maxScroll;
            _mapPanelScroll = Math.Clamp(_mapPanelScroll, 0, maxScroll);

            bool scrollable = maxScroll > 0;
            int contentRight = panel.Right - pad - (scrollable ? MapScrollW + MapScrollGap : 0);
            int end = Math.Min(_mapPanelScroll + visibleRows, entries.Count);

            _mapPanelRows.Clear();
            _worldMapRouteRenderer.HoverNpc = null;

            if (entries.Count == 0)
            {
                UiText.Draw(batch, small,
                    LocalizationHelper.Get(Helper.Translation, "map.panel.empty"),
                    new Rectangle(panel.X + pad, listTop, panel.Width - pad * 2, rowH),
                    UiColors.Muted, UiTextAlign.Left, 1f, true, 0.88f, null);
            }

            for (int i = _mapPanelScroll; i < end; i++)
            {
                var villager = entries[i];
                int rowY = listTop + (i - _mapPanelScroll) * rowH;
                var rowRect = new Rectangle(panel.X + pad, rowY,
                    Math.Max(1, contentRight - panel.X - pad), rowH);

                // Выбранная строка остаётся в общем списке и одновременно висит в избранном.
                bool selected = _state.SelectedNpcNames.Contains(villager.Name);
                if (selected)
                {
                    UiTheme.DrawRowFill(batch, rowRect, UiColors.RowSelected);
                    UiTheme.DrawRowFrame(batch, rowRect, UiColors.RowFrame);
                }
                else if (rowRect.Contains(mouse))
                {
                    UiTheme.DrawRowFill(batch, rowRect, UiColors.RowHover);
                    UiTheme.DrawRowFrame(batch, rowRect, UiColors.RowFrame);
                }

                var avatarRect = new Rectangle(rowRect.X + 6, rowY + (rowH - avatar) / 2,
                    avatar, avatar);
                DrawMapAvatar(batch, small, villager.Name, villager.DisplayName, avatarRect);

                int nameX = avatarRect.Right + 8;

                // Цвет маршрута стоит перед именем: он объясняет точки на карте.
                if (_worldMapRouteRenderer.TryGetColor(villager.Name, out Color routeColor))
                {
                    DrawMapSwatch(batch, nameX, rowY + (rowH - swatchFrame) / 2,
                        routeColor, swatchFrame, swatch);
                    nameX += swatchFrame + 8;
                }

                string fullName = string.IsNullOrEmpty(villager.DisplayName)
                    ? villager.Name : villager.DisplayName;
                int nameW = Math.Max(40, contentRight - nameX);
                string shown = UiText.Fit(small, fullName, nameW);
                // Имя всегда одного цвета: выбор показывает рамка, а не цвет текста.
                UiText.Draw(batch, small, shown, new Rectangle(nameX, rowY, nameW, rowH),
                    UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);

                _mapPanelRows.Add((rowRect, villager.Name));
            }

            var track = new Rectangle(contentRight + MapScrollGap, listTop, MapScrollW, listH);
            int thumbY = 0;
            int thumbH = 0;
            if (scrollable)
            {
                thumbH = UiMath.ThumbHeight(track.Height, entries.Count, visibleRows, 24);
                thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH, _mapPanelScroll, maxScroll);
                UiTheme.DrawScrollbar(batch, track, thumbY, thumbH);
            }

            if (_mapPanelDrag.TryUpdate(track, thumbY, thumbH,
                    _mapPanelMaxScroll, mouse, out int panelScroll))
                _mapPanelScroll = panelScroll;

            DrawMapFavorites(batch, panel, small, rowH, mouse);

            // Открытое избранное закрывает строки: наведение считается после него и только вне его рамки.
            if (!_mapFavArea.Contains(mouse))
            {
                foreach (var row in _mapPanelRows)
                {
                    if (!row.Rect.Contains(mouse)) continue;
                    _worldMapRouteRenderer.HoverNpc = row.Name;
                    break;
                }
            }
        }

        /// <summary>Выпадающее избранное: портрет, цвет маршрута, имя и сброс всего выбора.</summary>
        private void DrawMapFavorites(SpriteBatch batch, Rectangle panel, SpriteFont small, int rowH,
            Point mouse)
        {
            _mapFavRows.Clear();
            _mapFavResetRect = Rectangle.Empty;
            _mapFavArea = Rectangle.Empty;
            var names = _state.SelectedNpcOrder;
            if (!_mapFavOpen || names.Count == 0) return;

            // Последняя строка — кнопка сброса, поэтому имён влезает на две строки меньше.
            int capacity = Math.Max(1, (panel.Bottom - 8 - _mapFavHeaderRect.Bottom) / rowH - 2);
            int rows = Math.Min(names.Count, capacity);
            var area = new Rectangle(_mapFavHeaderRect.X, _mapFavHeaderRect.Bottom + 2,
                _mapFavHeaderRect.Width, (rows + 1) * rowH + 12);
            UiTheme.DrawPanel(batch, area);
            _mapFavArea = area;

            // Лишние имена листаются колесом и бегунком: панель при этом не растёт.
            int maxScroll = Math.Max(0, names.Count - rows);
            _mapFavMaxScroll = maxScroll;
            _mapFavScroll = Math.Clamp(_mapFavScroll, 0, maxScroll);
            bool scrollable = maxScroll > 0;
            int contentRight = area.Right - 8 - (scrollable ? MapScrollW + MapScrollGap : 0);

            const int avatar = 26;
            const int swatch = 10;
            const int swatchFrame = 18;

            int end = Math.Min(_mapFavScroll + rows, names.Count);
            for (int i = _mapFavScroll; i < end; i++)
            {
                string name = names[i];
                var row = new Rectangle(area.X + 8, area.Y + 4 + (i - _mapFavScroll) * rowH,
                    Math.Max(1, contentRight - (area.X + 8)), rowH);

                // Наведение — та же рамка, что у строк других таблиц: заливка на пергаменте сливалась с фоном.
                if (row.Contains(mouse))
                    UiTheme.DrawRowFrame(batch, row, UiColors.RowFrame);

                var npc = _registry.FindNpc(name);
                string fullName = string.IsNullOrEmpty(npc?.displayName) ? name : npc.displayName;
                var avatarRect = new Rectangle(row.X + 4, row.Y + (rowH - avatar) / 2,
                    avatar, avatar);
                DrawMapAvatar(batch, small, name, fullName, avatarRect);

                int nameX = avatarRect.Right + 6;
                // Цвет маршрута в деревянной рамке — тот же образец, что в общем списке.
                if (_worldMapRouteRenderer.TryGetColor(name, out Color routeColor))
                {
                    DrawMapSwatch(batch, nameX, row.Y + (rowH - swatchFrame) / 2,
                        routeColor, swatchFrame, swatch);
                    nameX += swatchFrame + 6;
                }

                int textW = Math.Max(1, row.Right - 6 - nameX);
                UiText.Draw(batch, small, UiText.Fit(small, fullName, textW),
                    new Rectangle(nameX, row.Y, textW, rowH),
                    UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);

                _mapFavRows.Add((row, name));
            }

            var track = new Rectangle(contentRight + MapScrollGap, area.Y + 4, MapScrollW, rows * rowH);
            int thumbY = 0;
            int thumbH = 0;
            if (scrollable)
            {
                thumbH = UiMath.ThumbHeight(track.Height, names.Count, rows, 24);
                thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH, _mapFavScroll, maxScroll);
                UiTheme.DrawScrollbar(batch, track, thumbY, thumbH);
            }

            if (_mapFavDrag.TryUpdate(track, thumbY, thumbH,
                    _mapFavMaxScroll, mouse, out int favScroll))
                _mapFavScroll = favScroll;

            // Сброс всего избранного: кнопка с отступом от края окна, чтобы не слипаться с рамкой панели.
            var reset = new Rectangle(area.X + 10, area.Y + 10 + rows * rowH,
                area.Width - 20, rowH - 4);
            UiTheme.DrawButton(batch, reset,
                LocalizationHelper.Get(Helper.Translation, "map.panel.favorites.reset"),
                reset.Contains(mouse), null, null, UiTheme.ButtonStyle.Danger);
            _mapFavResetRect = reset;
        }

        /// <summary>Образец цвета маршрута в деревянной рамке: одинаковый в обоих списках карты.</summary>
        private static void DrawMapSwatch(SpriteBatch batch, int x, int y, Color color,
            int frame, int swatch)
        {
            UiTheme.DrawWoodTrack(batch, new Rectangle(x, y, frame, frame), Color.White);
            int inset = (frame - swatch) / 2;
            batch.Draw(Game1.staminaRect,
                new Rectangle(x + inset, y + inset, swatch, swatch), color);
        }

        /// <summary>Аватар строки: портрет или лицо NPC, а без них — первая буква имени.</summary>
        private void DrawMapAvatar(SpriteBatch batch, SpriteFont small, string name,
            string displayName, Rectangle rect)
        {
            var npc = _registry.FindNpc(name);
            if (NpcAvatarDraw.TryDraw(batch, npc, npc?.Portrait, rect,
                    preferPortrait: !_config.ShowGameFaces)) return;

            string whole = !string.IsNullOrEmpty(displayName) ? displayName : npc?.displayName;
            if (string.IsNullOrEmpty(whole)) whole = name;

            string initial = string.IsNullOrEmpty(whole) ? "?" : whole.Substring(0, 1).ToUpperInvariant();
            Vector2 size = small.MeasureString(initial);
            batch.DrawString(small, initial,
                new Vector2(rect.X + (rect.Width - size.X) / 2f,
                            rect.Y + (rect.Height - size.Y) / 2f), UiColors.InkSoft);
        }

        /// <summary>Сброс избранного с карты: общее правило ModEntry плюс прокрутка своей панели.</summary>
        private void ClearMapFavorites()
        {
            ResetNpcSelection();
            _mapPanelScroll = 0;
        }

        /// <summary>Пиксельное скругление плашки: углы закрываются фоном панели ступеньками по 3 px.</summary>
        private static void CutMapPlateCorners(SpriteBatch b, Rectangle r)
        {
            const int step = 3;
            var pixel = new Rectangle(UiTheme.BoxSource.X + 16, UiTheme.BoxSource.Y + 16, 1, 1);

            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Y, step * 2, step), pixel, Color.White);
            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Y + step, step, step), pixel, Color.White);
            b.Draw(Game1.menuTexture, new Rectangle(r.Right - step * 2, r.Y, step * 2, step), pixel, Color.White);
            b.Draw(Game1.menuTexture, new Rectangle(r.Right - step, r.Y + step, step, step), pixel, Color.White);
            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Bottom - step, step * 2, step), pixel, Color.White);
            b.Draw(Game1.menuTexture, new Rectangle(r.X, r.Bottom - step * 2, step, step), pixel, Color.White);
            b.Draw(Game1.menuTexture, new Rectangle(r.Right - step * 2, r.Bottom - step, step * 2, step), pixel, Color.White);
            b.Draw(Game1.menuTexture, new Rectangle(r.Right - step, r.Bottom - step * 2, step, step), pixel, Color.White);
        }

        /// <summary>Стрелка вниз или вверх из квадратных пикселей: та же, что в инспекторе.</summary>
        private static void DrawMapChevron(SpriteBatch b, Rectangle area, Color color, bool up)
        {
            const int cell = 3;
            int x = area.Center.X - cell * 2;
            int y = area.Y + (area.Height - cell * 3) / 2;
            int wideRow = up ? y + cell * 2 : y;
            int pointRow = up ? y : y + cell * 2;

            b.Draw(Game1.staminaRect, new Rectangle(x, wideRow, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 4, wideRow, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell, y + cell, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 3, y + cell, cell, cell), color);
            b.Draw(Game1.staminaRect, new Rectangle(x + cell * 2, pointRow, cell, cell), color);
        }

        /// <summary>Фокус поиска живёт только пока открыта карта: закрытие карты или GameMenu его сбрасывает.</summary>
        private void UpdateMapSearchFocus()
        {
            if (!_mapPanelSearchFocused) return;
            if (!_config.ShowMapRoutes || GetVisibleMapPage() == null)
                _mapPanelSearchFocused = false;
        }

        /// <summary>Колесо над панелью листает её список, не меняя масштаб карты.</summary>
        private bool TryScrollMapPanel(MouseWheelScrolledEventArgs e)
        {
            if (!_config.ShowMapRoutes) return false;
            if (GetVisibleMapPage() == null) return false;
            if (_worldMapRouteRenderer.PanelBounds.IsEmpty) return false;

            var mouse = new Point((int)e.Position.ScreenPixels.X,
                (int)e.Position.ScreenPixels.Y);
            if (!_worldMapRouteRenderer.PanelBounds.Contains(mouse)) return false;

            // Открытое избранное листается первым: курсор над его списком не двигает общий.
            if (e.Delta != 0 && _mapFavOpen && !_mapFavArea.IsEmpty
                && _mapFavArea.Contains(mouse))
            {
                if (_mapFavMaxScroll > 0)
                    _mapFavScroll = Math.Clamp(_mapFavScroll - Math.Sign(e.Delta),
                        0, _mapFavMaxScroll);
            }
            else if (e.Delta != 0 && _mapPanelMaxScroll > 0)
            {
                _mapPanelScroll = Math.Clamp(_mapPanelScroll - Math.Sign(e.Delta),
                    0, _mapPanelMaxScroll);
            }

            Helper.Input.SuppressScrollWheel();
            return true;
        }

        /// <summary>Показывает имена NPC под курсором карты и подсказку выбора.</summary>
        private void DrawMapRouteTooltip(SpriteBatch batch)
        {
            // Без слоя маршрутов кеш точек не обновляется — старая подсказка была бы ложной.
            if (!_state.EnableDisplay) return;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (_worldMapRouteRenderer.PanelBounds.Contains(mouse)) return;

            if (!_worldMapRouteRenderer.TryGetOwnersAt(mouse.X, mouse.Y, out var names))
                return;

            string text = string.Join("\n", names);
            string hint = LocalizationHelper.Get(Helper.Translation, "map.selection.hint");
            if (!string.IsNullOrEmpty(hint))
                text += "\n" + hint;

            IClickableMenu.drawHoverText(batch, text, Game1.smallFont);
        }

        /// <summary>Ввод в поле поиска панели: карта живёт в GameMenu, поэтому слушаем окно.</summary>
        private void EnsureMapTextInput()
        {
            if (_mapTextInputHooked) return;

            var window = Game1.game1?.Window;
            if (window == null) return;

            window.TextInput += OnMapTextInput;
            _mapTextInputHooked = true;
        }

        private void OnMapTextInput(object sender, TextInputEventArgs e)
        {
            if (!_mapPanelSearchFocused || GetVisibleMapPage() == null) return;

            if (e.Character == '\b')
            {
                if (!string.IsNullOrEmpty(_state.MapSearch))
                {
                    _state.MapSearch = _state.MapSearch.Substring(0, _state.MapSearch.Length - 1);
                    _mapPanelScroll = 0;
                }
                return;
            }

            if (char.IsControl(e.Character)) return;
            if ((_state.MapSearch?.Length ?? 0) >= 30) return;

            _state.MapSearch = (_state.MapSearch ?? string.Empty) + e.Character;
            _mapPanelScroll = 0;
        }

        /// <summary>Клик по полю поиска, крестику или строке панели.</summary>
        private void HandleMapPanelClick(Point mouse)
        {
            if (_mapPanelSearchRect.Contains(mouse))
            {
                if (!_mapPanelClearRect.IsEmpty && _mapPanelClearRect.Contains(mouse))
                    _state.MapSearch = string.Empty;

                // Фокус остаётся в поле и после очистки: игрок сразу набирает новый запрос.
                _mapPanelSearchFocused = true;

                _mapPanelScroll = 0;
                return;
            }

            _mapPanelSearchFocused = false;

            if (_mapFavHeaderRect.Contains(mouse))
            {
                _mapFavOpen = !_mapFavOpen;
                _mapFavScroll = 0;
                return;
            }

            if (_mapFavOpen)
            {
                if (!_mapFavResetRect.IsEmpty && _mapFavResetRect.Contains(mouse))
                {
                    ClearMapFavorites();
                    _mapFavOpen = false;
                    _mapFavScroll = 0;
                    Game1.playSound("smallSelect");
                    return;
                }

                foreach (var row in _mapFavRows)
                {
                    if (!row.Rect.Contains(mouse)) continue;

                    ToggleNpc(row.Name);
                    Game1.playSound("smallSelect");
                    return;
                }

                // Клик внутри раскрытого избранного закрывает его и не снимает выбор со строки под ним.
                bool inOverlay = MapPanelHit.SwallowsClick(true, _mapFavArea.X, _mapFavArea.Y,
                    _mapFavArea.Width, _mapFavArea.Height, mouse.X, mouse.Y);

                _mapFavOpen = false;
                if (inOverlay) return;
            }

            for (int i = 0; i < _mapPanelRows.Count; i++)
            {
                if (!_mapPanelRows[i].Rect.Contains(mouse)) continue;

                ToggleNpc(_mapPanelRows[i].Name);
                Game1.playSound("smallSelect");
                return;
            }
        }

        /// <summary>Перетаскивание бегунка: клик по панели подавлен, поэтому мышь опрашивается каждый кадр.</summary>
        private sealed class ThumbDrag
        {
            private bool _dragging;
            private bool _mouseDown;
            private int _grab;

            /// <summary>Ведёт бегунок за мышью; false — бегунок не тянется, смещение не меняется.</summary>
            public bool TryUpdate(Rectangle track, int thumbY, int thumbH, int maxScroll,
                Point mouse, out int scroll)
            {
                scroll = 0;
                if (Mouse.GetState().LeftButton != ButtonState.Pressed)
                {
                    _dragging = false;
                    _mouseDown = false;
                    return false;
                }

                if (!_mouseDown)
                {
                    _mouseDown = true;
                    if (thumbH <= 0 || !track.Contains(mouse)) return false;

                    var thumb = new Rectangle(track.X, thumbY, track.Width, thumbH);
                    _dragging = true;
                    _grab = thumb.Contains(mouse) ? mouse.Y - thumb.Y : thumbH / 2;
                }

                if (!_dragging) return false;

                // Курсор считается центром бегунка: UiMath держит ту же математику, что у вкладок.
                scroll = UiMath.ScrollFromThumbY(mouse.Y - _grab + thumbH / 2, track.Y,
                    track.Height, thumbH, maxScroll);
                return true;
            }
        }
    }
}
