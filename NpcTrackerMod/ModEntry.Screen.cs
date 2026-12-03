using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Scheduling;
using NpcTrackerMod.Tracking;
using NpcTrackerMod.UI;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Menus;
using StardewValley.Monsters;

namespace NpcTrackerMod
{
    /// <summary>Экранные данные: список NPC локации, сброс экрана и callbacks меню.</summary>
    public partial class ModEntry : Mod
    {
        // Прокрутка легенды карты: панель слева, строки с аватарами и именем.
        private int _mapLegendScroll;
        private int _mapLegendEntryCount;
        private int _mapLegendMaxScroll;
        private bool _mapRoutesDrawnBeforeLabels;
        // Позиция бегунка для перетаскивания: считается при отрисовке, читается в тике.
        private Rectangle _mapLegendTrack;
        private int _mapLegendThumbY;
        private int _mapLegendThumbH;
        private bool _mapLegendDragging;
        private bool _mapLegendMouseDown;
        private int _mapLegendDragOffset;

        /// <summary>Рисует маршруты на карте после её текстуры, но до легенды и подсказок.</summary>
        internal void DrawMapRoutesBeforeLabels(MapPage page, SpriteBatch batch)
        {
            if (!Context.IsWorldReady || !_config.ShowMapRoutes || !_state.EnableDisplay) return;
            _mapRoutesDrawnBeforeLabels = _worldMapRouteRenderer.Draw(batch, page);
        }

        /// <summary>Дорисовывает маршруты поверх ванильной карты в GameMenu.</summary>
        private void OnRenderedActiveMenu(object sender, RenderedActiveMenuEventArgs e)
        {
            bool routesAlreadyDrawn = _mapRoutesDrawnBeforeLabels;
            _mapRoutesDrawnBeforeLabels = false;

            if (!Context.IsWorldReady || !_config.ShowMapRoutes) return;

            MapPage page = GetVisibleMapPage();
            if (page == null)
            {
                _worldMapRouteRenderer.LegendBounds = Rectangle.Empty;
                _mapLegendMaxScroll = 0;
                return;
            }

            try
            {
                if (routesAlreadyDrawn || _worldMapRouteRenderer.Draw(e.SpriteBatch, page))
                {
                    DrawMapRouteLegend(e.SpriteBatch, page);
                    DrawMapRouteTooltip(e.SpriteBatch);
                    page.drawMouse(e.SpriteBatch);
                }
                else
                {
                    _worldMapRouteRenderer.LegendBounds = Rectangle.Empty;
                    _mapLegendMaxScroll = 0;
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ошибка отрисовки маршрута на карте: {ex.Message}", LogLevel.Error);
            }
        }

        /// <summary>Ставит легенду снаружи карты, если есть место; иначе оставляет больший отступ внутри.</summary>
        private static Rectangle MapLegendPanelRect(MapPage page, int panelW, int panelH)
        {
            int mapX = page.mapBounds.X;
            int mapY = page.mapBounds.Y;
            int mapW = page.mapBounds.Width * WorldMapProjection.MapPixelZoom;

            const int gap = 24;
            int leftX = mapX - panelW - gap;
            if (leftX >= 8)
                return new Rectangle(leftX, Math.Max(8, mapY),
                    panelW, Math.Max(120, Math.Min(panelH,
                        Game1.uiViewport.Height - Math.Max(8, mapY) - 8)));

            int rightX = mapX + mapW + gap;
            if (rightX + panelW <= Game1.uiViewport.Width - 8)
                return new Rectangle(rightX, Math.Max(8, mapY),
                    panelW, Math.Max(120, Math.Min(panelH,
                        Game1.uiViewport.Height - Math.Max(8, mapY) - 8)));

            int x = Math.Max(64, mapX + Math.Max(28, gap + 4));
            int y = Math.Max(8, mapY + Math.Max(24, gap));
            int width = Math.Min(panelW, Math.Max(140, Game1.uiViewport.Width - x - 8));
            int height = Math.Min(panelH, Math.Max(120, Game1.uiViewport.Height - y - 8));
            return new Rectangle(x, y, width, height);
        }

        /// <summary>Рисует прокручиваемую легенду слева: цвет маршрута, аватар и имя NPC.</summary>
        private void DrawMapRouteLegend(SpriteBatch batch, MapPage page)
        {
            var entries = _worldMapRouteRenderer.Legend;
            if (entries.Count == 0)
            {
                _worldMapRouteRenderer.LegendBounds = Rectangle.Empty;
                _mapLegendScroll = 0;
                _mapLegendEntryCount = 0;
                _mapLegendMaxScroll = 0;
                return;
            }

            // Смена состава NPC возвращает список к началу, а не оставляет случайную позицию.
            if (entries.Count != _mapLegendEntryCount)
            {
                _mapLegendEntryCount = entries.Count;
                _mapLegendScroll = 0;
            }

            SpriteFont font = Game1.dialogueFont;
            string title = LocalizationHelper.Get(Helper.Translation, "map.legend.title",
                new { count = entries.Count });
            int titleH = (int)Math.Ceiling(font.MeasureString(title).Y);

            const int pad = 16;
            const int headerGap = 8;
            int rowH = Math.Max(46, UiMetrics.SmallLineH + 20);
            const int avatar = 36;
            const int swatch = 12;
            const int swatchFrame = 24;
            const int avatarGap = 8;
            const int scrollW = 16;
            const int scrollGap = 6;

            int mapX = page.mapBounds.X;
            int mapY = page.mapBounds.Y;
            int mapW = page.mapBounds.Width * WorldMapProjection.MapPixelZoom;
            int mapH = page.mapBounds.Height * WorldMapProjection.MapPixelZoom;

            int panelW = Math.Min(320, Math.Max(240, mapW / 3));
            panelW = Math.Min(panelW, Math.Max(140, mapW - 24));
            int panelH = Math.Max(160, mapH - 24);
            var panel = MapLegendPanelRect(page, panelW, panelH);
            _worldMapRouteRenderer.LegendBounds = panel;

            UiTheme.DrawPanel(batch, panel);
            batch.DrawString(font, UiText.Fit(font, title, panel.Width - pad * 2),
                new Vector2(panel.X + pad, panel.Y + pad), UiColors.Ink);

            int listTop = panel.Y + pad + titleH + headerGap;
            int listBottom = panel.Bottom - pad;
            int visibleRows = Math.Max(1, (listBottom - listTop) / rowH);
            int listH = visibleRows * rowH;
            int maxScroll = Math.Max(0, entries.Count - visibleRows);
            _mapLegendMaxScroll = maxScroll;
            _mapLegendScroll = Math.Clamp(_mapLegendScroll, 0, maxScroll);

            bool scrollable = maxScroll > 0;
            int contentRight = panel.Right - pad - (scrollable ? scrollW + scrollGap : 0);
            int end = Math.Min(_mapLegendScroll + visibleRows, entries.Count);

            for (int i = _mapLegendScroll; i < end; i++)
            {
                var cell = entries[i];
                int rowY = listTop + (i - _mapLegendScroll) * rowH;
                int colorX = panel.X + pad;
                int colorY = rowY + (rowH - swatchFrame) / 2;
                int avatarX = colorX + swatchFrame + avatarGap;

                // Цвет легенды сидит в деревянной плашке, а не висит голым квадратом.
                UiTheme.DrawWoodTrack(batch,
                    new Rectangle(colorX, colorY, swatchFrame, swatchFrame), Color.White);
                batch.Draw(Game1.staminaRect,
                    new Rectangle(colorX + 6, colorY + 6, swatch, swatch), cell.Color);

                var avatarRect = new Rectangle(avatarX, rowY + (rowH - avatar) / 2,
                    avatar, avatar);
                var npc = _registry.FindNpc(cell.NpcName);
                bool hasAvatar = NpcAvatarDraw.TryDraw(batch, npc, npc?.Portrait,
                    avatarRect, preferPortrait: !_config.ShowGameFaces);

                if (!hasAvatar)
                {
                    string initial = cell.NpcName.Length > 0
                        ? cell.NpcName.Substring(0, 1).ToUpperInvariant() : "?";
                    Vector2 initialSize = font.MeasureString(initial);
                    batch.DrawString(font, initial,
                        new Vector2(avatarRect.X + (avatarRect.Width - initialSize.X) / 2f,
                                    avatarRect.Y + (avatarRect.Height - initialSize.Y) / 2f),
                        new Color(170, 132, 82));
                }

                int nameX = avatarRect.Right + avatarGap;
                int nameW = Math.Max(40, contentRight - nameX);
                float nameY = rowY + (rowH - font.MeasureString("A").Y) / 2f;
                batch.DrawString(font, UiText.Fit(font, cell.NpcName, nameW),
                    new Vector2(nameX, (int)nameY), UiColors.Ink);
            }

            if (scrollable)
            {
                var track = new Rectangle(contentRight + scrollGap, listTop, scrollW, listH);
                int thumbH = UiMath.ThumbHeight(track.Height, entries.Count, visibleRows, 24);
                int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                    _mapLegendScroll, maxScroll);
                _mapLegendTrack = track;
                _mapLegendThumbY = thumbY;
                _mapLegendThumbH = thumbH;
                UiTheme.DrawScrollbar(batch, track, thumbY, thumbH);
            }
            else
            {
                _mapLegendTrack = Rectangle.Empty;
                _mapLegendThumbH = 0;
            }
        }

        /// <summary>Тянет бегунок легенды мышью: жёлоб и бегунок живут вне меню, поэтому состояние мыши читаем в тике.</summary>
        private void UpdateMapLegendDrag()
        {
            if (!_config.ShowMapRoutes || !_state.EnableDisplay || GetVisibleMapPage() == null)
            {
                _mapLegendDragging = false;
                _mapLegendMouseDown = false;
                return;
            }

            bool down = Game1.input?.GetMouseState().LeftButton == ButtonState.Pressed;
            bool justPressed = down && !_mapLegendMouseDown;
            _mapLegendMouseDown = down;
            if (!down)
            {
                _mapLegendDragging = false;
                return;
            }

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (justPressed && _mapLegendThumbH > 0 && _mapLegendTrack.Contains(mouse))
            {
                var thumb = new Rectangle(_mapLegendTrack.X, _mapLegendThumbY,
                    _mapLegendTrack.Width, _mapLegendThumbH);
                _mapLegendDragging = true;
                // Клик по жёлобу ставит бегунок под курсор, а не тянет его с края.
                _mapLegendDragOffset = thumb.Contains(mouse)
                    ? mouse.Y - thumb.Y
                    : _mapLegendThumbH / 2;
            }

            if (!_mapLegendDragging || _mapLegendMaxScroll <= 0) return;

            int travel = _mapLegendTrack.Height - _mapLegendThumbH;
            if (travel <= 0) return;

            int thumbTop = Math.Clamp(mouse.Y - _mapLegendDragOffset,
                _mapLegendTrack.Y, _mapLegendTrack.Y + travel);
            double ratio = (thumbTop - _mapLegendTrack.Y) / (double)travel;
            _mapLegendScroll = (int)Math.Round(ratio * _mapLegendMaxScroll);
        }

        /// <summary>Колесо над легендой листает её список, не меняя масштаб карты.</summary>
        private bool TryScrollMapLegend(MouseWheelScrolledEventArgs e)
        {
            if (!_config.ShowMapRoutes || !_state.EnableDisplay) return false;
            if (GetVisibleMapPage() == null) return false;
            if (_worldMapRouteRenderer.LegendBounds.IsEmpty) return false;

            var mouse = new Point((int)e.Position.ScreenPixels.X,
                (int)e.Position.ScreenPixels.Y);
            if (!_worldMapRouteRenderer.LegendBounds.Contains(mouse)) return false;

            if (e.Delta != 0 && _mapLegendMaxScroll > 0)
            {
                _mapLegendScroll = Math.Clamp(_mapLegendScroll - Math.Sign(e.Delta),
                    0, _mapLegendMaxScroll);
            }

            Helper.Input.SuppressScrollWheel();
            return true;
        }

        /// <summary>Показывает имена NPC под курсором карты и подсказку выбора.</summary>
        private void DrawMapRouteTooltip(SpriteBatch batch)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (_worldMapRouteRenderer.LegendBounds.Contains(mouse)) return;

            if (!_worldMapRouteRenderer.TryGetOwnersAt(mouse.X, mouse.Y, out var names))
                return;

            string text = string.Join("\n", names);
            string hint = LocalizationHelper.Get(Helper.Translation, "map.selection.hint");
            if (!string.IsNullOrEmpty(hint))
                text += "\n" + hint;

            IClickableMenu.drawHoverText(batch, text, Game1.smallFont);
        }

        /// <summary>Выбирает NPC с карты или забирает клик у легенды; false — клик остаётся ванильной карте.</summary>
        private bool TryHandleMapSelection(SButton button)
        {
            if (button != SButton.MouseLeft) return false;
            if (!_config.ShowMapRoutes || !_state.EnableDisplay) return false;
            if (GetVisibleMapPage() == null) return false;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (_worldMapRouteRenderer.LegendBounds.Contains(mouse))
            {
                // Иначе MapPage переключит вкладку GameMenu и откроет инвентарь.
                Helper.Input.Suppress(button);
                return true;
            }
            if (!_worldMapRouteRenderer.TryGetOwnersAt(mouse.X, mouse.Y, out var names))
                return false;

            SelectNpcsOnMap(names);
            Helper.Input.Suppress(button);
            Game1.playSound("smallSelect");
            return true;
        }

        /// <summary>Клик выбирает всех NPC маркера; повторный по той же группе снимает выбор.</summary>
        private void SelectNpcsOnMap(List<string> names)
        {
            if (names == null || names.Count == 0) return;

            var targets = new HashSet<string>(names, StringComparer.Ordinal);
            if (targets.SetEquals(_state.SelectedNpcNames))
            {
                _state.SelectedNpcNames.Clear();
                _state.CurrentNpcName = null;
                _state.StepNpcName = null;
            }
            else
            {
                _state.SelectedNpcNames.Clear();
                _state.SelectedNpcNames.UnionWith(targets);
                _state.CurrentNpcName = names[0];
                _state.StepNpcName = names[0];
            }

            _state.NotifySelectedNpcNamesChanged();
            _state.SwitchTargetNPC = _state.SelectedNpcNames.Count > 0;
            _state.CurrentNpcName = NpcSelection.ResolveCurrentAfterRemoval(
                _state.SelectedNpcNames, _state.CurrentNpcName);
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Карта может быть отдельным меню или вкладкой GameMenu.</summary>
        private static MapPage GetVisibleMapPage()
        {
            if (Game1.activeClickableMenu is MapPage page) return page;

            if (Game1.activeClickableMenu is GameMenu gameMenu
                && gameMenu.currentTab == GameMenu.mapTab)
                return gameMenu.GetCurrentPage() as MapPage;

            return null;
        }

        private void OpenMenu()
        {
            _reopenMenuAfterInspector = false;

            // Список NPC мог устареть, пока меню было закрыто.
            RefreshCurrentNpcList(_state);

            Game1.activeClickableMenu = new TrackingMenu(
                Monitor, _state, _registry, _tileRenderer, _config,
                () => Helper.WriteConfig(_config),
                Helper.Translation,
                () => _routeSync?.State ?? RouteSyncState.Singleplayer,
                npcName => OpenInspectorForNpc(npcName),
                RequestRoutesForStepNpc);
        }

        /// <summary>Обновляет список NPC текущей локации для экрана игрока.</summary>
        private void RefreshCurrentNpcList(ModState state)
        {
            state.CurrentNpcList.Clear();

            var characters = Game1.currentLocation?.characters;
            if (characters == null || characters.Count == 0)
            {
                state.CurrentNpcName = state.SwitchTargetNPC
                    ? state.SelectedNpcNames.FirstOrDefault()
                    : null;
                return;
            }

            var inLocation = new HashSet<string>(StringComparer.Ordinal);
            foreach (var npc in characters)
            {
                if (npc?.Name != null) inLocation.Add(npc.Name);
            }

            foreach (string name in _registry.TotalNpcList)
            {
                if (inLocation.Contains(name)) state.CurrentNpcList.Add(name);
            }
            state.CurrentNpcList.Sort(StringComparer.Ordinal);

            // CurrentNpcName — только реально выбранный NPC, а не первый житель локации.
            if (!state.SwitchTargetNPC || state.SelectedNpcNames.Count == 0)
                state.CurrentNpcName = null;
            else if (string.IsNullOrEmpty(state.CurrentNpcName)
                || !state.SelectedNpcNames.Contains(state.CurrentNpcName))
                state.CurrentNpcName = state.SelectedNpcNames.FirstOrDefault();
        }

        /// <summary>Сбрасывает флаги дня экрана, не трогая выбор игрока.</summary>
        private static void ResetScreenState(ModState state)
        {
            state.SelectedVariantKey = null;
            state.SwitchBuildVariant = false;
            state.SwitchGetNpcPath = true;
            state.NpcPreviousPositions.Clear();
            state.LastGlobalMode = state.SwitchGlobalNpcPath;
            state.LastAllLocations = state.SwitchTargetLocations;
            state.QuietToday = false;
        }

        /// <summary>Сбрасывает экран при загрузке сохранения, включая выбор из прошлого мира.</summary>
        private static void ResetScreenStateForSave(ModState state)
        {
            ResetScreenState(state);
            state.SelectedNpcNames.Clear();
            state.NotifySelectedNpcNamesChanged();
            state.CurrentNpcName = null;
            state.CurrentNpcList.Clear();
            state.SwitchTargetNPC = false;
            state.NpcSelected = 0;
            state.PreviousLocationName = null;
            state.NpcCount = 0;
            state.RouteStepMode = false;
            state.RouteStepIndex = 0;
            state.RouteStepTime = 0;
            state.RouteStepTotal = 0;
            state.RouteStepScheduleKey = null;
            state.RouteStepNpcName = null;
            state.RouteStepSnapToTime = false;
            state.LocationSet = false;
            state.RealMillisecondsPerGameMinute = NpcTravelTime.RealMillisecondsPerGameMinute;
        }

        /// <summary>Сбрасывает кеши всех экранов после общего изменения маршрутов.</summary>
        private void RefreshAllScreens()
        {
            foreach (var pair in _runtimes.GetActiveValues())
            {
                var runtime = pair.Value;
                if (runtime == null) continue;

                runtime.Tiles.Clear();
                runtime.State.SwitchGetNpcPath = true;
                runtime.Tracker.InvalidateNpcCache();
                RefreshCurrentNpcList(runtime.State);
            }
        }

        private void LogCurrentLocationWarps()
        {
            var location = Game1.currentLocation;
            if (location == null)
            {
                Monitor.Log("Не удалось прочитать варпы: текущая локация ещё не загружена.", LogLevel.Warn);
                return;
            }

            Monitor.Log($"Варпы локации «{location.Name}»:", LogLevel.Info);
            foreach (var w in location.warps)
                Monitor.Log($"варп X={w.X}, Y={w.Y} → {w.TargetName}", LogLevel.Debug);
            foreach (var d in location.doors.Pairs)
                Monitor.Log($"дверь X={d.Key.X}, Y={d.Key.Y} → {d.Value}", LogLevel.Debug);
        }

        private List<(string NpcName, string TimeInfo)> GetTileOwners(Point tile) =>
            _tileRenderer.TileOwners.TryGetValue(tile, out var owners)
                ? owners
                : new List<(string NpcName, string TimeInfo)>();

        /// <summary>Рисует debug-граф варпов текущей локации и легенду режима.</summary>
        private void DrawWarpGraph(SpriteBatch batch)
        {
#if DEV_BUILD
            if (!_debugWarpGraph) return;

            string location = Game1.currentLocation?.Name;
            var routeTiles = GetSelectedRouteTiles(location);
            string mode = LocalizationHelper.Get(Helper.Translation,
                _debugWarpGraphRouteOnly ? "debug.legend.route" : "debug.legend.all");
            string legend = LocalizationHelper.Get(Helper.Translation, "debug.legend", new
            {
                mode,
                npc = _state.CurrentNpcName
                    ?? LocalizationHelper.Get(Helper.Translation, "debug.legend.none"),
                graph = _locationMapper.Version
            });

            WarpGraphRenderer.Draw(batch, _locationMapper, location, routeTiles,
                _debugWarpGraphRouteOnly, legend, Helper.Translation);
#endif
        }

        /// <summary>Тайлы выбранного NPC в текущей локации: подсветка его варпов.</summary>
        private HashSet<Point> GetSelectedRouteTiles(string location)
        {
            var tiles = new HashSet<Point>();
            if (string.IsNullOrEmpty(location)) return tiles;

            var names = _state.SelectedNpcNames;

            foreach (string name in names)
            {
                if (string.IsNullOrEmpty(name)) continue;
                if (_pathStore.DayPaths.TryGetValue(name, out var byLocation)
                    && byLocation.TryGetValue(location, out var dayTiles))
                    tiles.UnionWith(dayTiles.Select(t => new Point(t.X, t.Y)));
                if (_pathStore.GlobalPaths.TryGetValue(name, out var globalByLocation)
                    && globalByLocation.TryGetValue(location, out var globalTiles))
                    tiles.UnionWith(globalTiles.Select(t => new Point(t.X, t.Y)));
            }

            return tiles;
        }

        /// <summary>Переключает NPC в множестве выбранных и обновляет состояние для перерисовки.</summary>
        private void ToggleNpc(string npcName)
        {
            if (_state.SelectedNpcNames.Contains(npcName))
                _state.SelectedNpcNames.Remove(npcName);
            else
            {
                _state.SelectedNpcNames.Add(npcName);
                _state.CurrentNpcName = npcName;
                _state.StepNpcName = npcName;
            }

            _state.NotifySelectedNpcNamesChanged();
            _state.SwitchTargetNPC = _state.SelectedNpcNames.Count > 0;
            _state.CurrentNpcName = NpcSelection.ResolveCurrentAfterRemoval(
                _state.SelectedNpcNames, _state.CurrentNpcName);

            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Выделяет всех NPC, которые проходят через тайл в текущем отображаемом маршруте.</summary>
        private void SelectNpcsOnTile(Point tile)
        {
            if (!_tileRenderer.TileOwners.TryGetValue(tile, out var owners)
                || owners.Count == 0) return;

            // Источник — только нарисованные владельцы: DayPaths/GlobalPaths шире видимого режима.
            var names = new HashSet<string>(StringComparer.Ordinal);
            string current = null;

            foreach (var owner in owners)
            {
                if (string.IsNullOrEmpty(owner.NpcName)) continue;
                names.Add(owner.NpcName);
                if (current == null) current = owner.NpcName;
            }

            if (names.Count == 0) return;
            current ??= names.FirstOrDefault();

            if (names.SetEquals(_state.SelectedNpcNames))
            {
                _state.SelectedNpcNames.Clear();
                _state.NotifySelectedNpcNamesChanged();
                _state.CurrentNpcName = null;
                _state.StepNpcName = null;
                _state.SwitchTargetNPC = false;
                _state.SelectedVariantKey = null;
                _state.SwitchBuildVariant = false;
                _tileRenderer.Clear();
                _state.CurrentNpcList.Clear();
                _state.SwitchGetNpcPath = true;
                return;
            }

            // Новый клик по пути задаёт новую группу, а не дополняет старый выбор.
            _state.SelectedNpcNames.Clear();
            foreach (string name in names)
                _state.SelectedNpcNames.Add(name);
            _state.NotifySelectedNpcNamesChanged();

            _state.CurrentNpcName = current;
            _state.StepNpcName = current;
            _state.SwitchTargetNPC = true;
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Инспектор тайла по правому клику в списке NPC: его текущая клетка и все владельцы этой клетки.</summary>
        private void OpenInspectorForNpc(string npcName, bool reopenMenu = true)
        {
            if (string.IsNullOrEmpty(npcName)) return;

            var npc = _registry.FindNpc(npcName);
            if (npc?.currentLocation == null) return;

            var tile = new Point(npc.TilePoint.X, npc.TilePoint.Y);
            _reopenMenuAfterInspector = reopenMenu;

            // На клетке может не быть маршрута (NPC ещё не сдвинулся) — тогда карточка одна.
            if (!_tileRenderer.TileOwners.TryGetValue(tile, out var owners) || owners.Count == 0)
                owners = new List<(string NpcName, string TimeInfo)> { (npcName, null) };

            Game1.activeClickableMenu = new TileInspectMenu(
                Monitor, _state, _registry, tile, owners, _registry.GameNpcs, Helper.Translation,
                ToggleNpc,
                locationName: npc.currentLocation.Name,
                onOpenInMenu: OpenInspectorNpcInMenu,
                onOpenSteps: OpenInspectorNpcInSteps,
                                        showMapPreview: _config.ShowMapPreview,
                        useGameFaces: _config.ShowGameFaces,
                        refreshOwners: GetTileOwners,
                        routeColor: _config.RouteColor);

            Game1.playSound("smallSelect");
        }

        /// <summary>Закрывает инспектор и открывает главное меню с выбранным NPC. Вызывается из TileInspectMenu кнопкой «Меню».</summary>
        private void OpenInspectorNpcInMenu(string npcName)
        {
            _reopenMenuAfterInspector = false;

            // Кнопка «Меню» только открывает меню: NPC не должен становиться выбранным.
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();

            Game1.activeClickableMenu?.exitThisMenu();
            OpenMenu();
        }

        /// <summary>Инспектор → «Шаги»: меню на «Маршрутах» с пошаговым просмотром этого NPC.</summary>
        private void OpenInspectorNpcInSteps(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return;

            _reopenMenuAfterInspector = false;

            // Без выбора NPC не удержится в StepNpc: резолвер берёт только выбранных.
            if (!_state.SelectedNpcNames.Contains(npcName)) ToggleNpc(npcName);

            _state.StepNpcName = npcName;
            _state.RouteStepMode = true;
            _state.SwitchTargetNPC = true;
            _state.SwitchGlobalNpcPath = false;
            // Старт с шага, который идёт сейчас, а не с начала маршрута.
            _state.RouteStepSnapToTime = true;

            // Шаги для этого NPC могли не строиться, пока он не был выбран.
            RequestRoutesForStepNpc();

            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();

            _config.LastActiveTab = TrackingMenu.TabRoutes;
            Game1.activeClickableMenu?.exitThisMenu();
            OpenMenu();
        }

        /// <summary>Инспектор, открытый из списка NPC, по закрытию возвращает в меню на ту же вкладку.</summary>
        private void ReopenMenuAfterInspector()
        {
            if (!_reopenMenuAfterInspector || Game1.activeClickableMenu != null) return;

            // Выставляем до OpenMenu: сам метод тоже сбрасывает флаг.
            _reopenMenuAfterInspector = false;
            if (!Context.IsWorldReady || Game1.CurrentEvent != null) return;

            OpenMenu();
        }

        private void PopulateModSources()
        {
            _registry.NpcModSource.Clear();
            foreach (string name in _registry.TotalNpcList)
            {
                bool known = _registry.GameNpcs == null || _registry.FindNpc(name) != null;
                bool custom = _scheduleLoader.NpcModNames.TryGetValue(name, out string mod);
                _scheduleLoader.NpcModIds.TryGetValue(name, out string modId);

                string id = custom ? modId : known ? "vanilla" : "unknown";
                string display = custom
                    ? mod
                    : Helper.Translation.Get(known ? "source.vanilla" : "source.unknown").ToString();

                _registry.NpcModIds[name] = id;
                _registry.NpcModSource[name] = DisplayText.Source(id, display, Helper.Translation);
            }

            _registry.NotifyModSourcesChanged();
        }

        private void ClearDay()
        {
            // Экранные кеши и флаги дня чистим у каждого игрока сплитскрина.
            foreach (var pair in _runtimes.GetActiveValues())
            {
                var runtime = pair.Value;
                if (runtime == null) continue;

                runtime.Tiles.Clear();
                runtime.Tiles.NpcPositionColors.Clear();

                var state = runtime.State;
                state.NpcPreviousPositions.Clear();
                    state.SwitchGetNpcPath = false;
                state.NpcCount = 0;
                state.RouteStepIndex = 0;
                state.RouteStepTime = 0;
                state.RouteStepTotal = 0;
                state.RouteStepScheduleKey = null;
                state.RouteStepNpcName = null;
                state.RouteStepSnapToTime = false;
                state.CurrentNpcList.Clear();
                state.CurrentNpcName = state.SelectedNpcNames.FirstOrDefault();

                // Сбрасываем выбранный вариант — данные варианта будут перестроены в новый день.
                state.SelectedVariantKey = null;
                state.SwitchBuildVariant = false;

                // Текущие режимы запоминаем, чтобы отловить их смену позже.
                state.LastGlobalMode = state.SwitchGlobalNpcPath;
                state.LastAllLocations = state.SwitchTargetLocations;
            }

            _registry.ClearDay();
            _pathStore.ClearDay();

            _routeBuildQueue.Clear();
            _dayRoutesQueued.Clear();
            _localFallbackBuild = false;

            // Глобальные маршруты переживают смену дня: их состав зависит от расписаний, а не от даты.
            // Сбрасывает их только загрузка сохранения (OnSaveLoaded) или смена When-условий у NPC.
            _routeBuildRunning = false;
            _routeBuildOnCompleted = null;
            _routeBuildPauseTicks = 0;
            _broadcastAfterRoutePreload = false;
            _lastTransfer = null;
        }
    }
}
